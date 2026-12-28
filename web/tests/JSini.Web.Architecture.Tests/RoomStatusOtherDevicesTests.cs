using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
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
/// 빈소현황(<c>/funeral/room-status</c>) 건물 섹션 내부의 호실별 묶음과
/// 호실 외 장비(그외 묶음) 카드 분리 표시, 필터, 미디어 변경 및 백엔드 계약을 검증한다.
/// </summary>
public sealed class RoomStatusOtherDevicesTests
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

    private static string ApiRoot => Path.Combine(RepoRoot(), "microservices", "funeralv2Api");

    [Fact]
    public void 건물별_섹션은_호실과_호실외_장비를_함께_묶고_장비만_있는_건물도_포함한다()
    {
        var rooms = new List<FuneralStatus>
        {
            new()
            {
                RoomId = "r-1",
                RoomName = "특1호실",
                BuildingId = "bld-1",
                BuildingName = "본관",
                Status = "USING",
                DeceasedId = "dec-1",
                DeceasedName = "홍길동",
            },
        };

        var commonDevices = new List<Device>
        {
            new()
            {
                Id = "dev-2",
                Name = "2층 층별 안내",
                Code = "MAIN-01-0020",
                DeviceType = "ROOM_GUIDE",
                Status = "OFFLINE",
                SortOrder = 2,
                BuildingId = "bld-1",
                BuildingName = "본관",
                FloorId = "flr-2",
                FloorName = "2층",
            },
            new()
            {
                Id = "dev-1",
                Name = "로비 입구 안내",
                Code = "MAIN-01-0010",
                DeviceType = "ENTRANCE_GUIDE",
                Status = "ONLINE",
                SortOrder = 1,
                BuildingId = "bld-1",
                BuildingName = "본관",
            },
            // 호실이 지정된 장비는 그외 묶음에서 제외된다.
            new()
            {
                Id = "dev-room",
                Name = "호실 영정",
                Code = "MAIN-01-0001",
                DeviceType = "FUNERAL_PORTRAIT",
                Status = "ONLINE",
                SortOrder = 0,
                BuildingId = "bld-1",
                BuildingName = "본관",
                RoomId = "r-1",
            },
            // 호실 없이 그외 장비만 존재하는 건물
            new()
            {
                Id = "dev-3",
                Name = "별관 키오스크",
                Code = "SIDE-01-0001",
                DeviceType = "KIOSK",
                Status = "ONLINE",
                SortOrder = 1,
                BuildingId = "bld-3",
                BuildingName = "별관",
            },
            // 건물 미지정 그외 장비
            new()
            {
                Id = "dev-u",
                Name = "임시 안내판",
                Code = "TMP-01-0001",
                DeviceType = "ENTRANCE_GUIDE",
                Status = "UNKNOWN",
                SortOrder = 1,
            },
        };

        var sections = RoomStatus.BuildBuildingSections(rooms, commonDevices);

        Assert.Equal(3, sections.Count);

        // 1. 본관: 호실 1개 + 그외 장비 2대 (SortOrder 순 정렬, RoomId 있는 장비 제외)
        Assert.Equal("bld-1", sections[0].Key);
        Assert.Equal("본관", sections[0].Name);
        Assert.Equal(1, sections[0].TotalCount);
        Assert.Equal(2, sections[0].OtherDeviceCount);
        Assert.Equal(1, sections[0].OnlineOtherDeviceCount);
        Assert.Equal(1, sections[0].OfflineOtherDeviceCount);
        Assert.Equal(["dev-1", "dev-2"], sections[0].OtherDeviceList.Select(d => d.Id));

        // 2. 별관: 호실 0개 + 그외 장비 1대
        Assert.Equal("bld-3", sections[1].Key);
        Assert.Equal("별관", sections[1].Name);
        Assert.Equal(0, sections[1].TotalCount);
        Assert.Equal(1, sections[1].OtherDeviceCount);
        Assert.Equal(["dev-3"], sections[1].OtherDeviceList.Select(d => d.Id));

        // 3. 건물 미지정은 맨 뒤
        Assert.Equal(RoomStatus.UnassignedBuildingKey, sections[2].Key);
        Assert.Equal("건물 미지정", sections[2].Name);
        Assert.Equal(1, sections[2].OtherDeviceCount);
    }

    [Fact]
    public async Task 건물섹션_안에서_호실별_묶음과_그외_장비_묶음을_나누어_카드로_렌더링한다()
    {
        var board = CreateBoardWithCommonDevices();

        var html = await RenderRoomStatusAsync(board);

        // 툴바에 호실 수와 그외 장비 수가 함께 표시된다.
        Assert.Contains("<strong>2</strong>개 호실 표시", html);
        Assert.Contains("<strong>2</strong>대 그외 장비", html);

        // 갱신 시각 옆에 다음 자동 갱신까지 남은 초가 선다.
        Assert.Matches(@"class=""jsini-refresh-status__countdown""[^>]*>4[23]초 후 갱신<", html);

        var mainIdx = html.IndexOf("본관 빈소 현황", StringComparison.Ordinal);
        var annexIdx = html.IndexOf("신관 빈소 현황", StringComparison.Ordinal);
        Assert.True(mainIdx >= 0 && annexIdx > mainIdx);

        var mainSection = html[mainIdx..annexIdx];
        var annexSection = html[annexIdx..];

        // 본관 헤더 요약: 그외 장비 2, 그외 이상 1
        Assert.Contains("그외 장비<b class=\"fn-building-pill__count\">2</b>", mainSection);
        Assert.Contains("그외 이상<b class=\"fn-building-pill__count\">1</b>", mainSection);

        // 본관 내부 순서: 호실별 묶음 → 그외 장비 묶음
        var mainRoomsGroupIdx = mainSection.IndexOf("fn-building-group--rooms", StringComparison.Ordinal);
        var mainOtherGroupIdx = mainSection.IndexOf("fn-building-group--other", StringComparison.Ordinal);
        Assert.True(mainRoomsGroupIdx >= 0 && mainOtherGroupIdx > mainRoomsGroupIdx);

        var mainRoomsChunk = mainSection[mainRoomsGroupIdx..mainOtherGroupIdx];
        var mainOtherChunk = mainSection[mainOtherGroupIdx..];

        // 호실별 묶음에는 호실 카드만 있다.
        Assert.Contains("호실별", mainRoomsChunk);
        Assert.Contains("특1호실", mainRoomsChunk);
        Assert.Contains("故 홍길동", mainRoomsChunk);
        Assert.DoesNotContain("로비 입구 안내", mainRoomsChunk);
        Assert.DoesNotContain("2층 층별 안내", mainRoomsChunk);

        // 그외 묶음에는 호실 외 장비 카드 2장이 표시된다.
        Assert.Contains("그외 장비", mainOtherChunk);
        Assert.Contains("2대", mainOtherChunk);
        Assert.Contains("온라인 1/2", mainOtherChunk);
        Assert.Equal(2, Regex.Matches(mainOtherChunk, @"<article class=""fn-other-device-card ").Count);

        Assert.Matches(@"<a class=""fn-other-device-card__name fn-other-device-card__name-link""[^>]*href=""/funeral/building/device/common-1""[^>]*>\s*로비 입구 안내\s*</a>", mainOtherChunk);
        Assert.Contains("건물 공용", mainOtherChunk);
        Assert.Contains("입구 안내", mainOtherChunk);
        Assert.Contains("MAIN-01-0010", mainOtherChunk);
        Assert.Contains("국화", mainOtherChunk);

        Assert.Matches(@"<a class=""fn-other-device-card__name fn-other-device-card__name-link""[^>]*href=""/funeral/building/device/common-2""[^>]*>\s*2층 층별 안내\s*</a>", mainOtherChunk);
        Assert.Contains("2층 공용", mainOtherChunk);
        Assert.Contains("층별 안내", mainOtherChunk);
        Assert.Contains("MAIN-01-0020", mainOtherChunk);
        Assert.Contains("fn-other-device-card--offline", mainOtherChunk);
        Assert.Contains("오프라인", mainOtherChunk);
        Assert.DoesNotContain("fn-other-device-card__foot\"", mainOtherChunk);
        Assert.DoesNotContain(">장비 상세<", mainOtherChunk);

        // 신관: 그외 장비가 없으면 그외 장비 묶음을 아예 그리지 않는다.
        Assert.Contains("fn-building-group--rooms", annexSection);
        Assert.DoesNotContain("fn-building-group--other", annexSection);
        Assert.DoesNotContain("그외 장비가 없습니다", annexSection);
        Assert.DoesNotContain("fn-other-device-card", annexSection);
    }

    [Fact]
    public async Task 건물_아코디언을_접으면_호실별_묶음과_그외_장비_묶음이_함께_숨겨진다()
    {
        var board = CreateBoardWithCommonDevices();

        var html = await RenderRoomStatusAsync(board, collapsedKeys: ["bld-1"]);

        var mainIdx = html.IndexOf("본관 빈소 현황", StringComparison.Ordinal);
        var annexIdx = html.IndexOf("신관 빈소 현황", StringComparison.Ordinal);
        Assert.True(mainIdx >= 0 && annexIdx > mainIdx);

        var mainSection = html[mainIdx..annexIdx];

        Assert.Contains("aria-expanded=\"false\"", mainSection);
        Assert.Contains("그외 장비<b class=\"fn-building-pill__count\">2</b>", mainSection);
        Assert.DoesNotContain("fn-building-group--rooms", mainSection);
        Assert.DoesNotContain("fn-building-group--other", mainSection);
        Assert.DoesNotContain("로비 입구 안내", mainSection);
    }

    [Fact]
    public async Task 장비이상만_필터는_오프라인_그외_장비만_있는_건물도_표시하고_사용중만_필터는_표시된_건물로_좁힌다()
    {
        var board = CreateBoardWithCommonDevices();

        // 1. 장비 이상만: 본관의 오프라인 그외 장비(2층 층별 안내)만 표시되고, 정상인 로비 입구 안내와 신관은 제외된다.
        var alertHtml = await RenderRoomStatusAsync(board, onlyAlert: true);
        Assert.Contains("본관 빈소 현황", alertHtml);
        Assert.Contains("2층 층별 안내", alertHtml);
        Assert.DoesNotContain("로비 입구 안내", alertHtml);
        Assert.DoesNotContain("신관 빈소 현황", alertHtml);
        Assert.Contains("조건에 맞는 호실이 없습니다.", alertHtml);

        // 2. 사용 중만: 사용 중인 호실이 있는 본관만 표시되고 본관의 그외 장비는 함께 보인다. 신관(빈 호실)은 제외된다.
        var inUseHtml = await RenderRoomStatusAsync(board, onlyInUse: true);
        Assert.Contains("본관 빈소 현황", inUseHtml);
        Assert.Contains("특1호실", inUseHtml);
        Assert.Contains("로비 입구 안내", inUseHtml);
        Assert.DoesNotContain("신관 빈소 현황", inUseHtml);
    }

    [Fact]
    public async Task 그외_장비_카드에서도_영상과_음원을_선택해_저장하고_즉시_갱신할_수_있다()
    {
        var handler = new RecordingMediaHandler();
        await using var provider = CreateServices(handler);

        var page = new RoomStatus();
        InjectServices(page, provider);

        var commonDevice = new Device
        {
            Id = "common-1",
            Name = "로비 입구 안내",
            Code = "MAIN-01-0010",
            DeviceType = "ENTRANCE_GUIDE",
            Status = "ONLINE",
            BuildingId = "bld-1",
            BuildingName = "본관",
            VideoId = "vid-1",
            IsVideoEnabled = true,
            VideoName = "국화",
            MusicId = null,
            IsMusicEnabled = false,
        };

        var board = new RoomBoard
        {
            Rooms = [],
            CommonDevices = [commonDevice],
            Summary = new StatusSummary { TotalDevices = 1, OnlineDevices = 1 },
        };

        typeof(RoomStatus).GetField("_board", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(page, board);
        typeof(RoomStatus).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(page, (IReadOnlyList<FuneralStatus>)board.Rooms);

        await page.OpenMediaPickerAsync(null, commonDevice, RoomStatus.MediaKind.Audio);
        Assert.Contains(handler.Requests, r => r.Contains("funeral/building/source/list?type=AUDIO", StringComparison.Ordinal));

        var nextAudio = new MediaSource { Id = "mus-2", Name = "고요한 성가", ShortName = "성가", SourceType = "AUDIO" };
        await page.SelectMediaAsync(nextAudio);

        Assert.NotNull(handler.LastPutAttribute);
        Assert.Equal("common-1", handler.LastPutAttribute!.DeviceId);
        Assert.Equal("mus-2", handler.LastPutAttribute.MusicId);
        Assert.True(handler.LastPutAttribute.IsMusicEnabled);
        Assert.Equal("vid-1", handler.LastPutAttribute.VideoId);
        Assert.Equal("성가", page.ResolveActiveMusicAbbreviation(commonDevice));
    }

    [Fact]
    public void 백엔드_서비스는_층에만_연결된_호실외_장비도_건물_범위에_포함하고_BuildingId를_복원한다()
    {
        var statusService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "StatusService.cs"));
        var deviceService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "DeviceService.cs"));

        Assert.Contains("d.Floor != null && !d.Floor.IsDeleted && allowedBuildingIds.Contains(d.Floor.BuildingId)", statusService, StringComparison.Ordinal);
        Assert.Contains("d.Floor != null && !d.Floor.IsDeleted && d.Floor.BuildingId == query.BuildingId", statusService, StringComparison.Ordinal);
        Assert.Contains("d.Floor != null && d.Floor.BuildingId == buildingId", deviceService, StringComparison.Ordinal);
        Assert.Contains("BuildingId = d.BuildingId ?? building?.Id", deviceService, StringComparison.Ordinal);
    }

    private static RoomBoard CreateBoardWithCommonDevices() => new()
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
                FloorName = "1층",
                Status = "USING",
                DeceasedId = "dec-1",
                DeceasedName = "홍길동",
                DeceasedGender = "MALE",
                DeceasedAge = 80,
                UseDays = 2,
                DeviceCount = 1,
                OnlineDeviceCount = 1,
            },
            new FuneralStatus
            {
                RoomId = "room-2",
                RoomName = "신관 101호",
                BuildingId = "bld-2",
                BuildingName = "신관",
                FloorId = "flr-2",
                FloorName = "1층",
                Status = "EMPTY",
                DeviceCount = 1,
                OnlineDeviceCount = 1,
            },
        ],
        CommonDevices =
        [
            new Device
            {
                Id = "common-1",
                Name = "로비 입구 안내",
                Code = "MAIN-01-0010",
                DeviceType = "ENTRANCE_GUIDE",
                Status = "ONLINE",
                SortOrder = 1,
                BuildingId = "bld-1",
                BuildingName = "본관",
                IpAddress = "192.168.10.21",
                VideoId = "vid-1",
                IsVideoEnabled = true,
                VideoName = "국화",
            },
            new Device
            {
                Id = "common-2",
                Name = "2층 층별 안내",
                Code = "MAIN-01-0020",
                DeviceType = "ROOM_GUIDE",
                Status = "OFFLINE",
                SortOrder = 2,
                BuildingId = "bld-1",
                BuildingName = "본관",
                FloorId = "flr-2",
                FloorName = "2층",
                IpAddress = "192.168.10.22",
            },
        ],
        Summary = new StatusSummary
        {
            TotalRooms = 2,
            UsingRooms = 1,
            EmptyRooms = 1,
            TotalDevices = 4,
            OnlineDevices = 3,
        },
    };

    private static void InjectServices(RoomStatus page, IServiceProvider provider)
    {
        void SetProp(Type owner, string name, object value)
        {
            var prop = owner.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(prop);
            prop!.SetValue(page, value);
        }

        SetProp(typeof(RoomStatus), "Api", provider.GetRequiredService<FuneralApi>());
        SetProp(typeof(RoomStatus), "Status", provider.GetRequiredService<DeviceStatusRelay>());
        SetProp(typeof(BasePage), "Permissions", provider.GetRequiredService<IPermissionContext>());
        SetProp(typeof(BasePage), "Navigation", provider.GetRequiredService<NavigationManager>());
        SetProp(typeof(DataPage), "Toasts", provider.GetRequiredService<Toasts>());
    }

    private static ServiceProvider CreateServices(HttpMessageHandler? handler = null)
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
        services.AddSingleton(new GatewayClient(new HttpClient(handler ?? new EmptyJsonHandler()) { BaseAddress = new Uri("http://localhost/") }));
        services.AddSingleton<FuneralApi>();
        services.AddSingleton(new FileUploadClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:59999/") }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<DeviceStatusRelay>();
        return services.BuildServiceProvider();
    }

    private static async Task<string> RenderRoomStatusAsync(
        RoomBoard board,
        IReadOnlyList<string>? collapsedKeys = null,
        bool onlyInUse = false,
        bool onlyAlert = false)
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        StubRoomStatus.NextBoard = board;
        StubRoomStatus.InitialCollapsedKeys = collapsedKeys ?? [];
        StubRoomStatus.InitialOnlyInUse = onlyInUse;
        StubRoomStatus.InitialOnlyAlert = onlyAlert;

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
        public static bool InitialOnlyInUse { get; set; }
        public static bool InitialOnlyAlert { get; set; }

        protected override Task OnInitializedAsync()
        {
            typeof(RoomStatus).GetField("_board", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, NextBoard);
            typeof(RoomStatus).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, (IReadOnlyList<FuneralStatus>)(NextBoard?.Rooms ?? []));
            typeof(RoomStatus).GetField("_onlyInUse", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, InitialOnlyInUse);
            typeof(RoomStatus).GetField("_onlyAlert", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, InitialOnlyAlert);
            typeof(RoomStatus).GetField("_nextRefreshAt", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, (DateTime?)AppTime.UtcNow.AddSeconds(42.5));

            foreach (var key in InitialCollapsedKeys)
            {
                ToggleBuilding(key);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class RecordingMediaHandler : HttpMessageHandler
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public List<string> Requests { get; } = [];
        public DeviceAttribute? LastPutAttribute { get; private set; }

        private DeviceAttribute _stored = new()
        {
            Id = "attr-common-1",
            DeviceId = "common-1",
            DisplayOrientation = "LANDSCAPE",
            MusicVolume = 50,
            VideoId = "vid-1",
            IsVideoEnabled = true,
            MusicId = null,
            IsMusicEnabled = false,
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.PathAndQuery.TrimStart('/') ?? string.Empty;
            Requests.Add(path);

            if (request.Method == HttpMethod.Get && path.StartsWith("funeral/building/source/list?type=AUDIO", StringComparison.Ordinal))
            {
                var audios = new[]
                {
                    new MediaSource { Id = "mus-2", Name = "고요한 성가", ShortName = "성가", SourceType = "AUDIO" },
                };
                return OkJson(new { success = true, data = new { result = audios } });
            }

            if (request.Method == HttpMethod.Get && path.StartsWith("funeral/building/device-attribute/", StringComparison.Ordinal))
            {
                return OkJson(new { success = true, data = new { result = new[] { _stored } } });
            }

            if (request.Method == HttpMethod.Put && path.StartsWith("funeral/building/device-attribute", StringComparison.Ordinal))
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                var updated = JsonSerializer.Deserialize<DeviceAttribute>(body, JsonOptions);
                Assert.NotNull(updated);
                LastPutAttribute = updated;
                _stored = updated!;
                return OkJson(new { success = true, data = new { result = new[] { _stored } } });
            }

            return OkJson(new { success = true, data = new { result = Array.Empty<object>() } });
        }

        private static HttpResponseMessage OkJson(object payload) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json"),
            };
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
