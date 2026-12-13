using JSini.Web.Components.Menu;

namespace JSini.Web.Site.Api;

/// <summary>사이드바 「사이트 문의내역」 메뉴의 빼지 — 아직 아무도 손대지 않은 접수(new) 건수.</summary>
public sealed class SiteInquiryBadgeSource(SiteAdminClient api) : IMenuBadgeSource
{
    public string RouteKey => SiteInquiryMenu.RouteKey;

    public Task<int> CountAsync(CancellationToken cancellationToken)
        => api.CountInquiriesAsync(SiteInquiryMenu.NewStatus, cancellationToken);
}

/// <summary>문의내역 메뉴를 가리키는 값들. 빼지·대시보드 카드·화면이 같은 값을 써야 한쪽만 어긋나지 않는다.</summary>
public static class SiteInquiryMenu
{
    public const string RouteKey = "site.inquiries";

    /// <summary>DB 메뉴 path(<c>SITE_INQUIRY</c>). 권한표의 열쇠라 바꾸지 않는다.</summary>
    public const string MenuPath = "/company/site-inquiries";

    public const string PagePath = "/site/inquiries";

    /// <summary>「접수」 상태의 서버 값.</summary>
    public const string NewStatus = "new";
}
