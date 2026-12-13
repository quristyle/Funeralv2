using Microsoft.AspNetCore.Mvc;
using funeralv2Api.DTOs;
using funeralv2Api.Services;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>건물별 사용자 / 사용자별 건물 배정 API 엔드포인트.</summary>
public static class BuildingUserEndpoints
{
    public static void MapBuildingUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/user").WithTags("BuildingUsers").AddApiResponseWrapper();

        // 전체 활성 건물-사용자 배정 목록
        group.MapGet("/list", async (
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            return await service.GetAllAsync(ct);
        })
        .WithName("GetBuildingUsers");

        // 현재 로그인한 사용자에게 배정된 건물 아이디 목록
        group.MapGet("/mine", async (
            UserContext? user,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var buildingIds = await service.GetBuildingIdsForUserAsync(user.UserId, ct);
            return Results.Ok(buildingIds);
        })
        .WithName("GetMyAssignedBuildings");

        // 특정 건물에 배정된 사용자 아이디 목록
        group.MapGet("/building/{buildingId}", async (
            string buildingId,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            return await service.GetUserIdsForBuildingAsync(buildingId, ct);
        })
        .WithName("GetUsersForBuilding");

        // 특정 건물에 배정할 사용자 목록 일괄 저장
        group.MapPut("/building/{buildingId}", async (
            string buildingId,
            [FromBody] BuildingUserSaveByBuildingDto dto,
            UserContext? user,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var result = await service.SaveUsersForBuildingAsync(user.UserId, buildingId, dto.UserIds, ct);
            if (result is null)
            {
                return Results.NotFound(ApiResponse<List<BuildingUserMappingDto>>.Fail("건물을 찾을 수 없습니다."));
            }

            return Results.Ok(result);
        })
        .WithName("SaveUsersForBuilding");

        // 특정 사용자에게 배정된 건물 아이디 목록
        group.MapGet("/user/{userId}", async (
            string userId,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            return await service.GetBuildingIdsForUserAsync(userId, ct);
        })
        .WithName("GetBuildingsForUser");

        // 특정 사용자에게 배정할 건물 목록 일괄 저장
        group.MapPut("/user/{userId}", async (
            string userId,
            [FromBody] BuildingUserSaveByUserDto dto,
            UserContext? user,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Results.BadRequest(ApiResponse<List<BuildingUserMappingDto>>.Fail("사용자 아이디가 비어 있습니다."));
            }

            var result = await service.SaveBuildingsForUserAsync(user.UserId, userId, dto.BuildingIds, ct);
            return Results.Ok(result);
        })
        .WithName("SaveBuildingsForUser");

        // 건물 또는 사용자 한쪽 기준 증분 배정 추가·해제
        group.MapPost("/batch", async (
            [FromBody] BuildingUserBatchDto dto,
            UserContext? user,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            try
            {
                var result = await service.ApplyBatchAsync(user.UserId, dto, ct);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ApiResponse<BuildingUserBatchResultDto>.Fail(ex.Message));
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(ApiResponse<BuildingUserBatchResultDto>.Fail(ex.Message));
            }
        })
        .WithName("ApplyBuildingUserBatch");
    }
}
