using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 표·나무의 편집 창(DevExpress PopupEditForm)이 화면 안에 갇히고 저장·닫기 단추가
/// 늘 보이도록, 글자로 맞잡은 자리를 지킨다.
/// </summary>
/// <remarks>
/// 어긋나도 오류가 안 나고 「창이 화면 밖으로 넘친다」 하나로만 보여서 눈으로는 못 지킨다.
/// </remarks>
public sealed class GridPopupFooterTests
{
    private static string SrcRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src");
    }

    private static string DataPath(string file) =>
        Path.Combine(SrcRoot(), "Shared", "JSini.Web.Components", "Data", file);

    private static string AppCssPath() =>
        Path.Combine(SrcRoot(), "Shared", "JSini.Web.Components", "wwwroot", "app.css");

    [Theory]
    [InlineData("CommGrd.razor")]
    [InlineData("CommTree.razor")]
    public void 편집창_클래스는_splat_뒤에_있다(string file)
    {
        var text = File.ReadAllText(DataPath(file));

        var splat = text.IndexOf("@attributes=\"_forwarded\"", StringComparison.Ordinal);
        var popup = text.IndexOf("PopupEditFormCssClass=\"@PopupClass\"", StringComparison.Ordinal);

        Assert.True(splat >= 0, $"{file}: @attributes=\"_forwarded\" 를 찾지 못했습니다.");
        Assert.True(popup >= 0, $"{file}: PopupEditFormCssClass=\"@PopupClass\" 를 찾지 못했습니다.");

        // 앞에 두면 splat 이 통째로 덮어써 jsini-gridpopup 이 사라진다 —
        // 높이 가둠도 바닥 단추 붙박음도 같이 사라지고, 화면은 멀쩡히 뜬다.
        Assert.True(popup > splat, $"{file}: PopupEditFormCssClass 가 @attributes 보다 앞에 있습니다.");
    }

    [Theory]
    [InlineData("CommGrd.razor")]
    [InlineData("CommTree.razor")]
    public void 화면이_준_클래스를_지우지_않고_합친다(string file)
    {
        var text = RazorSource.Read(DataPath(file));

        Assert.Contains("Read(\"PopupEditFormCssClass\")", text);
        Assert.Contains("jsini-gridpopup {extra}", text);
    }

    [Fact]
    public void 편집창은_화면_높이_안에_갇히고_본문만_구른다()
    {
        var css = File.ReadAllText(AppCssPath());

        var text = css.Replace("\r\n", "\n");

        Assert.Contains(".jsini-gridpopup {\n  max-height: 86vh;\n}", text);
        Assert.Contains(".jsini-gridpopup .dxbl-modal-body {\n  overflow: auto;", text);
    }

    [Fact]
    public void 창을_담는_판은_구르지_않는다()
    {
        var css = File.ReadAllText(AppCssPath()).Replace("\r\n", "\n");

        // 판이 구르면 구르는 것이 본문이 아니라 창 전체라, 머리와 바닥까지 함께 올라간다.
        Assert.Contains(".dxbl-modal > .dxbl-modal-root:has(> .dxbl-popup.jsini-gridpopup) {\n  overflow: hidden;\n}", css);

        // 인라인 max-height 가 남으면 속이 창보다 길어져 그 판이 구를 자리가 생긴다.
        Assert.Contains("max-height: inherit !important", css);
    }

    [Fact]
    public void 저장_닫기_단추는_굴림_상자_바닥에_붙는다()
    {
        var css = File.ReadAllText(AppCssPath()).Replace("\r\n", "\n");

        var at = css.IndexOf(".jsini-gridpopup .dxbl-grid-edit-form-buttons {", StringComparison.Ordinal);
        Assert.True(at >= 0, "편집 창 바닥 단추 규칙을 찾지 못했습니다.");

        var end = css.IndexOf('}', at);
        var body = css[at..end];

        // DevExpress 는 PopupEditForm 에 바닥 칸(.dxbl-modal-footer)을 두지 않아
        // 단추가 본문 맨 끝에 있다. 붙여 두지 않으면 폼이 길수록 화면 밖으로 밀린다.
        Assert.Contains("position: sticky", body);
        Assert.Contains("bottom: 0", body);
        Assert.Contains("background:", body);
    }

    [Theory]
    [InlineData("CommGrd.razor")]
    [InlineData("CommTree.razor")]
    public void 편집_폼_본문을_별도_스크롤_래퍼로_감싼다(string file)
    {
        var text = File.ReadAllText(DataPath(file));

        Assert.Contains("<div class=\"jsini-gridpopup__body\">", text);
        Assert.Contains("@EditFormTemplate?.Invoke(edit)", text);
    }

    [Fact]
    public void 팝업_스크롤은_본문_래퍼에만_적용되고_하단_버튼은_바깥에_고정된다()
    {
        var css = File.ReadAllText(AppCssPath()).Replace("\r\n", "\n");

        // 바깥 .dxbl-modal-body 는 스크롤과 패딩을 끄고 세로 flex 로 본문과 하단 버튼을 가른다.
        var modalBodyStart = css.IndexOf(
            ".dxbl-modal > .dxbl-modal-root > .dxbl-popup.jsini-gridpopup > .dxbl-modal-content > .dxbl-modal-body:has(.jsini-gridpopup__body) {",
            StringComparison.Ordinal);
        Assert.True(modalBodyStart >= 0, "본문 래퍼용 .dxbl-modal-body 규칙을 찾지 못했습니다.");
        var modalBodyBlock = css[modalBodyStart..css.IndexOf('}', modalBodyStart)];
        Assert.Contains("display: flex;", modalBodyBlock);
        Assert.Contains("flex-direction: column;", modalBodyBlock);
        Assert.Contains("overflow: hidden;", modalBodyBlock);
        Assert.Contains("padding: 0;", modalBodyBlock);

        // 실제 스크롤은 .jsini-gridpopup__body 에만 걸린다.
        var bodyStart = css.IndexOf(".jsini-gridpopup .jsini-gridpopup__body {", StringComparison.Ordinal);
        Assert.True(bodyStart >= 0, ".jsini-gridpopup__body 규칙을 찾지 못했습니다.");
        var bodyBlock = css[bodyStart..css.IndexOf('}', bodyStart)];
        Assert.Contains("flex: 1 1 auto;", bodyBlock);
        Assert.Contains("min-height: 0;", bodyBlock);
        Assert.Contains("overflow-y: auto;", bodyBlock);

        // 하단 버튼은 스크롤 영역 바깥 바닥에 고정된다.
        var footerStart = css.IndexOf(
            ".jsini-gridpopup .dxbl-modal-body:has(.jsini-gridpopup__body) .dxbl-grid-edit-form-buttons {",
            StringComparison.Ordinal);
        Assert.True(footerStart >= 0, "분리된 하단 버튼 규칙을 찾지 못했습니다.");
        var footerBlock = css[footerStart..css.IndexOf('}', footerStart)];
        Assert.Contains("flex: 0 0 auto;", footerBlock);
        Assert.Contains("position: static;", footerBlock);
        Assert.Contains("margin: 0;", footerBlock);
    }
}
