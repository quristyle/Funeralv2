namespace JSini.Web.LifeEnv.Components.Shared;

/// <summary>
/// 날씨 낱말 → 그림(이모지)과 바탕 톤. 기상 현황판과 주간 예보 줄이 함께 쓴다.
/// 낱말은 실황 문구 · 단기 SKY 낱말 · 중기 「구름많고 비」가 섞여 오므로 포함 여부로 가린다 — 비·눈이 하늘 상태를 이긴다.
/// </summary>
public static class WeatherLook
{
    public static string Icon(string? text, bool night = false)
    {
        var t = text?.Trim() ?? "";

        if (t.Length == 0 || t == "-") return "🌡️";
        if (t.Contains("뇌") || t.Contains("천둥")) return "⛈️";
        if (t.Contains("소나기")) return "🌦️";
        if (t.Contains("비") && t.Contains("눈")) return "🌨️";
        if (t.Contains("눈")) return "❄️";
        if (t.Contains("빗방울")) return "🌦️";
        if (t.Contains("비")) return "🌧️";
        if (t.Contains("안개") || t.Contains("박무") || t.Contains("연무")) return "🌫️";
        if (t.Contains("흐림") || t.Contains("흐리")) return "☁️";
        if (t.Contains("구름")) return night ? "☁️" : "⛅";
        if (t.Contains("맑")) return night ? "🌙" : "☀️";

        return "🌡️";
    }

    /// <summary>큰 카드의 바탕 톤(css 수식어). 모르는 낱말은 맑음 쪽이 아니라 중립으로 둔다.</summary>
    public static string Tone(string? text)
    {
        var t = text?.Trim() ?? "";

        if (t.Contains("눈")) return "snow";
        if (t.Contains("비") || t.Contains("소나기") || t.Contains("뇌")) return "rain";
        if (t.Contains("흐림") || t.Contains("흐리") || t.Contains("안개")) return "gray";
        if (t.Contains("구름")) return "cloud";
        if (t.Contains("맑")) return "sun";

        return "plain";
    }

    /// <summary>「8°」 꼴. 소수 한 자리까지만, 0 은 「0°」.</summary>
    public static string Deg(double value) => $"{value:0.#}°";
}
