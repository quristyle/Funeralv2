using JSini.Web.Components.Layout;

namespace JSini.Web.ProjMng.Api;

/// <summary>헤더 「내 개인일정」 배지의 숫자를 센다. 일정이 바뀌면(누가 어디서 고쳤든) 다시 세라고 알린다 — 남이 나를 담당자로 넣은 개인일정도 있어 내 것만 골라 듣지 않는다.</summary>
public sealed class PrivateScheduleCounter : IPrivateScheduleCounter, IDisposable
{
    private readonly WbsClient _api;
    private readonly WbsChangeFeed _feed;

    public PrivateScheduleCounter(WbsClient api, WbsChangeFeed feed)
    {
        _api = api;
        _feed = feed;
        _feed.Changed += OnChanged;
    }

    public event Action? Stale;

    public Task<int> CountPendingAsync(CancellationToken ct = default) => _api.CountPrivatePendingAsync(ct);

    /// <summary>바뀜 알림 없이 다시 세게 한다(서랍의 새로고침).</summary>
    public void Invalidate() => Stale?.Invoke();

    private void OnChanged(WbsChange change) => Stale?.Invoke();

    /// <summary>바뀜 알림은 싱글턴이다 — 떼지 않으면 닫힌 회로의 손잡이가 남아 매번 불린다.</summary>
    public void Dispose() => _feed.Changed -= OnChanged;
}
