using JSini.Web.Abstractions;
using JSini.Web.Components.Layout;
using JSini.Web.Components.Menu;
using JSini.Web.Http;
using JSini.Web.Site.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JSini.Web.Site;

/// <summary>
/// 소개사이트·AI 모듈이 셸에 자기를 알리는 자리.
/// </summary>
public sealed class SiteModule : IPortalModule
{
    public string Key => "site";

    public string DisplayName => "소개사이트·AI";

    public string RoutePrefix => "/site";

    /// <summary>소개사이트·AI 화면들이 함께 쓰는 스타일.</summary>
    public string? StyleSheet => "_content/JSini.Web.Site/site.css";

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // 관리 조회는 게이트웨이 클라이언트로 나간다 (문의내역).
        services.AddScoped<SiteAdminClient>();

        // 사이드바 문의내역 메뉴의 접수 건수 빼지와 대시보드 카드. 레이아웃·대시보드는 이 모듈을 모르므로 여기서 건넨다.
        services.AddScoped<IMenuBadgeSource, SiteInquiryBadgeSource>();
        services.AddSingleton(new DashboardCard(
            typeof(Components.Shared.InquiryDashboardCard),
            SiteInquiryMenu.RouteKey, SiteInquiryMenu.MenuPath, Order: 10));

        // AI 대화 클라이언트는 공용 AddJSiniGateway 가 등록한다(D11) — 헤더 대화창이 레이아웃에서 쓰고, 레이아웃은 업무 모듈을 참조할 수 없다.
    }
}
