namespace JSini.Web.Components.Layout;

/// <summary>
/// 대시보드에 얹을 카드 하나. 업무 모듈이 <c>ConfigureServices</c> 에서 싱글턴으로 등록하고 대시보드는 <c>DynamicComponent</c> 로 그린다 —
/// 대시보드는 업무 모듈을 이름으로 알 수 없다(의존 규칙 2·4번, <see cref="QuickAskContent"/> 와 같은 구도).
/// </summary>
/// <param name="Component">그릴 Blazor 부품. 매개변수 없이 그려진다.</param>
/// <param name="RouteKey">이 카드를 볼 권한을 따질 메뉴의 열쇠. 그 메뉴를 볼 수 있는 사람에게만 카드가 선다.</param>
/// <param name="MenuPath">같은 메뉴의 DB path. 열쇠가 아직 안 채워진 메뉴를 위한 되돌림이다.</param>
/// <param name="Order">카드 차례(작을수록 앞).</param>
public sealed record DashboardCard(Type Component, string RouteKey, string MenuPath, int Order = 0);
