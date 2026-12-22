using System.ComponentModel.DataAnnotations;

namespace funeralv2Api.DTOs;

/// <summary>
/// 장비 정보 응답 DTO
/// </summary>
public class DeviceDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string Code { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "FUNERAL_PORTRAIT";
    public string? IpAddress { get; set; }
    public string? MacAddress { get; set; }
    public string? PublicIpAddress { get; set; }
    public string Status { get; set; } = "UNKNOWN";
    public DateTime? LastSeenAt { get; set; }

    /// <summary>장비 CPU 온도(°C). 플레이어가 보고하지 않았거나 오프라인이면 null.</summary>
    public double? CpuTemperature { get; set; }

    /// <summary>장비 CPU 온도 마지막 보고 시각(UTC).</summary>
    public DateTime? CpuTemperatureReportedAt { get; set; }

    /// <summary>플레이어 실행 환경(windows · android · linux · macos · web). 보고한 적이 없으면 null.</summary>
    public string? PlayerPlatform { get; set; }
    public string? PlayerVersion { get; set; }
    /// <summary>실행 환경 상세 — 브라우저 이름이나 OS 판.</summary>
    public string? PlayerRuntime { get; set; }
    public DateTime? PlayerReportedAt { get; set; }
    /// <summary>허브 접속의 User-Agent — 플랫폼을 안 보내는 옛 플레이어도 무엇으로 도는지 가른다.</summary>
    public string? PlayerAgent { get; set; }

    public int SortOrder { get; set; }

    public string? CompanyId { get; set; }
    public string? BuildingId { get; set; }
    public string? FloorId { get; set; }
    public string? RoomId { get; set; }
    
    // For display
    public string? CompanyName { get; set; }
    public string? BuildingName { get; set; }
    public string? FloorName { get; set; }
    public string? RoomName { get; set; }
    public string? BuildingShortName { get; set; }
    public string? FloorShortName { get; set; }
    public string? RoomShortName { get; set; }
    public string? VideoId { get; set; }
    public string? MusicId { get; set; }
    public bool IsVideoEnabled { get; set; }
    public bool IsMusicEnabled { get; set; }
    public string? VideoName { get; set; }
    public string? MusicName { get; set; }
    public bool IsMemorialPhotoEnabled { get; set; }
    public bool IsDeceasedNameVisible { get; set; }
    public bool IsFamilyContactVisible { get; set; }
    public bool IsMemorialPhotoKeepAspectRatio { get; set; } = true;
    public double MusicVolume { get; set; }
    public bool IsBackgroundImageEnabled { get; set; }
    public string? BackgroundImageId { get; set; }
    public string? BackgroundImageName { get; set; }
    public string? BackgroundImageUrl { get; set; }
    public string BackgroundOrientation { get; set; } = "HORIZONTAL";
    /// <summary>배경 이미지 좌우 반전 — 세로축 기준 거울상</summary>
    public bool BackgroundFlipHorizontal { get; set; } = false;
    /// <summary>배경 이미지 위아래 반전 — 가로축 기준 거울상</summary>
    public bool BackgroundFlipVertical { get; set; } = false;
    public string DisplayOrientation { get; set; } = "LANDSCAPE";
    public string PortraitOrientation { get; set; } = "HORIZONTAL";
    /// <summary>영정사진 좌우 반전 — 세로축 기준 거울상</summary>
    public bool PortraitFlipHorizontal { get; set; } = false;
    /// <summary>영정사진 위아래 반전 — 가로축 기준 거울상</summary>
    public bool PortraitFlipVertical { get; set; } = false;
    public string VideoOrientation { get; set; } = "HORIZONTAL";
    /// <summary>영상 좌우 반전 — 세로축 기준 거울상</summary>
    public bool VideoFlipHorizontal { get; set; } = false;
    /// <summary>영상 위아래 반전 — 가로축 기준 거울상</summary>
    public bool VideoFlipVertical { get; set; } = false;
    public decimal? DisplayPaddingTop { get; set; } = 0;
    public decimal? DisplayPaddingLeft { get; set; } = 0;
    public decimal? DisplayPaddingRight { get; set; } = 0;
    public decimal? DisplayPaddingBottom { get; set; } = 0;
    public decimal? MemorialPaddingTop { get; set; } = 0;
    public decimal? MemorialPaddingLeft { get; set; } = 0;
    public decimal? MemorialPaddingRight { get; set; } = 0;
    public decimal? MemorialPaddingBottom { get; set; } = 0;
    public string PhotoVerticalAlignment { get; set; } = "TOP";
    public string PhotoHorizontalAlignment { get; set; } = "CENTER";
    public bool IsMuted { get; set; } = false;
    public string MemorialPhotoEffect { get; set; } = "FADE";
    public int ContentIntervalSec { get; set; } = 10;

    // 고인 경로(DeceasedDetailDto)와 같은 이름·같은 모양으로 둔다 — 플레이어가 파싱을 한 벌만 들고 있게.
    // 고인이 배정되지 않은 장비에서도 자리 설정이 내려가야 해서 기기 응답에도 싣는다.

    /// <summary>장비 화면에 얹히는 리본. 상세 조회(id · code)에서만 채운다.</summary>
    public List<DeviceRibbonDto> DeviceRibbons { get; set; } = [];

    /// <summary>장비 화면에 얹히는 문구. 상세 조회(id · code)에서만 채운다.</summary>
    public List<DeviceTextOverlayDto> DeviceTextOverlays { get; set; } = [];
}

/// <summary>
/// 장비 생성 DTO
/// </summary>
public class DeviceCreateDto
{
    [Required(ErrorMessage = "장비명은 필수입니다.")]
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }

    /// <summary>원격 명령의 열쇠. 비우면 서버가 [건물약어]-[월]-[번호] 로 짓는다.</summary>
    [MaxLength(50)]
    public string? Code { get; set; }

    public string DeviceType { get; set; } = "FUNERAL_PORTRAIT";
    public string? IpAddress { get; set; }
    public string? MacAddress { get; set; }
    public string Status { get; set; } = "UNKNOWN";
    public int SortOrder { get; set; }

    /// <summary>비우면 건물의 회사를 따른다.</summary>
    public string? CompanyId { get; set; }

    // A device can be associated with a building, a floor, or a room.
    public string? BuildingId { get; set; }
    public string? FloorId { get; set; }
    public string? RoomId { get; set; }
}

/// <summary>
/// 장비 수정 DTO
/// </summary>
public class DeviceUpdateDto
{
    [Required(ErrorMessage = "장비명은 필수입니다.")]
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }

    public string DeviceType { get; set; } = "FUNERAL_PORTRAIT";
    public string? IpAddress { get; set; }
    public string? MacAddress { get; set; }
    public string Status { get; set; } = "UNKNOWN";
    public int SortOrder { get; set; }

    [Required]
    public string? CompanyId { get; set; }

    public string? BuildingId { get; set; }
    public string? FloorId { get; set; }
    public string? RoomId { get; set; }
}
