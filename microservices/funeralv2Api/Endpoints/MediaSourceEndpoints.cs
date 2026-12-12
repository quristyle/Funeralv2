using Microsoft.AspNetCore.Mvc;
using funeralv2Api.Services;
using funeralv2Api.DTOs;
using JSini.Shared.DTOs;
using JSini.Shared.Infrastructure.Filters;

namespace funeralv2Api.Endpoints;

/// <summary>
/// 미디어 소스 (동영상, 음원 등) 관련 API 엔드포인트 정의
/// </summary>
public static class MediaSourceEndpoints
{
    public static void MapMediaSourceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/building/source").AddApiResponseWrapper();

        // 미디어 소스 목록 조회 (유형·태그 필터 적용)
        group.MapGet("/list", async ([FromQuery] string? type, [FromQuery] string? tagId, [FromServices] IMediaSourceService service) =>
        {
            return await service.GetMediaSourcesAsync(type, tagId);
        })
        .WithName("GetMediaSources");

        // 미디어 소스 태그 목록 조회
        group.MapGet("/tags", async ([FromQuery] string? type, [FromServices] IMediaSourceService service) =>
        {
            return await service.GetTagsAsync(type);
        })
        .WithName("GetMediaSourceTags");

        // 미디어 소스 태그 생성
        group.MapPost("/tags", async ([FromBody] MediaSourceTagUpsertDto dto, UserContext? user, [FromServices] IMediaSourceService service) =>
        {
            try
            {
                var created = await service.CreateTagAsync(dto, user?.UserId);
                return Results.Ok(created);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return Results.BadRequest(ApiResponse<MediaSourceTagDto>.Fail(ex.Message));
            }
        })
        .WithName("CreateMediaSourceTag");

        // 미디어 소스 태그 수정
        group.MapPut("/tags/{tagId}", async (string tagId, [FromBody] MediaSourceTagUpsertDto dto, UserContext? user, [FromServices] IMediaSourceService service) =>
        {
            try
            {
                var updated = await service.UpdateTagAsync(tagId, dto, user?.UserId);
                if (updated == null)
                {
                    return Results.NotFound(ApiResponse<MediaSourceTagDto>.Fail("수정할 태그를 찾을 수 없습니다."));
                }
                return Results.Ok(updated);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return Results.BadRequest(ApiResponse<MediaSourceTagDto>.Fail(ex.Message));
            }
        })
        .WithName("UpdateMediaSourceTag");

        // 미디어 소스 태그 삭제
        group.MapDelete("/tags/{tagId}", async (string tagId, UserContext? user, [FromServices] IMediaSourceService service) =>
        {
            var deleted = await service.DeleteTagAsync(tagId, user?.UserId);
            if (!deleted)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 태그를 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("DeleteMediaSourceTag");

        // 미디어 소스 개별 태그 일괄 갱신
        group.MapPut("/{id}/tags", async (string id, [FromBody] MediaSourceTagsUpdateDto dto, UserContext? user, [FromServices] IMediaSourceService service) =>
        {
            var result = await service.UpdateMediaSourceTagsAsync(id, dto, user?.UserId);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<MediaSourceDto>.Fail("미디어 소스를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("UpdateMediaSourceTags");

        // 미디어 소스 상세 조회
        group.MapGet("/{id}", async (string id, [FromServices] IMediaSourceService service) =>
        {
            var result = await service.GetMediaSourceByIdAsync(id);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<MediaSourceDto>.Fail("미디어 소스 정보를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("GetMediaSourceById");

        // 미디어 소스 생성
        group.MapPost("/", async ([FromBody] MediaSourceCreateDto dto, [FromServices] IMediaSourceService service) =>
        {
            return await service.CreateMediaSourceAsync(dto);
        })
        .WithName("CreateMediaSource");

        // 미디어 소스 삭제
        group.MapDelete("/{id}", async (string id, [FromServices] IMediaSourceService service) =>
        {
            var success = await service.DeleteMediaSourceAsync(id);
            if (!success)
            {
                return Results.NotFound(ApiResponse<bool>.Fail("삭제할 미디어 소스를 찾을 수 없습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("DeleteMediaSource");

        // 미디어 소스 변환 상태 업데이트 (FileServer 등에서 비동기 처리 완료 후 알림용)
        group.MapPatch("/{id}/status", async (string id, [FromBody] MediaSourceStatusUpdateDto dto, [FromServices] IMediaSourceService service) =>
        {
            var result = await service.UpdateMediaSourceStatusAsync(id, dto);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<MediaSourceDto>.Fail("상태를 업데이트할 미디어 소스를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("UpdateMediaSourceStatus");

        // 미디어 소스 썸네일 재추출
        group.MapPost("/{id}/retry/thumbnail", async (string id, [FromServices] IMediaSourceService service) =>
        {
            var success = await service.RetryThumbnailAsync(id);
            if (!success)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail("썸네일 재추출 처리에 실패했습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("RetryMediaSourceThumbnail");

        // 미디어 소스 WebM 재변환
        group.MapPost("/{id}/retry/webm", async (string id, [FromServices] IMediaSourceService service) =>
        {
            var success = await service.RetryWebmAsync(id);
            if (!success)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail("WebM 재변환 처리에 실패했습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("RetryMediaSourceWebm");

        // 미디어 소스 정보 수정
        group.MapPut("/{id}", async (string id, [FromBody] MediaSourceUpdateDto dto, [FromServices] IMediaSourceService service) =>
        {
            var result = await service.UpdateMediaSourceAsync(id, dto);
            if (result == null)
            {
                return Results.NotFound(ApiResponse<MediaSourceDto>.Fail("수정할 미디어 소스를 찾을 수 없습니다."));
            }
            return Results.Ok(result);
        })
        .WithName("UpdateMediaSource");

        // 미디어 소스 Audio 재변환
        group.MapPost("/{id}/retry/audio", async (string id, [FromServices] IMediaSourceService service) =>
        {
            var success = await service.RetryAudioAsync(id);
            if (!success)
            {
                return Results.BadRequest(ApiResponse<bool>.Fail("오디오 재변환 처리에 실패했습니다."));
            }
            return Results.Ok(true);
        })
        .WithName("RetryMediaSourceAudio");
    }
}
