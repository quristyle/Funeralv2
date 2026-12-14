using System.Collections.Concurrent;

namespace JSini.AdminConsole;

/// <summary>로그인 시도를 주소마다 센다. 몇 번 틀리면 잠시 받지 않는다.</summary>
/// <remarks>
/// 이 제어판의 비밀번호는 임시로 한 글자다(<c>quri</c> / <c>1</c>). 공개 도메인에 서 있고 뒤에
/// 도커 소켓이 있으므로, 제대로 된 인증으로 바꾸기 전까지는 **찍어 맞히는 것**을 늦추는 자리가
/// 하나라도 있어야 한다. 늦추는 것이지 막는 것이 아니다 — 이것을 보호막으로 세지 않는다.
///
/// 담는 곳이 메모리라 컨테이너를 다시 시작하면 비워진다. 그 값에 기대는 것이 없어 그대로 둔다
/// (DB 를 두면 이 앱이 참조를 하나도 두지 않기로 한 것이 깨진다).
/// </remarks>
public sealed class LoginGuard(IConfiguration config)
{
    private readonly int _max = config.GetValue("Console:MaxAttempts", 5);

    private readonly TimeSpan _lock =
        TimeSpan.FromMinutes(config.GetValue("Console:LockMinutes", 5));

    private readonly ConcurrentDictionary<string, (int Count, DateTimeOffset Until)> _fails = new();

    /// <summary>지금 잠겨 있나. 잠겨 있으면 언제 풀리는지 함께 준다.</summary>
    public bool IsLocked(string key, out DateTimeOffset until)
    {
        until = default;
        if (!_fails.TryGetValue(key, out var state)) return false;

        if (state.Count < _max) return false;

        if (DateTimeOffset.UtcNow >= state.Until)
        {
            // 기한이 지났으면 센 것을 버린다 — 안 버리면 한 번 잠긴 주소가 다음 한 번에 또 잠긴다.
            _fails.TryRemove(key, out _);
            return false;
        }

        until = state.Until;
        return true;
    }

    public void Fail(string key) => _fails.AddOrUpdate(
        key,
        _ => (1, DateTimeOffset.UtcNow + _lock),
        (_, old) => (old.Count + 1, DateTimeOffset.UtcNow + _lock));

    public void Clear(string key) => _fails.TryRemove(key, out _);
}
