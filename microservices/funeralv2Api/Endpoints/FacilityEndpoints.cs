using Microsoft.AspNetCore.Mvc;
using funeralv2Api.DTOs;
using funeralv2Api.Services;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>장례 시설 공통 목록 · 건물별 시설 지정 API</summary>
public static class FacilityEndpoints
{
    public static void MapFacilityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/facility").WithTags("Facilities").AddApiResponseWrapper();

        // 공통 시설 목록. activeOnly 면 사용 중인 것만.
        group.MapGet("/list", async (
            [FromQuery] bool? activeOnly,
            [FromServices] IFacilityService service,
            CancellationToken ct) => await service.GetFacilitiesAsync(activeOnly ?? false, ct))
        .WithName("GetFacilities");

        group.MapPost("/", async (
            [FromBody] FacilitySaveDto dto,
            UserContext? user,
            [FromServices] IFacilityService service,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            return await Guard(async () => Results.Ok(await service.CreateAsync(dto, user.UserId, ct)));
        })
        .WithName("CreateFacility");

        group.MapPut("/{id}", async (
            string id,
            [FromBody] FacilitySaveDto dto,
            UserContext? user,
            [FromServices] IFacilityService service,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            return await Guard(async () =>
            {
                var result = await service.UpdateAsync(id, dto, user.UserId, ct);
                return result is null
                    ? Results.NotFound(ApiResponse<FacilityDto>.Fail("시설을 찾을 수 없습니다."))
                    : Results.Ok(result);
            });
        })
        .WithName("UpdateFacility");

        group.MapDelete("/{id}", async (
            string id,
            UserContext? user,
            [FromServices] IFacilityService service,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            return await service.DeleteAsync(id, user.UserId, ct)
                ? Results.Ok(true)
                : Results.NotFound(ApiResponse<bool>.Fail("시설을 찾을 수 없습니다."));
        })
        .WithName("DeleteFacility");

        // 건물 하나에서 본 시설. assignedOnly 면 그 건물에 지정된 사용 중 시설만(고인 등록의 고르개).
        group.MapGet("/building/{buildingId}", async (
            string buildingId,
            [FromQuery] bool? assignedOnly,
            [FromServices] IFacilityService service,
            CancellationToken ct) => await service.GetForBuildingAsync(buildingId, assignedOnly ?? false, ct))
        .WithName("GetFacilitiesForBuilding");

        // 건물의 시설 지정을 통째로 바꾼다.
        group.MapPut("/building/{buildingId}", async (
            string buildingId,
            [FromBody] BuildingFacilitySaveDto dto,
            UserContext? user,
            [FromServices] IFacilityService service,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            return await Guard(async () => Results.Ok(await service.SaveForBuildingAsync(buildingId, dto, user.UserId, ct)));
        })
        .WithName("SaveFacilitiesForBuilding");
    }

    /// <summary>입력이 틀린 것(<see cref="InvalidOperationException"/>)은 400 과 그 문구로 돌려준다.</summary>
    private static async Task<IResult> Guard(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ex.Message, "ERR_VALIDATION"));
        }
    }
}
