using System.Globalization;
using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.LifeEnv.Api;

namespace JSini.Web.LifeEnv.Components.Shared;

public partial class WeekForecastRow
{
    /// <summary>
    /// 그릴 날들. <b>차례를 여기서 바꾸지 않는다</b> — 서버가 날짜 순으로 준다.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<MidTermForecast> Days { get; set; } = [];

    /// <summary>
    /// 하늘 상태 글(풍선 도움말). 오전·오후가 같으면 한 번만 적는다. 둘 다 비면 「-」.
    /// </summary>
    private static string Sky(MidTermForecast day)
    {
        var am = day.AmSky?.Trim() ?? "";
        var pm = day.PmSky?.Trim() ?? "";

        if (am.Length == 0 && pm.Length == 0) return "-";
        if (am.Length == 0) return pm;
        if (pm.Length == 0) return am;

        return string.Equals(am, pm, StringComparison.Ordinal) ? am : $"오전 {am} · 오후 {pm}";
    }

    /// <summary>오전·오후 그림. 같거나 한쪽이 비면 하나만.</summary>
    private static IEnumerable<string> Icons(MidTermForecast day)
    {
        var am = day.AmSky?.Trim() ?? "";
        var pm = day.PmSky?.Trim() ?? "";

        if (am.Length == 0 || pm.Length == 0 || string.Equals(am, pm, StringComparison.Ordinal))
        {
            yield return WeatherLook.Icon(am.Length > 0 ? am : pm);
            yield break;
        }

        yield return WeatherLook.Icon(am);
        yield return WeatherLook.Icon(pm);
    }

    private static int MaxPop(MidTermForecast day) => Math.Max(day.AmPop, day.PmPop);

    /// <summary>yyyyMMdd · yyyy-MM-dd 를 날짜로 읽는다. 다른 꼴이면 null.</summary>
    private static DateOnly? Parse(string date)
    {
        var digits = date.Replace("-", "", StringComparison.Ordinal);

        return DateOnly.TryParseExact(digits, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;
    }

    /// <summary>
    /// 줄 머리 이름 — 오늘 · 내일 · 요일. 등록 지역은 서버가 「3일후」처럼 주므로 날짜에서 다시 짓는다(한국 달력). 날짜를 못 읽으면 서버 값.
    /// </summary>
    private static string DayName(MidTermForecast day)
    {
        if (Parse(day.Date) is not { } d) return day.DayDisplay;

        var gap = d.DayNumber - AppTime.Today.DayNumber;

        return gap switch
        {
            0 => "오늘",
            1 => "내일",
            _ => "일월화수목금토"[(int)d.DayOfWeek].ToString(),
        };
    }

    /// <summary>M/d. 날짜를 못 읽으면 그대로.</summary>
    private static string DateText(string date)
        => Parse(date) is { } d ? $"{d.Month}/{d.Day}" : date;

    private static bool IsWeekend(MidTermForecast day)
        => Parse(day.Date) is { DayOfWeek: DayOfWeek.Saturday or DayOfWeek.Sunday };

    /// <summary>막대가 칠해지는 구간. 양 끝은 주 전체의 최저·최고다.</summary>
    private string RangeStyle(MidTermForecast day)
    {
        if (Days.Count == 0) return string.Empty;

        var lo = Days.Min(d => d.MinTemp);
        var hi = Days.Max(d => d.MaxTemp);
        var span = Math.Max(1, hi - lo);

        var left = (day.MinTemp - lo) * 100.0 / span;
        var right = (hi - day.MaxTemp) * 100.0 / span;

        return string.Create(CultureInfo.InvariantCulture, $"left: {left:0.#}%; right: {right:0.#}%");
    }
}
