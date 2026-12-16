using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace funeralv2Api.Entities;

/// <summary>
/// 장례 시설 공통 목록(안치실·염습실·영결식장 …). 건물과 무관한 한 벌이고, 건물마다 쓸 시설은 smfr.building_facilities 로 고른다.
/// </summary>
[Table("facilities", Schema = "smfr")]
public class Facility
{
    [Key]
    [Column("id")]
    [MaxLength(50)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>시설 코드 (예: MORGUE). 삭제되지 않은 것 사이에서 유일하다.</summary>
    [Required]
    [Column("code")]
    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    /// <summary>시설명. 고인 시설 사용의 <c>facility_type</c> 과 정산 항목 이름으로 그대로 옮겨 적힌다.</summary>
    [Required]
    [Column("name")]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>분류 (안치 · 염습 · 의식 · 접객 · 편의 · 기타)</summary>
    [Column("category")]
    [MaxLength(30)]
    public string? Category { get; set; }

    /// <summary>과금 단위 — HOUR(시간) · DAY(일) · ONCE(1회)</summary>
    [Required]
    [Column("charge_unit")]
    [MaxLength(10)]
    public string ChargeUnit { get; set; } = "ONCE";

    /// <summary>기본 단가. 건물 지정에서 따로 적으면 그 값이 앞선다.</summary>
    [Column("unit_price")]
    public decimal UnitPrice { get; set; }

    [Column("sort_order")]
    public int SortOrder { get; set; }

    /// <summary>사용 여부. 끄면 건물 지정·고인 등록의 고르개에서 빠진다(옛 사용 내역은 남는다).</summary>
    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("remark")]
    [MaxLength(500)]
    public string? Remark { get; set; }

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
}
