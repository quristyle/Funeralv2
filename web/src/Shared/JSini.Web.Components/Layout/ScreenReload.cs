namespace JSini.Web.Components.Layout;

/// <summary>
/// 열린 화면 하나를 새로 만들어 달라는 부탁(헤더의 「화면 새로 고침」 · 탭 메뉴의 「새로 고침」). 받아서 실제로 새로 만드는 것은 레이아웃이다.
/// 같은 주소로 NavigateTo 하는 것으로는 안 된다 — 라우터는 같은 화면 형식이면 부품을 그대로 두고 매개변수만 다시 넣어 OnInitialized 가 돌지 않고,
/// 「화면 유지」 화면은 애초에 라우터가 그리지 않는다. forceLoad 는 회로가 끊겨 다른 탭이 모두 사라진다.
/// scoped — 회로 하나가 곧 창 하나다.
/// </summary>
public sealed class ScreenReload
{
    /// <summary>새로 만들 화면의 주소. null 이면 지금 보이는 화면이다.</summary>
    public event Action<string?>? Requested;

    /// <summary>새로 고침을 부탁한다. 지금 화면이 아니면 레이아웃이 그 주소로 옮긴 뒤 새로 만든다.</summary>
    public void Request(string? href = null) => Requested?.Invoke(href);
}
