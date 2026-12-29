using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using JSini.Shared.Domain;

namespace NotificationServer.Entities;

/// <summary>「메일 보내기」가 골라 넣는 추천 문구 한 줄. 관리는 포털관리 › 알림관리 › 메일 추천 문구가 한다.
/// 본문은 줄바꿈이 든 평문이다 — 넣는 쪽이 문단으로 바꾼다(HTML 로 담으면 관리 화면이 태그를 보여 준다).</summary>
[Table("mail_phrases", Schema = "scom")]
public class MailPhrase : BaseEntity<string>
{
    public MailPhrase()
    {
        Id = Guid.NewGuid().ToString();
    }

    /// <summary>갈래(요청 · 독촉 · 사과 …). 고르는 칸의 탭이 이 값으로 선다.</summary>
    [Required]
    [Column("category")]
    public string Category { get; set; } = string.Empty;

    /// <summary>목록에서 알아볼 이름.</summary>
    [Required]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>넣을 글(평문, 줄바꿈 그대로).</summary>
    [Required]
    [Column("body")]
    public string Body { get; set; } = string.Empty;

    /// <summary>같은 갈래 안의 차례. 작은 것이 위다.</summary>
    [Column("sort_order")]
    public int SortOrder { get; set; }

    /// <summary>거짓이면 메일 보내기에 안 보인다(지우지 않고 잠깐 내려 둘 때).</summary>
    [Column("is_active")]
    public bool IsActive { get; set; } = true;
}
