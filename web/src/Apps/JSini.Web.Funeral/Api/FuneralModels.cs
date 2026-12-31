using System.Text.Json.Serialization;

namespace JSini.Web.Funeral.Api;

// 장례식장 DTO. 백엔드가 camelCase JSON 을 주고 GatewayClient 가 대소문자를 가리지 않아 속성은 PascalCase 다.
// 폼에 바로 바인딩하도록 전부 변경 가능(mutable) 클래스다.

/// <summary>건물 (빈소가 있는 시설 한 동)</summary>
public sealed class Building
{
    public string Id { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? Abbreviation { get; set; }
    public int SortOrder { get; set; }
    public string? Address { get; set; }
    public string? ZipCode { get; set; }
    public string? AddressDetail { get; set; }
    public string? Remark { get; set; }
    public string? BuildingPhotoGroupId { get; set; }
    public string? ParkingPhotoGroupId { get; set; }
    public string? LinkTitle { get; set; }
    public string? LinkUrl { get; set; }

    /// <summary>전경 사진 주소들. 서버가 세어 주며 보내지 않는다 — 그룹 아이디가 정본이다.</summary>
    public List<string> BuildingPhotos { get; set; } = [];

    /// <summary>주차장 안내 이미지 주소들. <see cref="BuildingPhotos"/> 와 같다.</summary>
    public List<string> ParkingPhotos { get; set; } = [];

    public DateTime? CreatedAt { get; set; }
}

/// <summary>층</summary>
public sealed class Floor
{
    public string Id { get; set; } = string.Empty;
    public string BuildingId { get; set; } = string.Empty;
    public string? BuildingName { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

/// <summary>호실 (빈소·안치실·참관실 등)</summary>
public sealed class Room
{
    public string Id { get; set; } = string.Empty;
    public string? BuildingId { get; set; }
    public string? FloorId { get; set; }
    public string? FloorName { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    /// <summary>빈소, 안치실, 참관실 등</summary>
    public string RoomType { get; set; } = string.Empty;
    /// <summary>ACTIVE · INACTIVE</summary>
    public string Status { get; set; } = "ACTIVE";

    /// <summary>나열 순서. 이름으로 세우면 101호보다 10호가 앞에 온다. 현황판과 목록이 이 값으로 줄을 세운다.</summary>
    public int SortOrder { get; set; }

    public string? Remark { get; set; }

    /// <summary>이 호실에 연결된 장비 수. 서버가 주지 않고 호실 관리 화면이 장비 목록으로 센다 — 저장 때 실어 보내지 않는다.</summary>
    [JsonIgnore]
    public int DeviceCount { get; set; }

    /// <summary>편집 폼의 「사용」 스위치. 팝업 안 편집기는 @@bind- 로 묶어야 한다. 값과 콜백을 따로 주면 검증 식이 없어 팝업이 말없이 안 열린다.</summary>
    public bool IsActive
    {
        get => Status == "ACTIVE";
        set => Status = value ? "ACTIVE" : "INACTIVE";
    }
}

/// <summary>장비 (영정사진 · 멀티미디어 · 안내판 · 키오스크 등)</summary>
public sealed class Device
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string Code { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public string? MacAddress { get; set; }
    public string? PublicIpAddress { get; set; }
    /// <summary>ONLINE · OFFLINE · UNKNOWN</summary>
    public string Status { get; set; } = "UNKNOWN";
    /// <summary>장비가 마지막으로 SignalR 에 붙은 시각</summary>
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
    /// <summary>실행 환경을 마지막으로 보고한 시각(UTC).</summary>
    public DateTime? PlayerReportedAt { get; set; }
    /// <summary>허브 접속의 User-Agent — 설치본은 「Dart/x (dart:io)」, 브라우저판은 브라우저 UA.</summary>
    public string? PlayerAgent { get; set; }
    public int SortOrder { get; set; }
    public string? CompanyId { get; set; }
    public string? BuildingId { get; set; }
    public string? FloorId { get; set; }
    public string? RoomId { get; set; }
    public string? BuildingName { get; set; }
    public string? FloorName { get; set; }
    public string? RoomName { get; set; }
    public string? BuildingShortName { get; set; }
    public string? FloorShortName { get; set; }
    public string? RoomShortName { get; set; }
    public string? VideoId { get; set; }
    public string? MusicId { get; set; }
    public bool? IsVideoEnabled { get; set; }
    public bool? IsMusicEnabled { get; set; }
    public string? VideoName { get; set; }
    public string? MusicName { get; set; }
}

/// <summary>장비 기기 설정 (볼륨·밝기·전원 시각)</summary>
public sealed class DeviceConfig
{
    public string Id { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public int Volume { get; set; }
    public int Brightness { get; set; }
    public string? RebootTime { get; set; }
    public bool IsAutoPower { get; set; }
    public string? PowerOnTime { get; set; }
    public string? PowerOffTime { get; set; }
}

/// <summary>미디어 소스 (영상 · 음원 · 이미지 · 배경)</summary>
public sealed class MediaSource
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>VIDEO · AUDIO · IMAGE · BACKGROUND</summary>
    public string SourceType { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public long? FileSize { get; set; }
    public string? Remark { get; set; }
    public string? ShortName { get; set; }
    public int? SortOrder { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? ThumbnailFileId { get; set; }
    public string? OriginalFileId { get; set; }

    /// <summary>브라우저가 바로 트는 변환본(H.264). 원본이 안 열리는 형식이면 서버가 만든다. 재생은 이것을 먼저 본다.</summary>
    public string? WebmUrl { get; set; }

    /// <summary>변환본이 실제로 있는가. 서버가 판정해 준다.</summary>
    public bool HasWebm { get; set; }

    /// <summary>음원 변환본(AAC).</summary>
    public string? AacUrl { get; set; }

    /// <summary>변환 상태 — READY · PROCESSING · COMPLETED · FAILED. 이 값이 없으면 화면이 「왜 안 나오는지」를 알 길이 없다.</summary>
    public string Status { get; set; } = "COMPLETED";

    /// <summary>변환이 실패한 이유. 실패했을 때만 있다.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>실패를 따질 때 쓰는 실제 실행 명령(ffmpeg).</summary>
    public string? ConversionCommand { get; set; }

    public DateTime? ConversionStartedAt { get; set; }
    public DateTime? ConversionCompletedAt { get; set; }

    /// <summary>연결된 태그 목록 (장식 등 다중 태그 분류)</summary>
    public List<MediaSourceTag> Tags { get; set; } = [];

    /// <summary>저장 시 서버에 넘길 태그 이름 목록. null 이면 서버가 기존 태그를 유지한다.</summary>
    public List<string>? TagNames { get; set; }

    /// <summary>편집 폼의 <c>DxTagBox</c> 다중 태그 바인딩용.</summary>
    [JsonIgnore]
    public IEnumerable<string> EditTagNames
    {
        get => TagNames ?? [];
        set => TagNames = value?
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];
    }

    /// <summary>그리드 정렬·필터·엑셀 내보내기용 태그 문자열.</summary>
    [JsonIgnore]
    public string TagsText => Tags.Count == 0
        ? string.Empty
        : string.Join(", ", Tags.Select(t => t.Name));
}

/// <summary>미디어 소스(장식 등)를 분류하는 태그 한 건</summary>
public sealed class MediaSourceTag
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SourceType { get; set; } = "IMAGE";
    public string? Color { get; set; }
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
    public int UsageCount { get; set; }
}

/// <summary>고인 (목록용)</summary>
public sealed class Deceased
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>MALE · FEMALE</summary>
    public string Gender { get; set; } = "MALE";
    public int Age { get; set; }
    public string? Religion { get; set; }
    public DateTime? DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public string? BuildingShortName { get; set; }
    public string? FloorId { get; set; }
    public string? FloorName { get; set; }
    /// <summary>장례 상태 — COMPLETED · FUNERAL_DEPARTURE_COMPLETED · FUNERAL_IN_PROGRESS</summary>
    public string Status { get; set; } = "FUNERAL_IN_PROGRESS";
    public string? MemorialPhotoUrl { get; set; }
    public string? MemorialPhotoFileId { get; set; }
    public string? MemorialEditedPhotoUrl { get; set; }
    public string? MemorialEditedPhotoFileId { get; set; }
}

/// <summary>상주</summary>
public sealed class DeceasedMourner
{
    public string? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Relation { get; set; } = string.Empty;
    public string? RelationName { get; set; }
    public string Contact { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Address { get; set; }
    public bool IsChief { get; set; }
    public int SortOrder { get; set; }

    /// <summary>표(CommGrd)가 줄을 가리는 열쇠. 새로 넣은 상주는 저장 전까지 Id 가 없어 그것으로는 못 가린다.</summary>
    [JsonIgnore]
    public Guid RowKey { get; } = Guid.NewGuid();
}

/// <summary>계약자</summary>
public sealed class DeceasedContractor
{
    public string Name { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public string? Relation { get; set; }
    public string? Address { get; set; }
    public string? Remark { get; set; }
    public string? SignatureFileId { get; set; }
}

/// <summary>장례지도사·직원 정보</summary>
public sealed class DeceasedManager
{
    public string? DirectorName { get; set; }
    public string? DirectorContact { get; set; }
    public string? MutualAidCompany { get; set; }
    public string? StaffName { get; set; }
    public string? StaffContact { get; set; }
}

/// <summary>시설 사용 (과금 항목의 원천)</summary>
public sealed class DeceasedFacility
{
    public string? Id { get; set; }

    /// <summary>공통 시설 목록에서 고른 시설. 그 목록이 생기기 전에 적은 줄은 비어 있다.</summary>
    public string? FacilityId { get; set; }

    /// <summary>시설 이름. 정산 항목 이름으로 그대로 쓰인다.</summary>
    public string FacilityType { get; set; } = string.Empty;
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public double UseHours { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
    public string? Remark { get; set; }
}

/// <summary>호실 배정 이력 한 줄</summary>
public sealed class DeceasedRoomAssignment
{
    public string? Id { get; set; }
    public string RoomId { get; set; } = string.Empty;
    public string? RoomName { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
}

/// <summary>고인 상세 — 상주·계약자·시설·호실까지 한 번에</summary>
public sealed class DeceasedDetail
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Gender { get; set; } = "MALE";
    public int Age { get; set; }
    public string? Religion { get; set; }
    public DateTime? DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }

    /// <summary>호실이 속한 건물(서버가 채운다). 호실 고르개는 보는 사람이 맡은 건물만 담으므로 거기서 못 찾을 때 이것을 쓴다.</summary>
    public string? BuildingId { get; set; }
    public string Status { get; set; } = "FUNERAL_IN_PROGRESS";
    public string? Remark { get; set; }
    public string? Ssn { get; set; }
    public string? CauseOfDeath { get; set; }
    public string? BurialPlot { get; set; }
    public string? MemorialPhotoUrl { get; set; }
    public string? MemorialPhotoFileId { get; set; }
    public string? MemorialEditedPhotoUrl { get; set; }
    public string? MemorialEditedPhotoFileId { get; set; }
    /// <summary>영정사진 보관함(파일 그룹). 원본과 자른 사진이 함께 담기고 그중 대표가 MemorialPhotoFileId 다.</summary>
    public string? MemorialPhotoGroupId { get; set; }
    public string? FamilyPhotoGroupId { get; set; }
    public List<string> FamilyPhotos { get; set; } = [];
    public string? ChiefMourner { get; set; }

    public List<DeceasedMourner> Mourners { get; set; } = [];
    public DeceasedContractor? Contractor { get; set; }
    public DeceasedManager? Manager { get; set; }
    public List<DeceasedFacility> Facilities { get; set; } = [];
    public List<DeceasedRoomAssignment> Rooms { get; set; } = [];

    /// <summary>발인·종료 상태의 고인을 진행 중으로 바꾸어 저장할 때 같은 호실의 입실 중인 고인을 함께 발인 처리할지 여부.</summary>
    public bool DepartExistingOccupant { get; set; }
}

/// <summary>고인 장례 상태 변경 요청</summary>
public sealed class DeceasedStatusChangeRequest
{
    public string Status { get; set; } = string.Empty;
    public string? RoomId { get; set; }
    public bool DepartExistingOccupant { get; set; }
}

/// <summary>고인 상태 변경 시 같은 호실에 이미 입실 중인 다른 고인 정보</summary>
public sealed class DeceasedStatusConflict
{
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string OccupyingDeceasedId { get; set; } = string.Empty;
    public string OccupyingDeceasedName { get; set; } = string.Empty;
}

/// <summary>고인 장례 상태 변경 응답</summary>
public sealed class DeceasedStatusChangeResult
{
    public bool Changed { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    public string? DepartedOccupantName { get; set; }
    public DeceasedStatusConflict? Conflict { get; set; }
}

/// <summary>장비 속성 — 플레이어 표시 방식 전반</summary>
public sealed class DeviceAttribute
{
    public string Id { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;

    // 공통 표시 설정
    public string DisplayOrientation { get; set; } = "LANDSCAPE";
    public string PortraitOrientation { get; set; } = "HORIZONTAL";
    public bool PortraitFlipHorizontal { get; set; }
    public bool PortraitFlipVertical { get; set; }
    public string VideoOrientation { get; set; } = "HORIZONTAL";
    public bool VideoFlipHorizontal { get; set; }
    public bool VideoFlipVertical { get; set; }
    public int DisplayPaddingTop { get; set; }
    public int DisplayPaddingLeft { get; set; }
    public int DisplayPaddingRight { get; set; }
    public int DisplayPaddingBottom { get; set; }
    public int ContentIntervalSec { get; set; }
    public bool IsScreensaverEnabled { get; set; }
    public int ScreensaverTimeoutSec { get; set; }

    // 영정사진/추모 콘텐츠 설정
    public bool IsMemorialPhotoEnabled { get; set; }
    public string MemorialPhotoEffect { get; set; } = "FADE";
    // 아래 둘은 플레이어가 값이 비었을 때 고르는 것과 같아야 한다 — 다르면 설정을 건드린 적 없는
    // 기기가 편집기·미리보기에서만 다르게 보인다.
    public string PhotoVerticalAlignment { get; set; } = "CENTER";
    public string PhotoHorizontalAlignment { get; set; } = "CENTER";
    public bool IsDeceasedNameVisible { get; set; }
    public bool IsFamilyContactVisible { get; set; }
    public bool IsMemorialPhotoKeepAspectRatio { get; set; } = true;
    public int MemorialPaddingTop { get; set; }
    public int MemorialPaddingLeft { get; set; }
    public int MemorialPaddingRight { get; set; }
    public int MemorialPaddingBottom { get; set; }

    // 멀티미디어 콘텐츠 설정
    public bool IsVideoEnabled { get; set; }
    public bool IsMusicEnabled { get; set; }
    public string? VideoId { get; set; }
    public string? MusicId { get; set; }
    public int? MusicVolume { get; set; }
    public bool IsMediaLoop { get; set; }
    public bool IsMuted { get; set; }
    public bool IsBackgroundImageEnabled { get; set; }
    public string? BackgroundImageId { get; set; }
    public string BackgroundOrientation { get; set; } = "HORIZONTAL";
    public bool BackgroundFlipHorizontal { get; set; }
    public bool BackgroundFlipVertical { get; set; }

    // 층별 안내 설정
    public bool IsFloorGuideEnabled { get; set; }
    public bool IsRoomAssignmentVisible { get; set; }
    public bool IsActiveRoomsOnly { get; set; }
    public int FloorGuideRefreshSec { get; set; }

    // 입구 정보/키오스크 설정
    public bool IsTouchEnabled { get; set; }
    public bool IsQrCodeVisible { get; set; }
    public bool IsBuildingMapVisible { get; set; }
    public string? EntranceGreeting { get; set; }
    public bool IsNoticeVisible { get; set; }
    public int NoticeScrollSpeed { get; set; }
    public string? Remark { get; set; }
}

/// <summary>장비 리본(장식 이미지) 배치 한 건</summary>
public sealed class DeviceRibbon
{
    public string Id { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string MediaSourceId { get; set; } = string.Empty;
    public string? MediaSourceName { get; set; }
    public string? MediaSourceUrl { get; set; }
    public string? MediaSourceThumbnailUrl { get; set; }
    /// <summary>위치·크기는 % (소수점 3자리)</summary>
    public double PositionLeft { get; set; }
    public double PositionTop { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public int SortOrder { get; set; }
    public bool FlipHorizontal { get; set; }
    public bool FlipVertical { get; set; }
    public string? Remark { get; set; }
}

/// <summary>리본 저장 요청 한 건</summary>
public sealed class DeviceRibbonUpsert
{
    public string DeviceId { get; set; } = string.Empty;
    public string MediaSourceId { get; set; } = string.Empty;
    public double PositionLeft { get; set; }
    public double PositionTop { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public int SortOrder { get; set; }
    public bool FlipHorizontal { get; set; }
    public bool FlipVertical { get; set; }
    public string? Remark { get; set; }
}

/// <summary>텍스트 오버레이 한 건</summary>
public sealed class DeviceTextOverlay
{
    public string Id { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string TextContent { get; set; } = string.Empty;

    /// <summary>
    /// 글자를 어디서 가져오는가 — TEXT(적은 그대로) · DECEASED_NAME(고인 성함) · CHIEF_MOURNER(상주).
    /// TEXT 가 아니면 <see cref="TextContent"/> 는 목록에 보일 이름일 뿐이고 화면에는 고인 자료가 찍힌다.
    /// </summary>
    public string SourceKind { get; set; } = "TEXT";

    /// <summary>글자 크기 (화면 대비 %, 소수점 3자리)</summary>
    public double FontSize { get; set; } = 3;
    public string FontColor { get; set; } = "#ffffff";
    public string BackgroundColor { get; set; } = "transparent";
    /// <summary>left · center · right</summary>
    public string TextAlign { get; set; } = "center";
    /// <summary>normal · bold</summary>
    public string FontWeight { get; set; } = "normal";
    public double PositionLeft { get; set; }
    public double PositionTop { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public int SortOrder { get; set; }
    public bool FlipHorizontal { get; set; }
    public bool FlipVertical { get; set; }
    public string? Remark { get; set; }
}

/// <summary>입구 안내·키오스크 화면용 호실 및 고인 요약 한 건</summary>
public sealed class EntranceGuideRoom
{
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string FloorName { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DeceasedDetail? DeceasedDetail { get; set; }
}

/// <summary>키오스크 화면용 건물 전체 호실 및 사진 응답</summary>
public sealed class KioskGuideResponse
{
    public List<EntranceGuideRoom> Rooms { get; set; } = [];
    public List<string> BuildingPhotos { get; set; } = [];
    public List<string> ParkingPhotos { get; set; } = [];
}

// ── 빈소 현황 ────────────────────────────────────────────────────

/// <summary>빈소 한 칸의 현황</summary>
public sealed class FuneralStatus
{
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string? RoomShortName { get; set; }
    public string? FloorId { get; set; }
    public string? FloorName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public string? BuildingLinkTitle { get; set; }
    public string? BuildingLinkUrl { get; set; }
    public int SortOrder { get; set; }

    /// <summary>EMPTY 비어 있음 · USING 사용 중</summary>
    public string Status { get; set; } = "EMPTY";

    public string? DeceasedId { get; set; }
    /// <summary>고인 장례 상태 — FUNERAL_IN_PROGRESS · FUNERAL_DEPARTURE_COMPLETED · COMPLETED</summary>
    public string? DeceasedStatus { get; set; }
    public string? DeceasedName { get; set; }
    public string? DeceasedGender { get; set; }
    public int? DeceasedAge { get; set; }
    public string? Religion { get; set; }

    /// <summary>영정 — 서버가 보정본 우선으로 골라 준다</summary>
    public string? PhotoFileId { get; set; }
    public string? PhotoUrl { get; set; }

    /// <summary>상주. 여러 명이면 쉼표로 이어져 온다.</summary>
    public string? ChiefMourner { get; set; }

    /// <summary>입관 일시</summary>
    public DateTime? CoffinTime { get; set; }
    /// <summary>발인 일시</summary>
    public DateTime? DischargeTime { get; set; }
    /// <summary>장지</summary>
    public string? BurialPlace { get; set; }
    /// <summary>사망 일시</summary>
    public DateTime? DeathDate { get; set; }

    public DateTime? StartTime { get; set; }
    /// <summary>빈 호실의 마지막 퇴실 일시</summary>
    public DateTime? LastVacatedAt { get; set; }
    /// <summary>빈 호실에서 마지막으로 출상한 고인 — 출상 취소 진입점</summary>
    public string? LastDepartedDeceasedId { get; set; }
    public string? LastDepartedDeceasedName { get; set; }
    /// <summary>출상 취소를 묻는 창에 띄울 그 고인의 영정</summary>
    public string? LastDepartedPhotoUrl { get; set; }
    /// <summary>같은 고인을 함께 모시는 다른 호실 이름. 혼자면 비어 있다.</summary>
    public List<string>? SharedRoomNames { get; set; }
    public int UseDays { get; set; }

    public int DeviceCount { get; set; }
    public int OnlineDeviceCount { get; set; }

    /// <summary>이 호실의 장비 목록 — room-board 만 채운다.</summary>
    public List<Device>? Devices { get; set; }

    public DateTime? UpdatedAt { get; set; }

    /// <summary>지금 고인이 모셔져 있는가. Status 문자열을 화면에서 비교하지 않는다 — 출상 대기 같은 중간 상태가 있어 화면마다 비교하면 어느 화면은 빈방으로 센다.</summary>
    public bool Occupied => !string.IsNullOrEmpty(DeceasedId);
}

/// <summary>현황 요약 숫자</summary>
public sealed class StatusSummary
{
    public int TotalRooms { get; set; }
    public int UsingRooms { get; set; }
    public int EmptyRooms { get; set; }
    public int TotalDevices { get; set; }
    public int OnlineDevices { get; set; }
}

/// <summary>현황 목록 + 요약</summary>
public class StatusBoard
{
    public List<FuneralStatus> Rooms { get; set; } = [];
    public StatusSummary Summary { get; set; } = new();
}

/// <summary>빈소현황 대시보드 응답 — 건물 공용 장비까지</summary>
public sealed class RoomBoard : StatusBoard
{
    /// <summary>호실에 매이지 않은 건물 공용 장비</summary>
    public List<Device> CommonDevices { get; set; } = [];
}

// ── 정보 화면 묶음 ───────────────────────────────────────────────

/// <summary>호실 히스토리 한 줄</summary>
public sealed class RoomHistory
{
    public string Id { get; set; } = string.Empty;
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string? FloorName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public string DeceasedId { get; set; } = string.Empty;
    public string DeceasedName { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public int? Age { get; set; }
    public string? MemorialPhotoFileId { get; set; }
    public string? MemorialPhotoUrl { get; set; }
    /// <summary>입실</summary>
    public DateTime? StartTime { get; set; }
    /// <summary>퇴실</summary>
    public DateTime? EndTime { get; set; }
    public int UseDays { get; set; }
    /// <summary>발인</summary>
    public DateTime? DepartureDate { get; set; }
    public string? BurialPlot { get; set; }
    public bool InUse { get; set; }
    public bool Departed { get; set; }
    public string Status { get; set; } = string.Empty;
}

/// <summary>고인 정보 조회 결과 한 줄</summary>
public sealed class DeceasedLookup
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public int? Age { get; set; }
    public string? Religion { get; set; }
    public string? MemorialPhotoFileId { get; set; }
    public string? MemorialPhotoUrl { get; set; }
    public DateTime? DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? BurialPlot { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    public string? FloorName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    /// <summary>상주 이름을 쉼표로 이어 붙인 것</summary>
    public string? MournerNames { get; set; }
    public DateTime? CreatedAt { get; set; }
}

/// <summary>계정별 업무 설정 한 줄 (환경설정 · 나의정보 공용)</summary>
public sealed class EnvironmentSetting
{
    /// <summary>설정 코드 (옛 conf_cd)</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>화면에서 구역을 나누는 묶음 이름</summary>
    public string GroupName { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool DefaultValue { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>나의 정보</summary>
public sealed class MyInfo
{
    public string UserId { get; set; } = string.Empty;
    public string? Role { get; set; }
    public int BuildingCount { get; set; }
    public int RoomsInUse { get; set; }
    public List<EnvironmentSetting> Settings { get; set; } = [];
}

/// <summary>미리보기 대상 장비</summary>
public sealed class DevicePreview
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? DeviceCode { get; set; }
    public string? DeviceType { get; set; }
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public bool IsOnline { get; set; }
    public DateTime? LastConnectedAt { get; set; }
    public string? BuildingShortName { get; set; }
    public string? FloorShortName { get; set; }

    // ── 화면 모형을 그릴 자료 ────────────────────────────────
    // 재생 장비가 설치형이라 실제 화면을 끌어올 주소가 없다. 설정으로 「이렇게 보일 것이다」를 그린다.

    public DeviceAttribute? Attribute { get; set; }
    public List<DeviceRibbon> Ribbons { get; set; } = [];
    public List<DeviceTextOverlay> Overlays { get; set; } = [];
    public DeceasedDetail? Deceased { get; set; }
    public List<EntranceGuideRoom> GuideRooms { get; set; } = [];

    /// <summary>걸린 음원·영상의 짧은 이름. 꺼져 있거나 안 걸렸으면 null.</summary>
    public string? MusicShortName { get; set; }

    public string? VideoShortName { get; set; }

    /// <summary>모형을 그릴 때 쓸 장비. 화면 부품이 Device 를 받으므로 목록 줄에서 떠낸다.</summary>
    public Device ToDevice() => new()
    {
        Id = Id,
        Name = Name,
        Code = DeviceCode ?? string.Empty,
        DeviceType = DeviceType ?? string.Empty,
        BuildingId = BuildingId,
        RoomId = RoomId,
        BuildingName = BuildingName,
        RoomName = RoomName,
        BuildingShortName = BuildingShortName,
        FloorShortName = FloorShortName,
        Status = IsOnline ? "ONLINE" : "OFFLINE",
        LastSeenAt = LastConnectedAt,
    };
}

// ── 통계 ────────────────────────────────────────────────────────

/// <summary>과금 항목 한 줄</summary>
public sealed class BillingItem
{
    public string Id { get; set; } = string.Empty;
    /// <summary>기본료 · 환경부담금 · 시설관리비 등</summary>
    public string Title { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    /// <summary>사용일수를 곱하는 항목인지</summary>
    public bool ApplyPerDay { get; set; }
    public decimal Amount { get; set; }
    public string? Remark { get; set; }
}

/// <summary>고인 한 명의 과금 내역</summary>
public sealed class Billing
{
    public string DeceasedId { get; set; } = string.Empty;
    public string DeceasedName { get; set; } = string.Empty;
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int UseDays { get; set; }
    public List<BillingItem> Items { get; set; } = [];
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
}

/// <summary>빈소 사용 내역 한 줄</summary>
public sealed class RoomUsage
{
    public string Id { get; set; } = string.Empty;
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string? FloorName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public string DeceasedId { get; set; } = string.Empty;
    public string DeceasedName { get; set; } = string.Empty;
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int UseDays { get; set; }
    public decimal BillingAmount { get; set; }
    public bool InUse { get; set; }
}

/// <summary>통계 요약 숫자</summary>
public sealed class StatSummary
{
    public int DeceasedCount { get; set; }
    public int RoomUsageCount { get; set; }
    public int TotalUseDays { get; set; }
    public decimal TotalAmount { get; set; }
}

// ── 음원-건물 배정 ───────────────────────────────────────────────

/// <summary>건물 한 줄. 고른 음원이 이 건물에 배정돼 있는지가 함께 온다.</summary>
public sealed class BuildingMusicMapping
{
    public string BuildingId { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public string? BuildingShortName { get; set; }
    public string? Address { get; set; }
    public int SortOrder { get; set; }
    public bool Mapped { get; set; }
    public string? MappingId { get; set; }
}

// ── 건물-사용자 배정 ─────────────────────────────────────────────

/// <summary>건물-사용자 배정 한 건 (<c>funeralv2Api</c> 의 <c>BuildingUserMappingDto</c> 와 짝이다).</summary>
public sealed class BuildingUserLink
{
    public string Id { get; set; } = string.Empty;
    public string BuildingId { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public string? BuildingShortName { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}

/// <summary>건물-사용자 증분 배정 처리 결과.</summary>
public sealed class BuildingUserBatchResult
{
    public int Added { get; set; }
    public int Removed { get; set; }
}

/// <summary>포털 계정 요약 한 줄 (AuthServer <c>/system/account/list</c>).</summary>
public sealed class PortalAccount
{
    public string Id { get; set; } = string.Empty;
    public string LoginId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CompanyId { get; set; }
    public string? CompanyName { get; set; }
    public string? DeptId { get; set; }
    public string? DeptName { get; set; }
    public List<string> RoleIds { get; set; } = [];
    public List<string> RoleNames { get; set; } = [];
    public List<string> RoleCategories { get; set; } = [];
}

// ── 파일 업로드 ─────────────────────────────────────────────────

/// <summary>FileServer 업로드 결과 한 건 (봉투의 result[0])</summary>
public sealed class UploadedFile
{
    public string? Id { get; set; }
    public string? FileId { get; set; }
    public string? FileName { get; set; }
    public long? FileSize { get; set; }
    public string? ContentType { get; set; }
    /// <summary>내려받기 주소 — 화면이 저장하는 값</summary>
    public string? DownloadUrl { get; set; }
    public string? Url { get; set; }
    /// <summary>영상이면 서버가 즉시 뽑아 주는 썸네일</summary>
    public string? ThumbnailUrl { get; set; }
    public string? ThumbnailFileId { get; set; }

    /// <summary>화면이 저장할 대표 주소. downloadUrl 우선, 없으면 url.</summary>
    public string? BestUrl => string.IsNullOrWhiteSpace(DownloadUrl) ? Url : DownloadUrl;
}

/// <summary>장례 시설 공통 목록 한 줄</summary>
public sealed class Facility
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }

    /// <summary>HOUR · DAY · ONCE</summary>
    public string ChargeUnit { get; set; } = "ONCE";
    public decimal UnitPrice { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }

    /// <summary>이 시설을 지정한 건물 수(읽기 전용)</summary>
    public int BuildingCount { get; set; }
}

/// <summary>건물 하나에서 본 시설 — 지정 여부와 그 건물의 단가</summary>
public sealed class BuildingFacility
{
    public string FacilityId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string ChargeUnit { get; set; } = "ONCE";
    public decimal DefaultPrice { get; set; }

    /// <summary>이 건물에서 따로 정한 단가. 비우면 기본 단가.</summary>
    public decimal? UnitPrice { get; set; }
    public decimal EffectivePrice { get; set; }
    public int SortOrder { get; set; }
    public bool Assigned { get; set; }
    public string? Remark { get; set; }
}

/// <summary>과금 단위 이름. 세 화면(시설 · 건물별 시설 · 고인 등록)이 같은 말을 쓰게 한 곳에 둔다.</summary>
public static class FacilityChargeUnits
{
    public sealed record Option(string Code, string Name);

    public static readonly IReadOnlyList<Option> All =
    [
        new("ONCE", "1회"),
        new("DAY", "일"),
        new("HOUR", "시간"),
    ];

    public static string NameOf(string? code) => All.FirstOrDefault(o => o.Code == code)?.Name ?? code ?? string.Empty;
}
