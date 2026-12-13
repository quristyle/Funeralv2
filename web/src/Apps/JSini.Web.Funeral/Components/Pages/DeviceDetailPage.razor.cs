using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DeviceDetailPage
{
    [Inject] private PortalTabs Tabs { get; set; } = default!;

    /// <summary>주소에서 받는 장비 id. 읽고 고치는 일은 모두 상세 판이 한다.</summary>
    [Parameter] public string DeviceId { get; set; } = string.Empty;

    /// <summary>읽어 온 기기명. 탭과 제목에 쓴다.</summary>
    private string? _name;

    /// <summary>지금 탭을 열어 둔 장비. 주소가 바뀌었는지 보는 값이다.</summary>
    private string? _opened;

    private string Href => $"/funeral/building/device/{DeviceId}";

    private string TabTitle => string.IsNullOrWhiteSpace(_name) ? "기기 상세" : _name;

    /// <summary>메뉴에 없는 화면이라 셸이 탭을 열어 주지 않는다(MainLayout.Track) — 스스로 연다.
    /// 읽기 전에 먼저 연다: 탭이 늦게 서면 화면은 바뀌었는데 탭 줄은 직전 화면을 켠 채로 남는다.</summary>
    protected override void OnParametersSet()
    {
        if (string.Equals(_opened, DeviceId, StringComparison.Ordinal))
        {
            return;
        }

        _opened = DeviceId;
        _name = null;

        Tabs.Open(Href, TabTitle, standalone: true);
    }

    /// <summary>상세 판이 장비를 읽었다(이름을 고쳐 저장했을 때도 온다). 탭 이름을 기기명으로 바꾼다.</summary>
    private void OnDeviceLoaded(Device? device)
    {
        _name = device?.Name;

        Tabs.Open(Href, TabTitle, standalone: true);
    }
}
