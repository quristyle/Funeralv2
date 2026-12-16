using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace funeralv2Api.Entities;

/// <summary>
/// 건물에 지정된 시설. 고인은 자기 호실이 속한 건물에 지정된 시설만 고른다. 지정을 풀면 줄을 지운다.
/// </summary>
[Table("building_facilities", Schema = "smfr")]
public class BuildingFacility
{
    [Key]
    [Column("id")]
    [MaxLength(50)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Required]
    [Column("building_id")]
    [MaxLength(50)]
    public string BuildingId { get; set; } = string.Empty;

    [Required]
    [Column("facility_id")]
    [MaxLength(50)]
    public string FacilityId { get; set; } = string.Empty;

    /// <summary>이 건물의 단가. 비우면 시설의 기본 단가를 쓴다.</summary>
    [Column("unit_price")]
    public decimal? UnitPrice { get; set; }

    [Column("sort_order")]
    public int SortOrder { get; set; }

    [Column("remark")]
    [MaxLength(500)]
    public string? Remark { get; set; }

    [ForeignKey(nameof(BuildingId))]
    public Building? Building { get; set; }

    [ForeignKey(nameof(FacilityId))]
    public Facility? Facility { get; set; }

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
