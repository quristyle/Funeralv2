using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using JSini.Web.Funeral.Components.Shared;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 빈소현황(<c>/funeral/room-status</c>) 카드의 고인출상 · 고인변경 · 호실변경(같은 건물 빈 호실)
/// UI 렌더링, 고인 등록 화면 재사용, 그리고 백엔드 계약을 검증한다.
/// </summary>
public sealed class RoomStatusActionsTests
{
    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string RepoRoot() => Directory.GetParent(WebRoot())!.FullName;

    private static string FuneralRoot => Path.Combine(WebRoot(), "src", "Apps", "JSini.Web.Funeral");

    private static string ApiRoot => Path.Combine(RepoRoot(), "microservices", "funeralv2Api");

    [Fact]
    public async Task 사용중_호실_카드에는_고인출상_고인변경_호실변경_버튼이_표시되고_빈호실에는_표시되지_않는다()
    {
        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-1",
                    RoomName = "특1호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    FloorId = "flr-1",
                    FloorName = "2층",
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    DeceasedGender = "MALE",
                    DeceasedAge = 82,
                    UseDays = 2,
                },
                new FuneralStatus
                {
                    RoomId = "room-2",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    FloorId = "flr-1",
                    FloorName = "2층",
                    Status = "EMPTY",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 2,
                UsingRooms = 1,
                EmptyRooms = 1,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        var occupiedCardStart = html.IndexOf("fn-card--in-use", StringComparison.Ordinal);
        var emptyCardStart = html.IndexOf("fn-card--empty", StringComparison.Ordinal);
        Assert.True(occupiedCardStart >= 0 && emptyCardStart > occupiedCardStart);

        var occupiedChunk = html[occupiedCardStart..emptyCardStart];
        var emptyChunk = html[emptyCardStart..];

        Assert.Contains("故 홍길동", occupiedChunk);
        Assert.Contains("고인출상", occupiedChunk);
        Assert.Contains("고인변경", occupiedChunk);
        Assert.Contains("호실변경", occupiedChunk);

        Assert.Contains("현재 비어 있습니다", emptyChunk);
        Assert.DoesNotContain("고인출상", emptyChunk);
        Assert.DoesNotContain("고인변경", emptyChunk);
        Assert.DoesNotContain("호실변경", emptyChunk);
    }

    [Fact]
    public void 호실변경_후보는_같은_건물의_현재호실을_제외한_빈호실만_반환한다()
    {
        var rooms = new List<Room>
        {
            new() { Id = "room-1", BuildingId = "bld-1", FloorName = "2층", Name = "201호" },
            new() { Id = "room-2", BuildingId = "bld-1", FloorName = "2층", Name = "202호" },
            new() { Id = "room-3", BuildingId = "bld-1", FloorName = null, Name = "301호" },
            new() { Id = "room-9", BuildingId = "bld-2", FloorName = "1층", Name = "신관 101호" },
        };

        var options = RoomStatus.BuildSameBuildingEmptyRoomOptions(rooms, "bld-1", "room-1");

        Assert.Equal(2, options.Count);
        Assert.Equal("room-2", options[0].Id);
        Assert.Equal("2층 · 202호", options[0].Label);
        Assert.Equal("room-3", options[1].Id);
        Assert.Equal("301호", options[1].Label);
    }

    [Fact]
    public async Task 고인변경_모드의_DeceasedEditor는_안내배너와_고정호실_및_변경저장_버튼을_표시한다()
    {
        var html = await RenderDeceasedEditorReplaceAsync();

        Assert.Contains("fn-decedit-replace-notice", html);
        Assert.Contains("특1호실", html);
        Assert.Contains("故 홍길동", html);
        Assert.Contains("출상 처리되고, 새 고인이 등록됩니다.", html);
        Assert.Contains("고인 변경 시 기존 고인이 입실 중인 호실로 고정됩니다.", html);
        Assert.Contains("변경 저장", html);
    }

    [Fact]
    public void 프론트와_백엔드는_고인출상_고인변경_같은건물_호실변경_계약을_갖춘다()
    {
        var roomStatusRazor = RazorSource.Read(Path.Combine(FuneralRoot, "Components", "Pages", "RoomStatus.razor"));
        var roomStatusCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "RoomStatus.razor.cs"));
        var editorCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "DeceasedEditor.razor.cs"));
        var funeralApi = File.ReadAllText(Path.Combine(FuneralRoot, "Api", "FuneralApi.cs"));
        var endpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "DeceasedEndpoints.cs"));
        var service = File.ReadAllText(Path.Combine(ApiRoot, "Services", "DeceasedService.cs"));

        // 빈소현황 화면은 고인추가 화면(DeceasedEditor)을 재사용하고 같은 건물 빈 호실만 조회·변경한다.
        Assert.Contains("<DeceasedEditor", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("ReplaceDeceasedId=", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("PresetRoomId=", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("Api.DepartDeceasedAsync(", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("Api.GetAvailableRoomsAsync(", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("buildingId: room.BuildingId", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("excludeRoomId: room.RoomId", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("sameBuildingOnly: true", roomStatusCs, StringComparison.Ordinal);

        // DeceasedEditor 는 고인 변경 시 ReplaceDeceasedAsync 를 호출한다.
        Assert.Contains("Api.ReplaceDeceasedAsync(", editorCs, StringComparison.Ordinal);
        Assert.Contains("ReplaceDeceasedAsync(", funeralApi, StringComparison.Ordinal);
        Assert.Contains("/replace", funeralApi, StringComparison.Ordinal);
        Assert.Contains("sameBuildingOnly", funeralApi, StringComparison.Ordinal);

        // 백엔드는 원자적 고인 교체(/replace)와 같은 건물 호실 변경(sameBuildingOnly)을 제공한다.
        Assert.Contains("group.MapPut(\"/{id}/replace\"", endpoints, StringComparison.Ordinal);
        Assert.Contains("sameBuildingOnly", endpoints, StringComparison.Ordinal);
        Assert.Contains("ReplaceDeceasedAsync(", service, StringComparison.Ordinal);
        Assert.Contains("existing.Status = DeceasedStatus.Departed;", service, StringComparison.Ordinal);
        Assert.Contains("같은 건물의 빈 호실로만 변경할 수 있습니다.", service, StringComparison.Ordinal);
    }

    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext>(new AllowAll());
        services.AddSingleton<ThemeSize>();
        services.AddSingleton<ScreenState>();
        services.AddSingleton<PageTransition>();
        services.AddSingleton<Toasts>();
        services.AddSingleton<ImagePreview>();
        services.AddSingleton(new GatewayClient(new HttpClient(new EmptyJsonHandler()) { BaseAddress = new Uri("http://localhost/") }));
        services.AddSingleton<FuneralApi>();
        services.AddSingleton(new FileUploadClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:59999/") }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<DeviceStatusRelay>();
        return services.BuildServiceProvider();
    }

    private static async Task<string> RenderRoomStatusAsync(RoomBoard board)
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        StubRoomStatus.NextBoard = board;

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubRoomStatus>();
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static async Task<string> RenderDeceasedEditorReplaceAsync()
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubReplaceEditor>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedEditor.Inline)] = true,
                    [nameof(DeceasedEditor.PresetRoomId)] = "room-1",
                    [nameof(DeceasedEditor.ReplaceDeceasedId)] = "dec-1",
                    [nameof(DeceasedEditor.ReplaceDeceasedName)] = "홍길동",
                    [nameof(DeceasedEditor.ReplaceRoomName)] = "특1호실",
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class StubRoomStatus : RoomStatus
    {
        public static RoomBoard? NextBoard { get; set; }

        protected override Task OnInitializedAsync()
        {
            typeof(RoomStatus).GetField("_board", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, NextBoard);
            typeof(RoomStatus).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, (IReadOnlyList<FuneralStatus>)(NextBoard?.Rooms ?? []));
            return Task.CompletedTask;
        }
    }

    private sealed class StubReplaceEditor : DeceasedEditor
    {
        protected override Task OnParametersSetAsync()
        {
            typeof(DeceasedEditor).GetField("_form", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, new DeceasedDetail { Age = 70, RoomId = PresetRoomId });
            typeof(DeceasedEditor).GetField("_tab", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, 0);
            typeof(DeceasedEditor).GetField("_roomDevicesLoading", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, false);
            return Task.CompletedTask;
        }
    }

    private sealed class AllowAll : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => true;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/room-status");
    }

    private sealed class EmptyJsonHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"success\":true,\"data\":{\"result\":[]}}", Encoding.UTF8, "application/json"),
            });
    }
}
