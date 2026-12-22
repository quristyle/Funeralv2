using System.ComponentModel.DataAnnotations;

namespace funeralv2Api.DTOs;

/// <summary>
/// 장비 텍스트 오버레이 응답 DTO
/// </summary>
public class DeviceTextOverlayDto
{
    public string Id { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>글자 출처 (TEXT | DECEASED_NAME | CHIEF_MOURNER). TEXT 가 아니면 표출 직전에 플레이어가 값을 채운다.</summary>
    public string SourceKind { get; set; } = "TEXT";

    public string TextContent { get; set; } = string.Empty;
    public decimal FontSize { get; set; }
    public string FontColor { get; set; } = "#FFFFFF";
    public string BackgroundColor { get; set; } = "transparent";
    public string TextAlign { get; set; } = "center";
    public string FontWeight { get; set; } = "normal";
    public decimal PositionLeft { get; set; }
    public decimal PositionTop { get; set; }
    public decimal Width { get; set; }
    public decimal Height { get; set; }

    /// <summary>좌우 반전 — 세로축 기준 거울상</summary>
    public bool FlipHorizontal { get; set; }

    /// <summary>위아래 반전 — 가로축 기준 거울상</summary>
    public bool FlipVertical { get; set; }

    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

/// <summary>
/// 장비 텍스트 오버레이 생성/수정 DTO
/// </summary>
public class DeviceTextOverlayUpsertDto
{
    [Required]
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>글자 출처 (TEXT | DECEASED_NAME | CHIEF_MOURNER)</summary>
    [MaxLength(20)]
    public string SourceKind { get; set; } = "TEXT";

    // 출처가 TEXT 가 아니면 적힌 글자를 안 쓰므로 빈 값을 받는다.
    [Required(AllowEmptyStrings = true)]
    [MaxLength(500)]
    public string TextContent { get; set; } = string.Empty;

    public decimal FontSize { get; set; } = 3;
    public string FontColor { get; set; } = "#FFFFFF";
    public string BackgroundColor { get; set; } = "transparent";
    public string TextAlign { get; set; } = "center";
    public string FontWeight { get; set; } = "normal";
    public decimal PositionLeft { get; set; }
    public decimal PositionTop { get; set; }
    public decimal Width { get; set; } = 30;
    public decimal Height { get; set; } = 10;

    /// <summary>좌우 반전 — 세로축 기준 거울상</summary>
    public bool FlipHorizontal { get; set; }

    /// <summary>위아래 반전 — 가로축 기준 거울상</summary>
    public bool FlipVertical { get; set; }

    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

/// <summary>
/// 장비 텍스트 오버레이 일괄 저장 DTO
/// </summary>
public class DeviceTextOverlayBulkSaveDto
{
    [Required]
    public string DeviceId { get; set; } = string.Empty;

    public List<DeviceTextOverlayUpsertDto> Overlays { get; set; } = new();
}
