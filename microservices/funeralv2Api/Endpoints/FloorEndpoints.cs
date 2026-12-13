using Microsoft.AspNetCore.Mvc;
using funeralv2Api.Services;
using funeralv2Api.DTOs;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>
/// 층 관련 API 엔드포인트 정의
/// </summary>
public static class FloorEndpoints
{
    public static void MapFloorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/floor").AddApiResponseWrapper();

        // 층 목록 조회 (건물 필터 적용)
        group.MapGet("/list", async ([FromQuery] string? buildingId, [FromServices] IFloorService floorService) =>
        {
            return await floorService.GetFloorsAsync(buildingId);
        })
        .WithName("GetFloors");

        // 로그인 사용자에게 할당된 건물의 층 목록 조회 (층 관리 화면 및 필터용)
        group.MapGet("/mine", async (
            [FromQuery] string? buildingId,
            UserContext? user,
            [FromServices] IFloorService floorService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var assignedBuildingIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
            var list = await floorService.GetFloorsAsync(buildingId, assignedBuildingIds);
            return Results.Ok(list);
        })
        .WithName("GetMyFloors");

        // 층 상세 조회
        group.MapGet("/{id}", async (string id, [FromServices] IFloorService floorService) =>
        {
            var result = await floorService.GetFloorByIdAsync(id);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<FloorDto>.Fail("층 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("GetFloorById");

        // 층 생성
        group.MapPost("/", async (
            [FromBody] FloorCreateDto dto,
            UserContext? user,
            [FromServices] IFloorService floorService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is not null && !string.IsNullOrWhiteSpace(dto.BuildingId))
            {
                var assignedIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
                if (!assignedIds.Contains(dto.BuildingId, StringComparer.Ordinal))
                {
                    return Results.Json(
                        ApiResponse<FloorDto>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            return Results.Ok(await floorService.CreateFloorAsync(dto));
        })
        .WithName("CreateFloor");

        // 층 수정
        group.MapPut("/{id}", async (
            string id,
            [FromBody] FloorUpdateDto dto,
            UserContext? user,
            [FromServices] IFloorService floorService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is not null)
            {
                var existing = await floorService.GetFloorByIdAsync(id);
                if (existing is null)
                {
                    return Results.NotFound(ApiResponse<FloorDto>.Fail("수정할 층 정보를 찾을 수 없습니다."));
                }

                var assignedIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
                if (!assignedIds.Contains(existing.BuildingId, StringComparer.Ordinal))
                {
                    return Results.Json(
                        ApiResponse<FloorDto>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            var result = await floorService.UpdateFloorAsync(id, dto);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<FloorDto>.Fail("수정할 층 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("UpdateFloor");

        // 층 삭제
        group.MapDelete("/{id}", async (
            string id,
            UserContext? user,
            [FromServices] IFloorService floorService,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is not null)
            {
                var existing = await floorService.GetFloorByIdAsync(id);
                if (existing is null)
                {
                    return Results.NotFound(ApiResponse<bool>.Fail("삭제할 층 정보를 찾을 수 없습니다."));
                }

                var assignedIds = await buildingUserService.GetBuildingIdsForUserAsync(user.UserId, ct);
                if (!assignedIds.Contains(existing.BuildingId, StringComparer.Ordinal))
                {
                    return Results.Json(
                        ApiResponse<bool>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            var success = await floorService.DeleteFloorAsync(id);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 층 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("DeleteFloor");
    }
}
