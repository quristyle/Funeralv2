using JSini.Web.Components.Data;
using JSini.Web.Funeral.Api;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceRuntime
{
    [Parameter, EditorRequired] public Device Device { get; set; } = default!;

    /// <summary>서버에 남은 플랫폼 코드를 사람이 읽는 이름으로. 모르는 코드는 그대로 보인다.</summary>
    internal static string? PlatformName(string? platform) => platform?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "windows" => "Windows",
        "android" => "Android",
        "linux" => "Linux",
        "macos" => "macOS",
        "ios" => "iOS",
        "web" => "브라우저",
        var other => other,
    };

    /// <summary>머리줄에 서는 한 줄. 브라우저판만 브라우저 이름을 붙인다 — OS 판 글자는 길어 풍선 도움말로 보낸다.</summary>
    internal static string? Describe(Device? device)
    {
        if (device is null) return null;

        var name = PlatformName(device.PlayerPlatform);
        if (name is not null
            && string.Equals(device.PlayerPlatform, "web", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(device.PlayerRuntime))
        {
            name = $"{name}({device.PlayerRuntime.Trim()})";
        }

        var version = string.IsNullOrWhiteSpace(device.PlayerVersion) ? null : $"v{device.PlayerVersion.Trim().TrimStart('v', 'V')}";

        return (name, version) switch
        {
            (null, null) => null,
            (null, { } v) => v,
            ({ } n, null) => n,
            ({ } n, { } v) => $"{n} · {v}",
        };
    }

    private static bool IsOnline(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase);

    private string? Text => Describe(Device);

    private string ValueText => Text ?? "정보 없음";

    private string StateCss => Text is null ? "fn-devrt--none"
        : IsOnline(Device?.Status) ? "fn-devrt--online"
        : "fn-devrt--offline";

    private string Title
    {
        get
        {
            if (Text is not { } text)
            {
                return "장비가 실행 환경을 보고한 적이 없습니다 — 실행 환경을 보내지 않는 옛 플레이어이거나 아직 연결된 적이 없습니다.";
            }

            var head = IsOnline(Device.Status) ? $"{text} 로 실행 중" : $"마지막 실행: {text} (지금은 오프라인)";
            var detail = string.IsNullOrWhiteSpace(Device.PlayerRuntime) ? null : Device.PlayerRuntime.Trim();
            var parts = new List<string> { head };
            if (detail is not null && !string.Equals(Device.PlayerPlatform, "web", StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(detail);
            }
            if (Device.PlayerPlatform is null)
            {
                parts.Add("플랫폼은 보고되지 않았습니다(옛 플레이어)");
            }
            if (Device.PlayerReportedAt is { } at)
            {
                parts.Add($"보고 {at.Kst("yyyy-MM-dd HH:mm:ss")}");
            }
            return string.Join(" · ", parts);
        }
    }
}
