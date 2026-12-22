namespace funeralv2Api.Services;

/// <summary>
/// 플레이어가 허브에 붙을 때의 User-Agent 로 무엇으로 도는지 가른다.
/// 브라우저판은 브라우저가 UA 를 붙이고, 설치본(Windows · Android · Linux)은 모두 「Dart/x (dart:io)」 라
/// OS 는 플레이어가 보고한 플랫폼으로만 갈린다.
/// </summary>
public static class PlayerAgentSniffer
{
    /// <summary>브라우저 UA 면 ("web", "Chrome 159 / Windows"), 아니면 null.</summary>
    public static (string Platform, string Runtime)? Sniff(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent) || !userAgent.Contains("Mozilla/", StringComparison.Ordinal))
        {
            return null;
        }

        var browser = Browser(userAgent);
        var os = Os(userAgent);
        var runtime = os is null ? browser : $"{browser} / {os}";
        return ("web", runtime.Length <= 200 ? runtime : runtime[..200]);
    }

    /// <summary>설치본 플레이어(Flutter 의 dart:io HTTP 클라이언트)의 UA 인가.</summary>
    public static bool IsNativeApp(string? userAgent)
        => !string.IsNullOrEmpty(userAgent) && userAgent.Contains("dart:io", StringComparison.Ordinal);

    // UA 는 서로를 흉내 내므로 고유 표식부터 본다 — Edge·웨일·삼성 인터넷·오페라는 모두 「Chrome」 을,
    // 크롬은 「Safari」 를 함께 적는다. 플레이어 web 의 BrowserHost.browserName 과 같은 차례다.
    private static string Browser(string ua)
    {
        foreach (var (token, name) in new[]
        {
            ("Edg/", "Edge"), ("EdgA/", "Edge"), ("EdgiOS/", "Edge"),
            ("Whale/", "Whale"),
            ("SamsungBrowser/", "Samsung Internet"),
            ("OPR/", "Opera"),
            ("Firefox/", "Firefox"), ("FxiOS/", "Firefox"),
            ("Chrome/", "Chrome"), ("CriOS/", "Chrome"),
        })
        {
            if (Major(ua, token) is { } major) return $"{name} {major}";
        }

        if (ua.Contains("Safari/", StringComparison.Ordinal))
        {
            return Major(ua, "Version/") is { } v ? $"Safari {v}" : "Safari";
        }

        return "브라우저";
    }

    private static string? Os(string ua)
    {
        if (ua.Contains("Windows", StringComparison.Ordinal)) return "Windows";
        if (ua.Contains("Android", StringComparison.Ordinal))
        {
            return Major(ua, "Android ") is { } v ? $"Android {v}" : "Android";
        }
        if (ua.Contains("iPhone", StringComparison.Ordinal) || ua.Contains("iPad", StringComparison.Ordinal)) return "iOS";
        if (ua.Contains("CrOS", StringComparison.Ordinal)) return "ChromeOS";
        if (ua.Contains("Mac OS X", StringComparison.Ordinal)) return "macOS";
        if (ua.Contains("Linux", StringComparison.Ordinal)) return "Linux";
        return null;
    }

    private static string? Major(string ua, string token)
    {
        var i = ua.IndexOf(token, StringComparison.Ordinal);
        if (i < 0) return null;
        i += token.Length;
        var j = i;
        while (j < ua.Length && char.IsAsciiDigit(ua[j])) j++;
        return j > i ? ua[i..j] : null;
    }
}
