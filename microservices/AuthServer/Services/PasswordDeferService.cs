using AuthServer.Data;
using AuthServer.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthServer.Services;

/// <summary>미루기 한 번의 결과.</summary>
public enum DeferPasswordResult
{
    /// <summary>미뤘다.</summary>
    Success,

    /// <summary>계정이 없다.</summary>
    AccountNotFound,

    /// <summary>설정이 미루기를 끄고 있다.</summary>
    Disabled,

    /// <summary>한도를 다 썼다.</summary>
    LimitReached,
}

/// <summary>지금 이 계정이 얼마나 더 미룰 수 있나.</summary>
/// <param name="MaxCount">이번 주기에 미룰 수 있는 횟수</param>
/// <param name="UsedCount">이미 미룬 횟수</param>
/// <param name="Days">한 번 미룰 때 늘어나는 날</param>
/// <param name="DeferredUntil">지금 미뤄 둔 기한(UTC). 미룬 적이 없거나 지났으면 null</param>
public readonly record struct PasswordDeferStatus(
    int MaxCount, int UsedCount, int Days, DateTime? DeferredUntil)
{
    /// <summary>남은 횟수.</summary>
    public int RemainingCount => Math.Max(0, MaxCount - UsedCount);

    /// <summary>한 번 더 미룰 수 있나.</summary>
    public bool CanDefer => RemainingCount > 0;
}

/// <summary>
/// 90일이 지난 사람이 비밀번호 변경을 뒤로 미루는 길.
/// </summary>
/// 미룬 기한은 토큰의 <c>PwdDeferUntil</c> 클레임으로 나가고 게이트웨이가 그것을 보고 통과시킨다
/// (<see cref="AccessTokenFactory"/>). 그래서 미룬 뒤에는 토큰을 한 번 갱신해야 실제로 풀린다.
/// 세션은 닫지 않는다 — 비밀번호가 바뀐 것이 아니므로 다른 기기를 쫓아낼 까닭이 없다.
public sealed class PasswordDeferService(
    AppDbContext db, IConfiguration config, ILogger<PasswordDeferService> logger)
{
    /// <summary>표가 아직 없다(PostgreSQL <c>undefined_table</c>).</summary>
    private const string UndefinedTable = "42P01";

    /// <summary>이번 주기에 미룬 기록을 세어 지금 상태를 돌려준다.</summary>
    public async Task<PasswordDeferStatus> GetStatusAsync(Account account, CancellationToken ct = default)
    {
        var max = PasswordDeferPolicy.MaxCount(config);
        var days = PasswordDeferPolicy.Days(config);

        var rows = await CycleQuery(account)
            .OrderByDescending(d => d.DeferredUntil)
            .Select(d => d.DeferredUntil)
            .ToListAsync(ct);

        var until = rows.Count == 0 ? (DateTime?)null : DateTime.SpecifyKind(rows[0], DateTimeKind.Utc);
        return new PasswordDeferStatus(max, rows.Count, days, until);
    }

    /// <summary>지금 유효한 미루기 기한. 지났거나 없으면 null — 토큰에 실을 값이다.</summary>
    public async Task<DateTime?> ActiveUntilAsync(Account account, DateTime utcNow, CancellationToken ct = default)
    {
        if (PasswordDeferPolicy.MaxCount(config) <= 0)
        {
            return null;
        }

        DateTime? until;
        try
        {
            until = await CycleQuery(account).MaxAsync(d => (DateTime?)d.DeferredUntil, ct);
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == UndefinedTable)
        {
            // 이 자리는 **로그인과 토큰 갱신이 반드시 지나는 길**이다. 마이그레이션이 아직 안 올라간
            // 서버에서 여기가 던지면 아무도 로그인하지 못한다. 미루기는 덧붙인 편의이고,
            // 「미룬 적 없다」가 안전한 쪽(= 원래대로 막힌다)이라 그렇게 읽고 넘어간다.
            // 미루기 자체(DeferAsync)는 삼키지 않는다 — 미뤘다고 믿은 사람이 그대로 막히면 안 된다.
            logger.LogError(ex, "비밀번호 미루기 표가 없다. 마이그레이션 AddPasswordChangeDeferrals 를 반영해야 한다.");
            return null;
        }

        if (until is null)
        {
            return null;
        }

        var value = DateTime.SpecifyKind(until.Value, DateTimeKind.Utc);
        return value > utcNow ? value : null;
    }

    /// <summary>한 번 미룬다. 한도를 다 썼으면 거절한다.</summary>
    public async Task<(DeferPasswordResult Result, PasswordDeferStatus Status)> DeferAsync(
        string userId, string? clientIp, CancellationToken ct = default)
    {
        var account = await db.Accounts
            .FirstOrDefaultAsync(a => a.UserId == userId || a.Id == userId, ct);
        if (account is null)
        {
            return (DeferPasswordResult.AccountNotFound, default);
        }

        var status = await GetStatusAsync(account, ct);
        if (status.MaxCount <= 0)
        {
            return (DeferPasswordResult.Disabled, status);
        }

        if (!status.CanDefer)
        {
            return (DeferPasswordResult.LimitReached, status);
        }

        var now = DateTime.UtcNow;

        // 기한은 「지금부터」 센다. 이미 미뤄 둔 기한에 이어 붙이면, 아직 남아 있는 동안 연달아 눌러
        // 한도를 한꺼번에 소진하고 날을 쌓을 수 있다. 미루기는 다시 물었을 때 한 번씩 쓰는 것이다.
        var row = new PasswordChangeDeferral
        {
            AccountId = account.Id,
            LoginId = account.UserId,
            DeferredAt = now,
            DeferredUntil = now.AddDays(status.Days),
            Seq = status.UsedCount + 1,
            CycleAt = account.PasswordChangedAt is null
                ? null
                : DateTime.SpecifyKind(account.PasswordChangedAt.Value, DateTimeKind.Utc),
            ClientIp = clientIp is { Length: > 64 } ? clientIp[..64] : clientIp,
        };

        db.PasswordChangeDeferrals.Add(row);
        await db.SaveChangesAsync(ct);

        return (DeferPasswordResult.Success, status with
        {
            UsedCount = status.UsedCount + 1,
            DeferredUntil = row.DeferredUntil,
        });
    }

    /// <summary>이번 주기의 미루기 줄. 비밀번호를 실제로 바꾸면 <c>cycle_at</c> 이 달라져 수가 0 으로 돌아간다.</summary>
    private IQueryable<PasswordChangeDeferral> CycleQuery(Account account)
    {
        var cycle = account.PasswordChangedAt is null
            ? (DateTime?)null
            : DateTime.SpecifyKind(account.PasswordChangedAt.Value, DateTimeKind.Utc);

        var rows = db.PasswordChangeDeferrals
            .AsNoTracking()
            .Where(d => d.AccountId == account.Id);

        // null 을 변수로 견주면 EF 가 `cycle_at = NULL` 을 만들어 한 줄도 안 걸린다. 갈라서 적는다.
        return cycle is null
            ? rows.Where(d => d.CycleAt == null)
            : rows.Where(d => d.CycleAt == cycle);
    }
}
