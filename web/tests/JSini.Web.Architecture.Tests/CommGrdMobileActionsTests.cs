using System.Reflection;
using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통 그리드(CommGrd) 우측 끝 관리(⋮) 컬럼이 모바일(≤767px) 환경에서
/// 데스크톱보다 더 좁은 너비로 렌더링되는지 검증한다.
/// </summary>
public sealed class CommGrdMobileActionsTests
{
    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string CommGrdRazorPath => Path.Combine(
        SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Data", "CommGrd.razor");

    private static string AppCssPath => Path.Combine(
        SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css");

    [Fact]
    public void CommGrd_관리_컬럼은_모바일에서_데스크톱보다_작은_너비를_반환한다()
    {
#pragma warning disable BL0005
        var grid = new CommGrd<object>
        {
            ShowExcelExport = false,
        };
#pragma warning restore BL0005

        var isPhoneField = typeof(CommGrd<object>).GetField("_isPhone", BindingFlags.NonPublic | BindingFlags.Instance);
        var pixelsProp = typeof(CommGrd<object>).GetProperty("ActionsColumnPixels", BindingFlags.NonPublic | BindingFlags.Instance);
        var widthProp = typeof(CommGrd<object>).GetProperty("ActionsColumnWidth", BindingFlags.NonPublic | BindingFlags.Instance);

        Assert.NotNull(isPhoneField);
        Assert.NotNull(pixelsProp);
        Assert.NotNull(widthProp);

        isPhoneField!.SetValue(grid, false);
        var desktopPixels = (int)pixelsProp!.GetValue(grid)!;
        var desktopWidth = (string)widthProp!.GetValue(grid)!;

        isPhoneField.SetValue(grid, true);
        var mobilePixels = (int)pixelsProp.GetValue(grid)!;
        var mobileWidth = (string)widthProp.GetValue(grid)!;

        Assert.Equal(48, desktopPixels);
        Assert.Equal("48", desktopWidth);
        Assert.True(mobilePixels > 0 && mobilePixels < desktopPixels, $"모바일 관리 컬럼 폭({mobilePixels})은 데스크톱({desktopPixels})보다 작아야 합니다.");
        Assert.Equal(mobilePixels.ToString(), mobileWidth);
    }

    [Fact]
    public void CommGrd_razor와_app_css가_모바일_관리_컬럼_축소_규칙을_갖춘다()
    {
        var razor = File.ReadAllText(CommGrdRazorPath);
        Assert.Matches(
            @"<DxGridDataColumn\b[^>]*Name=""@ActionsColumnName""[^>]*Width=""@ActionsColumnWidth""[^>]*MinWidth=""@ActionsColumnPixels""",
            razor);

        var css = File.ReadAllText(AppCssPath);
        var mobileIndex = css.LastIndexOf("@media (max-width: 767px)", StringComparison.Ordinal);
        Assert.True(mobileIndex >= 0, "app.css 에 767px 미디어 쿼리가 없습니다.");

        var mobileCss = css[mobileIndex..];
        Assert.Contains(".commgrd:not(.commgrd--cards) .dxbl-grid-table > tbody > tr > td.commgrd__cell--act", mobileCss);
        Assert.Contains(".commgrd:not(.commgrd--cards) .commgrd__more .dxbl-btn", mobileCss);
    }
}
