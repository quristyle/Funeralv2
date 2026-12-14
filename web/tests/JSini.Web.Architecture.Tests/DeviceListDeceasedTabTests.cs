using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 기기 상세 판(<see cref="DeviceDetailPanel"/>) 「고인」 탭과
/// 할당된 호실의 고인 정보를 표시하는 <see cref="DeviceDeceasedPanel"/> 구성 및 표기 규칙을 검증한다.
/// </summary>
public sealed class DeviceListDeceasedTabTests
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

    private static string DetailPanelRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceDetailPanel.razor");

    private static string PanelRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceDeceasedPanel.razor");

    private static string PanelCodePath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceDeceasedPanel.razor.cs");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 기기_상세판에_고인_탭과_고인정보_패널이_연결되어_있다()
    {
        var text = File.ReadAllText(DetailPanelRazorPath);

        var tabsMatch = Regex.Match(text, @"<DxTabs CssClass=""fn-devtabs""[\s\S]*</DxTabs>");
        Assert.True(tabsMatch.Success, "DeviceDetailPanel.razor 에 DxTabs 가 없습니다.");

        var tabPages = Regex.Matches(tabsMatch.Value, @"<DxTabPage\b[^>]*>")
            .Select(m => m.Value)
            .ToList();

        // 탭 이름은 연결된 고인의 성함을 달고 바뀐다 — 글자로 박혀 있지 않다(DeviceDetailPanelTests 가 그 내용을 지킨다).
        Assert.Contains(tabPages, p => p.Contains("Text=\"@DeceasedTabText\"", StringComparison.Ordinal));
        Assert.Contains("<DeviceDeceasedPanel", tabsMatch.Value);
        Assert.Contains("else if (_tabKey == TabDeceased)", text);
        Assert.Contains("Click=\"@RefreshDeceasedAsync\"", text);
    }

    [Fact]
    public void 고인정보_패널은_미할당_공실_배정_상태와_상세항목을_모두_다룬다()
    {
        Assert.True(File.Exists(PanelRazorPath), "DeviceDeceasedPanel.razor 가 없습니다.");
        Assert.True(File.Exists(PanelCodePath), "DeviceDeceasedPanel.razor.cs 가 없습니다.");

        var razor = File.ReadAllText(PanelRazorPath);
        Assert.Contains("이 장비에 할당된 호실이 없습니다.", razor);
        Assert.Contains("현재 배정된 고인이 없습니다.", razor);
        Assert.Contains("장례 일정 · 호실", razor);
        Assert.Contains("상주", razor);
        Assert.Contains("계약자", razor);
        Assert.Contains("담당", razor);
        Assert.Contains("추모 앨범", razor);
        Assert.Contains("/funeral/deceased", razor);

        var code = File.ReadAllText(PanelCodePath);
        Assert.Contains("GetFuneralStatusDetailAsync", code);
        Assert.Contains("GetDeceasedDetailAsync", code);
        Assert.Contains("SubscribeAssignments", code);

        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-devdec", css);
        Assert.Contains(".fn-devdec__hero", css);
        Assert.Contains(".fn-devdec__dl", css);
        Assert.Contains(".fn-devdec__mourners", css);
    }

    [Fact]
    public void 영정사진_주소는_보정본_우선으로_결정하고_중계경로로_바꾼다()
    {
        var editedDetail = new DeceasedDetail
        {
            MemorialEditedPhotoFileId = "edited-1",
            MemorialPhotoFileId = "orig-1",
        };
        var editedUrl = DeviceDeceasedPanel.ResolvePortraitUrl(editedDetail, null);
        Assert.NotNull(editedUrl);
        Assert.Contains("edited-1", editedUrl);

        const string origGuid = "11111111-2222-3333-4444-555555555555";
        var originalDetail = new DeceasedDetail
        {
            MemorialPhotoUrl = $"/api/file/download/{origGuid}",
        };
        var originalUrl = DeviceDeceasedPanel.ResolvePortraitUrl(originalDetail, null);
        Assert.Equal($"/files/{origGuid}", originalUrl);

        var fallbackStatus = new FuneralStatus
        {
            PhotoFileId = "status-3",
        };
        var fallbackUrl = DeviceDeceasedPanel.ResolvePortraitUrl(null, fallbackStatus);
        Assert.NotNull(fallbackUrl);
        Assert.Contains("status-3", fallbackUrl);

        Assert.Null(DeviceDeceasedPanel.ResolvePortraitUrl(null, null));
    }

    [Fact]
    public void 성별_상태_호실위치_표기를_일관되게_만든다()
    {
        Assert.Equal("남", DeviceDeceasedPanel.FormatGender("MALE"));
        Assert.Equal("여", DeviceDeceasedPanel.FormatGender("FEMALE"));
        Assert.Equal("-", DeviceDeceasedPanel.FormatGender(null));

        Assert.Equal("진행 중", DeviceDeceasedPanel.FormatStatus("FUNERAL_IN_PROGRESS"));
        Assert.Equal("출상 완료", DeviceDeceasedPanel.FormatStatus("FUNERAL_DEPARTURE_COMPLETED"));
        Assert.Equal("종료", DeviceDeceasedPanel.FormatStatus("COMPLETED"));
        Assert.Equal("-", DeviceDeceasedPanel.FormatStatus(null));

        var device = new Device
        {
            BuildingShortName = "본관",
            FloorShortName = "2층",
            RoomName = "특실 1호",
        };
        Assert.Equal("본관 · 2층 · 특실 1호", DeviceDeceasedPanel.FormatRoomLocation(null, device));

        var status = new FuneralStatus
        {
            BuildingName = "신관",
            FloorName = "3층",
            RoomName = "301호",
        };
        Assert.Equal("신관 · 3층 · 301호", DeviceDeceasedPanel.FormatRoomLocation(status, device));
    }
}
