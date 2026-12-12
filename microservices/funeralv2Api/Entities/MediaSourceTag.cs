using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace funeralv2Api.Entities;

/// <summary>미디어 소스(장식 등)를 분류하는 태그 마스터.</summary>
[Table("media_source_tags", Schema = "smfr")]
public class MediaSourceTag
{
    [Key]
    [Column("id")]
    [MaxLength(50)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>태그 표시 이름</summary>
    [Required]
    [Column("name")]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    /// <summary>적용 대상 미디어 유형 (IMAGE 등)</summary>
    [Required]
    [Column("source_type")]
    [MaxLength(30)]
    public string SourceType { get; set; } = "IMAGE";

    /// <summary>태그 배지 색상 (Hex, 비어 있으면 기본 강조색)</summary>
    [Column("color")]
    [MaxLength(30)]
    public string? Color { get; set; }

    /// <summary>정렬 순서</summary>
    [Column("sort_order")]
    public int SortOrder { get; set; }

    /// <summary>비고 및 설명</summary>
    [Column("remark")]
    [MaxLength(200)]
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
