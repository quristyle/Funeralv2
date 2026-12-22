using funeralv2Api.DTOs;

namespace funeralv2Api.Services;

/// <summary>
/// 장비 관리 서비스 인터페이스
/// </summary>
public interface IDeviceService
{
    /// <summary>장비 전체 목록 조회</summary>
    Task<List<DeviceDto>> GetAllAsync();

    /// <summary>필터 기반 장비 목록 조회 (회사, 건물, 층, 호실)</summary>
    Task<List<DeviceDto>> GetByFilterAsync(string? companyId, string? buildingId, string? floorId, string? roomId);

    /// <summary>단일 장비 상세 조회</summary>
    Task<DeviceDto?> GetByIdAsync(string id);

    /// <summary>장비 생성</summary>
    Task<DeviceDto> CreateAsync(DeviceCreateDto item);

    /// <summary>장비 수정</summary>
    Task<DeviceDto?> UpdateAsync(string id, DeviceUpdateDto item);

    /// <summary>장비 삭제</summary>
    Task<bool> DeleteAsync(string id);

    /// <summary>장비 코드로 조회</summary>
    Task<DeviceDto?> GetByCodeAsync(string code);

    /// <summary>장비 상태 및 마지막 확인 시간 업데이트</summary>
    Task<bool> UpdateStatusAsync(string deviceCode, string status, string? ipAddress = null, string? macAddress = null, string? publicIpAddress = null);

    /// <summary>
    /// 플레이어가 보고한 실행 환경을 장비 줄에 남긴다. platform 이 null 이면 허브 접속의 User-Agent 로 가르고,
    /// 그것으로도 모르면 그 칸은 그대로 둔다(버전만 보내는 옛 플레이어).
    /// </summary>
    Task<bool> UpdatePlayerRuntimeAsync(string deviceCode, string? platform, string? version, string? runtime, string? userAgent = null);
}
