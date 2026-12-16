using funeralv2Api.DTOs;

namespace funeralv2Api.Services;

/// <summary>장례 시설 공통 목록과 건물별 지정</summary>
public interface IFacilityService
{
    Task<List<FacilityDto>> GetFacilitiesAsync(bool activeOnly, CancellationToken ct = default);
    Task<FacilityDto> CreateAsync(FacilitySaveDto dto, string? userId, CancellationToken ct = default);
    Task<FacilityDto?> UpdateAsync(string id, FacilitySaveDto dto, string? userId, CancellationToken ct = default);
    Task<bool> DeleteAsync(string id, string? userId, CancellationToken ct = default);

    /// <summary>건물 하나에서 본 시설들. <paramref name="assignedOnly"/> 면 지정된 사용 중 시설만.</summary>
    Task<List<BuildingFacilityDto>> GetForBuildingAsync(string buildingId, bool assignedOnly, CancellationToken ct = default);

    /// <summary>건물의 시설 지정을 통째로 바꾼다.</summary>
    Task<int> SaveForBuildingAsync(string buildingId, BuildingFacilitySaveDto dto, string? userId, CancellationToken ct = default);
}
