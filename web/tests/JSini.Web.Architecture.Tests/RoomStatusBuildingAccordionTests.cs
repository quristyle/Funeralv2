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
/// 빈소현황(<c>/funeral/room-status</c>)의 건물별 섹션 구분과 아코디언 접기/펼치기 동작을 검증한다.
/// </summary>
public sealed class RoomStatusBuildingAccordionTests
{
    [Fact]
    public void 건물별로_호실을_묶어_요약수를_계산하고_건물미지정_호실은_뒤에_배치한다()
    {
        var rooms = new List<FuneralStatus>
        {
            new()
            {
                RoomId = "r-0",
                RoomName = "미지정실",
                BuildingId = null,
                BuildingName = null,
                Status = "EMPTY",
            },
            new()
            {
                RoomId = "r-1",
                RoomName = "특1호실",
                BuildingId = "bld-1",
                BuildingName = "본관",
                Status = "USING",
                DeceasedId = "dec-1",
                DeceasedName = "홍길동",
                DeviceCount = 2,
                OnlineDeviceCount = 1,
            },
            new()
            {
                RoomId = "r-2",
                RoomName = "특2호실",
                BuildingId = "bld-1",
                BuildingName = "본관",
                Status = "EMPTY",
                DeviceCount = 2,
                OnlineDeviceCount = 2,
            },
            new()
            {
                RoomId = "r-3",
                RoomName = "신관 101호",
                BuildingId = "bld-2",
                BuildingName = "신관",
                Status = "USING",
                DeceasedId = "dec-2",
                DeceasedName = "김철수",
            },
        };

        var sections = RoomStatus.BuildBuildingSections(rooms);

        Assert.Equal(3, sections.Count);

        Assert.Equal("bld-1", sections[0].Key);
        Assert.Equal("본관", sections[0].Name);
        Assert.Equal(2, sections[0].TotalCount);
        Assert.Equal(1, sections[0].UsingCount);
        Assert.Equal(1, sections[0].EmptyCount);
        Assert.Equal(1, sections[0].OfflineRoomCount);
        Assert.Equal(["r-1", "r-2"], sections[0].Rooms.Select(r => r.RoomId));

        Assert.Equal("bld-2", sections[1].Key);
        Assert.Equal("신관", sections[1].Name);
        Assert.Equal(1, sections[1].TotalCount);
        Assert.Equal(1, sections[1].UsingCount);
        Assert.Equal(0, sections[1].EmptyCount);
        Assert.Equal(0, sections[1].OfflineRoomCount);

        Assert.Equal(RoomStatus.UnassignedBuildingKey, sections[2].Key);
        Assert.Equal("건물 미지정", sections[2].Name);
        Assert.Equal(1, sections[2].TotalCount);
        Assert.Equal(0, sections[2].UsingCount);
        Assert.Equal(1, sections[2].EmptyCount);
    }

    [Fact]
    public async Task 빈소현황_화면은_건물별_아코디언_섹션과_요약_및_모두펼치기_접기_버튼을_렌더링한다()
    {
        var board = CreateMultiBuildingBoard();

        var html = await RenderRoomStatusAsync(board);

        Assert.Contains("fn-building-sections", html);
        Assert.Contains("2개 건물", html);
        // 접기·펴기는 조회판의 단추가 아니라 결과 줄의 글자 토글 하나다 — 지금 펼쳐져 있으니 「모두 접기」만 선다.
        Assert.Contains("fn-board-bar__fold", html);
        Assert.Contains("모두 접기", html);
        Assert.DoesNotContain("모두 펼치기", html);
        Assert.True(html.IndexOf("fn-board-bar__fold", StringComparison.Ordinal) > html.IndexOf("fn-board-bar", StringComparison.Ordinal));
        Assert.True(html.IndexOf("모두 접기", StringComparison.Ordinal) > html.IndexOf("commsch", StringComparison.Ordinal));
        Assert.DoesNotContain("fn-status-summary", html);
        Assert.DoesNotContain("jsini-stat__value", html);
        Assert.DoesNotContain("장비가 다 안 붙은 호실이 1곳 있습니다.</", html);

        var mainIdx = html.IndexOf("본관 빈소 현황", StringComparison.Ordinal);
        var annexIdx = html.IndexOf("신관 빈소 현황", StringComparison.Ordinal);
        Assert.True(mainIdx >= 0 && annexIdx > mainIdx);

        var mainSection = html[mainIdx..annexIdx];
        var annexSection = html[annexIdx..];

        Assert.Contains("aria-expanded=\"true\"", mainSection);
        Assert.Contains("전체<b class=\"fn-building-pill__count\">2</b>", mainSection);
        Assert.Contains("사용 중<b class=\"fn-building-pill__count\">1</b>", mainSection);
        Assert.Contains("빈 호실<b class=\"fn-building-pill__count\">1</b>", mainSection);
        Assert.Contains("장비 이상<b class=\"fn-building-pill__count\">1</b>", mainSection);
        Assert.Contains("특1호실", mainSection);
        Assert.Contains("특2호실", mainSection);
        Assert.DoesNotContain("신관 101호", mainSection);

        Assert.Contains("aria-expanded=\"true\"", annexSection);
        Assert.Contains("전체<b class=\"fn-building-pill__count\">1</b>", annexSection);
        Assert.Contains("사용 중<b class=\"fn-building-pill__count\">1</b>", annexSection);
        Assert.Contains("빈 호실<b class=\"fn-building-pill__count\">0</b>", annexSection);
        Assert.Contains("신관 101호", annexSection);
        Assert.Contains("故 김철수", annexSection);
        Assert.DoesNotContain("특1호실", annexSection);
    }

    [Fact]
    public async Task 건물_아코디언을_접으면_해당_건물의_카드만_숨기고_다른_건물은_펼친_채로_유지한다()
    {
        var board = CreateMultiBuildingBoard();

        var html = await RenderRoomStatusAsync(board, collapsedKeys: ["bld-1"]);

        var mainIdx = html.IndexOf("본관 빈소 현황", StringComparison.Ordinal);
        var annexIdx = html.IndexOf("신관 빈소 현황", StringComparison.Ordinal);
        Assert.True(mainIdx >= 0 && annexIdx > mainIdx);

        var mainSection = html[mainIdx..annexIdx];
        var annexSection = html[annexIdx..];

        // 본관은 접혀 있으므로 헤더 요약은 보이되 호실 카드는 렌더되지 않는다.
        Assert.Contains("aria-expanded=\"false\"", mainSection);
        Assert.Contains("전체<b class=\"fn-building-pill__count\">2</b>", mainSection);
        Assert.DoesNotContain("특1호실", mainSection);
        Assert.DoesNotContain("故 홍길동", mainSection);
        Assert.DoesNotContain("특2호실", mainSection);

        // 신관은 펼쳐져 있으므로 호실 카드가 그대로 보인다.
        Assert.Contains("aria-expanded=\"true\"", annexSection);
        Assert.Contains("신관 101호", annexSection);
        Assert.Contains("故 김철수", annexSection);
    }

    [Fact]
    public void 아코디언_개별_토글과_모두접기_모두펼치기가_정상_동작한다()
    {
        var page = new RoomStatus();
        var sections = RoomStatus.BuildBuildingSections(CreateMultiBuildingBoard().Rooms);

        Assert.False(page.IsBuildingCollapsed("bld-1"));
        Assert.False(page.IsBuildingCollapsed("bld-2"));

        page.ToggleBuilding("bld-1");
        Assert.True(page.IsBuildingCollapsed("bld-1"));
        Assert.False(page.IsBuildingCollapsed("bld-2"));

        page.ToggleBuilding("bld-1");
        Assert.False(page.IsBuildingCollapsed("bld-1"));

        page.CollapseAllBuildings(sections);
        Assert.True(page.IsBuildingCollapsed("bld-1"));
        Assert.True(page.IsBuildingCollapsed("bld-2"));

        page.ExpandAllBuildings();
        Assert.False(page.IsBuildingCollapsed("bld-1"));
        Assert.False(page.IsBuildingCollapsed("bld-2"));
    }

    private static RoomBoard CreateMultiBuildingBoard() => new()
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
                DeviceCount = 2,
                OnlineDeviceCount = 1,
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
                DeviceCount = 2,
                OnlineDeviceCount = 2,
            },
            new FuneralStatus
            {
                RoomId = "room-3",
                RoomName = "신관 101호",
                BuildingId = "bld-2",
                BuildingName = "신관",
                FloorId = "flr-2",
                FloorName = "1층",
                Status = "USING",
                DeceasedId = "dec-2",
                DeceasedName = "김철수",
                DeceasedGender = "MALE",
                DeceasedAge = 75,
                UseDays = 1,
            },
        ],
        Summary = new StatusSummary
        {
            TotalRooms = 3,
            UsingRooms = 2,
            EmptyRooms = 1,
            TotalDevices = 4,
            OnlineDevices = 3,
        },
    };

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

    private static async Task<string> RenderRoomStatusAsync(RoomBoard board, IReadOnlyList<string>? collapsedKeys = null)
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        StubRoomStatus.NextBoard = board;
        StubRoomStatus.InitialCollapsedKeys = collapsedKeys ?? [];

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
        public static IReadOnlyList<string> InitialCollapsedKeys { get; set; } = [];

        protected override Task OnInitializedAsync()
        {
            typeof(RoomStatus).GetField("_board", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, NextBoard);
            typeof(RoomStatus).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, (IReadOnlyList<FuneralStatus>)(NextBoard?.Rooms ?? []));

            foreach (var key in InitialCollapsedKeys)
            {
                ToggleBuilding(key);
            }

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
