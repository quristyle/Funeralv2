using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuthServer.Entities;

/// <summary>
/// 사용자별 만다라트(9x9 목표 계획표) 보드.
/// 73개 슬롯(핵심 목표 1 + 세부 목표 8 + 실천 항목 64)은 <c>cells_json</c> 에 JSON 으로 담는다.
/// </summary>
[Table("mandalart_boards", Schema = "scom")]
public class MandalartBoard
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    /// <summary>소유 계정 식별자(<c>scom.accounts.id</c>).</summary>
    [Required]
    [MaxLength(100)]
    [Column("account_id")]
    public string AccountId { get; set; } = string.Empty;

    /// <summary>보드 이름(목록 선택용). 비우면 핵심 목표로 채운다.</summary>
    [Required]
    [MaxLength(200)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>핵심 목표·세부 목표 8·실천 항목 8x8 JSON 본문.</summary>
    [Required]
    [Column("cells_json", TypeName = "jsonb")]
    public string CellsJson { get; set; } = "{}";

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("is_deleted")]
    public bool IsDeleted { get; set; }
}
