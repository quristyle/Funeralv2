namespace AuthServer.Services;

/// <summary>
/// 비밀번호 변경을 「다음에」로 미룰 수 있는 한도.
/// </summary>
/// 한 주기(= 마지막 변경 시각)에 <see cref="MaxCount"/> 번까지, 한 번에 <see cref="Days"/> 일씩 미룬다.
/// 기본값 3번 × 3일 = 최대 아흐레다. 90일 정책을 무르게 하지 않으면서 출장·휴가 한 번은 넘긴다.
/// <see cref="MaxCount"/> 를 0 으로 두면 미루기가 통째로 꺼진다(화면에서 단추가 사라진다).
public static class PasswordDeferPolicy
{
    /// <summary>미룰 수 있는 횟수의 기본값.</summary>
    public const int DefaultMaxCount = 3;

    /// <summary>한 번 미룰 때 늘어나는 날의 기본값.</summary>
    public const int DefaultDays = 3;

    /// <summary>설정 열쇠 — 횟수.</summary>
    public const string MaxCountKey = "Auth:PasswordDefer:MaxCount";

    /// <summary>설정 열쇠 — 한 번에 미루는 날.</summary>
    public const string DaysKey = "Auth:PasswordDefer:Days";

    /// <summary>미룰 수 있는 횟수. 음수는 0 으로 본다.</summary>
    public static int MaxCount(IConfiguration config) =>
        Math.Max(0, config.GetValue<int?>(MaxCountKey) ?? DefaultMaxCount);

    /// <summary>한 번에 미루는 날. 1 미만은 1 로 올린다 — 0 일을 미루면 누르자마자 다시 막힌다.</summary>
    public static int Days(IConfiguration config) =>
        Math.Max(1, config.GetValue<int?>(DaysKey) ?? DefaultDays);
}
