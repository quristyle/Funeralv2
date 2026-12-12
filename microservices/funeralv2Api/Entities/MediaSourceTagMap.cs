using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace funeralv2Api.Entities;

/// <summary>미디어 소스(장식)와 태그의 다대다 연결 테이블.</summary>
[Table("media_source_tag_maps", Schema = "smfr")]
public class MediaSourceTagMap
{
    [Key]
    [Column("id")]
    [MaxLength(50)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>대상 미디어 소스 식별자</summary>
    [Required]
    [Column("media_source_id")]
    [MaxLength(50)]
    public string MediaSourceId { get; set; } = string.Empty;

    [ForeignKey(nameof(MediaSourceId))]
    public MediaSource? MediaSource { get; set; }

    /// <summary>연결된 태그 식별자</summary>
    [Required]
    [Column("tag_id")]
    [MaxLength(50)]
    public string TagId { get; set; } = string.Empty;

    [ForeignKey(nameof(TagId))]
    public MediaSourceTag? Tag { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("created_by")]
    [MaxLength(100)]
    public string? CreatedBy { get; set; }
}
