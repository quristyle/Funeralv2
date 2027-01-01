using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// F.A.Q 화면(<c>/funeral/help/faq</c>)은 시스템 관리자(<c>SYSTEM_ADMINISTRATOR</c>)만
/// 등록·수정·삭제할 수 있고, 그 외 사용자는 활성 항목 읽기만 할 수 있어야 한다.
/// </summary>
public sealed class FaqListPageTests
{
    [Fact]
    public void 백엔드_FaqService_는_시스템관리자_역할로만_쓰기_권한을_허용한다()
    {
        var service = File.ReadAllText(AuthServerPath("Services", "FaqService.cs"));
        var endpoints = File.ReadAllText(AuthServerPath("Endpoints", "FaqEndpoints.cs"));

        // 메뉴 권한표가 아니라 시스템 관리자 역할(SYSTEM_ADMINISTRATOR)을 직접 확인한다.
        Assert.Contains("SYSTEM_ADMINISTRATOR", service, StringComparison.Ordinal);
        Assert.Contains("IRoleAssignmentService", service, StringComparison.Ordinal);
        Assert.Contains("ResolveEffectiveRolesAsync", service, StringComparison.Ordinal);
        Assert.DoesNotContain("GetEffectivePermissionAsync", service, StringComparison.Ordinal);

        // 등록·수정·삭제 모두 CanManageAsync 로 막고, 일반 사용자에게는 활성 항목과 활성 분류만 내려준다.
        Assert.Contains("if (!await CanManageAsync(userId)) return null;", service, StringComparison.Ordinal);
        Assert.Contains("if (!await CanManageAsync(userId)) return FaqSaveResult.Forbidden;", service, StringComparison.Ordinal);
        Assert.Contains("(canManage || f.Status == 1)", service, StringComparison.Ordinal);

        // 엔드포인트 403 문구도 시스템 관리자 전용임을 명확히 알린다.
        Assert.Contains("시스템 관리자만 F.A.Q 를 등록할 수 있습니다.", endpoints, StringComparison.Ordinal);
        Assert.Contains("시스템 관리자만 F.A.Q 를 수정할 수 있습니다.", endpoints, StringComparison.Ordinal);
        Assert.Contains("시스템 관리자만 F.A.Q 를 삭제할 수 있습니다.", endpoints, StringComparison.Ordinal);
    }

    [Fact]
    public void 프론트_FaqListPage_는_시스템관리자에게만_관리_UI와_편집_동작을_연다()
    {
        var razor = RazorSource.Read(FuneralPath("Components", "Pages", "FaqListPage.razor"));
        var codeBehind = File.ReadAllText(FuneralPath("Components", "Pages", "FaqListPage.razor.cs"));

        // 서버 판정과 CurrentUser.IsSystemAdmin 이 모두 참일 때만 관리 모드가 열린다.
        Assert.Contains("CurrentUser.IsSystemAdmin", codeBehind, StringComparison.Ordinal);
        Assert.Contains("private bool CanManage => _serverCanManage && CurrentUser.IsSystemAdmin;", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("<PermissionView", razor, StringComparison.Ordinal);

        // 등록·수정·삭제 UI 와 편집 팝업·삭제 확인창은 모두 CanManage 블록 안에 있다.
        Assert.Contains("@if (CanManage)", razor, StringComparison.Ordinal);
        Assert.Contains("<ConfirmDialog @ref=\"_confirm\" />", razor, StringComparison.Ordinal);
        Assert.Contains("if (!CanManage) return;", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void 프론트_FaqListPage_는_즉시검색_분류탭_모두펼치기_UI와_스타일을_갖춘다()
    {
        var razor = RazorSource.Read(FuneralPath("Components", "Pages", "FaqListPage.razor"));
        var css = RazorSource.Read(FuneralPath("wwwroot", "funeral.css"));

        Assert.Contains("BindValueMode=\"BindValueMode.OnInput\"", razor, StringComparison.Ordinal);
        Assert.Contains("role=\"tablist\"", razor, StringComparison.Ordinal);
        Assert.Contains("ToggleExpandAll", razor, StringComparison.Ordinal);
        Assert.Contains("ResetFilters", razor, StringComparison.Ordinal);

        Assert.Contains(".fn-faq-page", css, StringComparison.Ordinal);
        Assert.Contains(".fn-faq-hero", css, StringComparison.Ordinal);
        Assert.Contains(".fn-faq-cat.is-active", css, StringComparison.Ordinal);
        Assert.Contains(".fn-faq-card.is-open", css, StringComparison.Ordinal);
        Assert.Contains(".fn-faq-answer", css, StringComparison.Ordinal);
        Assert.Contains(".fn-faq-empty", css, StringComparison.Ordinal);

        // F.A.Q 화면은 고정 최대 너비로 좁히지 않고 가용 화면 너비를 모두 활용한다.
        var pageRuleStart = css.IndexOf(".fn-faq-page {", StringComparison.Ordinal);
        Assert.True(pageRuleStart >= 0, ".fn-faq-page 규칙이 있어야 합니다.");
        var pageRuleEnd = css.IndexOf('}', pageRuleStart);
        Assert.True(pageRuleEnd > pageRuleStart);
        var pageRule = css[pageRuleStart..pageRuleEnd];
        Assert.Contains("width: 100%", pageRule, StringComparison.Ordinal);
        Assert.DoesNotContain("max-width:", pageRule, StringComparison.Ordinal);

        // 자료실(ArchiveListPage) 설명 본문이 사용하는 클래스는 유지한다.
        Assert.Contains(".fn-faq__a", css, StringComparison.Ordinal);
    }

    [Fact]
    public void NormalizeCategory_는_빈_분류를_기타로_정리한다()
    {
        Assert.Equal("기타", FaqListPage.NormalizeCategory(null));
        Assert.Equal("기타", FaqListPage.NormalizeCategory("   "));
        Assert.Equal("플레이어", FaqListPage.NormalizeCategory("  플레이어 "));
    }

    [Fact]
    public void FormatAnswerHtml_은_일반텍스트_줄바꿈과_안전한_HTML을_정제한다()
    {
        Assert.Equal(string.Empty, FaqListPage.FormatAnswerHtml("   "));

        var plain = FaqListPage.FormatAnswerHtml("첫째 줄\n둘째 줄");
        Assert.Contains("첫째 줄<br />둘째 줄", plain, StringComparison.Ordinal);

        var rich = FaqListPage.FormatAnswerHtml("<p>안내 <strong>문구</strong></p><script>alert(1)</script>");
        Assert.Contains("<p>안내 <strong>문구</strong></p>", rich, StringComparison.Ordinal);
        Assert.DoesNotContain("script", rich, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StripHtml_은_태그를_제거해_본문_검색에_오탐을_막는다()
    {
        var text = FaqListPage.StripHtml("<p style=\"color:red\">빈소 <b>플레이어</b> &amp; 설정</p>");
        Assert.Contains("빈소", text, StringComparison.Ordinal);
        Assert.Contains("플레이어", text, StringComparison.Ordinal);
        Assert.Contains("& 설정", text, StringComparison.Ordinal);
        Assert.DoesNotContain("style", text, StringComparison.OrdinalIgnoreCase);
    }

    private static string FuneralPath(params string[] parts) =>
        Path.Combine([SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", .. parts]);

    private static string AuthServerPath(params string[] parts) =>
        Path.Combine([SolutionRoot(), "..", "microservices", "AuthServer", .. parts]);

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
}
