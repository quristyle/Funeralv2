using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/device 화면에서 조회영역(BuildingFilter)의 「기기 등록」 버튼을 없애고
/// 공통그리드(CommGrd) 하단 아래 띠의 추가 아이콘(<see cref="GridIcon"/> <c>add</c>)으로 대체했는지 검증한다.
/// </summary>
public sealed class DeviceListGridAddTests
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

    private static string CommGrdRazorPath => Path.Combine(
        SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Data", "CommGrd.razor");

    [Fact]
    public void 조회영역에_기기등록_버튼이_없다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);

        Assert.DoesNotMatch(
            @"<BuildingFilter\b[\s\S]*?</BuildingFilter>",
            text);
        Assert.DoesNotMatch(
            @"<DxButton\b[^>]*Text=""기기 등록""",
            text);
    }

    [Fact]
    public void 공통그리드에_권한을_감싼_기기등록_추가_아이콘이_연결되어_있다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");

        Assert.True(gridMatch.Success, "DeviceList.razor 에 CommGrd 가 없습니다.");

        var grid = gridMatch.Value;
        var ctxMatch = Regex.Match(grid, @"<ContextMenuItems>([\s\S]*?)</ContextMenuItems>");

        Assert.True(ctxMatch.Success, "CommGrd 안에 ContextMenuItems 가 없습니다.");

        var ctx = ctxMatch.Groups[1].Value;
        Assert.Contains("Action=\"MenuAction.Create\"", ctx);
        Assert.Matches(
            @"<CommMenuItem\b[^>]*Text=""기기 등록""[^>]*IconCssClass=""jsini-icon-plus""[^>]*GridIcon=""add""[^>]*Click=""@OpenNew""",
            ctx);

        // 기기 등록이 참조하는 add 아이콘이 실제 공통그리드 어셈블리 SVG 로 실려 있어야 한다.
        var svg = GridIcon.Markup("add");
        Assert.False(svg is null, "ico_grid_add.svg 가 어셈블리에 실리지 않았습니다.");
        Assert.StartsWith("<svg", svg);
    }

    [Fact]
    public void 공통그리드_하단_띠가_ContextMenuItems_항목을_아이콘_단추로_그린다()
    {
        var text = File.ReadAllText(CommGrdRazorPath);
        var footerMatch = Regex.Match(text, @"<div class=""commgrd__footer"">([\s\S]*?)</div>\s*</CascadingValue>");

        Assert.True(footerMatch.Success, "CommGrd.razor 에 commgrd__footer 가 없습니다.");

        var footer = footerMatch.Groups[1].Value;
        Assert.Contains("@foreach (var mine in _screenItems)", footer);
        Assert.Contains("mine.GridIcon", footer);
        Assert.Contains("CssClass=\"commgrd__gbtn\"", footer);
        Assert.Contains("<GridIcon Name=\"@gridIcon\" />", footer);
        Assert.Contains("IconCssClass=\"@mine.IconCssClass\"", footer);
        Assert.Contains("Click=\"@mine.Click\"", footer);
    }
}
