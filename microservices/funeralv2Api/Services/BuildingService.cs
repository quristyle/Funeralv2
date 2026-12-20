using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;

namespace funeralv2Api.Services;

/// <summary>
/// 건물 관리 서비스 구현체
/// </summary>
public class BuildingService : IBuildingService
{
    private readonly AppDbContext _context;
    private readonly ILogger<BuildingService> _logger;
    private readonly IConfiguration _configuration;

    private readonly IHttpClientFactory _httpClientFactory;

    public BuildingService(AppDbContext context, ILogger<BuildingService> logger, IConfiguration configuration, IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _logger = logger;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// 건물 목록 조회 (회사 필터 적용)
    /// </summary>
    public async Task<List<BuildingDto>> GetBuildingsAsync(string? companyId)
    {
        _logger.LogInformation("Retrieving buildings list for CompanyId: {CompanyId}", companyId);
        var query = _context.Buildings
            .Where(b => !b.IsDeleted);

        if (!string.IsNullOrEmpty(companyId))
        {
            query = query.Where(b => b.CompanyId == companyId);
        }

        var list = await query
            .OrderBy(b => b.Name)
            .ToListAsync();

        var dtoList = await Task.WhenAll(list.Select(async b =>
        {
            var buildingPhotosTask = GetThumbnailUrlsFromGroupAsync(b.BuildingPhotoGroupId);
            var parkingPhotosTask = GetThumbnailUrlsFromGroupAsync(b.ParkingPhotoGroupId);
            await Task.WhenAll(buildingPhotosTask, parkingPhotosTask);

            return new BuildingDto
            {
                Id = b.Id,
                CompanyId = b.CompanyId,
                Name = b.Name,
                ShortName = b.ShortName,
                Abbreviation = b.Abbreviation,
                Address = b.Address,
                ZipCode = b.ZipCode,
                AddressDetail = b.AddressDetail,
                Remark = b.Remark,
                BuildingPhotoGroupId = b.BuildingPhotoGroupId,
                ParkingPhotoGroupId = b.ParkingPhotoGroupId,
                LinkTitle = b.LinkTitle,
                LinkUrl = b.LinkUrl,
                BuildingPhotos = buildingPhotosTask.Result,
                ParkingPhotos = parkingPhotosTask.Result,
                CreatedAt = b.CreatedAt
            };
        }));

        return dtoList.ToList();
    }

    /// <summary>
    /// 로그인 사용자에게 할당된 건물 목록 조회 (건물 선택 콤보박스용)
    /// </summary>
    public async Task<List<BuildingDto>> GetAssignedBuildingsAsync(
        string userId, string? companyId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return [];
        }

        _logger.LogInformation(
            "Retrieving assigned buildings list for UserId: {UserId}, CompanyId: {CompanyId}",
            userId, companyId);

        var query =
            from bu in _context.BuildingUsers.AsNoTracking()
            join b in _context.Buildings.AsNoTracking() on bu.BuildingId equals b.Id
            where bu.UserId == userId && !bu.IsDeleted && !b.IsDeleted
            select b;

        if (!string.IsNullOrEmpty(companyId))
        {
            query = query.Where(b => b.CompanyId == companyId);
        }

        var list = await query
            .OrderBy(b => b.SortOrder)
            .ThenBy(b => b.Name)
            .ToListAsync(ct);

        return list.Select(b => new BuildingDto
        {
            Id = b.Id,
            CompanyId = b.CompanyId,
            Name = b.Name,
            ShortName = b.ShortName,
            Abbreviation = b.Abbreviation,
            Address = b.Address,
            ZipCode = b.ZipCode,
            AddressDetail = b.AddressDetail,
            Remark = b.Remark,
            BuildingPhotoGroupId = b.BuildingPhotoGroupId,
            ParkingPhotoGroupId = b.ParkingPhotoGroupId,
            LinkTitle = b.LinkTitle,
            LinkUrl = b.LinkUrl,
            CreatedAt = b.CreatedAt
        }).ToList();
    }

    /// <summary>
    /// 단일 건물 상세 조회
    /// </summary>
    public async Task<BuildingDto?> GetBuildingByIdAsync(string id)
    {
        _logger.LogInformation("Retrieving building details for Id: {Id}", id);
        var b = await _context.Buildings
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted);

        if (b == null) return null;

        var dto = new BuildingDto
        {
            Id = b.Id,
            CompanyId = b.CompanyId,
            Name = b.Name,
            ShortName = b.ShortName,
            Abbreviation = b.Abbreviation,
            Address = b.Address,
            ZipCode = b.ZipCode,
            AddressDetail = b.AddressDetail,
            Remark = b.Remark,
            BuildingPhotoGroupId = b.BuildingPhotoGroupId,
            ParkingPhotoGroupId = b.ParkingPhotoGroupId,
            LinkTitle = b.LinkTitle,
            LinkUrl = b.LinkUrl,
            CreatedAt = b.CreatedAt
        };

        dto.BuildingPhotos = await GetThumbnailUrlsFromGroupAsync(b.BuildingPhotoGroupId);
        dto.ParkingPhotos = await GetThumbnailUrlsFromGroupAsync(b.ParkingPhotoGroupId);

        return dto;
    }

    /// <summary>
    /// 건물 생성
    /// </summary>
    public async Task<BuildingDto> CreateBuildingAsync(BuildingCreateDto dto)
    {
        _logger.LogInformation("Creating new building. Name: {Name}, ShortName: {ShortName}, CompanyId: {CompanyId}", dto.Name, dto.ShortName, dto.CompanyId);
        var linkTitle = NormalizeAndValidateLinkTitle(dto.LinkTitle);
        var linkUrl = NormalizeAndValidateLinkUrl(dto.LinkUrl);
        var b = new Building
        {
            CompanyId = dto.CompanyId,
            Name = dto.Name,
            ShortName = dto.ShortName,
            Abbreviation = dto.Abbreviation,
            Address = dto.Address,
            ZipCode = dto.ZipCode,
            AddressDetail = dto.AddressDetail,
            Remark = dto.Remark,
            BuildingPhotoGroupId = dto.BuildingPhotoGroupId,
            ParkingPhotoGroupId = dto.ParkingPhotoGroupId,
            LinkTitle = linkTitle,
            LinkUrl = linkUrl
        };

        _context.Buildings.Add(b);
        await _context.SaveChangesAsync();

        var retDto = new BuildingDto
        {
            Id = b.Id,
            CompanyId = b.CompanyId,
            Name = b.Name,
            ShortName = b.ShortName,
            Abbreviation = b.Abbreviation,
            Address = b.Address,
            ZipCode = b.ZipCode,
            AddressDetail = b.AddressDetail,
            Remark = b.Remark,
            BuildingPhotoGroupId = b.BuildingPhotoGroupId,
            ParkingPhotoGroupId = b.ParkingPhotoGroupId,
            LinkTitle = b.LinkTitle,
            LinkUrl = b.LinkUrl,
            CreatedAt = b.CreatedAt
        };

        retDto.BuildingPhotos = await GetThumbnailUrlsFromGroupAsync(b.BuildingPhotoGroupId);
        retDto.ParkingPhotos = await GetThumbnailUrlsFromGroupAsync(b.ParkingPhotoGroupId);

        return retDto;
    }

    /// <summary>
    /// 건물 수정
    /// </summary>
    public async Task<BuildingDto?> UpdateBuildingAsync(string id, BuildingUpdateDto dto)
    {
        _logger.LogInformation("Updating building. Id: {Id}, Name: {Name}, ShortName: {ShortName}", id, dto.Name, dto.ShortName);
        var b = await _context.Buildings
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted);

        if (b == null) return null;

        var linkTitle = NormalizeAndValidateLinkTitle(dto.LinkTitle);
        var linkUrl = NormalizeAndValidateLinkUrl(dto.LinkUrl);

        b.Name = dto.Name;
        b.ShortName = dto.ShortName;
        b.Abbreviation = dto.Abbreviation;
        b.Address = dto.Address;
        b.ZipCode = dto.ZipCode;
        b.AddressDetail = dto.AddressDetail;
        b.Remark = dto.Remark;
        b.BuildingPhotoGroupId = dto.BuildingPhotoGroupId;
        b.ParkingPhotoGroupId = dto.ParkingPhotoGroupId;
        b.LinkTitle = linkTitle;
        b.LinkUrl = linkUrl;
        b.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var retDto = new BuildingDto
        {
            Id = b.Id,
            CompanyId = b.CompanyId,
            Name = b.Name,
            ShortName = b.ShortName,
            Abbreviation = b.Abbreviation,
            Address = b.Address,
            ZipCode = b.ZipCode,
            AddressDetail = b.AddressDetail,
            Remark = b.Remark,
            BuildingPhotoGroupId = b.BuildingPhotoGroupId,
            ParkingPhotoGroupId = b.ParkingPhotoGroupId,
            LinkTitle = b.LinkTitle,
            LinkUrl = b.LinkUrl,
            CreatedAt = b.CreatedAt
        };

        retDto.BuildingPhotos = await GetThumbnailUrlsFromGroupAsync(b.BuildingPhotoGroupId);
        retDto.ParkingPhotos = await GetThumbnailUrlsFromGroupAsync(b.ParkingPhotoGroupId);

        return retDto;
    }

    /// <summary>
    /// 건물 삭제
    /// </summary>
    public async Task<bool> DeleteBuildingAsync(string id)
    {
        _logger.LogInformation("Deleting building. Id: {Id}", id);
        var b = await _context.Buildings
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted);

        if (b == null) return false;

        b.IsDeleted = true;
        b.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return true;
    }

    private static string? NormalizeAndValidateLinkTitle(string? rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            return null;
        }

        var trimmed = rawTitle.Trim();
        if (trimmed.Length > 200)
        {
            throw new ArgumentException("링크 제목은 200자 이하로 입력해 주십시오.");
        }

        return trimmed;
    }

    private static string? NormalizeAndValidateLinkUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        var trimmed = rawUrl.Trim();
        if (trimmed.Length > 2000)
        {
            throw new ArgumentException("링크 URL은 2000자 이하로 입력해 주십시오.");
        }

        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return trimmed;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return trimmed;
        }

        throw new ArgumentException("링크 URL은 http://, https:// 또는 / 로 시작하는 주소여야 합니다.");
    }

    private string ResolveFileServerUrl()
    {
        var configured = _configuration["Services:FileServer"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        configured = _configuration["FileServer:BaseUrl"];
        return string.IsNullOrWhiteSpace(configured) ? "http://localhost:5350" : configured;
    }

    private async Task<List<string>> GetThumbnailUrlsFromGroupAsync(string? groupId)
    {
        var urls = new List<string>();
        if (string.IsNullOrEmpty(groupId) || !Guid.TryParse(groupId, out _))
        {
            return urls;
        }

        var fileServerUrl = ResolveFileServerUrl();
        var requestUrl = $"{fileServerUrl.TrimEnd('/')}/group/{groupId}";

        var client = _httpClientFactory.CreateClient();
        try
        {
            var response = await client.GetAsync(requestUrl);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "FileServer returned {StatusCode} when fetching thumbnail urls for groupId: {GroupId} ({RequestUrl})",
                    (int)response.StatusCode, groupId, requestUrl);
                return urls;
            }

            var body = await response.Content.ReadAsStringAsync();
            var jsonNode = System.Text.Json.Nodes.JsonNode.Parse(body);
            var success = jsonNode?["success"]?.GetValue<bool>() ?? false;
            if (!success)
            {
                return urls;
            }

            var dataArray = jsonNode?["data"] switch
            {
                System.Text.Json.Nodes.JsonObject dataObj => dataObj["result"] as System.Text.Json.Nodes.JsonArray,
                System.Text.Json.Nodes.JsonArray arr => arr,
                _ => null
            };

            if (dataArray == null)
            {
                return urls;
            }

            var representativeUrls = new List<string>();
            var otherUrls = new List<string>();
            foreach (var item in dataArray)
            {
                var fileId = item?["id"]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(fileId))
                {
                    continue;
                }

                var thumbUrl = $"/api/file/thumbnail/{fileId.Trim()}";
                var isRepresentative = item?["isRepresentative"]?.GetValue<bool>() ?? false;
                if (isRepresentative)
                {
                    representativeUrls.Add(thumbUrl);
                }
                else
                {
                    otherUrls.Add(thumbUrl);
                }
            }

            urls.AddRange(representativeUrls);
            urls.AddRange(otherUrls);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch thumbnail urls for groupId: {GroupId} ({RequestUrl})", groupId, requestUrl);
        }

        return urls;
    }
}
