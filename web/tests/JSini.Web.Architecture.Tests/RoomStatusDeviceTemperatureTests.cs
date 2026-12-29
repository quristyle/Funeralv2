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
/// 빈소현황(<c>/funeral/room-status</c>) 호실 내 기기 카드와 그외 장비 카드의
/// CPU 온도 표시 및 플레이어→서버→포털 전달 계약을 검증한다.
/// </summary>
public sealed class RoomStatusDeviceTemperatureTests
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

    [Fact]
    public async Task 호실_기기카드와_그외_장비카드에_CPU_온도와_상태별_스타일을_표시한다()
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
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    UseDays = 1,
                    DeviceCount = 3,
                    OnlineDeviceCount = 2,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-normal",
                            Name = "영정 1",
                            Code = "MAIN-01-0001",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            CpuTemperature = 48.5,
                            CpuTemperatureReportedAt = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
                            SortOrder = 1,
                        },
                        new Device
                        {
                            Id = "dev-warn",
                            Name = "멀티미디어 1",
                            Code = "MAIN-01-0002",
                            DeviceType = "MULTIMEDIA",
                            Status = "ONLINE",
                            CpuTemperature = 71.2,
                            SortOrder = 2,
                        },
                        new Device
                        {
                            Id = "dev-offline",
                            Name = "오프라인 기기",
                            Code = "MAIN-01-0003",
                            DeviceType = "ROOM_GUIDE",
                            Status = "OFFLINE",
                            CpuTemperature = null,
                            SortOrder = 3,
                        },
                    ],
                },
            ],
            CommonDevices =
            [
                new Device
                {
                    Id = "common-hot",
                    Name = "로비 입구 안내",
                    Code = "MAIN-01-0010",
                    DeviceType = "ENTRANCE_GUIDE",
                    Status = "ONLINE",
                    CpuTemperature = 84.3,
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    SortOrder = 1,
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 1,
                UsingRooms = 1,
                EmptyRooms = 0,
                TotalDevices = 4,
                OnlineDevices = 3,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        // 호실 기기 1: 정상 온도 (48.5°C)
        var dev1Idx = html.IndexOf("영정 1 기기 카드", StringComparison.Ordinal);
        var dev2Idx = html.IndexOf("멀티미디어 1 기기 카드", StringComparison.Ordinal);
        var dev3Idx = html.IndexOf("오프라인 기기 기기 카드", StringComparison.Ordinal);
        var commonIdx = html.IndexOf("로비 입구 안내 그외 장비 카드", StringComparison.Ordinal);

        Assert.True(dev1Idx > 0 && dev2Idx > dev1Idx && dev3Idx > dev2Idx && commonIdx > dev3Idx);

        var dev1Chunk = html[dev1Idx..dev2Idx];
        var dev2Chunk = html[dev2Idx..dev3Idx];
        var dev3Chunk = html[dev3Idx..commonIdx];
        var commonChunk = html[commonIdx..];

        Assert.Contains("fn-device-temp fn-device-temp--normal", dev1Chunk);
        Assert.Contains("48.5°C", dev1Chunk);
        Assert.Contains("측정: 2026-12-20 19:00:00", dev1Chunk);

        // 호실 기기 2: 주의 온도 (71.2°C)
        Assert.Contains("fn-device-temp fn-device-temp--warn", dev2Chunk);
        Assert.Contains("71.2°C", dev2Chunk);

        // 호실 기기 3: 온도 미보고 → 온도 배지 미표시
        Assert.DoesNotContain("fn-device-temp", dev3Chunk);

        // 그외 장비: 고온 경고 (84.3°C)
        Assert.Contains("fn-device-temp fn-device-temp--hot", commonChunk);
        Assert.Contains("84.3°C", commonChunk);
    }

    [Fact]
    public void 온도_포맷과_구간별_CSS_헬퍼가_경계값을_정확히_분류한다()
    {
        Assert.Equal("42.0°C", RoomStatus.FormatCpuTemperature(42));
        Assert.Equal("64.9°C", RoomStatus.FormatCpuTemperature(64.9));
        Assert.Null(RoomStatus.FormatCpuTemperature(null));
        Assert.Null(RoomStatus.FormatCpuTemperature(0));
        Assert.Null(RoomStatus.FormatCpuTemperature(-5));
        Assert.Null(RoomStatus.FormatCpuTemperature(200));
        Assert.Null(RoomStatus.FormatCpuTemperature(double.NaN));

        Assert.Equal("fn-device-temp--normal", RoomStatus.DeviceCpuTempCss(64.9));
        Assert.Equal("fn-device-temp--warn", RoomStatus.DeviceCpuTempCss(65.0));
        Assert.Equal("fn-device-temp--warn", RoomStatus.DeviceCpuTempCss(79.9));
        Assert.Equal("fn-device-temp--hot", RoomStatus.DeviceCpuTempCss(80.0));
    }

    [Theory]
    [InlineData("ONLINE", 52.3, "52.3°C", "fn-device-temp--normal", "정상")]
    [InlineData("ONLINE", 71.0, "71.0°C", "fn-device-temp--warn", "주의")]
    [InlineData("ONLINE", 85.4, "85.4°C", "fn-device-temp--hot", "과열")]
    [InlineData("ONLINE", null, "수집 안 됨", "fn-devtemp--none", null)]
    [InlineData("OFFLINE", 52.3, "—", "fn-devtemp--none", null)]
    public async Task 기기_상세_머리줄의_온도_영역이_상태별로_값과_색을_가른다(
        string status, double? celsius, string value, string css, string? level)
    {
        var device = new Device
        {
            Id = "dev-1",
            Name = "영정 1",
            Code = "MAIN-01-0001",
            Status = status,
            CpuTemperature = celsius,
            CpuTemperatureReportedAt = celsius is null ? null : new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
        };

        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DeviceTemperature>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { ["Device"] = device }));
            await root.QuiescenceTask;
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains($"fn-devtemp {css}", html);
        Assert.Contains($"<span class=\"fn-devtemp__value\">{value}</span>", html);
        if (level is null)
        {
            Assert.DoesNotContain("fn-devtemp__level", html);
        }
        else
        {
            Assert.Contains($"<span class=\"fn-devtemp__level\">{level}</span>", html);
            Assert.Contains("측정 2026-12-20 19:00:00", html);
        }
    }

    [Fact]
    public void 기기_상세_판_머리줄에_온도_영역이_선다()
    {
        var panel = File.ReadAllText(Path.Combine(WebRoot(), "src", "Apps", "JSini.Web.Funeral",
            "Components", "Shared", "DeviceDetailPanel.razor"));
        var title = panel[panel.IndexOf("<TitleTemplate>", StringComparison.Ordinal)..panel.IndexOf("</TitleTemplate>", StringComparison.Ordinal)];

        Assert.Contains("<DeviceTemperature Device=\"@device\"", title);
        Assert.Contains("<DeviceLastSeen Device=\"@device\" />", title);
    }

    [Fact]
    public void 최근_수신_시각은_접속_온도_실행정보_보고_중_가장_늦은_것이다()
    {
        var device = new Device
        {
            LastSeenAt = new DateTime(2026, 12, 29, 1, 0, 0, DateTimeKind.Utc),
            CpuTemperatureReportedAt = new DateTime(2026, 12, 29, 5, 30, 15, DateTimeKind.Utc),
            PlayerReportedAt = new DateTime(2026, 12, 29, 3, 0, 0, DateTimeKind.Utc),
        };

        Assert.Equal(device.CpuTemperatureReportedAt, DeviceLastSeen.LastReceived(device));
        Assert.Null(DeviceLastSeen.LastReceived(new Device()));
        Assert.Equal("방금 전", DeviceLastSeen.Ago(TimeSpan.FromSeconds(20)));
        Assert.Equal("3분 전", DeviceLastSeen.Ago(TimeSpan.FromMinutes(3.5)));
        Assert.Equal("2시간 전", DeviceLastSeen.Ago(TimeSpan.FromHours(2.2)));
        Assert.Equal("4일 전", DeviceLastSeen.Ago(TimeSpan.FromDays(4.1)));
    }

    [Theory]
    [InlineData("ONLINE", 0, "최근 수신", "fn-devseen--online")]
    [InlineData("ONLINE", 10, "최근 수신", "fn-devseen--stale")]
    [InlineData("OFFLINE", 600, "마지막 수신", "fn-devseen--offline")]
    public async Task 기기_상세_머리줄에_최근_수신_일시가_한국_시각으로_선다(
        string status, int minutesAgo, string label, string css)
    {
        var at = AppTime.UtcNow.AddMinutes(-minutesAgo);
        var device = new Device { Id = "dev-1", Name = "영정 1", Code = "MAIN-01-0001", Status = status, LastSeenAt = at };

        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DeviceLastSeen>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { ["Device"] = device }));
            await root.QuiescenceTask;
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains($"fn-devseen {css}", html);
        Assert.Contains($"<span class=\"fn-devseen__label\">{label}</span>", html);
        Assert.Contains($"<span class=\"fn-devseen__value\">{at.Kst("yyyy-MM-dd HH:mm:ss")}</span>", html);
    }

    [Fact]
    public async Task 수신_기록이_없으면_기록_없음으로_선다()
    {
        var device = new Device { Id = "dev-1", Name = "영정 1", Code = "MAIN-01-0001", Status = "UNKNOWN" };

        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DeviceLastSeen>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { ["Device"] = device }));
            await root.QuiescenceTask;
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains("fn-devseen fn-devseen--none", html);
        Assert.Contains("<span class=\"fn-devseen__value\">기록 없음</span>", html);
        Assert.DoesNotContain("fn-devseen__ago", html);
    }

    [Fact]
    public void 플레이어와_백엔드가_CPU_온도_추출_전송_및_DTO_매핑_계약을_갖춘다()
    {
        var apiRoot = Path.Combine(RepoRoot(), "microservices", "funeralv2Api");
        var playerRoot = Path.Combine(RepoRoot(), "funeralv2_player");

        var hub = File.ReadAllText(Path.Combine(apiRoot, "Hubs", "DeviceHub.cs"));
        Assert.Contains("public Task ReportCpuTemperature(string deviceCode, double temperatureCelsius)", hub, StringComparison.Ordinal);
        Assert.Contains("GetCpuTemperature", hub, StringComparison.Ordinal);
        Assert.Contains("ClearCpuTemperature", hub, StringComparison.Ordinal);

        var deviceService = File.ReadAllText(Path.Combine(apiRoot, "Services", "DeviceService.cs"));
        Assert.Contains("DeviceHub.GetCpuTemperature(d.Code)", deviceService, StringComparison.Ordinal);
        Assert.Contains("CpuTemperature = cpuTemp?.TemperatureCelsius", deviceService, StringComparison.Ordinal);

        var signalr = File.ReadAllText(Path.Combine(playerRoot, "lib", "services", "signalr", "signalr_service.dart"));
        Assert.Contains("ReportCpuTemperature", signalr, StringComparison.Ordinal);
        Assert.Contains("DeviceTemperatureService.readCelsius()", signalr, StringComparison.Ordinal);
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
