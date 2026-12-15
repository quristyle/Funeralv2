namespace JSini.Web.Components.Layout;

/// <summary>「내 개인일정」 서랍이 그릴 알맹이. 프로젝트관리 모듈이 등록한다 — 공용 레이아웃은 업무 모듈을 참조할 수 없다(QuickAskContent 와 같은 구도).
/// 등록이 없으면 헤더 단추도 서랍도 서지 않는다.</summary>
/// <param name="panelType">그릴 Blazor 부품의 타입. 매개변수 없이 그려진다.</param>
public sealed class PrivateScheduleContent(Type panelType)
{
    /// <summary>서랍이 그릴 부품.</summary>
    public Type PanelType { get; } = panelType;
}
