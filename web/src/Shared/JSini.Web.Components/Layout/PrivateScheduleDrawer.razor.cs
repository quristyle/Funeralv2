using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace JSini.Web.Components.Layout;

public partial class PrivateScheduleDrawer
{
    [Inject] private PrivateScheduleReveal Reveal { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    /// <summary>휴대폰인가. 고정핀을 그릴지와 화면을 옮길 때 접을지가 이 값으로 갈린다.</summary>
    [Parameter] public bool IsPhone { get; set; }

    /// <summary>한 번이라도 열린 적이 있나. 한 번도 안 연 사람의 화면이 알맹이의 조회 값을 치르지 않게 한다.</summary>
    private bool _ever;

    private bool Pinned
    {
        get => DrawerGroup.IsPinned(DrawerKey);
        set => DrawerGroup.SetPinned(DrawerKey, value);
    }

    /// <summary>판의 Id 이자 오른쪽 탭의 열쇠(RightDrawerGroup). 고정핀을 무리가 들고 있어야 새로고침 뒤에도 되살린다.</summary>
    private const string DrawerKey = "jsini-private-schedule-drawer";

    [Inject] private RightDrawerGroup DrawerGroup { get; set; } = default!;

    protected override void OnInitialized()
    {
        // 손잡이가 판보다 오래 산다(scoped) — 판이 다시 만들어질 때 이미 펴져 있으면 받아 둬야 빈 판이 안 된다.
        _ever = Reveal.IsOpen;

        Reveal.Changed += OnChanged;
        Navigation.LocationChanged += OnLocationChanged;
    }

    private void OnChanged()
    {
        if (Reveal.IsOpen)
        {
            _ever = true;
        }

        InvokeAsync(StateHasChanged);
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (Pinned && !IsPhone) return;

        Reveal.Close();
    }

    public void Dispose()
    {
        Reveal.Changed -= OnChanged;
        Navigation.LocationChanged -= OnLocationChanged;
    }
}
