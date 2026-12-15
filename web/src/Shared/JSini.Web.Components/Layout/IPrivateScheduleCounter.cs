namespace JSini.Web.Components.Layout;

/// <summary>「내 개인일정」 아이콘 배지에 얹을 대기 중인 개인일정 수를 센다. 프로젝트관리 모듈이 등록한다 — 공용 레이아웃은 업무 모듈의 클라이언트를 모른다(PrivateScheduleContent 와 같은 구도).</summary>
public interface IPrivateScheduleCounter
{
    /// <summary>로그인한 사람의 완료·폐기 아닌 개인일정 수.</summary>
    Task<int> CountPendingAsync(CancellationToken ct = default);

    /// <summary>일정이 바뀌어 다시 세야 한다. 다른 화면(일정표 · AI 일정 메모)에서 고친 것도 배지에 닿게 하는 길이다.</summary>
    event Action? Stale;
}
