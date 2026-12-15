using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통나무(CommTree) 아래 띠는 공통그리드(CommGrd)와 같은 통·클래스·grid-footer.js 로 한 줄에 선다.
/// 나무가 제 이름의 띠 규칙을 다시 들이면 폭마다 줄이는 단계가 한쪽에만 걸려 좁은 폭에서 둘이 갈린다.
/// </summary>
public sealed class CommTreeFooterLayoutTests
{
    private static string Components(params string[] rest)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine([dir!.FullName, "src", "Shared", "JSini.Web.Components", .. rest]);
    }

    private static string TreeFooter()
    {
        var razor = File.ReadAllText(Components("Data", "CommTree.razor"));
        var start = razor.IndexOf("<div class=\"commgrd__foot\">", StringComparison.Ordinal);
        var end = razor.IndexOf("@FooterRight", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "CommTree 아래 띠가 .commgrd__foot 통 안에 있어야 합니다.");
        return razor[start..end];
    }

    [Fact]
    public void 나무_아래띠는_표와_같은_통과_띠_클래스를_쓴다()
    {
        var footer = TreeFooter();

        Assert.Contains("<div class=\"commgrd__footer\">", footer);
        Assert.Contains("<div class=\"commgrd__spacer\"></div>", footer);
        Assert.DoesNotContain("commtree__footer", footer);

        // 띠 폭 재기는 표와 같은 모듈을 쓴다 — 뿌리에 @ref 가 없으면 watch 가 아무것도 못 찾는다.
        var tree = RazorSource.Read(Components("Data", "CommTree.razor"));
        Assert.Matches(@"<div class=""commtree""\s+@ref=""_root""", tree);
        Assert.Contains("js/grid-footer.js", tree);
        Assert.Contains("\"watch\"", tree);
        Assert.Contains("\"unwatch\"", tree);
    }

    [Fact]
    public void 나무_아래띠_단추는_모두_GridIcon_과_엑셀_다운로드_아이콘으로_그린다()
    {
        var footer = TreeFooter();

        foreach (var name in new[] { "add", "refresh", "expand-all", "collapse-all", "expand-children", "filter-off" })
        {
            Assert.Contains($"<GridIcon Name=\"{name}\" />", footer);
        }

        Assert.Contains("<i class=\"fa-thin fa-filter commgrd__gicon\" aria-hidden=\"true\"></i>", footer);

        Assert.Matches(
            @"<i\b[^>]*class=""[^""]*\bfa-sharp\b[^""]*\bfa-solid\b[^""]*\bfa-download\b[^""]*\bcommgrd__gicon\b[^""]*""[^>]*aria-hidden=""true""[^>]*></i>",
            footer);

        Assert.DoesNotMatch(
            @"IconCssClass=""jsini-icon-(plus|refresh|unfold|fold|child-unfold|filter|filter-off|excel)""",
            footer);

        // 단추 폭(32·28·25·21px) 단계와 그림 색은 commgrd__gbtn 이 받는다.
        var iconCount = Regex.Matches(footer, "<GridIcon ").Count
            + Regex.Matches(footer, @"fa-sharp fa-solid fa-download").Count
            + Regex.Matches(footer, @"fa-thin fa-filter").Count;
        Assert.Equal(
            iconCount,
            footer.Split('\n').Count(l => l.Contains("CssClass=", StringComparison.Ordinal) && l.Contains("commgrd__gbtn", StringComparison.Ordinal)));
    }

    [Fact]
    public void 나무만의_띠_규칙을_따로_두지_않고_페이저_규칙은_표와_함께_겨눈다()
    {
        var css = RazorSource.Read(Components("wwwroot", "app.css"));

        Assert.DoesNotContain(".commtree__footer", css);
        Assert.DoesNotContain(".commtree:has(.dxbl-grid-bottom-panel)", css);

        // 페이저 줄의 한 줄 규칙(nowrap · 컨테이너)과 띠를 얹는 규칙이 나무에도 걸린다.
        var bar = Regex.Match(
            css,
            @":is\(\.commgrd, \.commtree\):has\(\.dxbl-grid-bottom-panel\)\s+\.dxbl-grid-bottom-panel\s*\{(?<body>[^}]*container-name\s*:\s*commgrd-pager[^}]*)\}");
        Assert.True(bar.Success, "페이저 줄 규칙이 나무(.commtree)도 겨누어야 합니다.");
        Assert.Matches(@"flex-wrap\s*:\s*nowrap\b", bar.Groups["body"].Value);

        Assert.Matches(@":is\(\.commgrd, \.commtree\):has\(\.dxbl-grid-bottom-panel\)\s*>\s*\.commgrd__foot\s*\{[^}]*position\s*:\s*absolute", css);
        Assert.Contains(":is(.commgrd, .commtree):has(.dxbl-grid-bottom-panel):has(> .commgrd__foot)", css);

        // 띠 높이는 표의 변수로 읽힌다 — 나무에서 비면 띠와 페이저 줄 높이가 갈린다.
        Assert.Matches(@"\.commtree\s*\{[^}]*--commgrd-bar-height\s*:", css);
    }
}
