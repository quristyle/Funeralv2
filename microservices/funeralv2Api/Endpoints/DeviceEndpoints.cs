using Microsoft.AspNetCore.Mvc;
using funeralv2Api.Services;
using funeralv2Api.Hubs;
using funeralv2Api.DTOs;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>
/// 장비 관련 API 엔드포인트 정의
/// </summary>
public static class DeviceEndpoints
{
    public static void MapDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/device").WithTags("Devices").AddApiResponseWrapper();

        // 장비 목록 조회 (회사, 건물, 층, 호실 필터 적용)
        group.MapGet("/list", async (
            [FromQuery] string? companyId,
            [FromQuery] string? buildingId,
            [FromQuery] string? floorId,
            [FromQuery] string? roomId,
            UserContext? user,
            [FromServices] IDeviceService service,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            var result = string.IsNullOrEmpty(companyId) && string.IsNullOrEmpty(buildingId) && string.IsNullOrEmpty(floorId) && string.IsNullOrEmpty(roomId)
                ? await service.GetAllAsync()
                : await service.GetByFilterAsync(companyId, buildingId, floorId, roomId);

            if (user is null)
            {
                return Results.Ok(result);
            }

            var assignedIds = await buildingUserService.GetBuildingIdsInScopeAsync(user, ct);
            return Results.Ok(result.Where(d => IsVisible(d, assignedIds)).ToList());

        }).WithName("GetDevices");

        // 장비 상세 조회
        group.MapGet("/{id}", async (
            string id,
            UserContext? user,
            [FromServices] IDeviceService service,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<DeviceDto>.Fail("장비 정보를 찾을 수 없습니다."));
            }

            if (!await CanSeeAsync(user, result, buildingUserService, ct))
            {
                return Forbidden<DeviceDto>();
            }

            return Results.Ok(result);
        }).WithName("GetDeviceById");

        // 장비 코드로 상세 조회. [익명 라우트] 로그인 없이 통과하므로 표출과 무관한 망 정보는 내려보내지 않는다(AnonymousDisplayProjection).
        // 포털 장비 관리 화면은 이 경로를 쓰지 않는다(id 로 조회).
        group.MapGet("/code/{code}", async (string code, [FromServices] IDeviceService service) =>
        {
            var result = await service.GetByCodeAsync(code);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<DeviceDto>.Fail("장비 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result.ToAnonymousDisplay());
        }).WithName("GetDeviceByCode");

        // 장비 생성
        group.MapPost("/", async (
            [FromBody] DeviceCreateDto dto,
            UserContext? user,
            [FromServices] IDeviceService service,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            if (user is not null && !string.IsNullOrWhiteSpace(dto.BuildingId))
            {
                var assignedIds = await buildingUserService.GetBuildingIdsInScopeAsync(user, ct);
                if (!assignedIds.Contains(dto.BuildingId, StringComparer.Ordinal))
                {
                    return Results.Json(
                        ApiResponse<DeviceDto>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            try
            {
                var newDevice = await service.CreateAsync(dto);
                return Results.Ok(newDevice);
            }
            catch (DeviceRegistrationException ex)
            {
                return Results.Json(
                    ApiResponse<DeviceDto>.Fail(ex.Message, ex.Code),
                    statusCode: ex.Code == DeviceRegistrationException.Duplicate
                        ? StatusCodes.Status409Conflict
                        : StatusCodes.Status400BadRequest);
            }
        }).WithName("CreateDevice");

        // 장비 수정
        group.MapPut("/{id}", async (
            string id,
            [FromBody] DeviceUpdateDto dto,
            UserContext? user,
            [FromServices] IDeviceService service,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            var current = await service.GetByIdAsync(id);
            if (current is null)
            {
                return Results.NotFound(ApiResponse<DeviceDto>.Fail("수정할 장비 정보를 찾을 수 없습니다."));
            }

            if (!await CanSeeAsync(user, current, buildingUserService, ct))
            {
                return Forbidden<DeviceDto>();
            }

            if (user is not null && !string.IsNullOrWhiteSpace(dto.BuildingId))
            {
                if (!string.Equals(current.BuildingId, dto.BuildingId, StringComparison.Ordinal))
                {
                    var assignedIds = await buildingUserService.GetBuildingIdsInScopeAsync(user, ct);
                    if (!assignedIds.Contains(dto.BuildingId, StringComparer.Ordinal))
                    {
                        return Results.Json(
                            ApiResponse<DeviceDto>.Fail("할당된 건물만 사용할 수 있습니다.", "ERR_FORBIDDEN"),
                            statusCode: StatusCodes.Status403Forbidden);
                    }
                }
            }

            var updatedDevice = await service.UpdateAsync(id, dto);
            if (updatedDevice == null)
            {
                return Results.NotFound(ApiResponse<DeviceDto>.Fail("수정할 장비 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(updatedDevice);
        }).WithName("UpdateDevice");

        // 장비 삭제
        group.MapDelete("/{id}", async (
            string id,
            UserContext? user,
            [FromServices] IDeviceService service,
            [FromServices] IBuildingUserService buildingUserService,
            CancellationToken ct) =>
        {
            var existing = await service.GetByIdAsync(id);
            if (existing is not null && !await CanSeeAsync(user, existing, buildingUserService, ct))
            {
                return Forbidden<bool>();
            }

            var success = await service.DeleteAsync(id);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 장비 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(success);
        }).WithName("DeleteDevice");

        // 장비 상태 직접 업데이트 (기기코드 기준)
        group.MapPut("/status/{code}", async (
            string code,
            [FromQuery] string status,
            [FromServices] IDeviceService service) =>
        {
            var success = await service.UpdateStatusAsync(code, status);
            return Results.Ok(ApiResponse<bool>.Ok(success));
        }).WithName("UpdateDeviceStatus");

        // 원격 모니터 전원 제어(기기코드 기준). DB 에 저장하지 않는 즉시 실행 명령이라 SignalR 연결이 있어야 전달된다.
        // 오프라인이면 전달되지 않으므로 그 사실을 응답으로 알린다.
        group.MapPost("/screen-power/{code}", async (
            string code,
            [FromQuery] string state,
            [FromServices] IDeviceService service,
            [FromServices] IDeviceHubSender hubSender,
            [FromServices] IBuildingUserService buildingUserService,
            UserContext? user,
            CancellationToken ct) =>
        {
            // 장비 제어는 관리자 역할만 (47번 문서 D-RS4).
            if (user is null || !user.CanControlDevices)
            {
                return Results.Json(
                    ApiResponse<bool>.Fail("장비 제어 권한이 없습니다.", "ERR_FORBIDDEN"),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var normalized = (state ?? string.Empty).Trim().ToUpperInvariant();
            if (normalized != "ON" && normalized != "OFF")
            {
                return Results.BadRequest(
                    ApiResponse<bool>.Fail("state 는 ON 또는 OFF 여야 합니다.", "ERR_INVALID_STATE"));
            }

            // SignalR 그룹 전송은 수신자가 없어도 성공하므로, 대상 장비의 존재와 접속 상태를 먼저 확인한다.
            var device = await service.GetByCodeAsync(code);
            if (device == null)
            {
                return Results.NotFound(
                    ApiResponse<bool>.Fail($"장비를 찾을 수 없습니다: {code}", "ERR_DEVICE_NOT_FOUND"));
            }

            if (!await CanSeeAsync(user, device, buildingUserService, ct))
            {
                return Forbidden<bool>();
            }

            // DB 의 status 는 서버 재기동 뒤에도 ONLINE 으로 남으므로 실제 SignalR 연결 여부로 판단한다.
            if (!DeviceHub.IsDeviceConnected(code))
            {
                return Results.Ok(
                    ApiResponse<bool>.Fail(
                        "장비가 실시간 연결되어 있지 않아 명령이 전달되지 않았습니다. 잠시 후 다시 시도해 주세요.",
                        "ERR_DEVICE_OFFLINE"));
            }

            await hubSender.SendScreenPowerAsync(code, normalized == "ON");
            return Results.Ok(ApiResponse<bool>.Ok(true));
        }).WithName("SetDeviceScreenPower");

        // 플레이어 앱 재시작(OS 재부팅이 아님). 리눅스는 systemd Restart=always 가, 안드로이드는 키오스크 런처가 되살릴 때만 유효하다.
        // screen-power 와 같은 즉시 실행 명령 규칙을 따른다.
        group.MapPost("/app-restart/{code}", async (
            string code,
            [FromServices] IDeviceService service,
            [FromServices] IDeviceHubSender hubSender,
            [FromServices] IBuildingUserService buildingUserService,
            UserContext? user,
            CancellationToken ct) =>
        {
            if (user is null || !user.CanControlDevices)
            {
                return Results.Json(
                    ApiResponse<bool>.Fail("장비 제어 권한이 없습니다.", "ERR_FORBIDDEN"),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var device = await service.GetByCodeAsync(code);
            if (device == null)
            {
                return Results.NotFound(
                    ApiResponse<bool>.Fail($"장비를 찾을 수 없습니다: {code}", "ERR_DEVICE_NOT_FOUND"));
            }

            if (!await CanSeeAsync(user, device, buildingUserService, ct))
            {
                return Forbidden<bool>();
            }

            if (!DeviceHub.IsDeviceConnected(code))
            {
                return Results.Ok(
                    ApiResponse<bool>.Fail(
                        "장비가 실시간 연결되어 있지 않아 명령이 전달되지 않았습니다. 잠시 후 다시 시도해 주세요.",
                        "ERR_DEVICE_OFFLINE"));
            }

            await hubSender.SendAppRestartAsync(code);
            return Results.Ok(ApiResponse<bool>.Ok(true));
        }).WithName("RestartDeviceApp");
    }

    /// <summary>
    /// 장비는 그 건물에 배정된 사용자만 본다. 게이트웨이를 안 거친 내부 호출(사용자 없음)과
    /// 아직 건물이 없는 장비는 막지 않는다 — 건물을 정해 줄 사람이 볼 수 없게 된다.
    /// </summary>
    private static async Task<bool> CanSeeAsync(
        UserContext? user, DeviceDto device, IBuildingUserService buildingUserService, CancellationToken ct)
    {
        if (user is null || string.IsNullOrWhiteSpace(device.BuildingId))
        {
            return true;
        }

        var assignedIds = await buildingUserService.GetBuildingIdsInScopeAsync(user, ct);
        return IsVisible(device, assignedIds);
    }

    private static bool IsVisible(DeviceDto device, IReadOnlyCollection<string> assignedBuildingIds) =>
        string.IsNullOrWhiteSpace(device.BuildingId)
        || assignedBuildingIds.Contains(device.BuildingId, StringComparer.Ordinal);

    private static IResult Forbidden<T>() =>
        Results.Json(
            ApiResponse<T>.Fail("이 장비가 속한 건물에 배정된 사용자만 볼 수 있습니다.", "ERR_FORBIDDEN"),
            statusCode: StatusCodes.Status403Forbidden);

}
