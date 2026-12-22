using Microsoft.AspNetCore.Mvc;
using funeralv2Api.Services;
using funeralv2Api.DTOs;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>
/// 고인 정보 관리 API 엔드포인트 정의
/// </summary>
public static class DeceasedEndpoints
{
    public static void MapDeceasedEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/deceased").AddApiResponseWrapper();

        // 고인 목록 조회 (필터링 조건 수용)
        group.MapGet("/list", async ([AsParameters] DeceasedSearchDto searchDto, [FromServices] IDeceasedService service) =>
        {
            return await service.GetDeceasedListAsync(searchDto);
        })
        .WithName("GetDeceasedList");

        // 고인 등록
        // 상태·호실 배정 검증에 걸리면 400 으로 사유를 돌려준다 (D-RS1 · D-RS6).
        group.MapPost("/", async ([FromBody] DeceasedCreateDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            try
            {
                return Results.Ok(await service.CreateDeceasedAsync(dto, user?.UserId));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<DeceasedDto>.Fail(ex.Message));
            }
        })
        .WithName("CreateDeceased");

        // 고인 정보 수정
        group.MapPut("/{id}", async (string id, [FromBody] DeceasedUpdateDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            try
            {
                var result = await service.UpdateDeceasedAsync(id, dto, user?.UserId);
                if (result == null)
                {
                    return Results.NotFound(ApiResponse<DeceasedDto>.Fail("수정할 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<DeceasedDto>.Fail(ex.Message));
            }
        })
        .WithName("UpdateDeceased");

        // 고인 삭제
        group.MapDelete("/{id}", async (string id, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            var success = await service.DeleteDeceasedAsync(id, user?.UserId);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 고인 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("DeleteDeceased");

        // 고인 종합 상세 정보 조회
        group.MapGet("/{id}/detail", async (string id, [FromServices] IDeceasedService service) =>
        {
            var result = await service.GetDeceasedDetailAsync(id);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<DeceasedDetailDto>.Fail("해당 고인의 상세 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("GetDeceasedDetail");

        // 장비 코드로 고인 상세 조회. [익명 라우트] 로그인 없이 통과하므로 표출용 투영만 내려보낸다.
        // 열쇠가 추측 가능한 장비 코드 하나뿐이라 개인정보는 빼고 — AnonymousDisplayProjection 참고.
        group.MapGet("/deviceCode/{deviceCode}", async (string deviceCode, [FromServices] IDeceasedService service) =>
        {
            var result = await service.GetDeceasedDetailByDeviceCodeAsync(deviceCode);
            if (result == null)
            {
                // 데이터가 없는 것을 오류가 아닌 정상 응답(null)으로 처리
                return Results.Ok(ApiResponse<DeceasedDetailDto?>.Ok(null, "해당 호실에 배정된 고인 정보가 없습니다."));
            }
            return Results.Ok(result.ToAnonymousDisplay());
        })
        .WithName("GetDeceasedDetailByDeviceCode");

        // 장비코드로 입구 안내용 호실 및 고인 종합 상세 정보 목록 조회
        // [익명 라우트] 위와 같다.
        group.MapGet("/guide/deviceCode/{deviceCode}", async (string deviceCode, [FromServices] IDeceasedService service) =>
        {
            var result = await service.GetEntranceGuideRoomsByDeviceCodeAsync(deviceCode);
            return Results.Ok(result.ToAnonymousDisplay());
        })
        .WithName("GetEntranceGuideRoomsByDeviceCode");

        // 장비코드로 키오스크용 건물 전체 호실 및 고인 종합 상세 정보 목록 조회
        // [익명 라우트] 위와 같다.
        group.MapGet("/kiosk/deviceCode/{deviceCode}", async (string deviceCode, [FromServices] IDeceasedService service) =>
        {
            var result = await service.GetKioskRoomsByDeviceCodeAsync(deviceCode);
            return Results.Ok(result.ToAnonymousDisplay());
        })
        .WithName("GetKioskRoomsByDeviceCode");

        // 고인 종합 상세 정보 저장
        group.MapPut("/{id}/detail", async (string id, [FromBody] DeceasedDetailDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            try
            {
                var result = await service.SaveDeceasedDetailAsync(id, dto, user?.UserId);
                if (result == null)
                {
                    return Results.NotFound(ApiResponse<DeceasedDetailDto>.Fail("저장할 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<DeceasedDetailDto>.Fail(ex.Message));
            }
        })
        .WithName("SaveDeceasedDetail");

        // 고인 종합 상세 정보 저장 (신규 등록 시 ID가 없을 때)
        group.MapPut("/detail", async ([FromBody] DeceasedDetailDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            try
            {
                var result = await service.SaveDeceasedDetailAsync(string.Empty, dto, user?.UserId);
                if (result == null)
                {
                    return Results.NotFound(ApiResponse<DeceasedDetailDto>.Fail("저장할 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<DeceasedDetailDto>.Fail(ex.Message));
            }
        })
        .WithName("SaveDeceasedDetailNew");

        // 고인 상태 변경 전 같은 호실의 입실 중인 다른 고인 확인
        group.MapGet("/{id}/room-conflict", async (string id, [FromQuery] string? roomId, [FromServices] IDeceasedService service) =>
        {
            var conflict = await service.CheckRoomConflictAsync(id, roomId);
            return Results.Ok(ApiResponse<DeceasedStatusConflictDto?>.Ok(conflict));
        })
        .WithName("CheckDeceasedRoomConflict");

        // 고인 장례 상태 변경 — 발인·종료 고인을 진행 중으로 바꿀 때 같은 호실에 입실 중인 고인이 있으면 충돌 정보를 돌려준다.
        group.MapPut("/{id}/status", async (string id, [FromBody] DeceasedStatusChangeDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            try
            {
                var result = await service.ChangeStatusAsync(id, dto, user?.UserId);
                if (result == null)
                {
                    return Results.NotFound(ApiResponse<DeceasedStatusChangeResultDto>.Fail("상태를 변경할 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<DeceasedStatusChangeResultDto>.Fail(ex.Message));
            }
        })
        .WithName("ChangeDeceasedStatus");

        // 고인 변경 — 기존 고인을 출상 처리하고 새 고인을 같은 트랜잭션으로 등록·배정한다.
        group.MapPut("/{id}/replace", async (string id, [FromBody] DeceasedDetailDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            try
            {
                var result = await service.ReplaceDeceasedAsync(id, dto, user?.UserId);
                if (result == null)
                {
                    return Results.NotFound(ApiResponse<DeceasedDetailDto>.Fail("변경할 기존 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<DeceasedDetailDto>.Fail(ex.Message));
            }
        })
        .WithName("ReplaceDeceased");

        // 영정사진 보관함 · 대표 사진
        group.MapPut("/{id}/portrait", async (string id, [FromBody] DeceasedPortraitDto dto, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            var ok = await service.SetPortraitAsync(id, dto, user?.UserId);
            return ok
                ? Results.Ok(true)
                : Results.NotFound(ApiResponse<bool>.Fail("고인 정보를 찾을 수 없습니다."));
        })
        .WithName("SetDeceasedPortrait");

        // 고인 호실 이동 — 배정만 바꾼다. 대상 호실 검증에 걸리면 400.
        // fromRoomId 를 주면 그 호실의 배정만 옮긴다(여러 호실에 함께 모신 고인).
        group.MapPut("/{id}/room", async (string id, [FromQuery] string roomId, [FromQuery] bool? sameBuildingOnly, [FromQuery] string? fromRoomId, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                return Results.BadRequest(ApiResponse<bool>.Fail("옮길 호실을 지정해야 합니다."));
            }

            try
            {
                var success = await service.MoveRoomAsync(id, roomId, user?.UserId, sameBuildingOnly ?? false, fromRoomId);
                if (!success)
                {
                    return Results.NotFound(ApiResponse<bool>.Fail("호실을 옮길 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(true);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail(ex.Message));
            }
        })
        .WithName("MoveDeceasedRoom");

        // 같은 건물의 빈 호실에 함께 모신다 — 지금 호실은 그대로 두고 배정을 하나 더 연다.
        group.MapPut("/{id}/room/link", async (string id, [FromQuery] string roomId, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                return Results.BadRequest(ApiResponse<bool>.Fail("함께 모실 호실을 지정해야 합니다."));
            }

            try
            {
                var success = await service.LinkRoomAsync(id, roomId, user?.UserId);
                return success
                    ? Results.Ok(true)
                    : Results.NotFound(ApiResponse<bool>.Fail("고인 정보를 찾을 수 없습니다."));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail(ex.Message));
            }
        })
        .WithName("LinkDeceasedRoom");

        // 함께 모신 호실 하나에서만 고인을 뗀다. 하나뿐이면 400 — 그것은 출상이다.
        group.MapPut("/{id}/room/unlink", async (string id, [FromQuery] string roomId, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                return Results.BadRequest(ApiResponse<bool>.Fail("연결을 끊을 호실을 지정해야 합니다."));
            }

            try
            {
                var success = await service.UnlinkRoomAsync(id, roomId, user?.UserId);
                return success
                    ? Results.Ok(true)
                    : Results.NotFound(ApiResponse<bool>.Fail("고인 정보를 찾을 수 없습니다."));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail(ex.Message));
            }
        })
        .WithName("UnlinkDeceasedRoom");

        // 고인 출상 처리 — 상태 전환과 배정 해제만 한다. 전체 PUT 을 쓰지 않는 까닭: 목록 DTO 에 없는 칸이 지워진다.
        group.MapPut("/{id}/depart", async (string id, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            var success = await service.DepartAsync(id, user?.UserId);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("출상 처리할 고인 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("Depart");

        // 고인 출상 취소 처리 — 되돌아갈 호실에 다른 고인이 있으면 400.
        // 출상 취소는 관리자 역할만.
        group.MapPut("/{id}/cancel-departure", async (string id, [FromQuery] string? roomId, [FromServices] IDeceasedService service, UserContext? user) =>
        {
            if (user is null || !user.CanControlDevices)
            {
                return Results.Json(
                    ApiResponse<bool>.Fail("출상 취소 권한이 없습니다.", "ERR_FORBIDDEN"),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            try
            {
                var success = await service.CancelDepartureAsync(id, user?.UserId, roomId);
                if (!success)
                {
                    return Results.NotFound(ApiResponse<bool>.Fail("출상 취소할 고인 정보를 찾을 수 없습니다."));
                }
                return Results.Ok(true);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail(ex.Message));
            }
        })
        .WithName("CancelDeparture");
    }
}
