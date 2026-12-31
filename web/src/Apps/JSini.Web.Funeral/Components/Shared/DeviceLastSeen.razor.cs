using JSini.Web.Components.Data;
using JSini.Web.Funeral.Api;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceLastSeen
{
    /// <summary>붙어 있는데 이보다 오래 소식이 없으면 흐리게 경고한다. 온도 보고 간격(1분)의 몇 배이고, 서버가 온도를 버리는 기준(5분)보다 짧다.</summary>
    internal static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(3);

    [Parameter, EditorRequired] public Device Device { get; set; } = default!;

    /// <summary>장비가 서버에 마지막으로 소식을 보낸 시각(UTC) — 허브 접속 · 온도 보고 · 실행 정보 보고 중 가장 늦은 것.</summary>
    internal static DateTime? LastReceived(Device? device)
    {
        if (device is null) return null;

        DateTime? latest = null;
        foreach (var at in new[] { device.LastSeenAt, device.CpuTemperatureReportedAt, device.PlayerReportedAt })
        {
            if (at is { } v && (latest is null || v > latest))
            {
                latest = v;
            }
        }
        return latest;
    }

    /// <summary>「방금 전」 · 「3분 전」 · 「2시간 전」 · 「4일 전」. 시계가 어긋나 앞날이 오면 「방금 전」.</summary>
    internal static string Ago(TimeSpan elapsed) =>
        elapsed < TimeSpan.FromMinutes(1) ? "방금 전"
        : elapsed < TimeSpan.FromHours(1) ? $"{(int)elapsed.TotalMinutes}분 전"
        : elapsed < TimeSpan.FromDays(1) ? $"{(int)elapsed.TotalHours}시간 전"
        : $"{(int)elapsed.TotalDays}일 전";

    private static bool IsOnline(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase);

    private DateTime? Last => LastReceived(Device);

    private bool Online => IsOnline(Device?.Status);

    private bool Stale => Online && Last is { } at && AppTime.UtcNow - at > StaleAfter;

    private string Label => Online ? "최근 수신" : "마지막 수신";

    /// <summary>머리줄에 서는 수신 시각의 꼴 — 좁은 머리줄에 들어가게 해를 두 자리로, 초는 뺀다. 초까지는 풍선 도움말에 있다.</summary>
    internal const string ValueFormat = "yy-MM-dd HH:mm";

    private string ValueText => Last is { } at ? at.Kst(ValueFormat) : "기록 없음";

    private string? AgoText => Last is { } at ? Ago(AppTime.UtcNow - at) : null;

    private string StateCss => Last is null ? "fn-devseen--none"
        : Stale ? "fn-devseen--stale"
        : Online ? "fn-devseen--online"
        : "fn-devseen--offline";

    private string Title
    {
        get
        {
            if (Device is null || Last is null)
            {
                return "장비가 서버에 접속한 기록이 없습니다.";
            }

            var parts = new List<string>
            {
                Stale ? $"{AgoText} 뒤로 소식이 없습니다 — 연결이 끊겼을 수 있습니다"
                : Online ? "장비가 연결되어 소식을 보내고 있습니다"
                : "장비가 오프라인입니다",
            };
            if (Device.LastSeenAt is { } seen) parts.Add($"접속 {seen.Kst("yyyy-MM-dd HH:mm:ss")}");
            if (Device.CpuTemperatureReportedAt is { } temp) parts.Add($"온도 보고 {temp.Kst("yyyy-MM-dd HH:mm:ss")}");
            if (Device.PlayerReportedAt is { } run) parts.Add($"실행 정보 보고 {run.Kst("yyyy-MM-dd HH:mm:ss")}");
            return string.Join(" · ", parts);
        }
    }
}
