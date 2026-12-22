using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using FileServer.Services;
using JSini.Shared.DTOs;

namespace FileServer.Endpoints;

public static class FileEndpoints
{
    public static void MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/");

        // 1. 파일 업로드
        group.MapPost("/upload", async Task<IResult> (
            HttpContext context, 
            [FromServices] IFileService fileService, 
            UserContext? userContext) =>
        {
            var request = context.Request;
            var bizType = request.Query["bizType"].ToString();
            
            IFormFile? file = null;
            if (request.HasFormContentType)
            {
                var form = await request.ReadFormAsync();
                file = form.Files.GetFiles("file").FirstOrDefault() ?? form.Files.FirstOrDefault();
                if (form.TryGetValue("bizType", out var formBizType))
                {
                    bizType = formBizType.ToString();
                }
            }

            if (file == null || file.Length == 0)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_FILE_UPLOAD", "업로드할 파일이 존재하지 않거나 빈 파일입니다."));
            }

            try
            {
                var userId = userContext?.UserId;
                var metadata = await fileService.UploadFileAsync(file, userId, bizType);
                var isVideo = metadata.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) || 
                              metadata.OriginalName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".avi", StringComparison.OrdinalIgnoreCase);
                var isAudio = metadata.ContentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".aac", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".flac", StringComparison.OrdinalIgnoreCase) ||
                              metadata.OriginalName.EndsWith(".m4a", StringComparison.OrdinalIgnoreCase);

                Guid? thumbnailFileId = null;
                string? thumbnailUrl = null;

                if (isVideo)
                {
                    try
                    {
                        var thumbMeta = await fileService.ExtractVideoThumbnailAsync(metadata.Id);
                        if (thumbMeta != null)
                        {
                            thumbnailFileId = thumbMeta.Id;
                            thumbnailUrl = $"/api/file/download/{thumbMeta.Id}";
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Upload Direct Thumbnail Extraction Failed] {ex.Message}");
                    }
                }
                else if (isAudio)
                {
                    try
                    {
                        var thumbMeta = await fileService.ExtractAudioAlbumArtAsync(metadata.Id);
                        if (thumbMeta != null)
                        {
                            thumbnailFileId = thumbMeta.Id;
                            thumbnailUrl = $"/api/file/download/{thumbMeta.Id}";
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Upload Direct AlbumArt Extraction Failed] {ex.Message}");
                    }
                }

                return Results.Ok(ApiResponse<object>.Ok(new
                {
                    id = metadata.Id,
                    originalName = metadata.OriginalName,
                    size = metadata.Size,
                    contentType = metadata.ContentType,
                    isImage = metadata.IsImage,
                    isVideo = isVideo,
                    isAudio = isAudio,
                    createdAt = metadata.CreatedAt,
                    downloadUrl = $"/api/file/download/{metadata.Id}",
                    thumbnailFileId = thumbnailFileId,
                    thumbnailUrl = thumbnailUrl
                }));
            }
            catch (Exception ex)
            {
                return ex is ArgumentException
                    ? Results.BadRequest(ApiResponse<object>.Fail("ERR_FILE_UPLOAD", ex.Message))
                    : Results.Json(ApiResponse<object>.Fail("ERR_FILE_UPLOAD_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("UploadFile")
        .DisableAntiforgery();

        // 2. 파일 다운로드
        group.MapGet("/download/{fileName}", async Task<IResult> (string fileName, [FromServices] IFileService fileService, [FromServices] Microsoft.Extensions.Configuration.IConfiguration configuration, [FromServices] IWebHostEnvironment environment) =>
        {
            try
            {
                // .jpg 썸네일 요청인 경우 (예: {guid}.jpg)
                if (fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(fileName.Substring(0, fileName.Length - 4), out var mediaId))
                {
                    var metadata = await fileService.GetMetadataAsync(mediaId);
                    if (metadata != null)
                    {
                        var localPath = configuration["Storage:LocalPath"] ?? Path.Combine(AppContext.BaseDirectory, "Uploads");
                        var physicalPath = Path.Combine(localPath, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
                        var dir = Path.GetDirectoryName(physicalPath);
                        var thumbFile = Path.Combine(dir ?? "", $"{mediaId}.jpg");
                        if (File.Exists(thumbFile))
                        {
                            var thumbStream = new FileStream(thumbFile, FileMode.Open, FileAccess.Read);
                            return Results.File(thumbStream, "image/jpeg");
                        }
                    }
                }

                if (Guid.TryParse(fileName, out var id))
                {
                    var (fileStream, contentType, originalName) = await fileService.DownloadFileAsync(id);
                    return Results.File(fileStream, SafeContentType(contentType), fileDownloadName: originalName, enableRangeProcessing: true);
                }

                return Results.BadRequest(ApiResponse<object>.Fail("ERR_INVALID_FILE_ID", "유효하지 않은 파일 식별자입니다."));
            }
            catch (FileNotFoundException ex)
            {
                var fallbackUrl = FallbackBase(configuration, environment);
                if (fallbackUrl is not null && Guid.TryParse(fileName.Replace(".jpg", ""), out _))
                {
                    return Results.Redirect($"{fallbackUrl}/api/file/download/{fileName}");
                }
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_DOWNLOAD_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("DownloadFile")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 2-1. 파일 아이디로 다운로드
        group.MapGet("/download/id/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService, [FromServices] Microsoft.Extensions.Configuration.IConfiguration configuration, [FromServices] IWebHostEnvironment environment) =>
        {
            try
            {
                var (fileStream, contentType, originalName) = await fileService.DownloadFileAsync(id);
                return Results.File(fileStream, SafeContentType(contentType), fileDownloadName: originalName, enableRangeProcessing: true);
            }
            catch (FileNotFoundException ex)
            {
                var fallbackUrl = FallbackBase(configuration, environment);
                if (fallbackUrl is not null)
                {
                    return Results.Redirect($"{fallbackUrl}/api/file/download/id/{id}");
                }
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_DOWNLOAD_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("DownloadFileById")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 3. 이미지 썸네일 조회 (기본 150x150)
        group.MapGet("/thumbnail/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService, [FromServices] Microsoft.Extensions.Configuration.IConfiguration configuration, [FromServices] IWebHostEnvironment environment) =>
        {
            try
            {
                var (fileStream, contentType) = await fileService.GetThumbnailAsync(id);
                return Results.File(fileStream, contentType);
            }
            catch (FileNotFoundException ex)
            {
                var fallbackUrl = FallbackBase(configuration, environment);
                if (fallbackUrl is not null)
                {
                    return Results.Redirect($"{fallbackUrl}/api/file/thumbnail/{id}");
                }
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_NOT_IMAGE", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_THUMBNAIL_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("GetThumbnail")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 3-1. 이미지 중간 크기 조회 (기본 600x600)
        group.MapGet("/medium/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService, [FromServices] Microsoft.Extensions.Configuration.IConfiguration configuration, [FromServices] IWebHostEnvironment environment) =>
        {
            try
            {
                var (fileStream, contentType) = await fileService.GetMediumImageAsync(id);
                return Results.File(fileStream, contentType);
            }
            catch (FileNotFoundException ex)
            {
                var fallbackUrl = FallbackBase(configuration, environment);
                if (fallbackUrl is not null)
                {
                    return Results.Redirect($"{fallbackUrl}/api/file/medium/{id}");
                }
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_NOT_IMAGE", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_MEDIUM_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("GetMediumImage")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 3-2. 이미지 큰 크기 조회 (기본 1200x1200)
        group.MapGet("/large/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService, [FromServices] Microsoft.Extensions.Configuration.IConfiguration configuration, [FromServices] IWebHostEnvironment environment) =>
        {
            try
            {
                var (fileStream, contentType) = await fileService.GetLargeImageAsync(id);
                return Results.File(fileStream, contentType);
            }
            catch (FileNotFoundException ex)
            {
                var fallbackUrl = FallbackBase(configuration, environment);
                if (fallbackUrl is not null)
                {
                    return Results.Redirect($"{fallbackUrl}/api/file/large/{id}");
                }
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_NOT_IMAGE", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_LARGE_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("GetLargeImage")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 4. 이미지 크기 조정 후 조회
        group.MapGet("/resize/{id:guid}", async Task<IResult> (Guid id, [FromQuery] int width, [FromQuery] int height, [FromServices] IFileService fileService, [FromServices] Microsoft.Extensions.Configuration.IConfiguration configuration, [FromServices] IWebHostEnvironment environment) =>
        {
            if (width <= 0 || height <= 0)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_INVALID_SIZE", "가로(width)와 세로(height) 크기는 0보다 커야 합니다."));
            }

            // 익명도 부르는 경로라 큰 값으로 메모리·디스크를 먹지 못하게 자른다.
            width = Math.Min(width, FileService.MaxResizeDimension);
            height = Math.Min(height, FileService.MaxResizeDimension);

            try
            {
                var (fileStream, contentType) = await fileService.GetResizedImageAsync(id, width, height);
                return Results.File(fileStream, contentType);
            }
            catch (FileNotFoundException ex)
            {
                var fallbackUrl = FallbackBase(configuration, environment);
                if (fallbackUrl is not null)
                {
                    return Results.Redirect($"{fallbackUrl}/api/file/resize/{id}?width={width}&height={height}");
                }
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_NOT_IMAGE", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_RESIZE_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("GetResizedImage")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 5. 파일 메타데이터 조회
        group.MapGet("/metadata/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService) =>
        {
            try
            {
                var metadata = await fileService.GetMetadataAsync(id);
                if (metadata == null)
                {
                    return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", "파일 정보를 찾을 수 없습니다."));
                }

                return Results.Ok(ApiResponse<object>.Ok(new
                {
                    id = metadata.Id,
                    originalName = metadata.OriginalName,
                    size = metadata.Size,
                    contentType = metadata.ContentType,
                    isImage = metadata.IsImage,
                    isPublic = metadata.IsPublic,
                    createdAt = metadata.CreatedAt,
                    createdBy = metadata.CreatedBy
                }));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_METADATA_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("GetFileMetadata")
        .AddEndpointFilter<PublicFileAccessFilter>();

        // 5-1. 익명 열람 허용 여부 변경
        //
        // 회사 소개 사이트의 공개 자료실처럼 로그인하지 않은 사람에게도 내려줘야 하는 파일만 켠다.
        // 기본은 꺼짐이라, 아무것도 하지 않으면 모든 파일이 보호 대상이다.
        //
        // 게이트웨이의 `file-route` 가 인증을 요구하므로 토큰 없이는 여기까지 오지 못한다.
        // 그래도 한 번 더 본다 — 서비스를 직접 부르는 경로가 생겼을 때를 대비한 것이다.
        group.MapPut("/public/{id:guid}", async Task<IResult> (
            Guid id,
            [FromQuery] bool value,
            [FromServices] IFileService fileService,
            UserContext? userContext) =>
        {
            if (userContext == null)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("ERR_UNAUTHORIZED", "로그인이 필요합니다."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            // 공개로 켜면 익명에게 열리므로 관리자나 올린 사람만 바꾼다.
            var target = await fileService.GetMetadataAsync(id);
            if (target == null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", "대상 파일을 찾을 수 없습니다."));
            }
            if (!userContext.IsAdmin && !IsOwner(target.CreatedBy, userContext.UserId))
            {
                return Forbidden("이 파일의 공개 여부를 바꿀 권한이 없습니다.");
            }

            try
            {
                var changed = await fileService.SetPublicAsync(id, value, userContext.UserId);
                if (!changed)
                {
                    return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", "대상 파일을 찾을 수 없습니다."));
                }

                return Results.Ok(ApiResponse<object>.Ok(new { id, isPublic = value }));
            }
            catch (Exception ex)
            {
                return Results.Json(
                    ApiResponse<object>.Fail("ERR_SET_PUBLIC_FAILED", ex.Message),
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("SetFilePublic");

        // 6. 파일 삭제
        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService, UserContext? userContext) =>
        {
            if (userContext != null && !await CanDeleteAsync(fileService, id, userContext))
            {
                return Forbidden("이 파일을 지울 권한이 없습니다.");
            }

            try
            {
                var success = await fileService.DeleteFileAsync(id);
                if (!success)
                {
                    return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", "삭제 대상 파일을 찾을 수 없거나 이미 삭제되었습니다."));
                }

                return Results.Ok(ApiResponse<object>.Ok(new { message = "성공적으로 파일이 삭제되었습니다." }));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_DELETE_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("DeleteFile");

        // 7. 파일 그룹 내 다중 파일 업로드
        group.MapPost("/group/upload", async Task<IResult> (
            HttpContext context, 
            [FromServices] IFileService fileService, 
            UserContext? userContext) =>
        {
            var request = context.Request;
            if (!request.HasFormContentType)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_INVALID_CONTENT_TYPE", "Multipart Form-Data 형식이어야 합니다."));
            }

            var form = await request.ReadFormAsync();
            var files = form.Files.GetFiles("files");
            
            if (files == null || files.Count == 0)
            {
                files = form.Files;
            }

            if (files == null || files.Count == 0)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_FILE_UPLOAD", "업로드할 파일이 존재하지 않습니다."));
            }

            Guid? groupId = null;
            if (form.TryGetValue("groupId", out var groupIdStr) && Guid.TryParse(groupIdStr, out var parsedGroupId))
            {
                groupId = parsedGroupId;
            }

            string bizType = "basecom";
            if (form.TryGetValue("bizType", out var bizTypeStr))
            {
                bizType = bizTypeStr.ToString();
            }

            try
            {
                var userId = userContext?.UserId;
                var metadataList = await fileService.UploadGroupFilesAsync(files.ToList(), groupId, bizType, userId);
                
                var actualGroupId = metadataList.FirstOrDefault()?.FileGroupId ?? Guid.Empty;

                return Results.Ok(ApiResponse<object>.Ok(new
                {
                    groupId = actualGroupId,
                    files = metadataList.Select(m => new
                    {
                        id = m.Id,
                        originalName = m.OriginalName,
                        size = m.Size,
                        contentType = m.ContentType,
                        isImage = m.IsImage,
                        isRepresentative = m.IsRepresentative,
                        sortOrder = m.SortOrder,
                        createdAt = m.CreatedAt,
                        downloadUrl = $"/api/file/download/{m.Id}"
                    }).ToList()
                }));
            }
            catch (Exception ex)
            {
                return ex is ArgumentException
                    ? Results.BadRequest(ApiResponse<object>.Fail("ERR_FILE_UPLOAD", ex.Message))
                    : Results.Json(ApiResponse<object>.Fail("ERR_GROUP_UPLOAD_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("UploadGroupFiles")
        .DisableAntiforgery();

        // 8. 파일 그룹 내 대표 파일 지정
        group.MapPut("/group/{groupId:guid}/representative/{fileId:guid}", async Task<IResult> (
            Guid groupId, 
            Guid fileId, 
            [FromServices] IFileService fileService) =>
        {
            try
            {
                var success = await fileService.SetRepresentativeFileAsync(groupId, fileId);
                if (!success)
                {
                    return Results.NotFound(ApiResponse<object>.Fail("ERR_SET_REPRESENTATIVE_FAILED", "지정된 그룹이나 파일을 찾을 수 없습니다."));
                }
                return Results.Ok(ApiResponse<object>.Ok(new { message = "성공적으로 대표 파일이 설정되었습니다." }));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_SET_REPRESENTATIVE_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("SetRepresentativeFile");

        // 9. 파일 그룹 내 파일 목록 조회
        group.MapGet("/group/{groupId:guid}", async Task<IResult> (
            Guid groupId, 
            [FromServices] IFileService fileService) =>
        {
            try
            {
                var metadataList = await fileService.GetGroupFilesAsync(groupId);
                return Results.Ok(ApiResponse<object>.Ok(metadataList.Select(m => new
                {
                    id = m.Id,
                    originalName = m.OriginalName,
                    size = m.Size,
                    contentType = m.ContentType,
                    isImage = m.IsImage,
                    isRepresentative = m.IsRepresentative,
                    sortOrder = m.SortOrder,
                    createdAt = m.CreatedAt,
                    downloadUrl = $"/api/file/download/{m.Id}"
                }).ToList()));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_GET_GROUP_FILES_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("GetGroupFiles");

        // 10. 미디어 트랜스코딩 트리거 API (비디오 및 오디오 공용)
        group.MapPost("/transcode/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService) =>
        {
            try
            {
                var metadata = await fileService.GetMetadataAsync(id);
                if (metadata == null)
                {
                    return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", "변환할 파일 메타데이터를 찾을 수 없습니다."));
                }

                var extension = Path.GetExtension(metadata.OriginalName);
                var isVideo = metadata.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) || 
                              extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                              extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase) ||
                              extension.Equals(".avi", StringComparison.OrdinalIgnoreCase);

                var isAudio = metadata.ContentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) || 
                              extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                              extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
                              extension.Equals(".mpeg", StringComparison.OrdinalIgnoreCase) ||
                              extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase);

                if (isVideo)
                {
                    await fileService.StartVideoTranscodingAsync(id);
                    return Results.Ok(ApiResponse<object>.Ok(new { message = "비디오 트랜스코딩 작업이 성공적으로 트리거되었습니다." }));
                }
                else if (isAudio)
                {
                    await fileService.StartAudioTranscodingAsync(id);
                    return Results.Ok(ApiResponse<object>.Ok(new { message = "오디오 트랜스코딩 작업이 성공적으로 트리거되었습니다." }));
                }

                return Results.BadRequest(ApiResponse<object>.Fail("ERR_UNSUPPORTED_MEDIA_TYPE", "트랜스코딩을 지원하지 않는 미디어 형식입니다."));
            }
            catch (FileNotFoundException ex)
            {
                return Results.NotFound(ApiResponse<object>.Fail("ERR_FILE_NOT_FOUND", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ApiResponse<object>.Fail("ERR_INVALID_OPERATION", ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_TRANSCODE_TRIGGER_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("TriggerMediaTranscoding");

        // 10-1. 썸네일 단독 재추출 API
        group.MapPost("/transcode/thumbnail/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService) =>
        {
            try
            {
                await fileService.StartVideoThumbnailExtractionAsync(id);
                return Results.Ok(ApiResponse<object>.Ok(new { message = "썸네일 추출 작업이 트리거되었습니다." }));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_THUMBNAIL_TRIGGER_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("TriggerThumbnailExtraction");

        // 10-2. WebM 단독 재변환 API
        group.MapPost("/transcode/webm/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService) =>
        {
            try
            {
                await fileService.StartVideoWebmTranscodingAsync(id);
                return Results.Ok(ApiResponse<object>.Ok(new { message = "영상 재변환(H.264) 작업이 트리거되었습니다." }));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_WEBM_TRIGGER_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("TriggerWebmTranscoding");

        // 10-3. Audio 단독 인코딩 API (앨범아트 추출 생략)
        group.MapPost("/transcode/audio-only/{id:guid}", async Task<IResult> (Guid id, [FromServices] IFileService fileService) =>
        {
            try
            {
                await fileService.StartAudioEncodingOnlyAsync(id);
                return Results.Ok(ApiResponse<object>.Ok(new { message = "오디오 단독 트랜스코딩 작업이 트리거되었습니다." }));
            }
            catch (Exception ex)
            {
                return Results.Json(ApiResponse<object>.Fail("ERR_AUDIO_ONLY_TRIGGER_FAILED", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithName("TriggerAudioOnlyTranscoding");
    }

    // 브라우저가 문서로 열어 우리 도메인에서 스크립트를 돌릴 수 있는 종류.
    private static readonly string[] ActiveContentTypes =
        ["text/html", "image/svg+xml", "application/xhtml+xml", "text/xml", "application/xml", "text/javascript", "application/javascript", "application/ecmascript", "text/ecmascript"];

    /// <summary>로컬에 바이트가 없을 때 넘겨 줄 곳. 운영에서는 쓰지 않는다.</summary>
    ///
    /// <remarks>
    /// 개발 장비는 운영 DB 를 그대로 보는데 바이트는 로컬 디스크에만 있다. 그래서
    /// 운영에서 올라간 파일은 개발 쪽에서 늘 비어 있고, 영정사진이 그대로 안 뜬다.
    /// 그때 운영으로 넘겨 주면 개발 화면에서도 보인다.
    ///
    /// **운영에서는 끈다.** 운영에서 바이트가 없을 때 자기 자신으로 넘기면
    /// 무한 redirect 가 된다 — 그때는 404 가 맞다.
    /// </remarks>
    private static string? FallbackBase(IConfiguration configuration, IWebHostEnvironment environment)
    {
        if (environment.IsProduction())
        {
            return null;
        }

        var url = configuration["Storage:FallbackUrl"];
        return string.IsNullOrWhiteSpace(url) ? null : url.TrimEnd('/');
    }

    private static string SafeContentType(string? contentType)
    {
        var media = (contentType ?? string.Empty).Split(';')[0].Trim();
        return media.Length == 0
               || ActiveContentTypes.Contains(media, StringComparer.OrdinalIgnoreCase)
               || media.Contains("javascript", StringComparison.OrdinalIgnoreCase)
            ? "application/octet-stream"
            : contentType!;
    }

    private static bool IsOwner(string? createdBy, string userId) =>
        !string.IsNullOrEmpty(createdBy) && string.Equals(createdBy, userId, StringComparison.Ordinal);

    /// <summary>
    /// X-User-Id 가 없는 요청은 게이트웨이를 거치지 않은 서비스 간 호출이라 여기서 보지 않는다.
    /// 그룹 사진(WBS 첨부·건물·고인 사진)은 같은 업무 화면을 쓰는 동료가 서로 지우므로 열어 두고,
    /// 프로필 그룹과 낱장 파일만 관리자·올린 사람으로 묶는다.
    /// </summary>
    private static async Task<bool> CanDeleteAsync(IFileService fileService, Guid id, UserContext user)
    {
        if (user.IsAdmin)
        {
            return true;
        }

        var file = await fileService.GetMetadataAsync(id);
        if (file == null || IsOwner(file.CreatedBy, user.UserId))
        {
            // 없는 파일은 아래 삭제가 404 로 답한다.
            return true;
        }

        if (file.FileGroupId is { } groupId && await fileService.GetGroupAsync(groupId) is { } group)
        {
            return IsOwner(group.CreatedBy, user.UserId)
                   || !group.BizType.Equals("PROFILE", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static IResult Forbidden(string message) =>
        Results.Json(ApiResponse<object>.Fail("ERR_FORBIDDEN", message), statusCode: StatusCodes.Status403Forbidden);
}
