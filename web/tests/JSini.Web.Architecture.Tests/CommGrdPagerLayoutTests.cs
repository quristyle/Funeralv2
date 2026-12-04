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

    [Fact]
    public void 페이저_하단줄은_한줄을_유지하고_자체_너비_컨테이너_쿼리를_사용한다()
    {
        var css = RazorSource.Read(AppCssPath());
        var blocks = Regex.Matches(
            css,
            @"\.commgrd:has\(\.dxbl-grid-bottom-panel\)\s+\.dxbl-grid-bottom-panel\s*\{(?<body>[^}]*)\}");

        Assert.NotEmpty(blocks);

        var combined = string.Join("\n", blocks.Select(m => m.Groups["body"].Value));
        Assert.Matches(@"flex-wrap\s*:\s*nowrap\b", combined);
        Assert.Matches(@"container-type\s*:\s*inline-size\b", combined);
        Assert.Matches(@"container-name\s*:\s*commgrd-pager\b", combined);
        Assert.DoesNotMatch(@"flex-wrap\s*:\s*wrap\b", combined);
    }

    [Fact]
    public void 페이저_폭이_협소하면_요약과_쪽당줄수_라벨을_단계적으로_단순화하거나_숨긴다()
    {
        var css = RazorSource.Read(AppCssPath());

        var stage1Idx = css.IndexOf("@container commgrd-pager (max-width: 640px)", StringComparison.Ordinal);
        var stage2Idx = css.IndexOf("@container commgrd-pager (max-width: 440px)", StringComparison.Ordinal);
        var stage3Idx = css.IndexOf("@container commgrd-pager (max-width: 300px)", StringComparison.Ordinal);

        Assert.True(stage1Idx > 0, "1단계(640px 이하) 컨테이너 쿼리가 없습니다.");
        Assert.True(stage2Idx > stage1Idx, "2단계(440px 이하) 컨테이너 쿼리가 1단계 뒤에 와야 합니다.");
        Assert.True(stage3Idx > stage2Idx, "3단계(300px 이하) 컨테이너 쿼리가 2단계 뒤에 와야 합니다.");

        var stage1 = css[stage1Idx..stage2Idx];
        Assert.Contains(".dxbl-pager-summary", stage1);
        Assert.Matches(@"display\s*:\s*none\b", stage1);
        Assert.Contains(".dxbl-pager-page-size-selector > label::after", stage1);

        var stage2 = css[stage2Idx..stage3Idx];
        Assert.Contains(".dxbl-pager-page-size-selector > label", stage2);
        Assert.Matches(@"display\s*:\s*none\b", stage2);

        var mobileIdx = css.IndexOf("@media (max-width: 767px)", stage3Idx, StringComparison.Ordinal);
        Assert.True(mobileIdx > stage3Idx);
        var stage3 = css[stage3Idx..mobileIdx];
        Assert.Contains(".dxbl-pager-first-page-btn", stage3);
        Assert.Contains(".dxbl-pager-last-page-btn", stage3);
        Assert.Contains(".dxbl-pager-page-btn:not(.dxbl-pager-active-page-btn)", stage3);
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
}
