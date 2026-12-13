using Microsoft.AspNetCore.Components;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Components.Menu;

namespace JSini.Web.Admin.Components.Pages;

public partial class PortalDashboard
{
    [Inject] private IEnumerable<DashboardCard> Registered { get; set; } = default!;
    [Inject] private IMenuProvider Menus { get; set; } = default!;

    private IReadOnlyList<DashboardCard> _cards = [];

    protected override void OnInitialized()
    {
        Pick();
        // 권한표는 첫 그림보다 늦게 온다. 다시 따지지 않으면 처음 연 사람에게 카드가 안 선다.
        Menus.MenusChanged += OnMenusChanged;
    }

    private void OnMenusChanged() => InvokeAsync(() =>
    {
        Pick();
        StateHasChanged();
    });

    private void Pick() =>
        _cards = Registered
            .Where(c => MenuLookup.Find(Menus.VisibleMenus, c.RouteKey, c.MenuPath) is not null
                        || Permissions.CanView(c.MenuPath))
            .OrderBy(c => c.Order)
            .ToList();

    public void Dispose() => Menus.MenusChanged -= OnMenusChanged;
}
