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
/// 빈소현황(<c>/funeral/room-status</c>) 건물 아코디언 헤더 오른쪽의 건물 링크 표시 계약을 검증한다.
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
    public void 좁은_화면에서도_건물_링크는_헤더_아래줄로_내려가지_않는다()
    {
        // 전 폭으로 펴면 접힌 건물에서 링크가 카드 맨 아래 오른쪽에 앉는다.
        var css = File.ReadAllText(Path.Combine(FuneralRoot, "wwwroot", "funeral.css"));
        var rules = System.Text.RegularExpressions.Regex.Matches(
            css, @"\.fn-building-section__(?:head|actions)\s*\{[^}]*\}");

        Assert.NotEmpty(rules);
        foreach (System.Text.RegularExpressions.Match rule in rules)
        {
            Assert.DoesNotContain("width: 100%", rule.Value);
            Assert.DoesNotContain("flex-wrap: wrap", rule.Value);
        }
    }

    [Fact]
    public async Task 빈소현황은_건물_링크를_각_카드가_아니라_건물_아코디언_헤더_오른쪽에_표시한다()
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

        var sections = RoomStatus.BuildBuildingSections(board.Rooms);
        Assert.Equal(3, sections.Count);
        Assert.NotNull(sections[0].Link);
        Assert.Equal("본관 홈페이지", sections[0].Link!.Title);
        Assert.Equal("https://example.com/main", sections[0].Link!.Href);
        Assert.True(sections[0].Link!.IsExternal);
        Assert.Null(sections[1].Link);
        Assert.NotNull(sections[2].Link);
        Assert.Equal("내부 안내", sections[2].Link!.Title);
        Assert.Equal("/funeral/info/room-history", sections[2].Link!.Href);
        Assert.False(sections[2].Link!.IsExternal);

        var html = await RenderRoomStatusAsync(board);

        var mainStart = html.IndexOf("본관 빈소 현황", StringComparison.Ordinal);
        var annexStart = html.IndexOf("신관 빈소 현황", StringComparison.Ordinal);
        var sideStart = html.IndexOf("별관 빈소 현황", StringComparison.Ordinal);
        Assert.True(mainStart >= 0 && annexStart > mainStart && sideStart > annexStart);

        var mainSection = html[mainStart..annexStart];
        var annexSection = html[annexStart..sideStart];
        var sideSection = html[sideStart..];

        // 본관: 아코디언 헤더의 토글 버튼 뒤에 오른쪽 링크 영역이 한 번 표시되고, 개별 호실 카드에는 표시되지 않는다.
        var mainHeaderEnd = mainSection.IndexOf("</header>", StringComparison.Ordinal);
        Assert.True(mainHeaderEnd > 0);
        var mainHeader = mainSection[..mainHeaderEnd];
        var mainBody = mainSection[mainHeaderEnd..];

        var mainToggleEnd = mainHeader.IndexOf("</button>", StringComparison.Ordinal);
        var mainActionsIdx = mainHeader.IndexOf("fn-building-section__actions", StringComparison.Ordinal);
        Assert.True(mainToggleEnd > 0 && mainActionsIdx > mainToggleEnd);

        Assert.Contains("fn-building-section__link", mainHeader);
        Assert.Contains("href=\"https://example.com/main\"", mainHeader);
        Assert.Contains("target=\"_blank\"", mainHeader);
        Assert.Contains("rel=\"noopener noreferrer\"", mainHeader);
        Assert.Contains("본관 홈페이지", mainHeader);

        Assert.Contains("특1호실", mainBody);
        Assert.Contains("특2호실", mainBody);
        Assert.DoesNotContain("fn-card__building-link", mainBody);
        Assert.DoesNotContain("fn-building-section__link", mainBody);
        Assert.DoesNotContain("https://example.com/main", mainBody);
        Assert.DoesNotContain("본관 홈페이지", mainBody);

        // 신관: URL 이 없으므로 헤더와 본문 모두 링크를 표시하지 않는다.
        Assert.DoesNotContain("fn-building-section__actions", annexSection);
        Assert.DoesNotContain("fn-building-section__link", annexSection);
        Assert.DoesNotContain("제목만 있음", annexSection);

        // 별관: 내부 경로는 아코디언 헤더 오른쪽에 target="_blank" 없이 표시되고 카드에는 표시되지 않는다.
        var sideHeaderEnd = sideSection.IndexOf("</header>", StringComparison.Ordinal);
        Assert.True(sideHeaderEnd > 0);
        var sideHeader = sideSection[..sideHeaderEnd];
        var sideBody = sideSection[sideHeaderEnd..];

        Assert.Contains("fn-building-section__link", sideHeader);
        Assert.Contains("href=\"/funeral/info/room-history\"", sideHeader);
        Assert.DoesNotContain("target=\"_blank\"", sideHeader);
        Assert.Contains("내부 안내", sideHeader);

        Assert.Contains("별관 101호", sideBody);
        Assert.DoesNotContain("내부 안내", sideBody);
        Assert.DoesNotContain("/funeral/info/room-history", sideBody);
    }

    [Fact]
    public async Task 건물_아코디언을_접어도_헤더_오른쪽의_건물_링크는_계속_표시된다()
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
                    Status = "EMPTY",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 1,
                UsingRooms = 0,
                EmptyRooms = 1,
            },
        };

        var html = await RenderRoomStatusAsync(board, collapsedKeys: ["bld-1"]);

        Assert.Contains("aria-expanded=\"false\"", html);
        Assert.Contains("fn-building-section__link", html);
        Assert.Contains("href=\"https://example.com/main\"", html);
        Assert.Contains("본관 홈페이지", html);
        Assert.DoesNotContain("특1호실", html);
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
