using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통그리드(CommGrd) 하단 아래 띠(.commgrd__footer)의 아이콘·건수와
/// DevExpress 페이지네비게이션(.dxbl-grid-bottom-panel)이 데스크탑에서 겹치지 않도록
/// app.css 의 핵심 배치 규칙을 지킨다.
/// </summary>
public sealed class CommGrdPagerLayoutTests
{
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
            @"\.commgrd\s+\.dxbl-grid-bottom-panel\s+\.dxbl-pager-page-size-selector\s*\{(?<body>[^}]*)\}");

        Assert.True(match.Success, ".dxbl-pager-page-size-selector 규칙을 찾지 못했습니다.");
        Assert.DoesNotMatch(@"margin-left\s*:\s*auto\b", match.Groups["body"].Value);
    }

    [Fact]
    public void 하단_페이저_규칙이_왼쪽_아이콘_여유폭을_10rem_으로_덮어쓰지_않는다()
    {
        var css = RazorSource.Read(AppCssPath());
        var blocks = Regex.Matches(
            css,
            @"\.commgrd:has\(\.dxbl-grid-bottom-panel\)\s+\.dxbl-grid-bottom-panel\s*\{(?<body>[^}]*)\}");

        Assert.NotEmpty(blocks);

        foreach (Match block in blocks)
        {
            Assert.DoesNotMatch(@"padding[^;]*\b10rem\b", block.Groups["body"].Value);
        }

        Assert.Contains(".commgrd:has(.dxbl-grid-bottom-panel):has(> .commgrd__footer)", css);
        Assert.Contains("var(--commgrd-footer-pad", css);
    }

    [Fact]
    public void 좁은_화면_아래띠_줄바꿈_규칙이_데스크탑_절대배치_규칙보다_뒤에_온다()
    {
        var css = RazorSource.Read(AppCssPath());
        var desktopPos = css.IndexOf("position: absolute;", css.IndexOf(".commgrd:has(.dxbl-grid-bottom-panel) .commgrd__footer", StringComparison.Ordinal), StringComparison.Ordinal);
        var mobilePos = css.LastIndexOf("position: static;", StringComparison.Ordinal);
        var footerMobileIdx = css.LastIndexOf(".commgrd:has(.dxbl-grid-bottom-panel) .commgrd__footer", StringComparison.Ordinal);

        Assert.True(desktopPos > 0);
        Assert.True(footerMobileIdx > desktopPos, "모바일 .commgrd__footer 규칙이 데스크탑 규칙보다 뒤에 와야 덮어쓰기가 동작합니다.");
        Assert.True(mobilePos > footerMobileIdx);
    }
}
