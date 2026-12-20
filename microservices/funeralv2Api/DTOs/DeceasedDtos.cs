using System;
using System.Collections.Generic;

namespace funeralv2Api.DTOs;

/// <summary>
/// 고인 검색 필터 조건 DTO
/// </summary>
public class DeceasedSearchDto
{
    public string? CompanyId { get; set; }
    public string? BuildingId { get; set; }
    public string? FloorId { get; set; }
    public string? RoomId { get; set; }
    public string? Name { get; set; }
    public string? Gender { get; set; }
    public int? MinAge { get; set; }
    public int? MaxAge { get; set; }
    public string? Religion { get; set; }
    public DateTime? RoomEnterStartDate { get; set; }
    public DateTime? RoomEnterEndDate { get; set; }
    public DateTime? FuneralStartDate { get; set; }
    public DateTime? FuneralEndDate { get; set; }
    public string? Status { get; set; }
}

/// <summary>
/// 고인 정보 반환 DTO (기본 목록 조회용)
/// </summary>
public class DeceasedDto
{
    public string Id { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Gender { get; set; } = null!; // MALE, FEMALE
    public int Age { get; set; }
    public string? Religion { get; set; }
    public DateTime DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    public string? BuildingId { get; set; }
    public string? BuildingName { get; set; }
    public string? BuildingShortName { get; set; }
    public string? FloorId { get; set; }
    public string? FloorName { get; set; }
    public string Status { get; set; } = null!; // DeceasedStatus 참고: FUNERAL_IN_PROGRESS · FUNERAL_DEPARTURE_COMPLETED · COMPLETED
    public string? Remark { get; set; }
    public string? Ssn { get; set; }
    public string? CauseOfDeath { get; set; }
    public string? BurialPlot { get; set; }
    public string? MemorialPhotoUrl { get; set; }
    public string? MemorialPhotoFileId { get; set; }
    public string? MemorialEditedPhotoUrl { get; set; }
    public string? MemorialEditedPhotoFileId { get; set; }
    public string? MemorialPhotoGroupId { get; set; }
    public string? FamilyPhotoGroupId { get; set; }
    public string? ChiefMourner { get; set; }
}

/// <summary>
/// 고인 생성 DTO
/// </summary>
public class DeceasedCreateDto
{
    public string Name { get; set; } = null!;
    public string Gender { get; set; } = null!; // MALE, FEMALE
    public int Age { get; set; }
    public string? Religion { get; set; }
    public DateTime DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? RoomId { get; set; }
    public string Status { get; set; } = Entities.DeceasedStatus.InProgress;
    public string? Remark { get; set; }
    public string? Ssn { get; set; }
    public string? CauseOfDeath { get; set; }
    public string? BurialPlot { get; set; }
}

/// <summary>
/// 고인 수정 DTO
/// </summary>
public class DeceasedUpdateDto
{
    public string Name { get; set; } = null!;
    public string Gender { get; set; } = null!; // MALE, FEMALE
    public int Age { get; set; }
    public string? Religion { get; set; }
    public DateTime DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? RoomId { get; set; }
    public string Status { get; set; } = null!;
    public string? Remark { get; set; }
    public string? Ssn { get; set; }
    public string? CauseOfDeath { get; set; }
    public string? BurialPlot { get; set; }
}

/// <summary>
/// 상주 정보 DTO
/// </summary>
public class DeceasedMournerDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = null!;
    public string Relation { get; set; } = null!;
    public string? RelationName { get; set; } // 관계명 추가 (FAM_TYPE 매핑)
    public string Contact { get; set; } = null!;
    public string? Email { get; set; }
    public string? Address { get; set; }
    public bool IsChief { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>
/// 계약자 정보 DTO
/// </summary>
public class DeceasedContractorDto
{
    public string Name { get; set; } = null!;
    public string Contact { get; set; } = null!;
    public string? Relation { get; set; }
    public string? Address { get; set; }
    public string? Remark { get; set; }
    public string? SignatureFileId { get; set; }
}

/// <summary>
/// 담당자 정보 DTO
/// </summary>
public class DeceasedManagerDto
{
    public string? DirectorName { get; set; }
    public string? DirectorContact { get; set; }
    public string? MutualAidCompany { get; set; }
    public string? StaffName { get; set; }
    public string? StaffContact { get; set; }
}

/// <summary>
/// 시설이용 정보 DTO
/// </summary>
public class DeceasedFacilityDto
{
    public string? Id { get; set; }
    public string? FacilityId { get; set; }
    public string FacilityType { get; set; } = null!;
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public double UseHours { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
    public string? Remark { get; set; }
}

/// <summary>
/// 호실지정 정보 DTO
/// </summary>
public class DeceasedRoomDto
{
    public string? Id { get; set; }
    public string RoomId { get; set; } = null!;
    public string? RoomName { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
}

/// <summary>
/// 고인 종합 상세 DTO (조회 및 저장)
/// </summary>
public class DeceasedDetailDto
{
    // 기본정보
    public string Id { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Gender { get; set; } = null!; // MALE, FEMALE
    public int Age { get; set; }
    public string? Religion { get; set; }
    public DateTime DeathDate { get; set; }
    public DateTime? FuneralDate { get; set; }
    public DateTime? BurialDate { get; set; }
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }

    /// <summary>호실이 속한 건물. 읽기 전용 — 시설 사용 탭이 이 건물에 지정된 시설을 고른다(보는 사람이 그 건물을 고를 수 없어도).</summary>
    public string? BuildingId { get; set; }
    public string Status { get; set; } = null!;
    public string? Remark { get; set; }
    public string? Ssn { get; set; }
    public string? CauseOfDeath { get; set; }
    public string? BurialPlot { get; set; }
    public string? MemorialPhotoUrl { get; set; }
    public string? MemorialPhotoFileId { get; set; }
    public string? MemorialEditedPhotoUrl { get; set; }
    public string? MemorialEditedPhotoFileId { get; set; }
    public string? MemorialPhotoGroupId { get; set; }
    public string? FamilyPhotoGroupId { get; set; }
    public List<string> FamilyPhotos { get; set; } = new();
    public string? ChiefMourner { get; set; }

    // 관계 리스트 및 단일 속성들
    public List<DeceasedMournerDto> Mourners { get; set; } = new();
    public DeceasedContractorDto? Contractor { get; set; }
    public DeceasedManagerDto? Manager { get; set; }
    public List<DeceasedFacilityDto> Facilities { get; set; } = new();
    public List<DeceasedRoomDto> Rooms { get; set; } = new();

    // 장비에 설정된 장식 정보
    public List<DeviceRibbonDto> DeviceRibbons { get; set; } = new();

    // 장비에 설정된 글자(텍스트 오버레이) 정보
    public List<DeviceTextOverlayDto> DeviceTextOverlays { get; set; } = new();

    /// <summary>발인·종료 상태의 고인을 진행 중으로 바꾸어 저장할 때, 같은 호실의 기존 입실 고인을 함께 발인 처리할지 여부.</summary>
    public bool DepartExistingOccupant { get; set; }
}

/// <summary>
/// 고인 장례 상태 변경 요청 DTO
/// </summary>
public class DeceasedStatusChangeDto
{
    /// <summary>변경할 상태 (FUNERAL_IN_PROGRESS · FUNERAL_DEPARTURE_COMPLETED · COMPLETED)</summary>
    public string Status { get; set; } = null!;

    /// <summary>배정·복구할 호실 ID. 비어 있으면 고인의 기존(또는 마지막) 호실을 사용한다.</summary>
    public string? RoomId { get; set; }

    /// <summary>같은 호실에 이미 입실 중인 다른 고인이 있을 때, 그 고인을 발인 처리하고 상태를 변경할지 여부.</summary>
    public bool DepartExistingOccupant { get; set; }
}

/// <summary>
/// 고인 상태 변경 시 같은 호실에 이미 입실 중인 고인 정보 DTO
/// </summary>
public class DeceasedStatusConflictDto
{
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string OccupyingDeceasedId { get; set; } = string.Empty;
    public string OccupyingDeceasedName { get; set; } = string.Empty;
}

/// <summary>
/// 고인 상태 변경 결과 DTO
/// </summary>
public class DeceasedStatusChangeResultDto
{
    /// <summary>상태 변경이 반영되었는지 여부. false 이면 Conflict 에 기존 입실 고인 정보가 담긴다.</summary>
    public bool Changed { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? RoomId { get; set; }
    public string? RoomName { get; set; }
    /// <summary>기존 호실 입실 고인을 함께 발인 처리했을 때 그 고인명.</summary>
    public string? DepartedOccupantName { get; set; }
    /// <summary>호실에 다른 고인이 입실 중이어서 사용자 확인이 필요할 때 채워진다.</summary>
    public DeceasedStatusConflictDto? Conflict { get; set; }
}

/// <summary>
/// 입구 안내용 호실 및 고인 상세 정보 DTO
/// </summary>
public class EntranceGuideRoomDto
{
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string FloorName { get; set; } = string.Empty; // 층 안내용
    public int SortOrder { get; set; }
    public DeceasedDetailDto? DeceasedDetail { get; set; }
}

/// <summary>
/// 키오스크용 건물 전체 호실 및 이미지 정보 응답 DTO
/// </summary>
public class KioskGuideResponseDto
{
    public List<EntranceGuideRoomDto> Rooms { get; set; } = new();
    public List<string> BuildingPhotos { get; set; } = new();
    public List<string> ParkingPhotos { get; set; } = new();
}

/// <summary>
/// 영정사진 보관함과 대표 사진만 바꾼다. 고인 화면에서 사진을 올리거나 대표를 고르는 즉시 들어간다 — 묶음 저장을 기다리면 올린 사진이 어느 고인에도 안 이어진 채 남는다.
/// </summary>
public class DeceasedPortraitDto
{
    public string? GroupId { get; set; }
    /// <summary>대표 사진. 비우면 영정사진이 빠진다.</summary>
    public string? FileId { get; set; }
    public string? Url { get; set; }
}
