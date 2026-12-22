using System.Collections.Generic;
using System.Threading.Tasks;
using funeralv2Api.DTOs;

namespace funeralv2Api.Services;

/// <summary>
/// 고인 관리 서비스 인터페이스
/// </summary>
public interface IDeceasedService
{
    /// <summary>
    /// 고인 목록 조회 (필터링 가능)
    /// </summary>
    Task<List<DeceasedDto>> GetDeceasedListAsync(DeceasedSearchDto searchDto);

    /// <summary>
    /// 고인 등록. 상태가 허용 값이 아니거나 호실 배정이 불가하면 InvalidOperationException 을 던진다.
    /// </summary>
    Task<DeceasedDto> CreateDeceasedAsync(DeceasedCreateDto dto, string? actor = null);

    /// <summary>
    /// 고인 정보 수정. 상태가 허용 값이 아니거나 호실 배정이 불가하면 InvalidOperationException 을 던진다.
    /// </summary>
    Task<DeceasedDto?> UpdateDeceasedAsync(string id, DeceasedUpdateDto dto, string? actor = null);

    /// <summary>고인 삭제 (Soft Delete)</summary>
    Task<bool> DeleteDeceasedAsync(string id, string? actor = null);

    /// <summary>
    /// 고인 종합 상세 정보 조회
    /// </summary>
    Task<DeceasedDetailDto?> GetDeceasedDetailAsync(string id);

    /// <summary>
    /// 고인 종합 상세 정보 저장 및 일괄 갱신. RoomId 가 지금 배정과 다르면 호실을 옮긴다(비어 있으면 그대로 둔다).
    /// </summary>
    Task<DeceasedDetailDto?> SaveDeceasedDetailAsync(string id, DeceasedDetailDto dto, string? actor = null);

    /// <summary>
    /// 고인의 대상(또는 마지막) 호실에 현재 입실 중인 다른 고인이 있는지 조회한다.
    /// </summary>
    Task<DeceasedStatusConflictDto?> CheckRoomConflictAsync(string deceasedId, string? roomId = null);

    /// <summary>
    /// 고인의 장례 상태를 변경한다. 진행 중으로 복구할 때 같은 호실에 입실 중인 다른 고인이 있고
    /// <see cref="DeceasedStatusChangeDto.DepartExistingOccupant"/> 가 거짓이면 충돌 정보를 돌려준다.
    /// </summary>
    Task<DeceasedStatusChangeResultDto?> ChangeStatusAsync(string deceasedId, DeceasedStatusChangeDto dto, string? actor = null);

    /// <summary>
    /// 고인 변경 — 기존 고인을 출상 처리하고 새 고인을 같은 트랜잭션으로 등록·배정한다.
    /// 기존 고인이 없으면 null, 이미 출상했거나 대상 호실이 배정 불가하면 InvalidOperationException 을 던진다.
    /// </summary>
    Task<DeceasedDetailDto?> ReplaceDeceasedAsync(string departingDeceasedId, DeceasedDetailDto dto, string? actor = null);

    /// <summary>
    /// 영정사진 보관함과 대표 사진만 바꾼다. 붙은 호실의 장비에 알린다.
    /// </summary>
    Task<bool> SetPortraitAsync(string id, DeceasedPortraitDto dto, string? actor);

    /// <summary>
    /// 호실 ID로 현재 배정된 고인의 종합 상세 정보 조회
    /// </summary>
    Task<DeceasedDetailDto?> GetDeceasedDetailByDeviceCodeAsync(string deviceCode);

    /// <summary>
    /// 장비코드로 입구 안내용 호실 및 고인 상세 정보 목록 조회
    /// </summary>
    Task<List<EntranceGuideRoomDto>> GetEntranceGuideRoomsByDeviceCodeAsync(string deviceCode);

    /// <summary>
    /// 장비코드를 이용해 키오스크용 건물 전체 호실 및 이미지 리스트 조회
    /// </summary>
    Task<KioskGuideResponseDto> GetKioskRoomsByDeviceCodeAsync(string deviceCode);

    /// <summary>
    /// 고인의 호실 이동 — 배정만 바꾸고 인적 사항은 건드리지 않는다. 대상 호실이 배정 불가하면 InvalidOperationException 을 던진다.
    /// <paramref name="sameBuildingOnly"/> 가 참이면 현재 배정된 호실과 같은 건물의 빈 호실로만 이동한다.
    /// <paramref name="fromRoomId"/> 를 주면 그 호실의 배정만 옮긴다 — 여러 호실에 함께 모신 고인의 나머지 호실은 그대로다.
    /// </summary>
    Task<bool> MoveRoomAsync(string deceasedId, string newRoomId, string? actor = null, bool sameBuildingOnly = false, string? fromRoomId = null);

    /// <summary>
    /// 진행 중인 고인을 같은 건물의 빈 호실에 <b>함께</b> 모신다 — 지금 호실의 배정은 그대로 두고 배정을 하나 더 연다.
    /// 대상 호실이 배정 불가하거나 다른 건물이면 InvalidOperationException.
    /// </summary>
    Task<bool> LinkRoomAsync(string deceasedId, string roomId, string? actor = null);

    /// <summary>
    /// 함께 모신 호실 하나에서 고인을 뗀다. 모셔진 호실이 하나뿐이면 InvalidOperationException — 그것은 출상이다.
    /// </summary>
    Task<bool> UnlinkRoomAsync(string deceasedId, string roomId, string? actor = null);

    /// <summary>
    /// 고인의 출상 처리 — 상태를 출상 완료로 바꾸고 활성 배정을 끝낸다. 인적 사항은 건드리지 않는다(전체 PUT 이면 목록 DTO 에 없는 칸이 지워진다).
    /// </summary>
    Task<bool> DepartAsync(string deceasedId, string? actor = null);

    /// <summary>
    /// 고인의 출상 취소. 되돌아갈 호실에 다른 고인이 입실 중이면 InvalidOperationException 을 던진다.
    /// <paramref name="roomId"/> 를 주면 그 호실의 배정을 되살린다(빈소현황의 호실 카드). 없으면 가장 늦게 끝난 배정이다.
    /// </summary>
    Task<bool> CancelDepartureAsync(string deceasedId, string? actor = null, string? roomId = null);
}
