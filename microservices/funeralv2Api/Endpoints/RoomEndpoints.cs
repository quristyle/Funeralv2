using Microsoft.AspNetCore.Mvc;
using funeralv2Api.Services;
using funeralv2Api.DTOs;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>
/// 호실 관련 API 엔드포인트 정의
/// </summary>
public static class RoomEndpoints
{
    public static void MapRoomEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/room").AddApiResponseWrapper();

        // 호실 목록 조회 (회사, 건물, 층 필터 적용 — 로그인 사용자에게 할당된 건물 범위만 반환)
        group.MapGet("/list", async (
            [FromQuery] string? companyId,
            [FromQuery] string? buildingId,
            [FromQuery] string? floorId,
            UserContext? user,
            [FromServices] IRoomService roomService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var assignedBuildingIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
            var list = await roomService.GetRoomsAsync(companyId, buildingId, floorId, assignedBuildingIds);
            return Results.Ok(list);
        })
        .WithName("GetRooms");

        // 배정(이동) 가능한 호실 목록 — ACTIVE + 미점유. 빈소현황의 호실 변경이 쓴다.
        group.MapGet("/available", async (
            [FromQuery] string? companyId,
            [FromQuery] string? buildingId,
            [FromQuery] string? excludeRoomId,
            [FromServices] IRoomService roomService) =>
        {
            return await roomService.GetAvailableRoomsAsync(companyId, buildingId, excludeRoomId);
        })
        .WithName("GetAvailableRooms");

        // 호실 상세 조회
        group.MapGet("/{id}", async (string id, [FromServices] IRoomService roomService) =>
        {
            var result = await roomService.GetRoomByIdAsync(id);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<RoomDto>.Fail("호실 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("GetRoomById");

        // 호실 생성
        group.MapPost("/", async (
            [FromBody] RoomCreateDto dto,
            UserContext? user,
            [FromServices] IRoomService roomService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is not null && !string.IsNullOrWhiteSpace(dto.BuildingId))
            {
                var assignedIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
                if (!assignedIds.Contains(dto.BuildingId, StringComparer.Ordinal))
                {
                    return Results.Json(
                        ApiResponse<RoomDto>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            return Results.Ok(await roomService.CreateRoomAsync(dto));
        })
        .WithName("CreateRoom");

        // 호실 수정
        group.MapPut("/{id}", async (
            string id,
            [FromBody] RoomUpdateDto dto,
            UserContext? user,
            [FromServices] IRoomService roomService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is not null && !string.IsNullOrWhiteSpace(dto.BuildingId))
            {
                var assignedIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
                if (!assignedIds.Contains(dto.BuildingId, StringComparer.Ordinal))
                {
                    return Results.Json(
                        ApiResponse<RoomDto>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            var result = await roomService.UpdateRoomAsync(id, dto);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<RoomDto>.Fail("수정할 호실 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("UpdateRoom");

        // 호실 삭제
        group.MapDelete("/{id}", async (string id, [FromServices] IRoomService roomService) =>
        {
            var success = await roomService.DeleteRoomAsync(id);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 호실 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("DeleteRoom");
    }
}
