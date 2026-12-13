using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthServer.Entities;

/// <summary>비밀번호 변경을 한 번 미룬 기록.</summary>
/// 쌓기만 하고 고치지도 지우지도 않는 표라 BaseEntity 를 상속하지 않는다.
/// <see cref="CycleAt"/> 가 주기의 열쇠다 — 비밀번호를 실제로 바꾸면 기준 시각이 달라져 센 수가 0 으로 돌아간다.
/// 줄을 지우지 않으므로 「언제 몇 번 미뤘나」는 그대로 남는다.
[Table("password_change_deferrals", Schema = "scom")]
public class PasswordChangeDeferral
{
    /// <summary>줄 번호</summary>
    public long Id { get; set; }

    /// <summary>계정 식별자 (scom.accounts.id)</summary>
    [Required]
    [MaxLength(64)]
    [Column("account_id")]
    public string AccountId { get; set; } = string.Empty;

    /// <summary>로그인 아이디. 조회할 때 계정 표를 타지 않으려고 베껴 둔다</summary>
    [MaxLength(128)]
    [Column("login_id")]
    public string? LoginId { get; set; }

    /// <summary>미룬 때 (UTC)</summary>
    [Column("deferred_at")]
    public DateTime DeferredAt { get; set; }

    /// <summary>이때까지는 묻지 않는다 (UTC). 게이트웨이가 토큰의 <c>PwdDeferUntil</c> 로 본다</summary>
    [Column("deferred_until")]
    public DateTime DeferredUntil { get; set; }

    /// <summary>이번 주기의 몇 번째인가. 1 부터 센다</summary>
    [Column("seq")]
    public int Seq { get; set; }

    /// <summary>미룰 때의 <c>accounts.password_changed_at</c>. 주기를 가르는 열쇠다. 모르면 null</summary>
    [Column("cycle_at")]
    public DateTime? CycleAt { get; set; }

    /// <summary>미룬 사람의 접속 주소</summary>
    [MaxLength(64)]
    [Column("client_ip")]
    public string? ClientIp { get; set; }
}
