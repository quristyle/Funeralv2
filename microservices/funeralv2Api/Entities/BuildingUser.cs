using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace funeralv2Api.Entities;

/// <summary>건물과 포털 사용자의 다대다 배정 연결. 건물별 사용자·사용자별 건물 할당의 정본이다.</summary>
[Table("building_users")]
public class BuildingUser
{
    [Key]
    [Column("id")]
    [MaxLength(50)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>대상 건물 (<c>smfr.buildings.id</c>)</summary>
    [Required]
    [Column("building_id")]
    [MaxLength(50)]
    public string BuildingId { get; set; } = string.Empty;

    /// <summary>배정한 사용자 로그인 아이디 (게이트웨이 <c>X-User-Id</c> · <c>scom.accounts.user_id</c>)</summary>
    [Required]
    [Column("user_id")]
    [MaxLength(100)]
    public string UserId { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("created_by")]
    [MaxLength(100)]
    public string? CreatedBy { get; set; }

    [Column("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    [Column("updated_by")]
    [MaxLength(100)]
    public string? UpdatedBy { get; set; }

    [Column("is_deleted")]
    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(BuildingId))]
    public Building? Building { get; set; }
}
