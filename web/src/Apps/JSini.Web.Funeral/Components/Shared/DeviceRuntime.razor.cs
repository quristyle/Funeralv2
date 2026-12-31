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

    private static bool IsWeb(string? platform) =>
        string.Equals(platform?.Trim(), "web", StringComparison.OrdinalIgnoreCase);

    /// <summary>설치본(Flutter dart:io)은 OS 와 무관하게 UA 가 같다 — 플랫폼을 안 보낸 옛 판은 「설치형 앱」까지만 안다.</summary>
    private static bool IsNativeAgent(string? agent) =>
        agent?.Contains("dart:io", StringComparison.Ordinal) == true;

    /// <summary>
    /// 어떤 프로그램으로 도는가 — 브라우저판은 브라우저(판 · OS)까지, 설치본은 「OS 앱」.
    /// OS 판 글자는 길어 풍선 도움말로 보낸다.
    /// </summary>
    internal static string? ProgramName(Device? device)
    {
        if (device is null) return null;

        var platform = device.PlayerPlatform;
        if (IsWeb(platform))
        {
            return string.IsNullOrWhiteSpace(device.PlayerRuntime) ? "브라우저" : $"브라우저({device.PlayerRuntime.Trim()})";
        }
        if (PlatformName(platform) is { } name)
        {
            return $"{name} 앱";
        }
        return IsNativeAgent(device.PlayerAgent) ? "설치형 앱" : null;
    }

    /// <summary>머리줄에 서는 한 줄 — 프로그램과 버전.</summary>
    internal static string? Describe(Device? device)
    {
        if (device is null) return null;

        var name = ProgramName(device);
        var version = string.IsNullOrWhiteSpace(device.PlayerVersion) ? null : $"v{device.PlayerVersion.Trim().TrimStart('v', 'V')}";

        return (name, version) switch
        {
            (null, null) => null,
            (null, { } v) => v,
            ({ } n, null) => n,
            ({ } n, { } v) => $"{n} · {v}",
        };
    }

    /// <summary>
    /// 머리줄 그림의 갈래 — <c>jsini-icon-os-{갈래}</c>. 브라우저판은 OS 보다 「브라우저」가 먼저다(같은 PC 라도 도는 길이 다르다).
    /// 플랫폼을 안 보낸 옛 설치본은 OS 를 모르므로 「설치형 앱」, 보고가 아예 없으면 「none」.
    /// </summary>
    internal static string IconKind(Device? device)
    {
        if (device is null) return "none";

        var platform = device.PlayerPlatform?.Trim().ToLowerInvariant();
        return platform switch
        {
            "web" => "browser",
            "windows" => "windows",
            "android" => "android",
            "linux" => "linux",
            "macos" or "ios" => "apple",
            null or "" => IsNativeAgent(device.PlayerAgent) ? "app"
                : string.IsNullOrWhiteSpace(device.PlayerVersion) ? "none" : "app",
            _ => "app",
        };
    }

    /// <summary>그림 옆에 서는 글자 — 버전뿐이다. 프로그램 이름은 그림이 말하고 전체는 풍선 도움말에 있다.</summary>
    internal static string? VersionText(Device? device) =>
        string.IsNullOrWhiteSpace(device?.PlayerVersion) ? null : $"v{device.PlayerVersion.Trim().TrimStart('v', 'V')}";

    private static bool IsOnline(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase);

    private string? Text => Describe(Device);

    private string? ValueText => Text is null ? "정보 없음" : VersionText(Device);

    private string StateCss => Text is null ? "fn-devrt--none"
        : IsOnline(Device?.Status) ? "fn-devrt--online"
        : "fn-devrt--offline";

    private string Title
    {
        get
        {
            if (Text is not { } text)
            {
                return "장비가 실행 프로그램을 보고한 적이 없습니다 — 아직 연결된 적이 없거나 실행 정보를 보내지 않는 옛 플레이어입니다.";
            }

            var head = IsOnline(Device.Status) ? $"{text} 로 실행 중" : $"마지막 실행: {text} (지금은 오프라인)";
            var parts = new List<string> { head };
            if (!IsWeb(Device.PlayerPlatform) && !string.IsNullOrWhiteSpace(Device.PlayerRuntime))
            {
                parts.Add(Device.PlayerRuntime.Trim());
            }
            if (Device.PlayerPlatform is null && IsNativeAgent(Device.PlayerAgent))
            {
                parts.Add("OS 는 보고되지 않았습니다(옛 플레이어 — 새 판으로 올리면 Windows · Android · Linux 가 갈립니다)");
            }
            else if (Device.PlayerPlatform is null)
            {
                parts.Add("프로그램은 보고되지 않았습니다(옛 플레이어)");
            }
            if (Device.PlayerReportedAt is { } at)
            {
                parts.Add($"보고 {at.Kst("yyyy-MM-dd HH:mm:ss")}");
            }
            if (!string.IsNullOrWhiteSpace(Device.PlayerAgent))
            {
                parts.Add($"UA {Device.PlayerAgent.Trim()}");
            }
            return string.Join(" · ", parts);
        }
    }
}
