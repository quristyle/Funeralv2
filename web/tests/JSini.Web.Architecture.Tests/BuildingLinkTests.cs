using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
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
/// 건물관리(<c>/funeral/building/info</c>)의 링크제목·링크URL 관리와
/// 빈소현황(<c>/funeral/room-status</c>) 카드의 건물 링크 표시 계약을 검증한다.
/// </summary>
public sealed class BuildingLinkTests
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
    public void 건물관리_화면의_그리드와_편집폼에_링크제목과_링크URL_항목이_있다()
    {
        var razor = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "BuildingList.razor"));
        var cs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "BuildingList.razor.cs"));

        Assert.Contains("nameof(Building.LinkTitle)", razor);
        Assert.Contains("Caption=\"링크제목\"", razor);
        Assert.Contains("nameof(Building.LinkUrl)", razor);
        Assert.Contains("Caption=\"링크URL\"", razor);
        Assert.Contains("@bind-Text=\"b.LinkTitle\"", razor);
        Assert.Contains("@bind-Text=\"b.LinkUrl\"", razor);

        Assert.Contains("SafeLinkHrefOf(", cs);
        Assert.Contains("e.Item.LinkTitle", cs);
        Assert.Contains("e.Item.LinkUrl", cs);
    }

    [Fact]
    public void 건물_링크_해석기는_제목과_안전한_URL이_모두_있을_때만_반환한다()
    {
        var external = RoomStatus.ResolveBuildingLink("  장례식장 안내  ", "  https://example.com/guide?a=1  ");
        Assert.NotNull(external);
        Assert.Equal("장례식장 안내", external!.Title);
        Assert.Equal("https://example.com/guide?a=1", external.Href);
        Assert.True(external.IsExternal);

        var httpLink = RoomStatus.ResolveBuildingLink("HTTP 안내", "http://192.168.0.10:8080/info");
        Assert.NotNull(httpLink);
        Assert.True(httpLink!.IsExternal);

        var internalLink = RoomStatus.ResolveBuildingLink("내부 화면", "/funeral/building/info");
        Assert.NotNull(internalLink);
        Assert.Equal("/funeral/building/info", internalLink!.Href);
        Assert.False(internalLink.IsExternal);

        // 제목이나 URL 중 하나라도 비어 있으면 표시하지 않는다.
        Assert.Null(RoomStatus.ResolveBuildingLink(null, "https://example.com"));
        Assert.Null(RoomStatus.ResolveBuildingLink("   ", "https://example.com"));
        Assert.Null(RoomStatus.ResolveBuildingLink("안내", null));
        Assert.Null(RoomStatus.ResolveBuildingLink("안내", "   "));

        // 위험하거나 허용되지 않은 URL 스킴은 차단한다.
        Assert.Null(RoomStatus.ResolveBuildingLink("안내", "javascript:alert(1)"));
        Assert.Null(RoomStatus.ResolveBuildingLink("안내", "data:text/html,hello"));
        Assert.Null(RoomStatus.ResolveBuildingLink("안내", "//evil.example.com"));
        Assert.Null(RoomStatus.ResolveBuildingLink("안내", "example.com/no-scheme"));
    }

    [Fact]
    public async Task 빈소현황_카드는_해당_건물의_링크제목과_URL이_있으면_사용중과_빈호실_모두에_링크를_표시한다()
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
                    BuildingLinkTitle = "본관 홈페이지",
                    BuildingLinkUrl = "https://example.com/main",
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    UseDays = 1,
                },
                new FuneralStatus
                {
                    RoomId = "room-2",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    BuildingLinkTitle = "본관 홈페이지",
                    BuildingLinkUrl = "https://example.com/main",
                    Status = "EMPTY",
                },
                new FuneralStatus
                {
                    RoomId = "room-3",
                    RoomName = "신관 101호",
                    BuildingId = "bld-2",
                    BuildingName = "신관",
                    BuildingLinkTitle = "제목만 있음",
                    BuildingLinkUrl = null,
                    Status = "EMPTY",
                },
                new FuneralStatus
                {
                    RoomId = "room-4",
                    RoomName = "별관 101호",
                    BuildingId = "bld-3",
                    BuildingName = "별관",
                    BuildingLinkTitle = "내부 안내",
                    BuildingLinkUrl = "/funeral/info/room-history",
                    Status = "EMPTY",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 4,
                UsingRooms = 1,
                EmptyRooms = 3,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        var card1Start = html.IndexOf("특1호실", StringComparison.Ordinal);
        var card2Start = html.IndexOf("특2호실", StringComparison.Ordinal);
        var card3Start = html.IndexOf("신관 101호", StringComparison.Ordinal);
        var card4Start = html.IndexOf("별관 101호", StringComparison.Ordinal);
        Assert.True(card1Start >= 0 && card2Start > card1Start && card3Start > card2Start && card4Start > card3Start);

        var card1 = html[card1Start..card2Start];
        var card2 = html[card2Start..card3Start];
        var card3 = html[card3Start..card4Start];
        var card4 = html[card4Start..];

        // 본관 사용 중 카드: 외부 링크 + 새 창 + 링크제목
        Assert.Contains("fn-card__building-link", card1);
        Assert.Contains("href=\"https://example.com/main\"", card1);
        Assert.Contains("target=\"_blank\"", card1);
        Assert.Contains("rel=\"noopener noreferrer\"", card1);
        Assert.Contains("본관 홈페이지", card1);

        // 본관 빈 호실 카드: 동일하게 건물 링크 표시
        Assert.Contains("fn-card__building-link", card2);
        Assert.Contains("href=\"https://example.com/main\"", card2);
        Assert.Contains("target=\"_blank\"", card2);
        Assert.Contains("본관 홈페이지", card2);

        // 신관 카드: URL 이 없으므로 건물 링크를 표시하지 않는다.
        Assert.DoesNotContain("fn-card__building-link", card3);
        Assert.DoesNotContain("제목만 있음", card3);

        // 별관 카드: 내부 경로는 target="_blank" 없이 링크 표시
        Assert.Contains("fn-card__building-link", card4);
        Assert.Contains("href=\"/funeral/info/room-history\"", card4);
        Assert.DoesNotContain("target=\"_blank\"", card4);
        Assert.Contains("내부 안내", card4);
    }

    [Fact]
    public void 백엔드_엔티티와_서비스는_건물_링크_필드와_빈소현황_응답을_연결한다()
    {
        var entity = File.ReadAllText(Path.Combine(ApiRoot, "Entities", "Building.cs"));
        var buildingDtos = File.ReadAllText(Path.Combine(ApiRoot, "DTOs", "BuildingDtos.cs"));
        var buildingService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "BuildingService.cs"));
        var statusDtos = File.ReadAllText(Path.Combine(ApiRoot, "DTOs", "StatusDtos.cs"));
        var statusService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "StatusService.cs"));

        Assert.Contains("[Column(\"link_title\")]", entity);
        Assert.Contains("[Column(\"link_url\")]", entity);
        Assert.Contains("public string? LinkTitle", buildingDtos);
        Assert.Contains("public string? LinkUrl", buildingDtos);
        Assert.Contains("LinkTitle = b.LinkTitle", buildingService);
        Assert.Contains("LinkUrl = b.LinkUrl", buildingService);
        Assert.Contains("public string? BuildingLinkTitle", statusDtos);
        Assert.Contains("public string? BuildingLinkUrl", statusDtos);
        Assert.Contains("BuildingLinkTitle = buildingInfo?.LinkTitle", statusService);
        Assert.Contains("BuildingLinkUrl = buildingInfo?.LinkUrl", statusService);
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
            return WebUtility.HtmlDecode(root.ToHtmlString());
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
