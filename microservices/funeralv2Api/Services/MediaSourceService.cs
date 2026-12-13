using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;
using System.Text.RegularExpressions;

namespace funeralv2Api.Services;

/// <summary>
/// 미디어 소스 관리 서비스 구현체
/// </summary>
public class MediaSourceService : IMediaSourceService
{
    private readonly AppDbContext _context;
    private readonly ILogger<MediaSourceService> _logger;
    private readonly IConfiguration _configuration;

    private readonly IHttpClientFactory _httpClientFactory;

    public MediaSourceService(AppDbContext context, ILogger<MediaSourceService> logger, IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _logger = logger;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>장식 소스의 정본 유형은 IMAGE 다. 잘못 들어온 DECORATION 값도 IMAGE 로 통일한다.</summary>
    private static string NormalizeSourceType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return string.Empty;
        }

        var trimmed = type.Trim();
        return string.Equals(trimmed, "DECORATION", StringComparison.OrdinalIgnoreCase)
            ? "IMAGE"
            : trimmed;
    }

    private static MediaSourceDto MapToDto(MediaSource source, List<MediaSourceTagDto>? tags = null)
    {
        var tagList = tags ?? new List<MediaSourceTagDto>();
        return new MediaSourceDto
        {
            Id = source.Id,
            Name = source.Name,
            ShortName = source.ShortName,
            SourceType = NormalizeSourceType(source.SourceType),
            Url = source.Url,
            ThumbnailUrl = source.ThumbnailUrl,
            ThumbnailFileId = source.ThumbnailFileId,
            WebmUrl = source.WebmUrl,
            WebmFileId = source.WebmFileId,
            OggUrl = source.OggUrl,
            OggFileId = source.OggFileId,
            AacUrl = source.AacUrl,
            AacFileId = source.AacFileId,
            OriginalFileId = source.OriginalFileId,
            Status = source.Status,
            ErrorMessage = source.ErrorMessage,
            ConversionStartedAt = source.ConversionStartedAt,
            ConversionCompletedAt = source.ConversionCompletedAt,
            ConversionCommand = source.ConversionCommand,
            HasWebm = source.HasWebm,
            HasThumbnail = source.HasThumbnail,
            HasOgg = source.HasOgg,
            HasAac = source.HasAac,
            FileSize = source.FileSize,
            SortOrder = source.SortOrder,
            Remark = source.Remark,
            Tags = tagList,
            TagIds = tagList.Select(t => t.Id).ToList()
        };
    }

    private async Task<Dictionary<string, List<MediaSourceTagDto>>> LoadTagsBySourceIdsAsync(IEnumerable<string> sourceIds)
    {
        var ids = sourceIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<string, List<MediaSourceTagDto>>();
        }

        var rows = await _context.MediaSourceTagMaps
            .AsNoTracking()
            .Where(m => ids.Contains(m.MediaSourceId) && m.Tag != null && !m.Tag.IsDeleted)
            .Select(m => new
            {
                m.MediaSourceId,
                Tag = new MediaSourceTagDto
                {
                    Id = m.Tag!.Id,
                    Name = m.Tag.Name,
                    SourceType = m.Tag.SourceType,
                    Color = m.Tag.Color,
                    SortOrder = m.Tag.SortOrder,
                    Remark = m.Tag.Remark
                }
            })
            .ToListAsync();

        return rows
            .GroupBy(r => r.MediaSourceId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.Tag)
                      .OrderBy(t => t.SortOrder)
                      .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                      .ToList());
    }

    private async Task SyncTagsForSourceAsync(
        string mediaSourceId,
        string sourceType,
        List<string>? tagIds,
        List<string>? tagNames,
        string actor)
    {
        var normalizedType = NormalizeSourceType(sourceType);
        if (string.IsNullOrEmpty(normalizedType))
        {
            normalizedType = "IMAGE";
        }

        var resolvedTagIds = new HashSet<string>(StringComparer.Ordinal);

        if (tagIds is { Count: > 0 })
        {
            var wantedIds = tagIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (wantedIds.Count > 0)
            {
                var validIds = await _context.MediaSourceTags
                    .AsNoTracking()
                    .Where(t => !t.IsDeleted && wantedIds.Contains(t.Id))
                    .Select(t => t.Id)
                    .ToListAsync();

                foreach (var validId in validIds)
                {
                    resolvedTagIds.Add(validId);
                }
            }
        }

        if (tagNames is { Count: > 0 })
        {
            var cleanedNames = tagNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .Select(n => n.Length > 50 ? n[..50] : n)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (cleanedNames.Count > 0)
            {
                var allTypeTags = await _context.MediaSourceTags
                    .Where(t => t.SourceType == normalizedType)
                    .ToListAsync();

                var nextSortOrder = allTypeTags
                    .Where(t => !t.IsDeleted)
                    .Select(t => t.SortOrder)
                    .DefaultIfEmpty(0)
                    .Max();

                foreach (var name in cleanedNames)
                {
                    var match = allTypeTags.FirstOrDefault(t =>
                        string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

                    if (match is null)
                    {
                        nextSortOrder += 10;
                        match = new MediaSourceTag
                        {
                            Name = name,
                            SourceType = normalizedType,
                            SortOrder = nextSortOrder,
                            CreatedAt = DateTime.UtcNow,
                            CreatedBy = actor,
                            IsDeleted = false
                        };
                        _context.MediaSourceTags.Add(match);
                        allTypeTags.Add(match);
                    }
                    else if (match.IsDeleted)
                    {
                        match.IsDeleted = false;
                        match.Name = name;
                        match.UpdatedAt = DateTime.UtcNow;
                        match.UpdatedBy = actor;
                    }

                    resolvedTagIds.Add(match.Id);
                }

                await _context.SaveChangesAsync();
            }
        }

        var existingMaps = await _context.MediaSourceTagMaps
            .Where(m => m.MediaSourceId == mediaSourceId)
            .ToListAsync();

        var toRemove = existingMaps
            .Where(m => !resolvedTagIds.Contains(m.TagId))
            .ToList();

        if (toRemove.Count > 0)
        {
            _context.MediaSourceTagMaps.RemoveRange(toRemove);
        }

        var existingTagIds = existingMaps
            .Select(m => m.TagId)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var tagId in resolvedTagIds.Where(id => !existingTagIds.Contains(id)))
        {
            _context.MediaSourceTagMaps.Add(new MediaSourceTagMap
            {
                MediaSourceId = mediaSourceId,
                TagId = tagId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = actor
            });
        }

        await _context.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<List<MediaSourceDto>> GetMediaSourcesAsync(string? type, string? tagId = null)
    {
        _logger.LogInformation("Retrieving media sources list for type: {Type}, tagId: {TagId}", type, tagId);
        var query = _context.Set<MediaSource>()
            .Where(x => !x.IsDeleted);

        if (!string.IsNullOrEmpty(type))
        {
            var normalized = NormalizeSourceType(type);
            query = string.Equals(normalized, "IMAGE", StringComparison.OrdinalIgnoreCase)
                ? query.Where(x => x.SourceType == "IMAGE" || x.SourceType == "DECORATION")
                : query.Where(x => x.SourceType == normalized);
        }

        if (!string.IsNullOrWhiteSpace(tagId))
        {
            var trimmedTagId = tagId.Trim();
            query = query.Where(x => _context.MediaSourceTagMaps
                .Any(m => m.MediaSourceId == x.Id && m.TagId == trimmedTagId && m.Tag != null && !m.Tag.IsDeleted));
        }

        var list = await query
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .ToListAsync();

        var tagsBySource = await LoadTagsBySourceIdsAsync(list.Select(x => x.Id));

        return list.Select(x => MapToDto(
            x,
            tagsBySource.TryGetValue(x.Id, out var tags) ? tags : null)).ToList();
    }

    /// <inheritdoc />
    public async Task<MediaSourceDto?> GetMediaSourceByIdAsync(string id)
    {
        _logger.LogInformation("Retrieving media source for ID: {Id}", id);
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source == null)
        {
            return null;
        }

        var tagsBySource = await LoadTagsBySourceIdsAsync([source.Id]);
        return MapToDto(source, tagsBySource.TryGetValue(source.Id, out var tags) ? tags : null);
    }

    /// <inheritdoc />
    public async Task<MediaSourceDto> CreateMediaSourceAsync(MediaSourceCreateDto dto)
    {
        _logger.LogInformation("Creating new media source. Name: {Name}, Type: {Type}", dto.Name, dto.SourceType);
        
        Guid? parsedOriginalFileId = null;
        if (!string.IsNullOrEmpty(dto.Url))
        {
            var match = Regex.Match(dto.Url, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            if (match.Success && Guid.TryParse(match.Value, out var fileId))
            {
                parsedOriginalFileId = fileId;
            }
        }

        var normalizedType = NormalizeSourceType(dto.SourceType);
        if (string.IsNullOrEmpty(normalizedType))
        {
            normalizedType = "VIDEO";
        }

        var requiresTranscode = normalizedType == "VIDEO" || normalizedType == "AUDIO";

        var source = new MediaSource
        {
            Name = dto.Name,
            ShortName = dto.ShortName,
            SourceType = normalizedType,
            Url = dto.Url,
            ThumbnailUrl = dto.ThumbnailUrl,
            ThumbnailFileId = dto.ThumbnailFileId,
            WebmUrl = dto.WebmUrl,
            WebmFileId = dto.WebmFileId,
            OggUrl = dto.OggUrl,
            OggFileId = dto.OggFileId,
            AacUrl = dto.AacUrl,
            AacFileId = dto.AacFileId,
            OriginalFileId = parsedOriginalFileId ?? dto.OriginalFileId,
            Status = requiresTranscode ? (dto.Status ?? "PROCESSING") : "COMPLETED",
            ErrorMessage = dto.ErrorMessage,
            ConversionStartedAt = dto.ConversionStartedAt,
            ConversionCompletedAt = dto.ConversionCompletedAt,
            ConversionCommand = dto.ConversionCommand,
            HasWebm = dto.HasWebm,
            HasThumbnail = dto.ThumbnailFileId.HasValue || !string.IsNullOrEmpty(dto.ThumbnailUrl) || dto.HasThumbnail,
            HasOgg = dto.HasOgg,
            HasAac = dto.HasAac,
            FileSize = dto.FileSize,
            SortOrder = dto.SortOrder,
            Remark = dto.Remark,
            CreatedBy = "System",
            CreatedAt = DateTime.UtcNow
        };

        _context.Set<MediaSource>().Add(source);
        await _context.SaveChangesAsync();

        if (dto.TagIds is not null || dto.TagNames is not null)
        {
            await SyncTagsForSourceAsync(source.Id, source.SourceType, dto.TagIds, dto.TagNames, "System");
        }

        // 비디오 혹은 오디오 소스인 경우 업로드된 파일 ID를 추출하여 FileServer에 트랜스코딩 작업 트리거
        if (requiresTranscode && parsedOriginalFileId.HasValue)
        {
            var fileId = parsedOriginalFileId.Value;
            _ = Task.Run(async () =>
            {
                try
                {
                    var fileServerUrl = !string.IsNullOrWhiteSpace(_configuration["FileServer:BaseUrl"])
                    ? _configuration["FileServer:BaseUrl"]!
                    : !string.IsNullOrWhiteSpace(_configuration["Services:FileServer"])
                        ? _configuration["Services:FileServer"]!
                        : "http://localhost:5350";
                    var client = _httpClientFactory.CreateClient();
                    
                    // 비디오 소스인 경우 썸네일은 이미 업로드 시점에 생성되었으므로 WebM 변환만 트리거
                    // 오디오 소스인 경우 앨범아트는 이미 업로드 시점에 생성되었으므로 오디오 단독 인코딩만 트리거
                    var triggerUrl = normalizedType == "VIDEO"
                        ? $"{fileServerUrl.TrimEnd('/')}/transcode/webm/{fileId}"
                        : normalizedType == "AUDIO"
                            ? $"{fileServerUrl.TrimEnd('/')}/transcode/audio-only/{fileId}"
                            : $"{fileServerUrl.TrimEnd('/')}/transcode/{fileId}";
                        
                    _logger.LogInformation("Triggering media transcoding at FileServer: {Url}", triggerUrl);
                    
                    var response = await client.PostAsync(triggerUrl, null);
                    _logger.LogInformation("FileServer transcoding trigger response: {StatusCode}", response.StatusCode);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to trigger media transcoding on FileServer for fileId: {FileId}", fileId);
                }
            });
        }

        var createdTags = await LoadTagsBySourceIdsAsync([source.Id]);
        return MapToDto(source, createdTags.TryGetValue(source.Id, out var cTags) ? cTags : null);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteMediaSourceAsync(string id)
    {
        _logger.LogInformation("Deleting media source. Id: {Id}", id);
        
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source == null) return false;

        source.IsDeleted = true;
        source.UpdatedAt = DateTime.UtcNow;
        source.UpdatedBy = "System";

        await _context.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc />
    public async Task<MediaSourceDto?> UpdateMediaSourceStatusAsync(string id, MediaSourceStatusUpdateDto dto)
    {
        _logger.LogInformation("Updating media source status. Id: {Id}, Status: {Status}", id, dto.Status);
        
        // id는 URL의 다운로드 식별 UUID(36자리) 또는 MediaSource 자체의 고유키(N32자리) 둘 중 하나를 유연하게 찾아 처리
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => (x.Id == id || x.Url.Contains(id)) && !x.IsDeleted);

        if (source == null) return null;

        if (dto.Status != null)
        {
            source.Status = dto.Status;
        }
        
        // 에러메시지는 상태가 변경되거나 값이 넘어왔을 때 업데이트
        source.ErrorMessage = dto.ErrorMessage;

        if (dto.ConversionStartedAt.HasValue)
        {
            source.ConversionStartedAt = dto.ConversionStartedAt.Value;
        }
        if (dto.ConversionCompletedAt.HasValue)
        {
            source.ConversionCompletedAt = dto.ConversionCompletedAt.Value;
        }
        if (dto.ConversionCommand != null)
        {
            source.ConversionCommand = dto.ConversionCommand;
        }
        
        if (dto.HasWebm.HasValue)
        {
            source.HasWebm = dto.HasWebm.Value;
        }
        if (dto.HasThumbnail.HasValue)
        {
            source.HasThumbnail = dto.HasThumbnail.Value;
        }
        if (dto.HasOgg.HasValue)
        {
            source.HasOgg = dto.HasOgg.Value;
        }
        if (dto.HasAac.HasValue)
        {
            source.HasAac = dto.HasAac.Value;
        }
        
        if (dto.ThumbnailUrl != null)
        {
            source.ThumbnailUrl = dto.ThumbnailUrl;
        }
        if (dto.ThumbnailFileId.HasValue)
        {
            source.ThumbnailFileId = dto.ThumbnailFileId.Value;
        }
        if (dto.WebmUrl != null)
        {
            source.WebmUrl = dto.WebmUrl;
        }
        if (dto.WebmFileId.HasValue)
        {
            source.WebmFileId = dto.WebmFileId.Value;
        }
        if (dto.OggUrl != null)
        {
            source.OggUrl = dto.OggUrl;
        }
        if (dto.OggFileId.HasValue)
        {
            source.OggFileId = dto.OggFileId.Value;
        }
        if (dto.AacUrl != null)
        {
            source.AacUrl = dto.AacUrl;
        }
        if (dto.AacFileId.HasValue)
        {
            source.AacFileId = dto.AacFileId.Value;
        }

        source.UpdatedAt = DateTime.UtcNow;
        source.UpdatedBy = "System";

        await _context.SaveChangesAsync();

        return new MediaSourceDto
        {
            Id = source.Id,
            Name = source.Name,
            ShortName = source.ShortName,
            SourceType = source.SourceType,
            Url = source.Url,
            ThumbnailUrl = source.ThumbnailUrl,
            ThumbnailFileId = source.ThumbnailFileId,
            WebmUrl = source.WebmUrl,
            WebmFileId = source.WebmFileId,
            OggUrl = source.OggUrl,
            OggFileId = source.OggFileId,
            AacUrl = source.AacUrl,
            AacFileId = source.AacFileId,
            OriginalFileId = source.OriginalFileId,
            Status = source.Status,
            ErrorMessage = source.ErrorMessage,
            ConversionStartedAt = source.ConversionStartedAt,
            ConversionCompletedAt = source.ConversionCompletedAt,
            ConversionCommand = source.ConversionCommand,
            HasWebm = source.HasWebm,
            HasThumbnail = source.HasThumbnail,
            HasOgg = source.HasOgg,
            HasAac = source.HasAac,
            FileSize = source.FileSize,
            SortOrder = source.SortOrder,
            Remark = source.Remark
        };
    }

    /// <inheritdoc />
    public async Task<bool> RetryThumbnailAsync(string id)
    {
        _logger.LogInformation("Retrying media thumbnail extraction. Id: {Id}", id);
        
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source == null || !source.OriginalFileId.HasValue)
        {
            _logger.LogWarning("Media source not found or has no OriginalFileId. Id: {Id}", id);
            return false;
        }

        // 썸네일 정보 리셋 (상태 status는 유지)
        source.HasThumbnail = false;
        source.ThumbnailUrl = null;
        source.ThumbnailFileId = null;

        source.UpdatedAt = DateTime.UtcNow;
        source.UpdatedBy = "System";

        await _context.SaveChangesAsync();

        // FileServer에 썸네일 재추출 작업 요청 트리거
        var fileId = source.OriginalFileId.Value;
        _ = Task.Run(async () =>
        {
            try
            {
                var fileServerUrl = !string.IsNullOrWhiteSpace(_configuration["FileServer:BaseUrl"])
                    ? _configuration["FileServer:BaseUrl"]!
                    : !string.IsNullOrWhiteSpace(_configuration["Services:FileServer"])
                        ? _configuration["Services:FileServer"]!
                        : "http://localhost:5350";
                var client = _httpClientFactory.CreateClient();
                var triggerUrl = $"{fileServerUrl.TrimEnd('/')}/transcode/thumbnail/{fileId}";
                _logger.LogInformation("Triggering media thumbnail extraction at FileServer: {Url}", triggerUrl);
                
                var response = await client.PostAsync(triggerUrl, null);
                _logger.LogInformation("FileServer thumbnail trigger response: {StatusCode}", response.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to trigger media thumbnail extraction on FileServer for fileId: {FileId}", fileId);
            }
        });

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> RetryWebmAsync(string id)
    {
        _logger.LogInformation("Retrying media webm transcoding. Id: {Id}", id);
        
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source == null || !source.OriginalFileId.HasValue)
        {
            _logger.LogWarning("Media source not found or has no OriginalFileId. Id: {Id}", id);
            return false;
        }

        // webm 변환 재시도 상태로 설정
        source.Status = "PROCESSING";
        source.ErrorMessage = null;
        source.HasWebm = false;

        source.UpdatedAt = DateTime.UtcNow;
        source.UpdatedBy = "System";

        await _context.SaveChangesAsync();

        // FileServer에 webm 변환 작업 요청 트리거
        var fileId = source.OriginalFileId.Value;
        _ = Task.Run(async () =>
        {
            try
            {
                var fileServerUrl = !string.IsNullOrWhiteSpace(_configuration["FileServer:BaseUrl"])
                    ? _configuration["FileServer:BaseUrl"]!
                    : !string.IsNullOrWhiteSpace(_configuration["Services:FileServer"])
                        ? _configuration["Services:FileServer"]!
                        : "http://localhost:5350";
                var client = _httpClientFactory.CreateClient();
                var triggerUrl = $"{fileServerUrl.TrimEnd('/')}/transcode/webm/{fileId}";
                _logger.LogInformation("Triggering media webm transcoding at FileServer: {Url}", triggerUrl);
                
                var response = await client.PostAsync(triggerUrl, null);
                _logger.LogInformation("FileServer webm trigger response: {StatusCode}", response.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to trigger media webm transcoding on FileServer for fileId: {FileId}", fileId);
            }
        });

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> RetryAudioAsync(string id)
    {
        _logger.LogInformation("Retrying media audio transcoding. Id: {Id}", id);
        
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source == null || !source.OriginalFileId.HasValue)
        {
            _logger.LogWarning("Media source not found or has no OriginalFileId. Id: {Id}", id);
            return false;
        }

        // audio 변환 재시도 상태로 설정
        source.Status = "PROCESSING";
        source.ErrorMessage = null;
        source.HasOgg = false;
        source.HasAac = false;

        source.UpdatedAt = DateTime.UtcNow;
        source.UpdatedBy = "System";

        await _context.SaveChangesAsync();

        // FileServer에 audio 변환 작업 요청 트리거
        var fileId = source.OriginalFileId.Value;
        _ = Task.Run(async () =>
        {
            try
            {
                var fileServerUrl = !string.IsNullOrWhiteSpace(_configuration["FileServer:BaseUrl"])
                    ? _configuration["FileServer:BaseUrl"]!
                    : !string.IsNullOrWhiteSpace(_configuration["Services:FileServer"])
                        ? _configuration["Services:FileServer"]!
                        : "http://localhost:5350";
                var client = _httpClientFactory.CreateClient();
                var triggerUrl = $"{fileServerUrl.TrimEnd('/')}/transcode/{fileId}";
                _logger.LogInformation("Triggering media audio transcoding at FileServer: {Url}", triggerUrl);
                
                var response = await client.PostAsync(triggerUrl, null);
                _logger.LogInformation("FileServer audio trigger response: {StatusCode}", response.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to trigger media audio transcoding on FileServer for fileId: {FileId}", fileId);
            }
        });

        return true;
    }

    /// <inheritdoc />
    public async Task<MediaSourceDto?> UpdateMediaSourceAsync(string id, MediaSourceUpdateDto dto)
    {
        _logger.LogInformation("Updating media source info. Id: {Id}", id);

        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source == null) return null;

        source.Name = dto.Name;
        source.ShortName = dto.ShortName;
        source.SortOrder = dto.SortOrder;
        source.Remark = dto.Remark;
        source.SourceType = NormalizeSourceType(source.SourceType);

        // 이미지 교체 시: Url/ThumbnailUrl/ThumbnailFileId/OriginalFileId 업데이트
        if (!string.IsNullOrEmpty(dto.Url))
        {
            source.Url = dto.Url;
        }
        if (dto.ThumbnailUrl != null)
        {
            source.ThumbnailUrl = dto.ThumbnailUrl;
            source.HasThumbnail = !string.IsNullOrEmpty(dto.ThumbnailUrl);
        }
        if (dto.ThumbnailFileId.HasValue)
        {
            source.ThumbnailFileId = dto.ThumbnailFileId.Value;
        }
        if (dto.OriginalFileId.HasValue)
        {
            source.OriginalFileId = dto.OriginalFileId.Value;
            // 이미지 교체 시 파일 연결이 변경되었으므로 상태 초기화
            if (source.SourceType is "IMAGE" or "BACKGROUND")
            {
                source.Status = "COMPLETED";
            }
        }

        source.UpdatedAt = DateTime.UtcNow;
        source.UpdatedBy = "System";

        await _context.SaveChangesAsync();

        if (dto.TagIds is not null || dto.TagNames is not null)
        {
            await SyncTagsForSourceAsync(source.Id, source.SourceType, dto.TagIds, dto.TagNames, "System");
        }

        var updatedTags = await LoadTagsBySourceIdsAsync([source.Id]);
        return MapToDto(source, updatedTags.TryGetValue(source.Id, out var uTags) ? uTags : null);
    }

    /// <inheritdoc />
    public async Task<List<MediaSourceTagDto>> GetTagsAsync(string? type)
    {
        var normalizedType = NormalizeSourceType(type);
        if (string.IsNullOrEmpty(normalizedType))
        {
            normalizedType = "IMAGE";
        }

        var tags = await _context.MediaSourceTags
            .AsNoTracking()
            .Where(t => !t.IsDeleted && t.SourceType == normalizedType)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Name)
            .ToListAsync();

        var tagIds = tags.Select(t => t.Id).ToList();
        var counts = tagIds.Count == 0
            ? new Dictionary<string, int>()
            : await _context.MediaSourceTagMaps
                .AsNoTracking()
                .Where(m => tagIds.Contains(m.TagId) && m.MediaSource != null && !m.MediaSource.IsDeleted)
                .GroupBy(m => m.TagId)
                .Select(g => new { TagId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TagId, x => x.Count);

        return tags.Select(t => new MediaSourceTagDto
        {
            Id = t.Id,
            Name = t.Name,
            SourceType = t.SourceType,
            Color = t.Color,
            SortOrder = t.SortOrder,
            Remark = t.Remark,
            UsageCount = counts.TryGetValue(t.Id, out var c) ? c : 0
        }).ToList();
    }

    /// <inheritdoc />
    public async Task<MediaSourceTagDto> CreateTagAsync(MediaSourceTagUpsertDto dto, string? userId = null)
    {
        var name = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("태그 이름을 입력해 주십시오.");
        }
        if (name.Length > 50)
        {
            throw new ArgumentException("태그 이름은 50자 이하로 입력해 주십시오.");
        }

        var normalizedType = NormalizeSourceType(dto.SourceType);
        if (string.IsNullOrEmpty(normalizedType))
        {
            normalizedType = "IMAGE";
        }

        var actor = string.IsNullOrWhiteSpace(userId) ? "System" : userId;
        var existingAll = await _context.MediaSourceTags
            .Where(t => t.SourceType == normalizedType)
            .ToListAsync();

        var duplicate = existingAll.FirstOrDefault(t =>
            string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        MediaSourceTag entity;
        if (duplicate is not null)
        {
            if (!duplicate.IsDeleted)
            {
                throw new InvalidOperationException($"이미 등록된 태그입니다: {name}");
            }

            duplicate.IsDeleted = false;
            duplicate.Name = name;
            duplicate.Color = string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color.Trim();
            duplicate.SortOrder = dto.SortOrder;
            duplicate.Remark = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim();
            duplicate.UpdatedAt = DateTime.UtcNow;
            duplicate.UpdatedBy = actor;
            entity = duplicate;
        }
        else
        {
            entity = new MediaSourceTag
            {
                Name = name,
                SourceType = normalizedType,
                Color = string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color.Trim(),
                SortOrder = dto.SortOrder,
                Remark = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim(),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = actor,
                IsDeleted = false
            };
            _context.MediaSourceTags.Add(entity);
        }

        await _context.SaveChangesAsync();

        return new MediaSourceTagDto
        {
            Id = entity.Id,
            Name = entity.Name,
            SourceType = entity.SourceType,
            Color = entity.Color,
            SortOrder = entity.SortOrder,
            Remark = entity.Remark,
            UsageCount = 0
        };
    }

    /// <inheritdoc />
    public async Task<MediaSourceTagDto?> UpdateTagAsync(string tagId, MediaSourceTagUpsertDto dto, string? userId = null)
    {
        var entity = await _context.MediaSourceTags
            .FirstOrDefaultAsync(t => t.Id == tagId && !t.IsDeleted);

        if (entity is null)
        {
            return null;
        }

        var name = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("태그 이름을 입력해 주십시오.");
        }
        if (name.Length > 50)
        {
            throw new ArgumentException("태그 이름은 50자 이하로 입력해 주십시오.");
        }

        var siblings = await _context.MediaSourceTags
            .AsNoTracking()
            .Where(t => !t.IsDeleted && t.SourceType == entity.SourceType && t.Id != entity.Id)
            .Select(t => t.Name)
            .ToListAsync();

        if (siblings.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"이미 등록된 태그입니다: {name}");
        }

        var actor = string.IsNullOrWhiteSpace(userId) ? "System" : userId;
        entity.Name = name;
        entity.Color = string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color.Trim();
        entity.SortOrder = dto.SortOrder;
        entity.Remark = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actor;

        await _context.SaveChangesAsync();

        var usageCount = await _context.MediaSourceTagMaps
            .AsNoTracking()
            .CountAsync(m => m.TagId == entity.Id && m.MediaSource != null && !m.MediaSource.IsDeleted);

        return new MediaSourceTagDto
        {
            Id = entity.Id,
            Name = entity.Name,
            SourceType = entity.SourceType,
            Color = entity.Color,
            SortOrder = entity.SortOrder,
            Remark = entity.Remark,
            UsageCount = usageCount
        };
    }

    /// <inheritdoc />
    public async Task<bool> DeleteTagAsync(string tagId, string? userId = null)
    {
        var entity = await _context.MediaSourceTags
            .FirstOrDefaultAsync(t => t.Id == tagId && !t.IsDeleted);

        if (entity is null)
        {
            return false;
        }

        var maps = await _context.MediaSourceTagMaps
            .Where(m => m.TagId == tagId)
            .ToListAsync();

        if (maps.Count > 0)
        {
            _context.MediaSourceTagMaps.RemoveRange(maps);
        }

        var actor = string.IsNullOrWhiteSpace(userId) ? "System" : userId;
        entity.IsDeleted = true;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actor;

        await _context.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc />
    public async Task<MediaSourceDto?> UpdateMediaSourceTagsAsync(string id, MediaSourceTagsUpdateDto dto, string? userId = null)
    {
        var source = await _context.Set<MediaSource>()
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (source is null)
        {
            return null;
        }

        var actor = string.IsNullOrWhiteSpace(userId) ? "System" : userId;
        await SyncTagsForSourceAsync(source.Id, source.SourceType, dto.TagIds, dto.TagNames, actor);

        var updatedTags = await LoadTagsBySourceIdsAsync([source.Id]);
        return MapToDto(source, updatedTags.TryGetValue(source.Id, out var uTags) ? uTags : null);
    }
}
