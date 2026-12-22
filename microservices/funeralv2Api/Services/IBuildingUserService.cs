using funeralv2Api.DTOs;

namespace funeralv2Api.Services;

/// <summary>건물-사용자 다대다 배정 관리 서비스.</summary>
public interface IBuildingUserService
{
    /// <summary>활성 건물-사용자 배정 전체를 돌려준다.</summary>
    Task<List<BuildingUserMappingDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>특정 건물에 배정된 사용자 로그인 아이디 목록.</summary>
    Task<List<string>> GetUserIdsForBuildingAsync(string buildingId, CancellationToken ct = default);

    /// <summary>특정 사용자에게 배정된 건물 아이디 목록.</summary>
    Task<List<string>> GetBuildingIdsForUserAsync(string userId, CancellationToken ct = default);

    /// <summary>로그인 사용자가 다룰 수 있는 건물 아이디. 시스템관리자는 배정과 무관하게 모든 건물이다.</summary>
    Task<List<string>> GetBuildingIdsInScopeAsync(UserContext user, CancellationToken ct = default);

    /// <summary>건물 하나에 배정된 사용자 목록을 통째로 바꾼다. 건물이 없으면 <c>null</c>.</summary>
    Task<List<BuildingUserMappingDto>?> SaveUsersForBuildingAsync(
        string actorUserId, string buildingId, List<string> userIds, CancellationToken ct = default);

    /// <summary>사용자 한 명에게 배정된 건물 목록을 통째로 바꾼다.</summary>
    Task<List<BuildingUserMappingDto>> SaveBuildingsForUserAsync(
        string actorUserId, string userId, List<string> buildingIds, CancellationToken ct = default);

    /// <summary>건물 또는 사용자 한쪽을 기준으로 배정을 증분 추가·해제한다.</summary>
    Task<BuildingUserBatchResultDto> ApplyBatchAsync(
        string actorUserId, BuildingUserBatchDto dto, CancellationToken ct = default);
}
