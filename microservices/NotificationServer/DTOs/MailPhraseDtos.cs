namespace NotificationServer.DTOs;

/// <summary>추천 문구 한 줄(읽기·쓰기 같은 모양).</summary>
public class MailPhraseDto
{
    public string? Id { get; set; }

    public string Category { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    /// <summary>평문. 줄바꿈 그대로.</summary>
    public string Body { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? UpdatedAt { get; set; }
}
