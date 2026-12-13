using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Menu;
using JSini.Web.Site.Api;

namespace JSini.Web.Site.Components.Shared;

public partial class InquiryDashboardCard
{
    [Inject] private SiteAdminClient Api { get; set; } = default!;
    [Inject] private MenuBadges Badges { get; set; } = default!;

    private int? _count;
    private bool _failed;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _count = await Api.CountInquiriesAsync(SiteInquiryMenu.NewStatus);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _failed = true;
        }
    }

    // 사이드바 빼지가 1분마다 다시 세므로 그 값이 바뀌면 카드도 따라간다.
    protected override void OnInitialized() => Badges.Changed += OnBadgesChanged;

    private void OnBadgesChanged() => InvokeAsync(() =>
    {
        _count = Badges.CountOf(SiteInquiryMenu.RouteKey);
        _failed = false;
        StateHasChanged();
    });

    public void Dispose() => Badges.Changed -= OnBadgesChanged;
}
