using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 기기 상세 판(<see cref="DeviceDetailPanel"/>) 「편집」 탭과 실제 화면 미리보기 기반 장식·문구 편집기
/// (<see cref="DeviceScreenEditor"/>) 구성 및 좌표·회전 계산 규칙을 검증한다.
/// </summary>
public sealed class DeviceListEditTabTests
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

    private static string EditorRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceScreenEditor.razor");

    private static string ScreenViewRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceScreenView.razor");

    private static string PreviewRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DevicePreviewList.razor");

    private static string EditorJsPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "js", "device-screen-editor.js");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 기기_상세판에_편집_탭과_화면편집기_컴포넌트가_연결되어_있다()
    {
        var text = File.ReadAllText(DetailPanelRazorPath);

        // 탭은 한 단이다. 화면 표시 묶음 탭은 종류에 따라 수가 달라 foreach 한 줄로 서고, 나머지는 손으로 적은 차례 그대로다.
        var tabsMatch = Regex.Match(text, @"<DxTabs CssClass=""fn-devtabs""[\s\S]*</DxTabs>");
        Assert.True(tabsMatch.Success, "DeviceDetailPanel.razor 에 DxTabs 가 없습니다.");

        var tabPages = Regex.Matches(tabsMatch.Value, @"<DxTabPage\b[^>]*>")
            .Select(m => m.Value)
            .ToList();

        Assert.Equal(7, tabPages.Count);
        Assert.Contains("기기 정보", tabPages[0]);
        Assert.Contains("DisplayTabText(devSec)", tabPages[1]);
        Assert.Contains("\"동작\"", tabPages[2]);
        Assert.Contains("\"장식\"", tabPages[3]);
        Assert.Contains("편집", tabPages[4]);
        Assert.Contains("DeceasedTabText", tabPages[5]);
        Assert.Contains("쓰지 않는 항목", tabPages[6]);

        // 저장 단추는 탭 열쇠로 갈린다 — 열쇠 목록이 마크업의 탭 차례와 어긋나면 엉뚱한 탭에서 엉뚱한 것을 저장한다.
        var code = File.ReadAllText(Path.ChangeExtension(DetailPanelRazorPath, ".razor.cs"));
        var keys = code[code.IndexOf("private List<string> TabKeys", StringComparison.Ordinal)..];
        keys = keys[..keys.IndexOf("];", StringComparison.Ordinal)];
        var order = new[] { "TabInfo", "DisplayTabs.Select", "TabBehavior", "TabDecor", "TabEdit", "TabDeceased", "TabOther" }
            .Select(k => keys.IndexOf(k, StringComparison.Ordinal))
            .ToList();
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.OrderBy(i => i), order);

        // 「장식」 한 탭 안에 리본과 문구가 위아래로 선다 — 저장 경로가 달라 부품마다 제 저장 단추를 든다.
        var decor = Regex.Match(tabsMatch.Value, @"<DxTabPage Text=""장식"">[\s\S]*?</DxTabPage>").Value;
        Assert.DoesNotContain("<DxTabs", decor);
        Assert.Contains("<DeviceRibbonEditor", decor);
        Assert.Contains("<DeviceOverlayEditor", decor);
        Assert.DoesNotContain("<DeviceConfigEditor", decor);

        Assert.Contains("<DeviceScreenEditor", tabsMatch.Value);
        Assert.Contains("else if (_tabKey == TabEdit)", text);
        Assert.Contains("Click=\"@SaveEditAsync\"", text);
    }

    [Fact]
    public void 화면편집기는_실제화면_유형별_렌더와_장식_삽입_이동_제거_기능을_갖춘다()
    {
        var razor = File.ReadAllText(EditorRazorPath);

        // 종류별 화면 본문은 DeviceScreenView 한 벌이고 편집기·미리보기 카드가 나눠 쓴다.
        // 편집기가 제 것을 따로 그리기 시작하면 한쪽만 고쳐지는 날이 온다.
        var view = File.ReadAllText(ScreenViewRazorPath);
        Assert.Contains("PortraitScreen()", view);
        Assert.Contains("RoomGuideScreen()", view);
        Assert.Contains("EntranceGuideScreen()", view);
        Assert.Contains("KioskScreen()", view);
        Assert.Contains("MultimediaScreen()", view);

        Assert.Contains("<DeviceScreenView", razor);
        Assert.Contains("<DeviceScreenView", File.ReadAllText(PreviewRazorPath));

        // 편집기는 손잡이 달린 제 장식·문구를 그려야 하므로 부품의 몫을 끈다.
        Assert.Contains("Items=\"false\"", razor);

        Assert.Contains("data-scred-source-id=", razor);
        Assert.Contains("data-scred-item=\"true\"", razor);
        Assert.Contains("data-scred-handle=\"nw\"", razor);
        Assert.Contains("data-scred-handle=\"se\"", razor);
        Assert.Contains("data-scred-rotate=\"true\"", razor);
        Assert.Contains("SuppressFixedInfo=\"@IsPortraitDevice\"", razor);
        Assert.Contains("InsertDecorationAtCenterAsync", razor);
        Assert.Contains("RemoveRibbonAsync", razor);
        Assert.Contains("RemoveOverlayAsync", razor);

        Assert.True(File.Exists(EditorJsPath), "device-screen-editor.js 가 없습니다.");
        var js = File.ReadAllText(EditorJsPath);
        Assert.Contains("export function attach", js);
        Assert.Contains("export function refreshScale", js);
        Assert.Contains("export function detach", js);
        Assert.Contains("OnItemGeometryCommitted", js);
        Assert.Contains("OnItemRotationCommitted", js);
        Assert.Contains("OnDecorationDropped", js);

        var overlayEditorPath = Path.Combine(
            SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceOverlayEditor.razor");
        Assert.Contains("SetRotationInRemark", File.ReadAllText(overlayEditorPath));

        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-scred", css);
        Assert.Contains(".fn-scred__stage", css);
        Assert.Contains(".fn-scred__rotate-handle", css);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("rotation:45", 45)]
    [InlineData("rotation:90", 90)]
    [InlineData("메모 rotation:270", 270)]
    [InlineData("rotation:-90", 270)]
    [InlineData("rotation:360", 0)]
    public void 회전_표식을_플레이어와_같은_규칙으로_읽는다(string? remark, int expected)
    {
        Assert.Equal(expected, DeviceScreenEditor.ParseRotation(remark));
    }

    [Fact]
    public void 회전_표식을_갱신해도_기존_비고_메모는_유지된다()
    {
        Assert.Equal("rotation:90", DeviceScreenEditor.SetRotationInRemark(null, 90));
        Assert.Equal("rotation:45", DeviceScreenEditor.SetRotationInRemark(null, 45));
        Assert.Equal("rotation:270", DeviceScreenEditor.SetRotationInRemark(null, -90));
        Assert.Equal("상단 리본 rotation:180", DeviceScreenEditor.SetRotationInRemark("상단 리본 rotation:90", 180));
        Assert.Equal("상단 리본", DeviceScreenEditor.SetRotationInRemark("상단 리본 rotation:180", 0));
        Assert.Equal(string.Empty, DeviceScreenEditor.SetRotationInRemark("rotation:270", 0));
    }

    [Fact]
    public void 고인명_상주_오버레이_글자는_플레이어와_동일한_형식으로_만든다()
    {
        var deceased = new DeceasedDetail
        {
            Name = "홍길동",
            ChiefMourner = "홍판서, 홍인형",
        };

        var nameOverlay = new DeviceTextOverlay { SourceKind = DeviceScreenView.SourceDeceasedName };
        var mournerOverlay = new DeviceTextOverlay { SourceKind = DeviceScreenView.SourceChiefMourner };
        var plainOverlay = new DeviceTextOverlay { SourceKind = "TEXT", TextContent = "삼가 고인의 명복을 빕니다" };

        Assert.Equal("故 홍길동 魂靈", DeviceScreenView.OverlayText(nameOverlay, deceased));
        Assert.Equal("상주 : 홍판서, 홍인형", DeviceScreenView.OverlayText(mournerOverlay, deceased));
        Assert.Equal("삼가 고인의 명복을 빕니다", DeviceScreenView.OverlayText(plainOverlay, deceased));
    }

    [Fact]
    public void 영정사진_탭의_고인이름_상주연락처_표시여부가_종류별로_오버레이와_고정층을_제어한다()
    {
        var nameOverlay = new DeviceTextOverlay { SourceKind = DeviceScreenView.SourceDeceasedName };
        var mournerOverlay = new DeviceTextOverlay { SourceKind = DeviceScreenView.SourceChiefMourner };
        var textOverlay = new DeviceTextOverlay { SourceKind = "TEXT", TextContent = "문구" };

        var attrBothOn = new DeviceAttribute { IsDeceasedNameVisible = true, IsFamilyContactVisible = true };
        var attrOnlyName = new DeviceAttribute { IsDeceasedNameVisible = true, IsFamilyContactVisible = false };
        var attrBothOff = new DeviceAttribute { IsDeceasedNameVisible = false, IsFamilyContactVisible = false };

        // 둘 다 켜진 상태에서 고인명만 오버레이로 옮겨도 상주 고정층은 유지된다.
        Assert.False(DeviceScreenView.ShouldShowFixedDeceasedName(attrBothOn, [nameOverlay]));
        Assert.True(DeviceScreenView.ShouldShowFixedChiefMourner(attrBothOn, [nameOverlay]));

        // 영정사진 탭에서 끄면 오버레이도 숨기고 일반 문구만 남긴다.
        Assert.True(DeviceScreenView.IsOverlayVisible(nameOverlay, attrOnlyName, "FUNERAL_PORTRAIT"));
        Assert.False(DeviceScreenView.IsOverlayVisible(mournerOverlay, attrOnlyName, "FUNERAL_PORTRAIT"));
        Assert.False(DeviceScreenView.IsOverlayVisible(nameOverlay, attrBothOff, "FUNERAL_PORTRAIT"));
        Assert.False(DeviceScreenView.IsOverlayVisible(mournerOverlay, attrBothOff, "FUNERAL_PORTRAIT"));
        Assert.True(DeviceScreenView.IsOverlayVisible(textOverlay, attrBothOff, "FUNERAL_PORTRAIT"));
    }

    [Fact]
    public void 영정사진_편집기의_기본_고인명_상주_가상항목은_방향별_초기좌표를_갖는다()
    {
        var landName = DeviceScreenEditor.BuildDefaultSourceOverlay("dev-1", DeviceScreenView.SourceDeceasedName, isPortrait: false);
        var portMourner = DeviceScreenEditor.BuildDefaultSourceOverlay("dev-1", DeviceScreenView.SourceChiefMourner, isPortrait: true);

        Assert.True(DeviceScreenEditor.IsVirtualOverlay(landName));
        Assert.True(DeviceScreenEditor.IsVirtualOverlay(portMourner));
        Assert.Equal("left", landName.TextAlign);
        Assert.Equal("center", portMourner.TextAlign);
        Assert.InRange(landName.PositionLeft, 0, 100 - landName.Width);
        Assert.InRange(portMourner.PositionTop, 0, 100 - portMourner.Height);
    }

    [Fact]
    public void 좌표와_크기는_화면_0에서_100퍼센트_안으로_제한된다()
    {
        var g1 = DeviceScreenEditor.ClampGeometry(-5, 95, 20, 20, minW: 1, minH: 1);
        Assert.Equal((0d, 80d, 20d, 20d), g1);

        var g2 = DeviceScreenEditor.ClampGeometry(50.1234, 50.5678, 0.2, 0.2, minW: 1, minH: 1);
        Assert.Equal((50.123d, 50.568d, 1d, 1d), g2);
    }

    [Fact]
    public void 빠른_위치_정렬_프리셋은_9방향_좌표를_정확히_계산한다()
    {
        Assert.Equal((0d, 0d), DeviceScreenEditor.AlignBox("tl", 20, 10));
        Assert.Equal((40d, 45d), DeviceScreenEditor.AlignBox("mc", 20, 10));
        Assert.Equal((80d, 90d), DeviceScreenEditor.AlignBox("br", 20, 10));
    }
}
