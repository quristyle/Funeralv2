using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using FileServer.Data;
using FileServer.Entities;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace FileServer.Services;

/// <summary>
/// 파일 처리 비즈니스 로직을 구현한 서비스 클래스
/// </summary>
public class FileService : IFileService
{
    private readonly FileDbContext _dbContext;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly string _localPathRoot;

    private readonly IHttpClientFactory _httpClientFactory;

    // 변환 결과를 알려 줄 장례식장 API. 컨테이너 안에서 localhost 는 자기 자신이라 운영에서는 설정으로 덮는다.
    private readonly string _funeralApiBaseUrl;

    public FileService(
        FileDbContext dbContext, 
        Microsoft.Extensions.Configuration.IConfiguration configuration, 
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory)
    {
        _dbContext = dbContext;
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        // 설정에서 파일 저장소 경로 획득, 없으면 실행 경로 기준 Uploads로 폴백
        _localPathRoot = configuration["Storage:LocalPath"] ?? Path.Combine(AppContext.BaseDirectory, "Uploads");
        _funeralApiBaseUrl = (configuration["FuneralApi:BaseUrl"] is { Length: > 0 } funeralUrl
            ? funeralUrl
            : "http://localhost:5320").TrimEnd('/');
    }

    private string GetBizFolder(string? bizType)
    {
        if (string.IsNullOrWhiteSpace(bizType))
        {
            return "basecom";
        }

        var trimmed = bizType.Trim();
        if (trimmed.Equals("null", StringComparison.OrdinalIgnoreCase) || 
            trimmed.Equals("undefined", StringComparison.OrdinalIgnoreCase) || 
            trimmed.Equals("general", StringComparison.OrdinalIgnoreCase))
        {
            return "basecom";
        }

        if (trimmed.Equals("DECEASED", StringComparison.OrdinalIgnoreCase))
        {
            return "funeralv2/deceased";
        }

        if (trimmed.Equals("DECORATION", StringComparison.OrdinalIgnoreCase))
        {
            return "funeralv2/decoration";
        }

        // 경로 탐색(..) 등의 비정상 문자 제거 및 소문자 정화 (하위 비즈니스 폴더 슬래시는 허용)
        var safeFolder = trimmed.Replace("..", "").Trim('/', '\\');
        return string.IsNullOrEmpty(safeFolder) ? "basecom" : safeFolder.ToLower();
    }

    // 사용자가 보낸 bizType 은 저장 폴더가 되고, funeralv2/ 아래는 익명도 읽는다(PublicFileAccessFilter).
    // 그래서 하위 폴더는 서버가 아는 이름만 받고, 나머지는 한 마디 폴더 이름만 받는다.
    private static readonly HashSet<string> KnownNestedBizTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "funeralv2/building",
    };

    private static readonly System.Text.RegularExpressions.Regex SingleBizFolder =
        new(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>업로드 요청의 bizType 을 검사한다. 받을 수 없는 값이면 <see cref="ArgumentException"/>.</summary>
    public static string? ValidateUploadBizType(string? bizType)
    {
        if (string.IsNullOrWhiteSpace(bizType))
        {
            return bizType;
        }

        var trimmed = bizType.Trim();
        if (KnownNestedBizTypes.Contains(trimmed) || SingleBizFolder.IsMatch(trimmed))
        {
            return trimmed;
        }

        throw new ArgumentException($"허용되지 않는 업무 구분(bizType)입니다: {trimmed}");
    }

    private string GetPath(string? bizType, string folderName)
    {
        var bizFolder = GetBizFolder(bizType);
        var targetDir = Path.Combine(_localPathRoot, bizFolder, folderName);
        if (!Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }
        return targetDir;
    }

    /// <inheritdoc />
    public async Task<FileMetadata> UploadFileAsync(IFormFile file, string? userId, string? bizType = null)
    {
        if (file == null || file.Length == 0)
        {
            throw new ArgumentException("파일이 유효하지 않습니다.");
        }

        bizType = ValidateUploadBizType(bizType);

        var fileId = Guid.NewGuid();
        var extension = Path.GetExtension(file.FileName);
        var storedName = $"{fileId}{extension}";

        // 비디오/오디오 여부 선제 판단
        var contentType = file.ContentType;
        var isImage = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        var isVideo = contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) || 
                      extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".avi", StringComparison.OrdinalIgnoreCase);

        var isAudio = contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".mpeg", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".aac", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".m4a", StringComparison.OrdinalIgnoreCase);

        // 업무 영역(bizType) 획득
        var bizFolder = GetBizFolder(bizType);
        
        // 업로드 저장 대상 폴더 동적 변경 (비디오는 Video 폴더, 오디오는 Audio 폴더, 나머지는 Original)
        var folderName = isVideo ? "Video" : (isAudio ? "Audio" : "Original");
        var physicalPath = Path.Combine(GetPath(bizType, folderName), storedName);

        // 로컬 디스크에 물리적 파일 저장
        using (var stream = new FileStream(physicalPath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        long finalFileSize = file.Length;

        // DECEASED 이미지 파일일 경우 FFmpeg 압축 및 리사이징 적용
        if (isImage && !string.IsNullOrEmpty(bizType) && bizType.Equals("DECEASED", StringComparison.OrdinalIgnoreCase))
        {
            var webpStoredName = $"{fileId}.webp";
            var webpPhysicalPath = Path.Combine(GetPath(bizType, folderName), webpStoredName);

            var success = await ConvertAndResizeImageWithFFmpegAsync(physicalPath, webpPhysicalPath, 1200);
            if (success)
            {
                try
                {
                    if (File.Exists(physicalPath))
                    {
                        File.Delete(physicalPath);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[FFmpeg Clean Original Failed] {ex.Message}");
                }

                storedName = webpStoredName;
                physicalPath = webpPhysicalPath;
                contentType = "image/webp";

                var fileInfo = new FileInfo(webpPhysicalPath);
                if (fileInfo.Exists)
                {
                    finalFileSize = fileInfo.Length;
                }
            }
        }

        // DB에 메타데이터 저장 (웹 URL 형태 슬래시 호환)
        var metadata = new FileMetadata
        {
            Id = fileId,
            OriginalName = file.FileName,
            StoredName = storedName,
            Path = $"{bizFolder}/{folderName}/{storedName}",
            Size = finalFileSize,
            ContentType = contentType,
            IsImage = isImage,
            CreatedBy = userId ?? "System",
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };

        _dbContext.FileMetadatas.Add(metadata);
        await _dbContext.SaveChangesAsync();

        return metadata;
    }

    /// <inheritdoc />
    public async Task StartVideoTranscodingAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null)
        {
            throw new FileNotFoundException("변환할 비디오 파일의 메타데이터를 찾을 수 없습니다.");
        }

        var extension = Path.GetExtension(metadata.OriginalName);
        var isVideo = metadata.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) || 
                      extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".avi", StringComparison.OrdinalIgnoreCase);

        if (!isVideo)
        {
            throw new InvalidOperationException("비디오 파일만 트랜스코딩 처리가 가능합니다.");
        }

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var videoFolder = GetPath(bizType, "Video");

        try
        {
            var thumbFileId = Guid.NewGuid();
            var thumbStoredName = $"{thumbFileId}.jpg";
            var thumbnailImagePath = Path.Combine(videoFolder, thumbStoredName);

            // [보관용 변환본 포맷]
            // 기존에는 VP9/WebM 으로 보관했으나 H.264/MP4 로 교체했다.
            // 사이니지 재생 장비(라즈베리파이 등)에는 VP9 하드웨어 디코더가 없어 전량 소프트웨어
            // 디코딩이 되는 반면, H.264 는 디코딩 부하가 절반 이하이고 하드웨어 디코더(h264_v4l2m2m)도
            // 사용할 수 있다. DB/DTO 의 webm* 필드명은 하위 호환을 위해 그대로 둔다.
            var convertedFileId = Guid.NewGuid();
            var convertedStoredName = $"{convertedFileId}.mp4";
            var convertedPath = Path.Combine(videoFolder, convertedStoredName);

            //--------------------------------------------------
            // Thumbnail
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                try
                {
                    var args = $"-ss 00:00:00 -i \"{physicalPath}\" -vframes 1 -q:v 2 \"{thumbnailImagePath}\" -y";
                    Console.WriteLine("[Thumbnail] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromSeconds(30));
                    Console.WriteLine($"[Thumbnail] Success={result.Success}");

                    if (!result.Success)
                    {
                        Console.WriteLine(result.StdErr);
                        return;
                    }

                    var fileInfo = new FileInfo(thumbnailImagePath);
                    var thumbMetadata = new FileMetadata
                    {
                        Id = thumbFileId,
                        OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + "_thumb.jpg",
                        StoredName = thumbStoredName,
                        Path = $"{GetBizFolder(bizType)}/Video/{thumbStoredName}",
                        Size = fileInfo.Exists ? fileInfo.Length : 0,
                        ContentType = "image/jpeg",
                        // 뽑아낸 장면은 JPEG 이다. 이 표시가 없으면 축소본 경로
                        // (/api/file/thumbnail|medium|large)가 "이미지가 아니다" 로 거절한다.
                        IsImage = true,
                        CreatedBy = "System",
                        CreatedAt = DateTime.UtcNow,
                        IsDeleted = false
                    };

                    using (var scope = _scopeFactory.CreateScope())
                    {
                        var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                        dbContext.FileMetadatas.Add(thumbMetadata);
                        await dbContext.SaveChangesAsync();
                    }

                    await NotifyStatusAsync(fileId, "PROCESSING", true, false, 
                        thumbnailUrl: $"/api/file/download/{thumbFileId}", 
                        thumbnailFileId: thumbFileId);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            });

            //--------------------------------------------------
            // 보관용 변환 (H.264 / MP4)
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                var conversionStartedAt = DateTime.UtcNow;
                var args = BuildH264TranscodeArgs(physicalPath, convertedPath);
                try
                {
                    Console.WriteLine("[H264] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromMinutes(30));
                    Console.WriteLine($"[H264] Success={result.Success}");
                    var conversionCompletedAt = DateTime.UtcNow;

                    if (!result.Success)
                    {
                        Console.WriteLine(result.StdErr);
                    }

                    if (result.Success)
                    {
                        var fileInfo = new FileInfo(convertedPath);
                        var convertedMetadata = new FileMetadata
                        {
                            Id = convertedFileId,
                            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + ".mp4",
                            StoredName = convertedStoredName,
                            Path = $"{GetBizFolder(bizType)}/Video/{convertedStoredName}",
                            Size = fileInfo.Exists ? fileInfo.Length : 0,
                            ContentType = "video/mp4",
                            CreatedBy = "System",
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false
                        };

                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                            dbContext.FileMetadatas.Add(convertedMetadata);
                            await dbContext.SaveChangesAsync();
                        }
                    }

                    await NotifyStatusAsync(fileId, result.Success ? "COMPLETED" : "FAILED", true, result.Success,
                        webmUrl: result.Success ? $"/api/file/download/{convertedFileId}" : null,
                        webmFileId: result.Success ? convertedFileId : null,
                        errorMessage: result.Success ? null : result.StdErr,
                        conversionStartedAt: conversionStartedAt,
                        conversionCompletedAt: conversionCompletedAt,
                        conversionCommand: args);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    try
                    {
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: ex.Message,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: DateTime.UtcNow,
                            conversionCommand: args);
                    }
                    catch (Exception notifyEx)
                    {
                        Console.WriteLine($"Failed to notify FAILED status in catch block: {notifyEx.Message}");
                    }
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task StartVideoThumbnailExtractionAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null)
        {
            throw new FileNotFoundException("변환할 비디오 파일의 메타데이터를 찾을 수 없습니다.");
        }

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var videoFolder = GetPath(bizType, "Video");

        try
        {
            var thumbFileId = Guid.NewGuid();
            var thumbStoredName = $"{thumbFileId}.jpg";
            var thumbnailImagePath = Path.Combine(videoFolder, thumbStoredName);

            //--------------------------------------------------
            // Thumbnail Extraction
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                try
                {
                    var args = $"-ss 00:00:00 -i \"{physicalPath}\" -vframes 1 -q:v 2 \"{thumbnailImagePath}\" -y";
                    Console.WriteLine("[Thumbnail Extraction] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromSeconds(30));
                    Console.WriteLine($"[Thumbnail Extraction] Success={result.Success}");

                    if (!result.Success)
                    {
                        Console.WriteLine(result.StdErr);
                        return;
                    }

                    var fileInfo = new FileInfo(thumbnailImagePath);
                    var thumbMetadata = new FileMetadata
                    {
                        Id = thumbFileId,
                        OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + "_thumb.jpg",
                        StoredName = thumbStoredName,
                        Path = $"{GetBizFolder(bizType)}/Video/{thumbStoredName}",
                        Size = fileInfo.Exists ? fileInfo.Length : 0,
                        ContentType = "image/jpeg",
                        // 뽑아낸 장면은 JPEG 이다. 이 표시가 없으면 축소본 경로
                        // (/api/file/thumbnail|medium|large)가 "이미지가 아니다" 로 거절한다.
                        IsImage = true,
                        CreatedBy = "System",
                        CreatedAt = DateTime.UtcNow,
                        IsDeleted = false
                    };

                    using (var scope = _scopeFactory.CreateScope())
                    {
                        var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                        dbContext.FileMetadatas.Add(thumbMetadata);
                        await dbContext.SaveChangesAsync();
                    }

                    await NotifyStatusAsync(fileId, null!, hasThumbnail: true, 
                        thumbnailUrl: $"/api/file/download/{thumbFileId}", 
                        thumbnailFileId: thumbFileId);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task StartVideoWebmTranscodingAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null)
        {
            throw new FileNotFoundException("변환할 비디오 파일의 메타데이터를 찾을 수 없습니다.");
        }

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var videoFolder = GetPath(bizType, "Video");

        try
        {
            var convertedFileId = Guid.NewGuid();
            var convertedStoredName = $"{convertedFileId}.mp4";
            var convertedPath = Path.Combine(videoFolder, convertedStoredName);

            //--------------------------------------------------
            // 보관용 재변환 (H.264 / MP4)
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                var conversionStartedAt = DateTime.UtcNow;
                var args = BuildH264TranscodeArgs(physicalPath, convertedPath);
                try
                {
                    Console.WriteLine("[H264 Transcoding] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromMinutes(30));
                    Console.WriteLine($"[H264 Transcoding] Success={result.Success}");
                    var conversionCompletedAt = DateTime.UtcNow;

                    if (!result.Success)
                    {
                        Console.WriteLine(result.StdErr);
                    }

                    if (result.Success)
                    {
                        var fileInfo = new FileInfo(convertedPath);
                        var convertedMetadata = new FileMetadata
                        {
                            Id = convertedFileId,
                            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + ".mp4",
                            StoredName = convertedStoredName,
                            Path = $"{GetBizFolder(bizType)}/Video/{convertedStoredName}",
                            Size = fileInfo.Exists ? fileInfo.Length : 0,
                            ContentType = "video/mp4",
                            CreatedBy = "System",
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false
                        };

                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                            dbContext.FileMetadatas.Add(convertedMetadata);
                            await dbContext.SaveChangesAsync();
                        }
                    }

                    // 실패해도 앞서 만들어 둔 변환본은 그대로 쓸 수 있으므로 hasWebm 은 성공일 때만 보낸다.
                    await NotifyStatusAsync(fileId, result.Success ? "COMPLETED" : "FAILED",
                        hasWebm: result.Success ? true : null,
                        webmUrl: result.Success ? $"/api/file/download/{convertedFileId}" : null,
                        webmFileId: result.Success ? convertedFileId : null,
                        errorMessage: result.Success ? null : result.StdErr,
                        conversionStartedAt: conversionStartedAt,
                        conversionCompletedAt: conversionCompletedAt,
                        conversionCommand: args);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    try
                    {
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: ex.Message,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: DateTime.UtcNow,
                            conversionCommand: args);
                    }
                    catch (Exception notifyEx)
                    {
                        Console.WriteLine($"Failed to notify FAILED status in catch block: {notifyEx.Message}");
                    }
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            throw;
        }
    }


    /// <inheritdoc />
    public async Task StartAudioTranscodingAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null)
        {
            throw new FileNotFoundException("변환할 오디오 파일의 메타데이터를 찾을 수 없습니다.");
        }

        var extension = Path.GetExtension(metadata.OriginalName);
        var isAudio = metadata.ContentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) || 
                      extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".mpeg", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase);

        if (!isAudio)
        {
            throw new InvalidOperationException("오디오 파일만 트랜스코딩 처리가 가능합니다.");
        }

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var audioFolder = GetPath(bizType, "Audio");

        try
        {
            var oggFileId = Guid.NewGuid();
            var oggStoredName = $"{oggFileId}.ogg";
            var oggPath = Path.Combine(audioFolder, oggStoredName);

            var aacFileId = Guid.NewGuid();
            var aacStoredName = $"{aacFileId}.aac";
            var aacPath = Path.Combine(audioFolder, aacStoredName);

            var thumbFileId = Guid.NewGuid();
            var thumbStoredName = $"{thumbFileId}.jpg";
            var thumbnailImagePath = Path.Combine(audioFolder, thumbStoredName);

            //--------------------------------------------------
            // 앨범 아트 추출 시도
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                try
                {
                    // 오디오 파일에서 앨범 아트를 단독 추출해 jpeg 파일로 변환 저장 시도
                    var args = $"-i \"{physicalPath}\" -an -vcodec copy \"{thumbnailImagePath}\" -y";
                    Console.WriteLine("[Audio AlbumArt Extract] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromSeconds(20));
                    Console.WriteLine($"[Audio AlbumArt Extract] Success={result.Success}");

                    if (result.Success && File.Exists(thumbnailImagePath))
                    {
                        var fileInfo = new FileInfo(thumbnailImagePath);
                        
                        // 크기가 0바이트인 빈 파일인 경우는 제외
                        if (fileInfo.Exists && fileInfo.Length > 0)
                        {
                            var thumbMetadata = new FileMetadata
                            {
                                Id = thumbFileId,
                                OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + "_thumb.jpg",
                                StoredName = thumbStoredName,
                                Path = $"{GetBizFolder(bizType)}/Audio/{thumbStoredName}",
                                Size = fileInfo.Length,
                                ContentType = "image/jpeg",
                                IsImage = true,
                                CreatedBy = "System",
                                CreatedAt = DateTime.UtcNow,
                                IsDeleted = false
                            };

                            using (var scope = _scopeFactory.CreateScope())
                            {
                                var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                                dbContext.FileMetadatas.Add(thumbMetadata);
                                await dbContext.SaveChangesAsync();
                            }

                            await NotifyStatusAsync(fileId, "PROCESSING", 
                                hasThumbnail: true, 
                                thumbnailUrl: $"/api/file/download/{thumbFileId}", 
                                thumbnailFileId: thumbFileId);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"앨범 아트 추출 건너뜀 (이미지 미포함 음원 가능성): {ex.Message}");
                }
            });

            //--------------------------------------------------
            // OGG 변환 (Libopus 코덱 사용, 96k, 앨범아트 비디오 스트림을 배제하기 위해 -vn 추가)
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                var conversionStartedAt = DateTime.UtcNow;
                var args = $"-i \"{physicalPath}\" -c:a libopus -b:a 96k -vn \"{oggPath}\" -y";
                try
                {
                    Console.WriteLine("[OGG Audio] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromMinutes(3));
                    Console.WriteLine($"[OGG Audio] Success={result.Success}");
                    var conversionCompletedAt = DateTime.UtcNow;

                    if (result.Success)
                    {
                        var fileInfo = new FileInfo(oggPath);
                        var oggMetadata = new FileMetadata
                        {
                            Id = oggFileId,
                            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + ".ogg",
                            StoredName = oggStoredName,
                            Path = $"{GetBizFolder(bizType)}/Audio/{oggStoredName}",
                            Size = fileInfo.Exists ? fileInfo.Length : 0,
                            ContentType = "audio/ogg",
                            CreatedBy = "System",
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false
                        };

                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                            dbContext.FileMetadatas.Add(oggMetadata);
                            await dbContext.SaveChangesAsync();
                        }

                        await NotifyStatusAsync(fileId, "PROCESSING", false, false, hasOgg: true, 
                            oggUrl: $"/api/file/download/{oggFileId}", 
                            oggFileId: oggFileId,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                    else
                    {
                        Console.WriteLine(result.StdErr);
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: result.StdErr,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    try
                    {
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: ex.Message,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: DateTime.UtcNow,
                            conversionCommand: args);
                    }
                    catch (Exception notifyEx)
                    {
                        Console.WriteLine($"Failed to notify FAILED status in catch block: {notifyEx.Message}");
                    }
                }
            });

            //--------------------------------------------------
            // AAC 변환 (128k, 앨범아트 비디오 스트림을 배제하기 위해 -vn 추가)
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                var conversionStartedAt = DateTime.UtcNow;
                var args = $"-i \"{physicalPath}\" -c:a aac -b:a 128k -vn \"{aacPath}\" -y";
                try
                {
                    Console.WriteLine("[AAC Audio] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromMinutes(3));
                    Console.WriteLine($"[AAC Audio] Success={result.Success}");
                    var conversionCompletedAt = DateTime.UtcNow;

                    if (result.Success)
                    {
                        var fileInfo = new FileInfo(aacPath);
                        var aacMetadata = new FileMetadata
                        {
                            Id = aacFileId,
                            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + ".aac",
                            StoredName = aacStoredName,
                            Path = $"{GetBizFolder(bizType)}/Audio/{aacStoredName}",
                            Size = fileInfo.Exists ? fileInfo.Length : 0,
                            ContentType = "audio/aac",
                            CreatedBy = "System",
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false
                        };

                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                            dbContext.FileMetadatas.Add(aacMetadata);
                            await dbContext.SaveChangesAsync();
                        }

                        await NotifyStatusAsync(fileId, "COMPLETED", false, false, hasAac: true, 
                            aacUrl: $"/api/file/download/{aacFileId}", 
                            aacFileId: aacFileId,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                    else
                    {
                        Console.WriteLine(result.StdErr);
                        await NotifyStatusAsync(fileId, "FAILED", false, false, errorMessage: result.StdErr,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    try
                    {
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: ex.Message,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: DateTime.UtcNow,
                            conversionCommand: args);
                    }
                    catch (Exception notifyEx)
                    {
                        Console.WriteLine($"Failed to notify FAILED status in catch block: {notifyEx.Message}");
                    }
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            throw;
        }
    }


    /// <inheritdoc />
    public async Task StartAudioEncodingOnlyAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null)
        {
            throw new FileNotFoundException("변환할 오디오 파일의 메타데이터를 찾을 수 없습니다.");
        }

        var extension = Path.GetExtension(metadata.OriginalName);
        var isAudio = metadata.ContentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) || 
                      extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".mpeg", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase);

        if (!isAudio)
        {
            throw new InvalidOperationException("오디오 파일만 트랜스코딩 처리가 가능합니다.");
        }

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var audioFolder = GetPath(bizType, "Audio");

        try
        {
            var oggFileId = Guid.NewGuid();
            var oggStoredName = $"{oggFileId}.ogg";
            var oggPath = Path.Combine(audioFolder, oggStoredName);

            var aacFileId = Guid.NewGuid();
            var aacStoredName = $"{aacFileId}.aac";
            var aacPath = Path.Combine(audioFolder, aacStoredName);

            //--------------------------------------------------
            // OGG 변환 (Libopus 코덱 사용, 96k, 앨범아트 비디오 스트림을 배제하기 위해 -vn 추가)
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                var conversionStartedAt = DateTime.UtcNow;
                var args = $"-i \"{physicalPath}\" -c:a libopus -b:a 96k -vn \"{oggPath}\" -y";
                try
                {
                    Console.WriteLine("[OGG Audio Only] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromMinutes(3));
                    Console.WriteLine($"[OGG Audio Only] Success={result.Success}");
                    var conversionCompletedAt = DateTime.UtcNow;

                    if (result.Success)
                    {
                        var fileInfo = new FileInfo(oggPath);
                        var oggMetadata = new FileMetadata
                        {
                            Id = oggFileId,
                            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + ".ogg",
                            StoredName = oggStoredName,
                            Path = $"{GetBizFolder(bizType)}/Audio/{oggStoredName}",
                            Size = fileInfo.Exists ? fileInfo.Length : 0,
                            ContentType = "audio/ogg",
                            CreatedBy = "System",
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false
                        };

                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                            dbContext.FileMetadatas.Add(oggMetadata);
                            await dbContext.SaveChangesAsync();
                        }

                        await NotifyStatusAsync(fileId, "PROCESSING", false, false, hasOgg: true, 
                            oggUrl: $"/api/file/download/{oggFileId}", 
                            oggFileId: oggFileId,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                    else
                    {
                        Console.WriteLine(result.StdErr);
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: result.StdErr,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    try
                    {
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: ex.Message,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: DateTime.UtcNow,
                            conversionCommand: args);
                    }
                    catch (Exception notifyEx)
                    {
                        Console.WriteLine($"Failed to notify FAILED status in catch block: {notifyEx.Message}");
                    }
                }
            });

            //--------------------------------------------------
            // AAC 변환 (128k, 앨범아트 비디오 스트림을 배제하기 위해 -vn 추가)
            //--------------------------------------------------
            _ = Task.Run(async () =>
            {
                var conversionStartedAt = DateTime.UtcNow;
                var args = $"-i \"{physicalPath}\" -c:a aac -b:a 128k -vn \"{aacPath}\" -y";
                try
                {
                    Console.WriteLine("[AAC Audio Only] Start");
                    var result = await RunFfmpegAsync(args, TimeSpan.FromMinutes(3));
                    Console.WriteLine($"[AAC Audio Only] Success={result.Success}");
                    var conversionCompletedAt = DateTime.UtcNow;

                    if (result.Success)
                    {
                        var fileInfo = new FileInfo(aacPath);
                        var aacMetadata = new FileMetadata
                        {
                            Id = aacFileId,
                            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + ".aac",
                            StoredName = aacStoredName,
                            Path = $"{GetBizFolder(bizType)}/Audio/{aacStoredName}",
                            Size = fileInfo.Exists ? fileInfo.Length : 0,
                            ContentType = "audio/aac",
                            CreatedBy = "System",
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false
                        };

                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var dbContext = scope.ServiceProvider.GetRequiredService<FileDbContext>();
                            dbContext.FileMetadatas.Add(aacMetadata);
                            await dbContext.SaveChangesAsync();
                        }

                        await NotifyStatusAsync(fileId, "COMPLETED", false, false, hasAac: true, 
                            aacUrl: $"/api/file/download/{aacFileId}", 
                            aacFileId: aacFileId,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                    else
                    {
                        Console.WriteLine(result.StdErr);
                        await NotifyStatusAsync(fileId, "FAILED", false, false, errorMessage: result.StdErr,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: conversionCompletedAt,
                            conversionCommand: args);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    try
                    {
                        await NotifyStatusAsync(fileId, "FAILED", errorMessage: ex.Message,
                            conversionStartedAt: conversionStartedAt,
                            conversionCompletedAt: DateTime.UtcNow,
                            conversionCommand: args);
                    }
                    catch (Exception notifyEx)
                    {
                        Console.WriteLine($"Failed to notify FAILED status in catch block: {notifyEx.Message}");
                    }
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            throw;
        }
    }


    /// <summary>
    /// 보관용 영상 변환(H.264 / MP4) ffmpeg 인자를 만든다.
    /// 업로드 직후 변환과 재변환(retry) 양쪽에서 같은 설정을 쓰도록 한 곳에 모아둔다.
    ///
    /// 선택 근거:
    /// - libx264 high@4.0 / yuv420p : 라즈베리파이 4 의 하드웨어 디코더(h264_v4l2m2m)와
    ///   구형 재생 장비까지 커버되는 가장 호환성 높은 조합.
    /// - crf 23 / veryfast : 사이니지 배경 영상 용도로 화질과 변환 시간의 절충값.
    /// - 최대 1920x1080 으로 축소, 짝수 해상도 보정(코덱 요구사항).
    /// - faststart : 앞부분만 받아도 재생을 시작할 수 있게 moov 를 파일 앞으로 옮긴다.
    /// </summary>
    private static string BuildH264TranscodeArgs(string inputPath, string outputPath)
    {
        return $"-i \"{inputPath}\" " +
               "-vf \"scale='min(1920,iw)':'min(1080,ih)':force_original_aspect_ratio=decrease,scale=trunc(iw/2)*2:trunc(ih/2)*2\" " +
               "-c:v libx264 " +
               "-profile:v high -level 4.0 " +
               "-preset veryfast " +
               "-crf 23 " +
               "-pix_fmt yuv420p " +
               "-c:a aac -b:a 128k -ac 2 " +
               "-movflags +faststart " +
               $"\"{outputPath}\" -y";
    }

private async Task<(bool Success, string StdOut, string StdErr)> RunFfmpegAsync(
    string arguments,
    TimeSpan timeout)
{
    var psi = new ProcessStartInfo
    {
        FileName = "ffmpeg",
        Arguments = arguments,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };

    using var process = Process.Start(psi);

    if (process == null)
    {
        return (false, "", "Failed to start ffmpeg process.");
    }

    var stdoutTask = process.StandardOutput.ReadToEndAsync();
    var stderrTask = process.StandardError.ReadToEndAsync();

    var waitTask = process.WaitForExitAsync();

    var completedTask = await Task.WhenAny(waitTask, Task.Delay(timeout));

    if (completedTask != waitTask)
    {
        try
        {
            process.Kill(true);
        }
        catch
        {
        }

        await process.WaitForExitAsync();

        return (false,
            await stdoutTask,
            "FFmpeg timed out.");
    }

    await Task.WhenAll(stdoutTask, stderrTask);

    return
    (
        process.ExitCode == 0,
        await stdoutTask,
        await stderrTask
    );
}


private async Task NotifyStatusAsync(
    Guid fileId,
    string? status,
    bool? hasThumbnail = null,
    bool? hasWebm = null,
    string? thumbnailUrl = null,
    string? webmUrl = null,
    bool? hasOgg = null,
    bool? hasAac = null,
    string? oggUrl = null,
    string? aacUrl = null,
    Guid? thumbnailFileId = null,
    Guid? webmFileId = null,
    Guid? oggFileId = null,
    Guid? aacFileId = null,
    string? errorMessage = null,
    DateTime? conversionStartedAt = null,
    DateTime? conversionCompletedAt = null,
    string? conversionCommand = null)
{
    var client = _httpClientFactory.CreateClient();

    var jsonOptions = new System.Text.Json.JsonSerializerOptions
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    var content = new StringContent(
        System.Text.Json.JsonSerializer.Serialize(new
        {
            status,
            errorMessage,
            conversionStartedAt,
            conversionCompletedAt,
            conversionCommand,
            hasThumbnail,
            hasWebm,
            hasOgg,
            hasAac,
            thumbnailUrl,
            webmUrl,
            oggUrl,
            aacUrl,
            thumbnailFileId,
            webmFileId,
            oggFileId,
            aacFileId
        }, jsonOptions),
        Encoding.UTF8,
        "application/json");

    var url = $"{_funeralApiBaseUrl}/building/source/{fileId}/status";
    using var response = await client.PatchAsync(url, content);

    if (!response.IsSuccessStatusCode)
    {
        // 못 알리면 자료는 「변환 중」에 멈추고 만든 파일은 아무도 가리키지 않는다 — 로그에라도 남긴다.
        Console.WriteLine($"Notify Status FAILED : {(int)response.StatusCode} {url}");
        return;
    }

    Console.WriteLine($"Notify Status : {response.StatusCode}");
}

    /// <inheritdoc />
    public async Task<(Stream FileStream, string ContentType, string OriginalName)> DownloadFileAsync(Guid id)
    {
        var metadata = await _dbContext.FileMetadatas
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (metadata == null)
        {
            throw new FileNotFoundException("파일 메타데이터를 찾을 수 없습니다.");
        }

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));

        if (!File.Exists(physicalPath))
        {
            var bundledPath = DecorationAssetSeeder.TryResolveBundledPath(metadata.OriginalName);
            if (bundledPath is null)
            {
                throw new FileNotFoundException("서버 물리 스토리지에 파일이 존재하지 않습니다.");
            }
            physicalPath = bundledPath;
        }

        var stream = new FileStream(physicalPath, FileMode.Open, FileAccess.Read);
        return (stream, metadata.ContentType, metadata.OriginalName);
    }

    /// <inheritdoc />
    public async Task<(Stream FileStream, string ContentType)> GetThumbnailAsync(Guid id)
    {
        // 썸네일 규격: 150x150
        return await GetPresetImageAsync(id, "Thumbnail", 150, 150);
    }

    /// <inheritdoc />
    public async Task<(Stream FileStream, string ContentType)> GetMediumImageAsync(Guid id)
    {
        // 미디움 규격: 600x600
        return await GetPresetImageAsync(id, "Medium", 600, 600);
    }

    /// <inheritdoc />
    public async Task<(Stream FileStream, string ContentType)> GetLargeImageAsync(Guid id)
    {
        // 라지 규격: 1200x1200
        return await GetPresetImageAsync(id, "Large", 1200, 1200);
    }

    /// <summary>
    /// 지정된 크기 규격(Preset)의 이미지를 조회 혹은 Lazy Generation 방식으로 WebP 포맷 생성하여 반환
    /// </summary>
    private async Task<(Stream FileStream, string ContentType)> GetPresetImageAsync(Guid id, string folderName, int width, int height)
    {
        var metadata = await _dbContext.FileMetadatas
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (metadata == null)
        {
            throw new FileNotFoundException("파일 메타데이터를 찾을 수 없습니다.");
        }

        if (!metadata.IsImage)
        {
            throw new InvalidOperationException("이미지 파일만 크기를 변환할 수 있습니다.");
        }

        var pathSegments = metadata.Path.Split('/');
        string bizType = "basecom";
        if (pathSegments.Length >= 3)
        {
            bizType = string.Join("/", pathSegments.Take(pathSegments.Length - 2));
        }
        else if (pathSegments.Length > 0)
        {
            bizType = pathSegments[0];
        }
        var targetFolderPath = GetPath(bizType, folderName);

        var targetFileName = $"{id}.webp";
        var targetFilePath = Path.Combine(targetFolderPath, targetFileName);

        // 1. 이미 존재 시 (연산 없음) 즉시 스트림 반환
        if (File.Exists(targetFilePath))
        {
            var existingStream = new FileStream(targetFilePath, FileMode.Open, FileAccess.Read);
            return (existingStream, "image/webp");
        }

        // 2. 미존재 시 Lazy Generation (원본 기준 WebP 생성)
        var originalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(originalPath))
        {
            var bundledPath = DecorationAssetSeeder.TryResolveBundledPath(metadata.OriginalName);
            if (bundledPath is null)
            {
                throw new FileNotFoundException("서버 물리 스토리지에 원본 파일이 존재하지 않습니다.");
            }
            originalPath = bundledPath;
        }

        var info = await IdentifyBoundedAsync(originalPath);
        var (outW, outH) = FitWithin(info.Width, info.Height, width, height);

        using (var image = await Image.LoadAsync(BoundedDecoder, originalPath))
        {
            image.Mutate(x => x.Resize(outW, outH));

            // WebP 포맷으로 저장
            await image.SaveAsWebpAsync(targetFilePath);
        }

        var stream = new FileStream(targetFilePath, FileMode.Open, FileAccess.Read);
        return (stream, "image/webp");
    }

    /// <summary>임의 크기 요청의 한 변 상한.</summary>
    public const int MaxResizeDimension = 2000;

    // 작은 파일이 거대한 그림으로 풀리는 것(압축 폭탄)을 머리만 읽고 막는다.
    private const long MaxDecodePixels = 50_000_000;

    private static readonly SixLabors.ImageSharp.Formats.DecoderOptions BoundedDecoder = new() { MaxFrames = 100 };

    private static async Task<ImageInfo> IdentifyBoundedAsync(string path)
    {
        var info = await Image.IdentifyAsync(BoundedDecoder, path);
        if ((long)info.Width * info.Height > MaxDecodePixels)
        {
            throw new InvalidOperationException("이미지가 너무 커서 변환할 수 없습니다.");
        }
        return info;
    }

    /// <summary>원본 비율을 지키며 상자 안에 맞춘 크기. 원본보다 키우지 않는다.</summary>
    private static (int Width, int Height) FitWithin(int srcW, int srcH, int boxW, int boxH)
    {
        var scale = Math.Min(1.0, Math.Min((double)boxW / srcW, (double)boxH / srcH));
        return (Math.Max(1, (int)Math.Round(srcW * scale)), Math.Max(1, (int)Math.Round(srcH * scale)));
    }

    /// <inheritdoc />
    public async Task<(Stream FileStream, string ContentType)> GetResizedImageAsync(Guid id, int width, int height)
    {
        var metadata = await _dbContext.FileMetadatas
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (metadata == null)
        {
            throw new FileNotFoundException("파일 메타데이터를 찾을 수 없습니다.");
        }

        if (!metadata.IsImage)
        {
            throw new InvalidOperationException("이미지 파일만 크기를 변환할 수 있습니다.");
        }

        var originalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(originalPath))
        {
            throw new FileNotFoundException("서버 물리 스토리지에 원본 파일이 존재하지 않습니다.");
        }

        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var cacheFolderPath = GetPath(bizType, "Cache");

        // 캐시 이름은 요청 값이 아니라 실제로 나올 크기로 짓는다 — 요청 값으로 지으면 같은 그림이 width·height 조합마다 쌓인다.
        var info = await IdentifyBoundedAsync(originalPath);
        var (outW, outH) = FitWithin(info.Width, info.Height, width, height);

        var cacheFileName = $"{id}_{outW}_{outH}.webp";
        var cachePath = Path.Combine(cacheFolderPath, cacheFileName);

        // 캐시가 있으면 즉시 반환
        if (File.Exists(cachePath))
        {
            var cachedStream = new FileStream(cachePath, FileMode.Open, FileAccess.Read);
            return (cachedStream, "image/webp");
        }

        // 없으면 WebP로 리사이즈 및 캐싱
        using (var image = await Image.LoadAsync(BoundedDecoder, originalPath))
        {
            image.Mutate(x => x.Resize(outW, outH));

            await image.SaveAsWebpAsync(cachePath);
        }

        var stream = new FileStream(cachePath, FileMode.Open, FileAccess.Read);
        return (stream, "image/webp");
    }

    /// <inheritdoc />
    public async Task<bool> DeleteFileAsync(Guid id)
    {
        var metadata = await _dbContext.FileMetadatas
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (metadata == null)
        {
            return false;
        }

        // DB Soft Delete 처리
        metadata.IsDeleted = true;
        metadata.UpdatedAt = DateTime.UtcNow;
        metadata.UpdatedBy = "System";

        await _dbContext.SaveChangesAsync();

        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";

        // 1. 원본 파일 삭제 시도
        var originalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(originalPath))
        {
            try
            {
                File.Delete(originalPath);
            }
            catch (Exception) { }
        }

        // 2. 각 규격 폴더 내 WebP 파일들 삭제 시도
        var webpFileName = $"{id}.webp";
        
        var thumbnailFilePath = Path.Combine(GetPath(bizType, "Thumbnail"), webpFileName);
        if (File.Exists(thumbnailFilePath)) try { File.Delete(thumbnailFilePath); } catch {}

        var mediumFilePath = Path.Combine(GetPath(bizType, "Medium"), webpFileName);
        if (File.Exists(mediumFilePath)) try { File.Delete(mediumFilePath); } catch {}

        var largeFilePath = Path.Combine(GetPath(bizType, "Large"), webpFileName);
        if (File.Exists(largeFilePath)) try { File.Delete(largeFilePath); } catch {}

        // 3. 임의 캐시 삭제 시도
        var cacheFolderPath = GetPath(bizType, "Cache");
        if (Directory.Exists(cacheFolderPath))
        {
            var cachedFiles = Directory.GetFiles(cacheFolderPath, $"{id}_*");
            foreach (var cachedFile in cachedFiles)
            {
                try { File.Delete(cachedFile); } catch { }
            }
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<FileMetadata?> GetMetadataAsync(Guid id)
    {
        return await _dbContext.FileMetadatas
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
    }

    /// <inheritdoc />
    public async Task<FileGroup?> GetGroupAsync(Guid groupId)
    {
        return await _dbContext.FileGroups
            .FirstOrDefaultAsync(x => x.Id == groupId && !x.IsDeleted);
    }

    /// <inheritdoc />
    public async Task<bool> SetPublicAsync(Guid id, bool isPublic, string? userId)
    {
        var metadata = await _dbContext.FileMetadatas
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (metadata == null)
        {
            return false;
        }

        metadata.IsPublic = isPublic;
        metadata.UpdatedAt = DateTime.UtcNow;
        metadata.UpdatedBy = string.IsNullOrEmpty(userId) ? "System" : userId;

        await _dbContext.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc />
    public async Task<List<FileMetadata>> UploadGroupFilesAsync(List<IFormFile> files, Guid? groupId, string bizType, string? userId)
    {
        if (files == null || files.Count == 0)
        {
            throw new ArgumentException("업로드할 파일이 존재하지 않습니다.");
        }

        bizType = ValidateUploadBizType(bizType) ?? "basecom";

        // 1. 그룹 ID가 제공되지 않은 경우 생성 및 저장
        FileGroup? group = null;
        if (groupId == null || groupId == Guid.Empty)
        {
            groupId = Guid.NewGuid();
            group = new FileGroup
            {
                Id = groupId.Value,
                BizType = bizType,
                CreatedBy = userId ?? "System",
                CreatedAt = DateTime.UtcNow,
                IsDeleted = false
            };
            _dbContext.FileGroups.Add(group);
            await _dbContext.SaveChangesAsync();
        }
        else
        {
            group = await _dbContext.FileGroups.FirstOrDefaultAsync(x => x.Id == groupId && !x.IsDeleted);
            if (group == null)
            {
                throw new InvalidOperationException("지정된 파일 그룹을 찾을 수 없습니다.");
            }
        }

        var uploadedFiles = new List<FileMetadata>();
        
        // 현재 그룹에 이미 존재하는 대표 파일이 있는지 검사
        var hasRepresentative = await _dbContext.FileMetadatas
            .AnyAsync(x => x.FileGroupId == groupId && x.IsRepresentative && !x.IsDeleted);

        // 현재 그룹의 최대 SortOrder 획득
        var maxSortOrder = 0;
        var existingFiles = await _dbContext.FileMetadatas
            .Where(x => x.FileGroupId == groupId && !x.IsDeleted)
            .ToListAsync();
        if (existingFiles.Any())
        {
            maxSortOrder = existingFiles.Max(x => x.SortOrder);
        }

        var bizFolder = GetBizFolder(bizType);
        var originalFolderPath = GetPath(bizType, "Original");

        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var fileId = Guid.NewGuid();
            var extension = Path.GetExtension(file.FileName);
            var storedName = $"{fileId}{extension}";
            var physicalPath = Path.Combine(originalFolderPath, storedName);

            // 로컬 파일 디스크 저장
            using (var stream = new FileStream(physicalPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var contentType = file.ContentType;
            var isImage = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

            // 이 파일이 대표 사진이 되어야 하는가?
            // 그룹에 아직 대표 사진이 없고, 업로드하려는 파일 중 첫 번째 파일인 경우 대표 사진으로 지정
            var isRepresentative = !hasRepresentative && i == 0;

            var metadata = new FileMetadata
            {
                Id = fileId,
                FileGroupId = groupId,
                OriginalName = file.FileName,
                StoredName = storedName,
                Path = $"{bizFolder}/Original/{storedName}",
                Size = file.Length,
                ContentType = contentType,
                IsImage = isImage,
                IsRepresentative = isRepresentative,
                SortOrder = maxSortOrder + i + 1,
                CreatedBy = userId ?? "System",
                CreatedAt = DateTime.UtcNow,
                IsDeleted = false
            };

            _dbContext.FileMetadatas.Add(metadata);
            uploadedFiles.Add(metadata);
        }

        await _dbContext.SaveChangesAsync();
        return uploadedFiles;
    }

    /// <inheritdoc />
    public async Task<List<FileMetadata>> GetGroupFilesAsync(Guid groupId)
    {
        return await _dbContext.FileMetadatas
            .Where(x => x.FileGroupId == groupId && !x.IsDeleted)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<bool> SetRepresentativeFileAsync(Guid groupId, Guid fileId)
    {
        var groupExists = await _dbContext.FileGroups.AnyAsync(x => x.Id == groupId && !x.IsDeleted);
        if (!groupExists) return false;

        var files = await _dbContext.FileMetadatas
            .Where(x => x.FileGroupId == groupId && !x.IsDeleted)
            .ToListAsync();

        var targetFile = files.FirstOrDefault(x => x.Id == fileId);
        if (targetFile == null) return false;

        foreach (var file in files)
        {
            file.IsRepresentative = (file.Id == fileId);
            file.UpdatedAt = DateTime.UtcNow;
            file.UpdatedBy = "System";
        }

        await _dbContext.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc />
    public async Task<FileMetadata?> ExtractVideoThumbnailAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null) return null;

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var videoFolder = GetPath(bizType, "Video");

        var thumbFileId = Guid.NewGuid();
        var thumbStoredName = $"{thumbFileId}.jpg";
        var thumbnailImagePath = Path.Combine(videoFolder, thumbStoredName);

        var args = $"-ss 00:00:00 -i \"{physicalPath}\" -vframes 1 -q:v 2 \"{thumbnailImagePath}\" -y";
        Console.WriteLine("[Direct Thumbnail Extraction] Start");
        var result = await RunFfmpegAsync(args, TimeSpan.FromSeconds(30));
        Console.WriteLine($"[Direct Thumbnail Extraction] Success={result.Success}");

        if (!result.Success)
        {
            Console.WriteLine(result.StdErr);
            return null;
        }

        var fileInfo = new FileInfo(thumbnailImagePath);
        var thumbMetadata = new FileMetadata
        {
            Id = thumbFileId,
            OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + "_thumb.jpg",
            StoredName = thumbStoredName,
            Path = $"{GetBizFolder(bizType)}/Video/{thumbStoredName}",
            Size = fileInfo.Exists ? fileInfo.Length : 0,
            ContentType = "image/jpeg",
            IsImage = true,
            CreatedBy = "System",
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };

        _dbContext.FileMetadatas.Add(thumbMetadata);
        await _dbContext.SaveChangesAsync();

        return thumbMetadata;
    }

    /// <inheritdoc />
    public async Task<FileMetadata?> ExtractAudioAlbumArtAsync(Guid fileId)
    {
        var metadata = await _dbContext.FileMetadatas.FirstOrDefaultAsync(x => x.Id == fileId && !x.IsDeleted);
        if (metadata == null) return null;

        var physicalPath = Path.Combine(_localPathRoot, metadata.Path.Replace('/', Path.DirectorySeparatorChar));
        var pathSegments = metadata.Path.Split('/');
        var bizType = pathSegments.Length > 0 ? pathSegments[0] : "basecom";
        var audioFolder = GetPath(bizType, "Audio");

        var thumbFileId = Guid.NewGuid();
        var thumbStoredName = $"{thumbFileId}.jpg";
        var thumbnailImagePath = Path.Combine(audioFolder, thumbStoredName);

        var args = $"-i \"{physicalPath}\" -an -vcodec copy \"{thumbnailImagePath}\" -y";
        Console.WriteLine("[Direct Audio AlbumArt Extract] Start");
        var result = await RunFfmpegAsync(args, TimeSpan.FromSeconds(20));
        Console.WriteLine($"[Direct Audio AlbumArt Extract] Success={result.Success}");

        if (result.Success && File.Exists(thumbnailImagePath))
        {
            var fileInfo = new FileInfo(thumbnailImagePath);
            if (fileInfo.Exists && fileInfo.Length > 0)
            {
                var thumbMetadata = new FileMetadata
                {
                    Id = thumbFileId,
                    OriginalName = Path.GetFileNameWithoutExtension(metadata.OriginalName) + "_thumb.jpg",
                    StoredName = thumbStoredName,
                    Path = $"{GetBizFolder(bizType)}/Audio/{thumbStoredName}",
                    Size = fileInfo.Length,
                    ContentType = "image/jpeg",
                    IsImage = true,
                    CreatedBy = "System",
                    CreatedAt = DateTime.UtcNow,
                    IsDeleted = false
                };

                _dbContext.FileMetadatas.Add(thumbMetadata);
                await _dbContext.SaveChangesAsync();
                return thumbMetadata;
            }
        }

        return null;
    }

    /// <summary>
    /// FFmpeg를 기동하여 영정사진 이미지의 최대 해상도를 1200px로 제한 및 WebP 포맷 압축 변환 처리합니다.
    /// </summary>
    private async Task<bool> ConvertAndResizeImageWithFFmpegAsync(string inputPath, string outputPath, int maxDimension = 1200)
    {
        try
        {
            // 가로세로 중 긴 쪽을 maxDimension(1200px)으로 란초스 다운샘플링하는 vf 스케일 필터
            var videoFilter = $"scale='if(gt(iw,ih),min(iw,{maxDimension}),-1)':'if(gt(iw,ih),-1,min(ih,{maxDimension}))':flags=lanczos";

            var processStartInfo = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = $"-y -i \"{inputPath}\" -vf \"{videoFilter}\" -codec:v libwebp -quality 80 \"{outputPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var process = new Process { StartInfo = processStartInfo })
            {
                process.Start();

                var completedTask = Task.Run(() => process.WaitForExit());
                var timeoutTask = Task.Delay(15000); // 최대 15초 제한 타임아웃 방어

                if (await Task.WhenAny(completedTask, timeoutTask) == timeoutTask)
                {
                    process.Kill();
                    Console.WriteLine("[FFmpeg Deceased Image Compression] Process timeout killed.");
                    return false;
                }

                return process.ExitCode == 0;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FFmpeg Deceased Image Compression Exception] {ex.Message}");
            return false;
        }
    }
}
