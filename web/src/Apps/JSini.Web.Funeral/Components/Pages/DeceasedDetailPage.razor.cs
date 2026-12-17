using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DeceasedDetailPage
{
    private const string ListHref = "/funeral/deceased";

    [Inject] private PortalTabs Tabs { get; set; } = default!;

    /// <summary>주소에서 받는 고인 id. 읽고 고치는 일은 모두 편집 부품이 한다.</summary>
    [Parameter] public string DeceasedId { get; set; } = string.Empty;

    /// <summary>읽어 온 고인명. 탭과 제목에 쓴다.</summary>
    private string? _name;

    /// <summary>지금 탭을 열어 둔 고인. 주소가 바뀌었는지 보는 값이다.</summary>
    private string? _opened;

    private string Href => $"{ListHref}/{Uri.EscapeDataString(DeceasedId)}";

    /// <summary>상단 탭 이름 — 「고인-성명」. 읽기 전에는 「고인 상세」.</summary>
    private string TabTitle => string.IsNullOrWhiteSpace(_name) ? "고인 상세" : $"고인-{_name.Trim()}";

    /// <summary>메뉴에 없는 화면이라 셸이 탭을 열어 주지 않는다(MainLayout.Track) — 스스로 연다.
    /// 읽기 전에 먼저 연다: 탭이 늦게 서면 화면은 바뀌었는데 탭 줄은 직전 화면을 켠 채로 남는다.</summary>
    protected override void OnParametersSet()
    {
        if (string.Equals(_opened, DeceasedId, StringComparison.Ordinal))
        {
            return;
        }

        _opened = DeceasedId;
        _name = null;

        Tabs.Open(Href, TabTitle, standalone: true);
    }

    /// <summary>고인을 읽었다(이름을 고쳐 저장했을 때도 온다). 탭 이름을 고인명으로 바꾼다.</summary>
    private void OnDeceasedLoaded(DeceasedDetail? detail)
    {
        _name = detail?.Name;

        Tabs.Open(Href, TabTitle, standalone: true);
    }

    /// <summary>「목록으로」 — 이 탭을 닫고 고인 관리로 간다.</summary>
    private void BackToList()
    {
        Tabs.Close(Href);
        Navigation.NavigateTo(ListHref);
    }
}
