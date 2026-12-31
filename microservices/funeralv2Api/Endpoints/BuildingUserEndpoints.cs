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

        // 활성 건물-사용자 배정 목록. 관리자는 전체, 그 밖은 자기가 다루는 건물의 배정만이다.
        group.MapGet("/list", async (
            UserContext? user,
            [FromServices] IBuildingUserService service,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var all = await service.GetAllAsync(ct);
            if (user.SeesAllBuildings)
            {
                return Results.Ok(all);
            }

            var scope = (await service.GetBuildingIdsInScopeAsync(user, ct)).ToHashSet(StringComparer.Ordinal);
            return Results.Ok(all.Where(link => scope.Contains(link.BuildingId)).ToList());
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

            if (!await InScopeAsync(user, [buildingId], service, ct))
            {
                return OutOfScope<List<BuildingUserMappingDto>>();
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

            // 통째로 갈아 끼우는 길이라 범위 밖 건물의 배정까지 지운다 — 모든 건물을 보는 관리자만 쓴다.
            if (!user.SeesAllBuildings)
            {
                return OutOfScope<List<BuildingUserMappingDto>>();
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

            var touched = !string.IsNullOrWhiteSpace(dto.BuildingId)
                ? new[] { dto.BuildingId! }
                : (dto.Add ?? []).Concat(dto.Remove ?? []);
            if (!await InScopeAsync(user, touched, service, ct))
            {
                return OutOfScope<BuildingUserBatchResultDto>();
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

    /// <summary>건드리려는 건물이 모두 이 사람이 다루는 범위 안인가. 관리자는 언제나 참이다.</summary>
    private static async Task<bool> InScopeAsync(
        UserContext user, IEnumerable<string> buildingIds, IBuildingUserService service, CancellationToken ct)
    {
        if (user.SeesAllBuildings)
        {
            return true;
        }

        var wanted = buildingIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .ToList();
        if (wanted.Count == 0)
        {
            return true;
        }

        var scope = (await service.GetBuildingIdsInScopeAsync(user, ct)).ToHashSet(StringComparer.Ordinal);
        return wanted.All(scope.Contains);
    }

    private static IResult OutOfScope<T>() => Results.Json(
        ApiResponse<T>.Fail("관리하는 건물만 배정할 수 있습니다.", "ERR_FORBIDDEN"),
        statusCode: StatusCodes.Status403Forbidden);
}
