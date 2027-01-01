using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthServer.Entities;

/// <summary>
/// 만다라트 보드의 각 슬롯(핵심·세부·실천)에 연결된 위시리스트 항목.
/// </summary>
[Table("mandalart_wishlists", Schema = "scom")]
public class MandalartWishlist
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Required]
    [Column("board_id")]
    public Guid BoardId { get; set; }

    [Required]
    [MaxLength(100)]
    [Column("account_id")]
    public string AccountId { get; set; } = string.Empty;

    /// <summary>만다라트 고유 슬롯 키(<c>core</c>, <c>sub:0..7</c>, <c>act:0..7:0..7</c>).</summary>
    [Required]
    [MaxLength(20)]
    [Column("slot_key")]
    public string SlotKey { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Required]
    [Column("memo")]
    public string Memo { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    [Column("link_url")]
    public string LinkUrl { get; set; } = string.Empty;

    [Column("target_price")]
    public long? TargetPrice { get; set; }

    [Column("is_completed")]
    public bool IsCompleted { get; set; }

    [Column("sort_order")]
    public int SortOrder { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("is_deleted")]
    public bool IsDeleted { get; set; }

    public MandalartBoard? Board { get; set; }
}
