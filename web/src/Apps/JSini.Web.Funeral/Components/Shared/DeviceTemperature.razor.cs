using System.Globalization;
using JSini.Web.Components.Data;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceTemperature : IDisposable
{
    /// <summary>플레이어가 온도를 보내는 간격과 같다. 더 자주 읽어도 서버 값이 그대로다.</summary>
    internal static readonly TimeSpan Poll = TimeSpan.FromSeconds(60);

    internal const double WarnCelsius = 65.0;
    internal const double HotCelsius = 80.0;

    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>보여 줄 장비. 다시 읽은 온도는 이 객체의 칸에 그대로 적는다 — 판이 든 줄과 같은 값을 보게.</summary>
    [Parameter, EditorRequired] public Device Device { get; set; } = default!;

    /// <summary>다시 읽은 값을 적은 뒤 부른다 — 같은 장비 객체를 보는 이웃 부품(최근 수신)이 판과 함께 다시 그려지게.</summary>
    [Parameter] public EventCallback Refreshed { get; set; }

    private readonly CancellationTokenSource _cts = new();

    protected override void OnInitialized() => _ = WatchAsync(_cts.Token);

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }

    private async Task WatchAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(Poll);

        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                var device = Device;
                if (device is null || string.IsNullOrWhiteSpace(device.Id) || !IsOnline(device.Status))
                {
                    continue;
                }

                try
                {
                    var fresh = await Api.GetDeviceAsync(device.Id, token);
                    if (fresh is null || !ReferenceEquals(device, Device))
                    {
                        continue;
                    }

                    device.CpuTemperature = fresh.CpuTemperature;
                    device.CpuTemperatureReportedAt = fresh.CpuTemperatureReportedAt;
                    device.LastSeenAt = fresh.LastSeenAt ?? device.LastSeenAt;
                    device.PlayerReportedAt = fresh.PlayerReportedAt ?? device.PlayerReportedAt;

                    await InvokeAsync(async () =>
                    {
                        StateHasChanged();
                        await Refreshed.InvokeAsync();
                    });
                }
                catch (ApiException)
                {
                    // 한 번 못 읽어도 다음 차례에 다시 읽는다. 토스트를 띄우면 1분마다 뜬다.
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static bool IsOnline(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase);

    /// <summary>보일 온도 글자. 값이 없거나 센서가 낸 값으로 볼 수 없으면 <c>null</c> — 서버가 거르는 범위(0 초과 150 이하)와 같다.</summary>
    internal static string? FormatCelsius(double? celsius)
    {
        if (celsius is not { } c || double.IsNaN(c) || double.IsInfinity(c) || c <= 0 || c > 150)
        {
            return null;
        }

        return $"{c.ToString("0.0", CultureInfo.InvariantCulture)}°C";
    }

    internal static string LevelCss(double? celsius) =>
        celsius >= HotCelsius ? "fn-device-temp--hot"
        : celsius >= WarnCelsius ? "fn-device-temp--warn"
        : "fn-device-temp--normal";

    internal static string LevelLabel(double? celsius) =>
        celsius >= HotCelsius ? "과열"
        : celsius >= WarnCelsius ? "주의"
        : "정상";

    private string? TempText => IsOnline(Device?.Status) ? FormatCelsius(Device?.CpuTemperature) : null;

    private string ValueText => TempText ?? (IsOnline(Device?.Status) ? "수집 안 됨" : "—");

    private string? LevelText => TempText is null ? null : LevelLabel(Device.CpuTemperature);

    private string StateCss => TempText is null ? "fn-devtemp--none" : LevelCss(Device.CpuTemperature);

    private string Title
    {
        get
        {
            if (TempText is { } text)
            {
                return Device.CpuTemperatureReportedAt is { } at
                    ? $"CPU 온도 {text} · {LevelLabel(Device.CpuTemperature)} (측정 {at.Kst("yyyy-MM-dd HH:mm:ss")})"
                    : $"CPU 온도 {text} · {LevelLabel(Device.CpuTemperature)}";
            }

            return IsOnline(Device?.Status)
                ? "장비가 온도를 보내지 않습니다 — 플레이어가 v1.0.7 보다 옛 판이거나 이 장비에서 센서를 읽지 못합니다. 5분 넘게 소식이 없어도 이렇게 보입니다."
                : "장비가 오프라인이라 온도를 알 수 없습니다.";
        }
    }
}
