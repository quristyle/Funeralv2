using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/device 화면의 그리드 컬럼 순서(상태, 코드, 기기명, 호실, 종류 …)와
/// 모바일 환경(≤767px)에서 상태 컬럼을 작은 아이콘으로 표시하는 규칙을 검증한다.
/// </summary>
public sealed class DeviceListColumnsTests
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

    private static string DeviceListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DeviceList.razor");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 기기관리_그리드_컬럼은_상태_코드_기기명_호실_종류_순으로_배치된다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");

        Assert.True(gridMatch.Success, "DeviceList.razor 에 CommGrd 가 없습니다.");

        var columnsMatch = Regex.Match(gridMatch.Value, @"<Columns>([\s\S]*?)</Columns>");
        Assert.True(columnsMatch.Success, "CommGrd 안에 Columns 가 없습니다.");

        var captions = Regex.Matches(columnsMatch.Groups[1].Value, @"<DxGridDataColumn\b[^>]*\bCaption=""([^""]+)""")
            .Select(m => m.Groups[1].Value)
            .ToArray();

        Assert.Equal(["상태", "코드", "기기명", "호실", "종류", "IP", "최근 연결"], captions);
    }

    [Fact]
    public void 기기관리_상태_컬럼은_모바일에서_작은_아이콘으로_표시할_마크업과_폭을_갖춘다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);

        Assert.Matches(@"<DxLayoutBreakpoint\b[^>]*MaxWidth=""767""[^>]*IsActive=""_isPhone""", text);

        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");
        Assert.True(gridMatch.Success);

        var statusCol = Regex.Match(
            gridMatch.Value,
            @"<DxGridDataColumn\b[^>]*Caption=""상태""[\s\S]*?</DxGridDataColumn>");

        Assert.True(statusCol.Success, "상태 컬럼을 찾지 못했습니다.");
        Assert.Contains("fn-dev-status__badge", statusCol.Value);
        Assert.Contains("fn-dev-status__icon", statusCol.Value);
        Assert.Contains("jsini-icon-check-circle", statusCol.Value);
        Assert.Contains("jsini-icon-close-circle", statusCol.Value);
        Assert.Contains("_isPhone", statusCol.Value);
    }

    [Fact]
    public void funeral_css가_모바일에서_상태_배지를_숨기고_작은_아이콘을_보인다()
    {
        var css = File.ReadAllText(FuneralCssPath);

        Assert.Matches(@"\.fn-dev-status\s*>\s*\.fn-dev-status__icon\s*\{[^}]*display:\s*none", css);

        var mobileBlock = Regex.Match(
            css,
            @"@media\s*\(max-width:\s*767px\)\s*\{[\s\S]*?\.fn-dev-status\s*>\s*\.fn-dev-status__badge[\s\S]*?\.fn-dev-status\s*>\s*\.fn-dev-status__icon[\s\S]*?\}\s*\}");

        Assert.True(mobileBlock.Success, "funeral.css 에 767px 모바일 상태 아이콘 전환 규칙이 없습니다.");
        Assert.Matches(@"\.fn-dev-status\s*>\s*\.fn-dev-status__badge\s*\{[^}]*display:\s*none", mobileBlock.Value);
        Assert.Matches(@"\.fn-dev-status\s*>\s*\.fn-dev-status__icon\s*\{[^}]*display:\s*inline-block", mobileBlock.Value);
    }
}
