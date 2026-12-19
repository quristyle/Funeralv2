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

        // 조회영역에는 검색 조건(코드·기기명)만 둔다 — 등록은 그리드 아래 띠의 몫이다.
        var filter = Regex.Match(text, @"<BuildingFilter\b[\s\S]*?(?:/>|</BuildingFilter>)");
        Assert.True(filter.Success, "DeviceList.razor 에 BuildingFilter 가 없습니다.");
        Assert.DoesNotContain("기기 등록", filter.Value);
        Assert.DoesNotContain("OpenNew", filter.Value);
        Assert.DoesNotMatch(
            @"<DxButton\b[^>]*Text=""기기 등록""",
            text);
    }

    [Fact]
    public void 조회영역에_코드와_기기명_검색칸이_있다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        var filter = Regex.Match(text, @"<BuildingFilter\b[\s\S]*?</BuildingFilter>");

        Assert.True(filter.Success, "BuildingFilter 안에 검색 칸이 없습니다.");
        Assert.Contains("Label=\"코드·기기명\"", filter.Value);
        Assert.Matches(@"<DxTextBox\b[^>]*@bind-Text=""_keyword""", filter.Value);
    }

    [Fact]
    public void 검색어는_코드와_기기명을_대소문자_없이_거른다()
    {
        var devices = new List<JSini.Web.Funeral.Api.Device>
        {
            new() { Id = "1", Code = "DEV-A01", Name = "1층 로비" },
            new() { Id = "2", Code = "DEV-B02", Name = "빈소 3호실" },
            new() { Id = "3", Code = "X9", Name = "dev 시험기" },
        };

        Assert.Equal(3, JSini.Web.Funeral.Components.Pages.DeviceList.MatchKeyword(devices, null).Count);
        Assert.Equal(3, JSini.Web.Funeral.Components.Pages.DeviceList.MatchKeyword(devices, "  ").Count);
        Assert.Equal(["1"], JSini.Web.Funeral.Components.Pages.DeviceList.MatchKeyword(devices, "a01").Select(d => d.Id));
        Assert.Equal(["2"], JSini.Web.Funeral.Components.Pages.DeviceList.MatchKeyword(devices, " 3호실 ").Select(d => d.Id));
        Assert.Equal(["1", "2", "3"], JSini.Web.Funeral.Components.Pages.DeviceList.MatchKeyword(devices, "DEV").Select(d => d.Id));
    }

    [Fact]
    public void 조회줄에_장비_종류_고르개가_있다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        var filter = Regex.Match(text, @"<BuildingFilter\b[\s\S]*?</BuildingFilter>");

        Assert.True(filter.Success, "BuildingFilter 안에 검색 칸이 없습니다.");
        Assert.Contains("Label=\"장비 종류\"", filter.Value);
        Assert.Matches(@"<DxComboBox\b[^>]*@bind-Value=""_deviceType""", filter.Value);
    }

    [Fact]
    public void 장비_종류는_고른_종류만_남긴다()
    {
        var devices = new List<JSini.Web.Funeral.Api.Device>
        {
            new() { Id = "1", Code = "A", Name = "영정", DeviceType = "FUNERAL_PORTRAIT" },
            new() { Id = "2", Code = "B", Name = "키오스크", DeviceType = "KIOSK" },
            new() { Id = "3", Code = "C", Name = "영정2", DeviceType = "FUNERAL_PORTRAIT" },
        };

        Assert.Equal(3, JSini.Web.Funeral.Components.Pages.DeviceList.MatchType(devices, null).Count);
        Assert.Equal(3, JSini.Web.Funeral.Components.Pages.DeviceList.MatchType(devices, "").Count);
        Assert.Equal(["1", "3"], JSini.Web.Funeral.Components.Pages.DeviceList.MatchType(devices, "FUNERAL_PORTRAIT").Select(d => d.Id));
        Assert.Empty(JSini.Web.Funeral.Components.Pages.DeviceList.MatchType(devices, "ROOM_GUIDE"));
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
