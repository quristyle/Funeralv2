using Microsoft.AspNetCore.Mvc;
using funeralv2Api.Services;
using funeralv2Api.DTOs;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>
/// 건물 관련 API 엔드포인트 정의
/// </summary>
public static class BuildingEndpoints
{
    public static void MapBuildingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/info").AddApiResponseWrapper();

        // 건물 목록 조회 (회사 필터 적용)
        group.MapGet("/list", async ([FromQuery] string? companyId, [FromServices] IBuildingService buildingService) =>
        {
            return await buildingService.GetBuildingsAsync(companyId);
        })
        .WithName("GetBuildings");

        // 로그인 사용자가 다룰 건물 목록 (하위 메뉴 건물 선택 콤보박스용). 시스템관리자는 배정과 무관하게 모든 건물이다.
        group.MapGet("/mine", async (
            [FromQuery] string? companyId,
            UserContext? user,
            [FromServices] IBuildingService buildingService,
            CancellationToken ct) =>
        {
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var list = user.SeesAllBuildings
                ? await buildingService.GetBuildingsAsync(companyId)
                : await buildingService.GetAssignedBuildingsAsync(user.UserId, companyId, ct);
            return Results.Ok(list);
        })
        .WithName("GetMyBuildings");

        // 건물 상세 조회
        group.MapGet("/{id}", async (string id, [FromServices] IBuildingService buildingService) =>
        {
            var result = await buildingService.GetBuildingByIdAsync(id);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<BuildingDto>.Fail("건물을 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("GetBuildingById");

        // 건물 생성
        group.MapPost("/", async ([FromBody] BuildingCreateDto dto, UserContext? user, [FromServices] IBuildingService buildingService) =>
        {
            try
            {
                return Results.Ok(await buildingService.CreateBuildingAsync(dto, user?.UserId));
            }
            catch (BuildingValidationException ex)
            {
                return Invalid(ex);
            }
        })
        .WithName("CreateBuilding");

        // 건물 수정
        group.MapPut("/{id}", async (string id, [FromBody] BuildingUpdateDto dto, [FromServices] IBuildingService buildingService) =>
        {
            BuildingDto? result;
            try
            {
                result = await buildingService.UpdateBuildingAsync(id, dto);
            }
            catch (BuildingValidationException ex)
            {
                return Invalid(ex);
            }
            if (result == null)
            {
                return Results.NotFound(ApiResponse<BuildingDto>.Fail("수정할 건물을 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("UpdateBuilding");

        // 건물 삭제
        group.MapDelete("/{id}", async (string id, [FromServices] IBuildingService buildingService) =>
        {
            var success = await buildingService.DeleteBuildingAsync(id);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 건물을 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("DeleteBuilding");
    }

    private static IResult Invalid(BuildingValidationException ex)
        => Results.Json(
            ApiResponse<BuildingDto>.Fail(ex.Message, ex.Code),
            statusCode: ex.Code == BuildingValidationException.Duplicate
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest);
}
