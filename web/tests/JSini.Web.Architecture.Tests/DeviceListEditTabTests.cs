using System.Text.RegularExpressions;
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

        // 바깥 탭(fn-devtabs) 안에 묶음 탭(fn-devsubtabs)이 들어 있다 — 바깥 탭만 세려면 안쪽을 걷어 낸다.
        var tabsMatch = Regex.Match(text, @"<DxTabs CssClass=""fn-devtabs""[\s\S]*</DxTabs>");
        Assert.True(tabsMatch.Success, "DeviceDetailPanel.razor 에 DxTabs 가 없습니다.");
        var outer = Regex.Replace(tabsMatch.Value, @"<DxTabs CssClass=""fn-devsubtabs""[\s\S]*?</DxTabs>", string.Empty);

        var tabPages = Regex.Matches(outer, @"<DxTabPage\b[^>]*>")
            .Select(m => m.Value)
            .ToList();

        Assert.Equal(6, tabPages.Count);
        Assert.Contains("기기 정보", tabPages[0]);
        Assert.Contains("화면 표시", tabPages[1]);
        Assert.Contains("\"동작\"", tabPages[2]);
        Assert.Contains("\"장식\"", tabPages[3]);
        Assert.Contains("편집", tabPages[4]);
        Assert.Contains("DeceasedTabText", tabPages[5]);

        // 저장 단추가 탭 차례로 갈린다 — 상수가 바깥 탭 차례와 어긋나면 엉뚱한 탭에서 엉뚱한 것을 저장한다.
        var code = File.ReadAllText(Path.ChangeExtension(DetailPanelRazorPath, ".razor.cs"));
        Assert.Contains("private const int TabDisplay = 1;", code);
        Assert.Contains("private const int TabEdit = 4;", code);
        Assert.Contains("private const int TabDeceased = 5;", code);

        // 「장식」 안은 리본과 문구가 탭으로 갈린다. 부품이 고치던 값을 들고 있어 OnDemand 여야 옆 탭을 다녀와도 남는다.
        var decor = Regex.Match(tabsMatch.Value, @"<DxTabPage Text=""장식"">[\s\S]*?</DxTabs>").Value;
        Assert.Contains("RenderMode=\"TabsRenderMode.OnDemand\"", decor);
        Assert.Contains("<DxTabPage Text=\"리본\">", decor);
        Assert.Contains("<DeviceRibbonEditor", decor);
        Assert.Contains("<DxTabPage Text=\"문구\">", decor);
        Assert.Contains("<DeviceOverlayEditor", decor);
        Assert.DoesNotContain("<DeviceConfigEditor", decor);

        Assert.Contains("<DeviceScreenEditor", tabsMatch.Value);
        Assert.Contains("else if (_tab == TabEdit)", text);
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
        Assert.Contains("InsertDecorationAtCenterAsync", razor);
        Assert.Contains("RemoveRibbonAsync", razor);
        Assert.Contains("RemoveOverlayAsync", razor);

        Assert.True(File.Exists(EditorJsPath), "device-screen-editor.js 가 없습니다.");
        var js = File.ReadAllText(EditorJsPath);
        Assert.Contains("export function attach", js);
        Assert.Contains("export function refreshScale", js);
        Assert.Contains("export function detach", js);
        Assert.Contains("OnItemGeometryCommitted", js);
        Assert.Contains("OnDecorationDropped", js);

        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-scred", css);
        Assert.Contains(".fn-scred__stage", css);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("rotation:90", 90)]
    [InlineData("메모 rotation:270", 270)]
    [InlineData("rotation:360", 0)]
    public void 회전_표식을_플레이어와_같은_규칙으로_읽는다(string? remark, int expected)
    {
        Assert.Equal(expected, DeviceScreenEditor.ParseRotation(remark));
    }

    [Fact]
    public void 회전_표식을_갱신해도_기존_비고_메모는_유지된다()
    {
        Assert.Equal("rotation:90", DeviceScreenEditor.SetRotationInRemark(null, 90));
        Assert.Equal("상단 리본 rotation:180", DeviceScreenEditor.SetRotationInRemark("상단 리본 rotation:90", 180));
        Assert.Equal("상단 리본", DeviceScreenEditor.SetRotationInRemark("상단 리본 rotation:180", 0));
        Assert.Equal(string.Empty, DeviceScreenEditor.SetRotationInRemark("rotation:270", 0));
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
