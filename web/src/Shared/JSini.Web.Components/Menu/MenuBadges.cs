using Microsoft.Extensions.Logging;

namespace JSini.Web.Components.Menu;

/// <summary>
/// 사이드바 메뉴 오른쪽에 띄울 건수 하나. 업무 모듈이 scoped 로 등록한다 — Components 는 업무 모듈을 모르므로
/// (의존 규칙 4번) 방향을 뒤집어 모듈이 자기 메뉴의 열쇠와 세는 법을 건넨다. 모듈을 빼면 빼지가 조용히 없어질 뿐이다.
/// </summary>
public interface IMenuBadgeSource
{
    /// <summary>빼지를 붙일 메뉴의 열쇠(<c>scom.system_menus.route_key</c>). 화면의 <c>[RouteKey]</c> 와 같은 값이다.</summary>
    string RouteKey { get; }

    /// <summary>지금 건수. 0 이면 빼지가 안 선다. 실패해도 던지지 않고 0 을 줘도 되지만, 던지면 <see cref="MenuBadges"/> 가 0 으로 본다.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken);
}

/// <summary>
/// 메뉴 빼지 건수를 회로 하나(scoped)에 들고 있는 통. 사이드바가 1분마다 다시 세게 하고,
/// 건수를 바꾸는 화면(문의 상태 전환 등)은 <see cref="RefreshAsync(CancellationToken)"/> 를 불러 시계를 기다리지 않는다.
/// </summary>
/// <remarks>
/// 세는 것은 <b>지금 메뉴에 보이는 열쇠</b>뿐이다. 권한이 없어 메뉴가 안 보이는 사람에게 왕복을 내지 않고,
/// 빼지가 권한 없는 사람에게 건수를 흘리지도 않는다.
/// </remarks>
public sealed class MenuBadges(IEnumerable<IMenuBadgeSource> sources, ILogger<MenuBadges> logger)
{
    private readonly IReadOnlyList<IMenuBadgeSource> _sources = sources.ToList();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlySet<string> _visibleKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>건수가 바뀌었다. 사이드바가 듣고 다시 그린다.</summary>
    public event Action? Changed;

    /// <summary>등록된 빼지가 하나라도 있나. 없으면 사이드바가 시계를 걸지 않는다.</summary>
    public bool HasSources => _sources.Count > 0;

    /// <summary>그 열쇠의 건수. 모르면 0.</summary>
    public int CountOf(string? routeKey) =>
        !string.IsNullOrEmpty(routeKey) && _counts.TryGetValue(routeKey, out var n) ? n : 0;

    /// <summary>건수가 하나라도 0 보다 큰가. 메뉴 줄마다 나무를 훑지 않으려고 먼저 본다.</summary>
    public bool Any => _counts.Count > 0;

    /// <summary>세어 볼 열쇠를 정하고 센다. 사이드바가 메뉴가 바뀔 때 부른다.</summary>
    public Task RefreshAsync(IReadOnlySet<string> visibleKeys, CancellationToken cancellationToken = default)
    {
        _visibleKeys = visibleKeys;
        return RefreshAsync(cancellationToken);
    }

    /// <summary>지난번에 정한 열쇠로 다시 센다.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (_sources.Count == 0)
        {
            return;
        }

        // 겹쳐 부르면(시계 + 화면) 뒤의 것은 건너뛴다 — 앞의 것이 곧 같은 값을 가져온다.
        if (!await _gate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            var next = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in _sources.Where(s => _visibleKeys.Contains(s.RouteKey)))
            {
                try
                {
                    var n = await source.CountAsync(cancellationToken);
                    if (n > 0)
                    {
                        next[source.RouteKey] = n;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // 빼지 하나 못 센 것으로 사이드바가 멎으면 안 된다. 그 빼지만 안 선다.
                    logger.LogDebug(ex, "메뉴 빼지를 세지 못했습니다: {RouteKey}", source.RouteKey);
                }
            }

            var changed = next.Count != _counts.Count
                || next.Any(kv => !_counts.TryGetValue(kv.Key, out var old) || old != kv.Value);
            _counts = next;

            if (changed)
            {
                Changed?.Invoke();
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
