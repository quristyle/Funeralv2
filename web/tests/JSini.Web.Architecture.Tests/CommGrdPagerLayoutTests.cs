using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통그리드(CommGrd) 하단 아래 띠(.commgrd__footer)의 아이콘·건수와
/// DevExpress 페이지네비게이션(.dxbl-grid-bottom-panel)이 폭과 무관하게 한 줄에 겹치지 않고
/// 서도록 app.css · CommGrd · grid-footer.js 의 핵심 배치 규칙을 지킨다.
/// </summary>
public sealed class CommGrdPagerLayoutTests
{
    /// <summary>페이저·띠 규칙의 앞머리. 나무(CommTree)도 같은 규칙을 쓰므로 <c>:is(.commgrd, .commtree)</c> 로 함께 겨눈다.</summary>
    private const string Host = @"(?::is\(\.commgrd, \.commtree\)|\.commgrd)";

    private static string AppCssPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css");
    }

    [Fact]
    public void 쪽당줄수_고르개가_margin_left_auto_로_페이저를_왼쪽으로_밀지_않는다()
    {
        var css = RazorSource.Read(AppCssPath());
        var match = Regex.Match(
            css,
            Host + @"\s+\.dxbl-grid-bottom-panel\s+\.dxbl-pager-page-size-selector\s*\{(?<body>[^}]*)\}");

        Assert.True(match.Success, ".dxbl-pager-page-size-selector 규칙을 찾지 못했습니다.");
        Assert.DoesNotMatch(@"margin-left\s*:\s*auto\b", match.Groups["body"].Value);
    }

    [Fact]
    public void 하단_페이저_규칙이_왼쪽_아이콘_여유폭을_10rem_으로_덮어쓰지_않는다()
    {
        var css = RazorSource.Read(AppCssPath());
        var blocks = Regex.Matches(
            css,
            Host + @":has\(\.dxbl-grid-bottom-panel\)\s+\.dxbl-grid-bottom-panel\s*\{(?<body>[^}]*)\}");

        Assert.NotEmpty(blocks);

        foreach (Match block in blocks)
        {
            Assert.DoesNotMatch(@"padding[^;]*\b10rem\b", block.Groups["body"].Value);
        }

        Assert.Contains(":is(.commgrd, .commtree):has(.dxbl-grid-bottom-panel):has(> .commgrd__foot)", css);
        Assert.Contains("var(--commgrd-footer-pad", css);
    }

    /// <summary>좁은 화면에서 띠를 페이저 아래 제 줄로 내리던 규칙이 되살아나면 다시 두 줄이 된다 — 띠는 어느 폭에서나 페이저 줄 위에 겹쳐 앉는다.</summary>
    [Fact]
    public void 좁은_화면에서도_아래띠를_페이저_아래_줄로_내리지_않는다()
    {
        var css = RazorSource.Read(AppCssPath());

        foreach (Match rule in Regex.Matches(css, @"(?<sel>[^{}]*\.commgrd__foot(?:er)?\b[^{}]*)\{(?<body>[^}]*)\}"))
        {
            var body = rule.Groups["body"].Value;
            Assert.DoesNotMatch(@"position\s*:\s*static\b", body);
            Assert.DoesNotMatch(@"\border\s*:\s*2\b", body);
            Assert.DoesNotMatch(@"flex-wrap\s*:\s*wrap\b", body);
        }

        var overlay = Regex.Match(
            css,
            Host + @":has\(\.dxbl-grid-bottom-panel\)\s*>\s*\.commgrd__foot\s*\{(?<body>[^}]*)\}");
        Assert.True(overlay.Success, "페이저 줄 위에 띠를 얹는 규칙(.commgrd:has(.dxbl-grid-bottom-panel) > .commgrd__foot)이 없습니다.");
        Assert.Matches(@"position\s*:\s*absolute\b", overlay.Groups["body"].Value);
        Assert.Matches(@"pointer-events\s*:\s*none\b", overlay.Groups["body"].Value);
    }

    [Fact]
    public void 페이저_하단줄은_한줄을_유지하고_자체_너비_컨테이너_쿼리를_사용한다()
    {
        var css = RazorSource.Read(AppCssPath());
        var blocks = Regex.Matches(
            css,
            Host + @":has\(\.dxbl-grid-bottom-panel\)\s+\.dxbl-grid-bottom-panel\s*\{(?<body>[^}]*)\}");

        Assert.NotEmpty(blocks);

        var combined = string.Join("\n", blocks.Select(m => m.Groups["body"].Value));
        Assert.Matches(@"flex-wrap\s*:\s*nowrap\b", combined);
        Assert.Matches(@"container-type\s*:\s*inline-size\b", combined);
        Assert.Matches(@"container-name\s*:\s*commgrd-pager\b", combined);
        Assert.DoesNotMatch(@"flex-wrap\s*:\s*wrap\b", combined);
    }

    /// <summary>아래 띠와 페이저 줄은 줄바꿈하지 않는다 — 「한 줄 유지」의 바닥 규칙이다.</summary>
    [Fact]
    public void 아래띠와_페이저_줄은_줄바꿈하지_않는다()
    {
        var css = RazorSource.Read(AppCssPath());

        var footer = Regex.Match(css, @"(?m)^\.commgrd__footer\s*\{(?<body>[^}]*)\}");
        Assert.True(footer.Success, ".commgrd__footer 기본 규칙을 찾지 못했습니다.");
        Assert.Matches(@"flex-wrap\s*:\s*nowrap\b", footer.Groups["body"].Value);

        var bar = Regex.Matches(
            css,
            Host + @":has\(\.dxbl-grid-bottom-panel\)\s+\.dxbl-grid-bottom-panel\s*\{(?<body>[^}]*)\}");
        Assert.Contains(bar, m => Regex.IsMatch(m.Groups["body"].Value, @"flex-wrap\s*:\s*nowrap\b"));
        Assert.DoesNotContain(bar, m => Regex.IsMatch(m.Groups["body"].Value, @"flex-wrap\s*:\s*wrap\b"));
    }

    /// <summary>
    /// 페이저는 남은 폭(commgrd-pager)이 줄수록 덜 중요한 것부터 걷는다 —
    /// 요약 → 「of N」 → 처음·끝 단추 → 「쪽당 줄 수」 라벨 → 쪽 칸·고르개 폭 → 고르개.
    /// 이전·다음 단추와 지금 쪽 칸은 어느 단계에서도 감추지 않는다.
    /// </summary>
    [Fact]
    public void 페이저_폭이_협소하면_덜_중요한_것부터_단계적으로_줄이거나_숨긴다()
    {
        var css = RazorSource.Read(AppCssPath());
        var stages = Stages(css, "commgrd-pager");

        Assert.True(stages.Count >= 5, "페이저 축약 단계가 다섯 이상이어야 합니다.");
        Assert.Equal(stages.Select(x => x.Width).OrderByDescending(w => w), stages.Select(x => x.Width));

        int StageOf(string needle, string what)
        {
            var i = stages.FindIndex(x => x.Body.Contains(needle, StringComparison.Ordinal));
            Assert.True(i >= 0, $"{what} 을(를) 다루는 단계가 없습니다.");
            return i;
        }

        var summary = StageOf(".dxbl-pager-summary", "요약");
        var ofN = StageOf(".dxbl-pager-page-edit-text", "of N");
        var firstLast = StageOf("button:first-child", "처음·끝 단추");
        var label = StageOf(".dxbl-pager-page-size-selector > label {", "쪽당 줄 수 라벨");
        var narrow = StageOf(".dxbl-pager-page-edit {", "쪽 칸 폭");

        Assert.True(summary < ofN && ofN < firstLast && firstLast < label && label < narrow,
            "요약 → of N → 처음·끝 → 라벨 → 쪽 칸 폭 순으로 걷혀야 합니다.");
        Assert.Contains(".dxbl-pager-page-size-selector > label::after", stages[summary].Body);

        // 줄 수 고르개를 통째로 감추는 것은 맨 끝 단계뿐이다.
        var selectorHidden = stages.FindIndex(x =>
            Regex.IsMatch(x.Body, @"\.dxbl-pager-page-size-selector\s*\{\s*display\s*:\s*none"));
        Assert.Equal(stages.Count - 1, selectorHidden);

        foreach (var (_, body) in stages)
        {
            Assert.DoesNotContain("Previous", body);
            Assert.DoesNotContain("Next", body);
            Assert.DoesNotMatch(@"\.dxbl-pager-page-edit\s*\{[^}]*display\s*:\s*none", body);
        }
    }

    /// <summary>
    /// 아래 띠는 표 폭(commgrd-foot)으로 줄인다 — 「총 N건」은 수만 남기고 아이콘 단추는 폭·간격만 좁힌다.
    /// 기능 단추를 감추는 단계는 없다.
    /// </summary>
    [Fact]
    public void 아래띠는_표_폭으로_건수와_아이콘_간격만_줄이고_단추는_감추지_않는다()
    {
        var css = RazorSource.Read(AppCssPath());
        Assert.Matches(@"\.commgrd__foot\s*\{[^}]*container\s*:\s*commgrd-foot\s*/\s*inline-size", css);

        var stages = Stages(css, "commgrd-foot");
        Assert.True(stages.Count >= 2, "아래 띠 축약 단계가 둘 이상이어야 합니다.");

        var first = stages[0].Body;
        Assert.Matches(@"\.commgrd__total--footer\s*\{[^}]*font-size\s*:\s*0\b", first);
        Assert.Matches(@"\.commgrd__total--footer b\s*\{[^}]*font-size\s*:\s*var\(--jsini-fs-sm\)", first);

        foreach (var (_, body) in stages)
        {
            Assert.DoesNotMatch(@"display\s*:\s*none", body);
            Assert.DoesNotContain("visibility", body);
        }
    }

    /// <summary>
    /// 띠 단추는 좁아질수록 폭만 줄고(32 → 28 → 25px), 단추가 여덟 이상인 띠만 한 단 더 줄인다(21px).
    /// 그림은 17px 에 배율을 걸지 않으므로 단추가 그보다 좁아지면 그림이 잘린다 — 바닥은 그림 + 좌우 1px 이다.
    /// 단추가 적은 표는 그 단계의 영향을 받지 않아야 하고, 가장 좁은 단추는 높이를 줄이지 않는다(누를 자리).
    /// </summary>
    [Fact]
    public void 띠_단추는_좁아질수록_폭만_줄고_단추가_많은_띠만_그림_폭_가까이까지_줄인다()
    {
        var css = RazorSource.Read(AppCssPath());
        var stages = Stages(css, "commgrd-foot");

        const string plain = @"\.commgrd__foot \.commgrd__footer \.dxbl-btn\s*\{(?<body>[^}]*)\}";
        const string many = @"\.commgrd__foot \.commgrd__footer:has\(> button:nth-of-type\((?<n>\d+)\)\) \.dxbl-btn\s*\{(?<body>[^}]*)\}";

        static double? Px(string body, string prop)
        {
            var m = Regex.Match(body, @"(?<![-\w])" + prop + @"\s*:\s*(?<v>[\d.]+)(?<u>rem|px)\s*;");
            return m.Success ? double.Parse(m.Groups["v"].Value) * (m.Groups["u"].Value == "rem" ? 16 : 1) : null;
        }

        var plainWidths = stages
            .Select(s => Regex.Match(s.Body, plain))
            .Where(m => m.Success)
            .Select(m => Px(m.Groups["body"].Value, "width"))
            .OfType<double>()
            .ToList();
        Assert.True(plainWidths.Count >= 2, "아래 띠 단추 폭을 줄이는 단계가 둘 이상이어야 합니다.");
        Assert.Equal(plainWidths.OrderByDescending(w => w), plainWidths);

        var manyRules = stages
            .Select(s => Regex.Match(s.Body, many))
            .Where(m => m.Success)
            .ToList();
        Assert.NotEmpty(manyRules);

        var manyWidths = manyRules.Select(m => Px(m.Groups["body"].Value, "width")).OfType<double>().ToList();
        Assert.Equal(manyWidths.OrderByDescending(w => w), manyWidths);
        Assert.True(manyWidths[^1] < plainWidths[^1], "단추가 많은 띠의 가장 좁은 단추가 보통 띠보다 좁아야 합니다.");
        Assert.True(manyWidths[^1] >= 17 + 2, "단추가 그림(17px) + 좌우 1px 보다 좁으면 그림이 잘립니다.");

        // 세는 수가 적으면 단추 네댓 개짜리 표까지 좁아진다.
        Assert.All(manyRules, m => Assert.True(int.Parse(m.Groups["n"].Value) >= 8, "단추가 여덟 이상인 띠만 더 좁혀야 합니다."));

        // 가장 좁은 단추는 높이를 기본(2rem)보다 줄이지 않는다.
        var lastHeight = Px(manyRules[^1].Groups["body"].Value, "height");
        Assert.True(lastHeight is null || lastHeight >= 32, "가장 좁은 단추의 높이를 줄이면 누를 자리가 너무 작아집니다.");
    }

    /// <summary>
    /// 페이저 줄이 비울 자리는 띠의 **실제 폭**이다. CommGrd 가 띠를 통(.commgrd__foot)으로 감싸 grid-footer.js 에 맡기고,
    /// 그 모듈이 뿌리에 --commgrd-footer-pad 를 적는다 — 셋 중 하나만 어긋나도 좁은 표에서 페이저가 띠 밑으로 들어간다.
    /// </summary>
    [Fact]
    public void 아래띠_폭을_재어_페이저_줄이_비울_자리로_넘긴다()
    {
        var components = Path.GetDirectoryName(Path.GetDirectoryName(AppCssPath()))!;

        var grid = RazorSource.Read(Path.Combine(components, "Data", "CommGrd.razor"));
        var foot = grid.IndexOf("<div class=\"commgrd__foot\">", StringComparison.Ordinal);
        var footer = grid.IndexOf("<div class=\"commgrd__footer\">", StringComparison.Ordinal);
        Assert.True(foot > 0 && footer > foot, "CommGrd.razor 의 아래 띠가 .commgrd__foot 통 안에 있어야 합니다.");
        Assert.Contains("js/grid-footer.js", grid);
        Assert.Contains("\"watch\"", grid);

        var js = File.ReadAllText(Path.Combine(components, "wwwroot", "js", "grid-footer.js"));
        Assert.Contains("--commgrd-footer-pad", js);
        Assert.Contains(".commgrd__foot > .commgrd__footer", js);
        Assert.Contains("export function watch", js);
        Assert.Contains("export function unwatch", js);
    }

    [Fact]
    public void 공통그리드는_전체_쪽_수와_무관하게_입력칸형_페이지네비게이션을_기본으로_쓴다()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var grid = RazorSource.Read(Path.Combine(
            dir!.FullName, "src", "Shared", "JSini.Web.Components", "Data", "CommGrd.razor"));

        var modeIdx = grid.IndexOf("PagerNavigationMode=\"PagerNavigationMode.InputBox\"", StringComparison.Ordinal);
        var splatIdx = grid.IndexOf("@attributes=\"_forwarded\"", StringComparison.Ordinal);

        Assert.True(modeIdx > 0, "CommGrd.razor 에 PagerNavigationMode=\"PagerNavigationMode.InputBox\" 기본 설정이 없습니다.");
        Assert.True(splatIdx > modeIdx, "화면에서 덮어쓸 수 있도록 PagerNavigationMode 기본값은 @attributes 앞에 있어야 합니다.");
    }

    /// <summary>한 컨테이너 이름의 단계를 넓은 것부터 차례로 꺼낸다(짝 맞는 닫는 괄호까지가 한 단계).</summary>
    private static List<(int Width, string Body)> Stages(string css, string container)
    {
        var list = new List<(int Width, string Body)>();
        var head = new Regex(@"@container\s+" + Regex.Escape(container) + @"\s*\(max-width:\s*(?<w>\d+)px\)\s*\{");

        foreach (Match m in head.Matches(css))
        {
            var depth = 1;
            var i = m.Index + m.Length;
            for (; i < css.Length && depth > 0; i++)
            {
                depth += css[i] == '{' ? 1 : css[i] == '}' ? -1 : 0;
            }

            list.Add((int.Parse(m.Groups["w"].Value), css[(m.Index + m.Length)..i]));
        }

        return list;
    }
}
