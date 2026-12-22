using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;
using funeralv2Api.Hubs;
using JSini.Shared.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;

namespace funeralv2Api.Services;

/// <summary>
/// 장비 관리 서비스 구현체
/// </summary>
public class DeviceService : IDeviceService
{
    private readonly AppDbContext _context;
    private readonly ILogger<DeviceService> _logger;
    private readonly IDeviceHubSender _deviceHubSender;

    public DeviceService(AppDbContext context, ILogger<DeviceService> logger, IDeviceHubSender deviceHubSender)
    {
        _context = context;
        _logger = logger;
        _deviceHubSender = deviceHubSender;
    }

    /// <summary>
    /// 장비 전체 목록 조회
    /// </summary>
    public async Task<List<DeviceDto>> GetAllAsync()
    {
        _logger.LogInformation("모든 장비 목록을 조회합니다.");

        var devices = await _context.Devices
            .AsNoTracking()
            .Include(d => d.Building)
            .Include(d => d.Floor)
                .ThenInclude(f => f!.Building)
            .Include(d => d.Room)
                .ThenInclude(r => r!.Floor)
                    .ThenInclude(f => f!.Building)
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Name)
            .ToListAsync();

        var deviceIds = devices.Select(d => d.Id).ToList();
        var attributes = await _context.DeviceAttributes
            .Where(a => deviceIds.Contains(a.DeviceId) && !a.IsDeleted)
            .ToListAsync();

        var videoIds = attributes.Where(a => !string.IsNullOrEmpty(a.VideoId)).Select(a => a.VideoId!).Distinct().ToList();
        var musicIds = attributes.Where(a => !string.IsNullOrEmpty(a.MusicId)).Select(a => a.MusicId!).Distinct().ToList();
        var backgroundIds = attributes.Where(a => !string.IsNullOrEmpty(a.BackgroundImageId)).Select(a => a.BackgroundImageId!).Distinct().ToList();
        var mediaIds = videoIds.Concat(musicIds).Concat(backgroundIds).Distinct().ToList();
        
        var mediaSources = await _context.MediaSources
            .Where(m => mediaIds.Contains(m.Id) && !m.IsDeleted)
            .Select(m => new { m.Id, m.ShortName, m.Name, m.Url })
            .ToListAsync();

        var mediaMap = mediaSources.ToDictionary(m => m.Id, m => MediaDisplayName(m.ShortName, m.Name));
        var mediaUrlMap = mediaSources.ToDictionary(m => m.Id, m => m.Url);

        return devices.Select(d => {
            var dto = MapToDto(d);
            var attr = attributes.FirstOrDefault(a => a.DeviceId == d.Id);
            if (attr != null)
            {
                dto.VideoId = attr.VideoId;
                dto.MusicId = attr.MusicId;
                dto.IsVideoEnabled = attr.IsVideoEnabled;
                dto.IsMusicEnabled = attr.IsMusicEnabled;
                dto.IsBackgroundImageEnabled = attr.IsBackgroundImageEnabled;
                dto.IsMemorialPhotoKeepAspectRatio = attr.IsMemorialPhotoKeepAspectRatio;
                dto.BackgroundImageId = attr.BackgroundImageId;
                dto.BackgroundOrientation = attr.BackgroundOrientation ?? "HORIZONTAL";
                dto.BackgroundFlipHorizontal = attr.BackgroundFlipHorizontal;
                dto.BackgroundFlipVertical = attr.BackgroundFlipVertical;
                dto.VideoName = !string.IsNullOrEmpty(attr.VideoId) && mediaMap.TryGetValue(attr.VideoId, out var vName) ? vName : null;
                dto.MusicName = !string.IsNullOrEmpty(attr.MusicId) && mediaMap.TryGetValue(attr.MusicId, out var mName) ? mName : null;
                dto.BackgroundImageName = !string.IsNullOrEmpty(attr.BackgroundImageId) && mediaMap.TryGetValue(attr.BackgroundImageId, out var bgName) ? bgName : null;
                dto.BackgroundImageUrl = !string.IsNullOrEmpty(attr.BackgroundImageId) && mediaUrlMap.TryGetValue(attr.BackgroundImageId, out var bgUrl) ? bgUrl : null;
            }
            return dto;
        }).ToList();
    }

    /// <summary>
    /// 필터 기반 장비 목록 조회 (회사, 건물, 층, 호실)
    /// </summary>
    public async Task<List<DeviceDto>> GetByFilterAsync(string? companyId, string? buildingId, string? floorId, string? roomId)
    {
        _logger.LogInformation(
            "필터 조건으로 장비 목록을 조회합니다. CompanyId: {CompanyId}, BuildingId: {BuildingId}, FloorId: {FloorId}, RoomId: {RoomId}",
            companyId, buildingId, floorId, roomId);

        var query = _context.Devices.AsNoTracking();

        if (!string.IsNullOrEmpty(roomId))
        {
            query = query.Where(d => d.RoomId == roomId);
        }
        else if (!string.IsNullOrEmpty(floorId))
        {
            query = query.Where(d => d.FloorId == floorId || (d.Room != null && d.Room.FloorId == floorId));
        }
        else if (!string.IsNullOrEmpty(buildingId))
        {
            query = query.Where(d => d.BuildingId == buildingId
                || (d.Floor != null && d.Floor.BuildingId == buildingId)
                || (d.Room != null && d.Room.BuildingId == buildingId));
        }
        else if (!string.IsNullOrEmpty(companyId))
        {
            var companyBuildingIds = _context.Buildings
                .Where(b => !b.IsDeleted && b.CompanyId == companyId)
                .Select(b => b.Id);
            query = query.Where(d =>
                (d.BuildingId != null && companyBuildingIds.Contains(d.BuildingId))
                || (d.Floor != null && companyBuildingIds.Contains(d.Floor.BuildingId))
                || (d.Room != null && companyBuildingIds.Contains(d.Room.BuildingId)));
        }
        else
        {
            return [];
        }

        var devices = await query
            .Include(d => d.Building)
            .Include(d => d.Floor)
                .ThenInclude(f => f!.Building)
            .Include(d => d.Room)
                .ThenInclude(r => r!.Floor)
                    .ThenInclude(f => f!.Building)
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Name)
            .ToListAsync();

        var deviceIds = devices.Select(d => d.Id).ToList();
        var attributes = await _context.DeviceAttributes
            .Where(a => deviceIds.Contains(a.DeviceId) && !a.IsDeleted)
            .ToListAsync();

        var videoIds = attributes.Where(a => !string.IsNullOrEmpty(a.VideoId)).Select(a => a.VideoId!).Distinct().ToList();
        var musicIds = attributes.Where(a => !string.IsNullOrEmpty(a.MusicId)).Select(a => a.MusicId!).Distinct().ToList();
        var backgroundIds = attributes.Where(a => !string.IsNullOrEmpty(a.BackgroundImageId)).Select(a => a.BackgroundImageId!).Distinct().ToList();
        var mediaIds = videoIds.Concat(musicIds).Concat(backgroundIds).Distinct().ToList();
        
        var mediaSources = await _context.MediaSources
            .Where(m => mediaIds.Contains(m.Id) && !m.IsDeleted)
            .Select(m => new { m.Id, m.ShortName, m.Name, m.Url })
            .ToListAsync();

        var mediaMap = mediaSources.ToDictionary(m => m.Id, m => MediaDisplayName(m.ShortName, m.Name));
        var mediaUrlMap = mediaSources.ToDictionary(m => m.Id, m => m.Url);

        return devices.Select(d => {
            var dto = MapToDto(d);
            var attr = attributes.FirstOrDefault(a => a.DeviceId == d.Id);
            if (attr != null)
            {
                dto.VideoId = attr.VideoId;
                dto.MusicId = attr.MusicId;
                dto.IsVideoEnabled = attr.IsVideoEnabled;
                dto.IsMusicEnabled = attr.IsMusicEnabled;
                dto.IsMemorialPhotoEnabled = attr.IsMemorialPhotoEnabled;
                dto.IsDeceasedNameVisible = attr.IsDeceasedNameVisible;
                dto.IsFamilyContactVisible = attr.IsFamilyContactVisible;
                dto.IsMemorialPhotoKeepAspectRatio = attr.IsMemorialPhotoKeepAspectRatio;
                dto.MusicVolume = attr.MusicVolume ?? 50;
                dto.DisplayOrientation = attr.DisplayOrientation;
                dto.PortraitOrientation = attr.PortraitOrientation ?? "HORIZONTAL";
                dto.PortraitFlipHorizontal = attr.PortraitFlipHorizontal;
                dto.PortraitFlipVertical = attr.PortraitFlipVertical;
                dto.VideoOrientation = attr.VideoOrientation ?? "HORIZONTAL";
                dto.VideoFlipHorizontal = attr.VideoFlipHorizontal;
                dto.VideoFlipVertical = attr.VideoFlipVertical;
                dto.MemorialPhotoEffect = attr.MemorialPhotoEffect;
                dto.ContentIntervalSec = attr.ContentIntervalSec;
                dto.IsBackgroundImageEnabled = attr.IsBackgroundImageEnabled;
                dto.BackgroundImageId = attr.BackgroundImageId;
                dto.BackgroundOrientation = attr.BackgroundOrientation ?? "HORIZONTAL";
                dto.BackgroundFlipHorizontal = attr.BackgroundFlipHorizontal;
                dto.BackgroundFlipVertical = attr.BackgroundFlipVertical;
                dto.VideoName = !string.IsNullOrEmpty(attr.VideoId) && mediaMap.TryGetValue(attr.VideoId, out var vName) ? vName : null;
                dto.MusicName = !string.IsNullOrEmpty(attr.MusicId) && mediaMap.TryGetValue(attr.MusicId, out var mName) ? mName : null;
                dto.BackgroundImageName = !string.IsNullOrEmpty(attr.BackgroundImageId) && mediaMap.TryGetValue(attr.BackgroundImageId, out var bgName) ? bgName : null;
                dto.BackgroundImageUrl = !string.IsNullOrEmpty(attr.BackgroundImageId) && mediaUrlMap.TryGetValue(attr.BackgroundImageId, out var bgUrl) ? bgUrl : null;
            }
            return dto;
        }).ToList();
    }

    /// <summary>
    /// 단일 장비 상세 조회
    /// </summary>
    public async Task<DeviceDto?> GetByIdAsync(string id)
    {
        _logger.LogInformation("장비 상세 정보를 조회합니다. Id: {Id}", id);

        var device = await _context.Devices
            .Include(d => d.Building)
            .Include(d => d.Floor)
                .ThenInclude(f => f!.Building)
            .Include(d => d.Room)
                .ThenInclude(r => r!.Floor)
                    .ThenInclude(f => f!.Building)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (device == null)
        {
            _logger.LogWarning("장비를 찾을 수 없습니다. Id: {Id}", id);
            return null;
        }

        var dto = MapToDto(device);
        
        var attr = await _context.DeviceAttributes
            .FirstOrDefaultAsync(a => a.DeviceId == id && !a.IsDeleted);
        if (attr != null)
        {
            dto.VideoId = attr.VideoId;
            dto.MusicId = attr.MusicId;
            dto.IsVideoEnabled = attr.IsVideoEnabled;
            dto.IsMusicEnabled = attr.IsMusicEnabled;
            dto.IsMemorialPhotoEnabled = attr.IsMemorialPhotoEnabled;
            dto.IsDeceasedNameVisible = attr.IsDeceasedNameVisible;
            dto.IsFamilyContactVisible = attr.IsFamilyContactVisible;
            dto.IsMemorialPhotoKeepAspectRatio = attr.IsMemorialPhotoKeepAspectRatio;
            dto.MusicVolume = attr.MusicVolume ?? 50;
            dto.DisplayOrientation = attr.DisplayOrientation;
            dto.PortraitOrientation = attr.PortraitOrientation ?? "HORIZONTAL";
            dto.PortraitFlipHorizontal = attr.PortraitFlipHorizontal;
            dto.PortraitFlipVertical = attr.PortraitFlipVertical;
            dto.VideoOrientation = attr.VideoOrientation ?? "HORIZONTAL";
            dto.VideoFlipHorizontal = attr.VideoFlipHorizontal;
            dto.VideoFlipVertical = attr.VideoFlipVertical;
            dto.DisplayPaddingTop = attr.DisplayPaddingTop ?? 0;
            dto.DisplayPaddingLeft = attr.DisplayPaddingLeft ?? 0;
            dto.DisplayPaddingRight = attr.DisplayPaddingRight ?? 0;
            dto.DisplayPaddingBottom = attr.DisplayPaddingBottom ?? 0;
            dto.MemorialPaddingTop = attr.MemorialPaddingTop ?? 0;
            dto.MemorialPaddingLeft = attr.MemorialPaddingLeft ?? 0;
            dto.MemorialPaddingRight = attr.MemorialPaddingRight ?? 0;
            dto.MemorialPaddingBottom = attr.MemorialPaddingBottom ?? 0;
            dto.PhotoVerticalAlignment = attr.PhotoVerticalAlignment;
            dto.PhotoHorizontalAlignment = attr.PhotoHorizontalAlignment;
            dto.IsMuted = attr.IsMuted;
            dto.MemorialPhotoEffect = attr.MemorialPhotoEffect;
            dto.ContentIntervalSec = attr.ContentIntervalSec;
            dto.IsBackgroundImageEnabled = attr.IsBackgroundImageEnabled;
            dto.BackgroundImageId = attr.BackgroundImageId;
            dto.BackgroundOrientation = attr.BackgroundOrientation ?? "HORIZONTAL";
            dto.BackgroundFlipHorizontal = attr.BackgroundFlipHorizontal;
            dto.BackgroundFlipVertical = attr.BackgroundFlipVertical;
            
            if (!string.IsNullOrEmpty(attr.VideoId))
            {
                var video = await _context.MediaSources.FindAsync(attr.VideoId);
                dto.VideoName = MediaDisplayName(video?.ShortName, video?.Name);
            }
            if (!string.IsNullOrEmpty(attr.MusicId))
            {
                var music = await _context.MediaSources.FindAsync(attr.MusicId);
                dto.MusicName = MediaDisplayName(music?.ShortName, music?.Name);
            }
            if (!string.IsNullOrEmpty(attr.BackgroundImageId))
            {
                var bgImage = await _context.MediaSources.FindAsync(attr.BackgroundImageId);
                dto.BackgroundImageName = MediaDisplayName(bgImage?.ShortName, bgImage?.Name);
                dto.BackgroundImageUrl = bgImage?.Url;
            }
        }

        await LoadOverlaysAndRibbonsAsync(dto);

        return dto;
    }

    /// <summary>
    /// 장비 코드로 상세 조회
    /// </summary>
    public async Task<DeviceDto?> GetByCodeAsync(string code)
    {
        _logger.LogInformation("장비 코드로 상세 정보를 조회합니다. Code: {Code}", code);

        var device = await _context.Devices
            .Include(d => d.Building)
            .Include(d => d.Floor)
                .ThenInclude(f => f!.Building)
            .Include(d => d.Room)
                .ThenInclude(r => r!.Floor)
                    .ThenInclude(f => f!.Building)
            .FirstOrDefaultAsync(d => d.Code == code && !d.IsDeleted);
            
        if (device == null)
        {
            _logger.LogWarning("장비를 찾을 수 없습니다. Code: {Code}", code);
            return null;
        }

        var dto = MapToDto(device);
        
        var attr = await _context.DeviceAttributes
            .FirstOrDefaultAsync(a => a.DeviceId == device.Id && !a.IsDeleted);
        if (attr != null)
        {
            dto.VideoId = attr.VideoId;
            dto.MusicId = attr.MusicId;
            dto.IsVideoEnabled = attr.IsVideoEnabled;
            dto.IsMusicEnabled = attr.IsMusicEnabled;
            dto.IsMemorialPhotoEnabled = attr.IsMemorialPhotoEnabled;
            dto.IsDeceasedNameVisible = attr.IsDeceasedNameVisible;
            dto.IsFamilyContactVisible = attr.IsFamilyContactVisible;
            dto.IsMemorialPhotoKeepAspectRatio = attr.IsMemorialPhotoKeepAspectRatio;
            dto.MusicVolume = attr.MusicVolume ?? 50;
            dto.DisplayOrientation = attr.DisplayOrientation;
            dto.PortraitOrientation = attr.PortraitOrientation ?? "HORIZONTAL";
            dto.PortraitFlipHorizontal = attr.PortraitFlipHorizontal;
            dto.PortraitFlipVertical = attr.PortraitFlipVertical;
            dto.VideoOrientation = attr.VideoOrientation ?? "HORIZONTAL";
            dto.VideoFlipHorizontal = attr.VideoFlipHorizontal;
            dto.VideoFlipVertical = attr.VideoFlipVertical;
            dto.DisplayPaddingTop = attr.DisplayPaddingTop ?? 0;
            dto.DisplayPaddingLeft = attr.DisplayPaddingLeft ?? 0;
            dto.DisplayPaddingRight = attr.DisplayPaddingRight ?? 0;
            dto.DisplayPaddingBottom = attr.DisplayPaddingBottom ?? 0;
            dto.MemorialPaddingTop = attr.MemorialPaddingTop ?? 0;
            dto.MemorialPaddingLeft = attr.MemorialPaddingLeft ?? 0;
            dto.MemorialPaddingRight = attr.MemorialPaddingRight ?? 0;
            dto.MemorialPaddingBottom = attr.MemorialPaddingBottom ?? 0;
            dto.PhotoVerticalAlignment = attr.PhotoVerticalAlignment;
            dto.PhotoHorizontalAlignment = attr.PhotoHorizontalAlignment;
            dto.IsMuted = attr.IsMuted;
            dto.MemorialPhotoEffect = attr.MemorialPhotoEffect;
            dto.ContentIntervalSec = attr.ContentIntervalSec;
            dto.IsBackgroundImageEnabled = attr.IsBackgroundImageEnabled;
            dto.BackgroundImageId = attr.BackgroundImageId;
            dto.BackgroundOrientation = attr.BackgroundOrientation ?? "HORIZONTAL";
            dto.BackgroundFlipHorizontal = attr.BackgroundFlipHorizontal;
            dto.BackgroundFlipVertical = attr.BackgroundFlipVertical;
            
            if (!string.IsNullOrEmpty(attr.VideoId))
            {
                var video = await _context.MediaSources.FindAsync(attr.VideoId);
                dto.VideoName = MediaDisplayName(video?.ShortName, video?.Name);
            }
            if (!string.IsNullOrEmpty(attr.MusicId))
            {
                var music = await _context.MediaSources.FindAsync(attr.MusicId);
                dto.MusicName = MediaDisplayName(music?.ShortName, music?.Name);
            }
            if (!string.IsNullOrEmpty(attr.BackgroundImageId))
            {
                var bgImage = await _context.MediaSources.FindAsync(attr.BackgroundImageId);
                dto.BackgroundImageName = MediaDisplayName(bgImage?.ShortName, bgImage?.Name);
                dto.BackgroundImageUrl = bgImage?.Url;
            }
        }

        await LoadOverlaysAndRibbonsAsync(dto);

        return dto;
    }

    /// <summary>
    /// 장비 생성 - 생성된 장비 ID 반환
    /// </summary>
    public async Task<DeviceDto> CreateAsync(DeviceCreateDto item)
    {
        _logger.LogInformation("새 장비를 생성합니다. Name: {Name}", item.Name);

        if (string.IsNullOrWhiteSpace(item.BuildingId))
        {
            throw new DeviceRegistrationException("건물을 고르십시오.");
        }

        var building = await _context.Buildings.FindAsync(item.BuildingId);
        if (building is null || building.IsDeleted)
        {
            throw new DeviceRegistrationException("고른 건물을 찾을 수 없습니다.");
        }

        // 등록 창은 회사를 묻지 않는다 — 회사는 건물이 정한다.
        var companyId = string.IsNullOrWhiteSpace(item.CompanyId) ? building.CompanyId : item.CompanyId;

        var code = item.Code?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            code = await GenerateCodeAsync(building, companyId);
        }
        else if (await _context.Devices.AnyAsync(d => d.Code == code && !d.IsDeleted))
        {
            throw new DeviceRegistrationException($"이미 쓰고 있는 코드입니다: {code}", DeviceRegistrationException.Duplicate);
        }

        var entity = new Device
        {
            Name = item.Name,
            ShortName = item.ShortName,
            Code = code,
            DeviceType = item.DeviceType,
            IpAddress = item.IpAddress,
            MacAddress = item.MacAddress,
            Status = item.Status,
            LastSeenAt = item.Status == "ONLINE" ? DateTime.UtcNow : null,
            SortOrder = item.SortOrder,
            BuildingId = item.BuildingId,
            FloorId = item.FloorId,
            RoomId = item.RoomId,
            CompanyId = companyId,
        };

        _context.Devices.Add(entity);
        await _context.SaveChangesAsync();

        // 실시간 변경 알림 송신
        try
        {
            await _deviceHubSender.SendDeviceChangedByDeviceIdAsync(entity.Code);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SignalR 장비 생성 알림 전송 중 에러 발생");
        }

        _logger.LogInformation("장비 생성 완료. Id: {Id}, Code: {Code}", entity.Id, entity.Code);
        return MapToDto(entity);
    }

    /// <summary>코드를 비워 보냈을 때 짓는다 — [건물약어]-[생성월]-[회사 안 4자리 번호]. 지운 기기가 있으면 개수로 센 번호가 겹치므로 빈 번호까지 올린다.</summary>
    private async Task<string> GenerateCodeAsync(Building building, string? companyId)
    {
        if (string.IsNullOrWhiteSpace(building.Abbreviation))
        {
            throw new DeviceRegistrationException(
                $"건물 「{building.Name}」에 약어가 없어 코드를 지을 수 없습니다. 코드를 직접 넣거나 건물 약어를 먼저 설정하십시오.");
        }

        var prefix = $"{building.Abbreviation}-{AppTime.UtcNow:MM}-";
        var next = await _context.Devices.CountAsync(d => d.CompanyId == companyId) + 1;
        var taken = await _context.Devices
            .Where(d => d.Code.StartsWith(prefix) && !d.IsDeleted)
            .Select(d => d.Code)
            .ToListAsync();

        while (taken.Contains($"{prefix}{next:D4}"))
        {
            next++;
        }

        return $"{prefix}{next:D4}";
    }

    /// <summary>
    /// 장비 수정 - 성공 여부 반환
    /// </summary>
    public async Task<DeviceDto?> UpdateAsync(string id, DeviceUpdateDto item)
    {
        _logger.LogInformation("장비 정보를 수정합니다. Id: {Id}", id);

        var entity = await _context.Devices.FindAsync(id);
        if (entity == null)
        {
            return null;
        }

        entity.Name = item.Name;
        entity.ShortName = item.ShortName;
        entity.DeviceType = item.DeviceType;
        entity.IpAddress = item.IpAddress;
        entity.MacAddress = item.MacAddress;
        entity.Status = item.Status;
        if (item.Status == "ONLINE")
        {
            entity.LastSeenAt = DateTime.UtcNow;
        }
        entity.SortOrder = item.SortOrder;
        entity.BuildingId = item.BuildingId;
        entity.FloorId = item.FloorId;
        entity.RoomId = item.RoomId;
        entity.CompanyId = item.CompanyId;
        entity.UpdatedAt = DateTime.UtcNow;

        try
        {
            _context.Entry(entity).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            // 실시간 변경 알림 송신
            try
            {
                await _deviceHubSender.SendDeviceChangedByDeviceIdAsync(id);
                _logger.LogInformation("장비 수정 완료 SignalR 알림 송신. Code: {Code}", entity.Code);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 장비 수정 알림 전송 중 에러 발생");
            }

            _logger.LogInformation("장비 수정 완료. Code: {Code}", entity.Code);
            return MapToDto(entity);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "장비 수정 중 오류가 발생했습니다. Code: {Code}", entity.Code);
            throw;
        }
    }

    /// <summary>
    /// 장비 삭제 - 성공 여부 반환
    /// </summary>
    public async Task<bool> DeleteAsync(string id)
    {
        _logger.LogInformation("장비를 삭제합니다. Id: {Id}", id);

        var entity = await _context.Devices.FindAsync(id);
        if (entity == null)
        {
            _logger.LogWarning("삭제할 장비를 찾을 수 없습니다. Id: {Id}", id);
            return false;
        }

        try
        {
            _context.Devices.Remove(entity);
            await _context.SaveChangesAsync();
            _logger.LogInformation("장비 삭제 완료. Code: {Code}", entity.Code);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "장비 삭제 중 오류가 발생했습니다. Code: {Code}", entity.Code);
            throw;
        }
    }

    /// <summary>값이 같으면 이 시간 동안은 다시 쓰지 않는다 — 플레이어가 60초 하트비트마다 보고한다.</summary>
    internal static readonly TimeSpan PlayerRuntimeRefresh = TimeSpan.FromMinutes(10);

    public async Task<bool> UpdatePlayerRuntimeAsync(string deviceCode, string? platform, string? version, string? runtime, string? userAgent = null)
    {
        var entity = await _context.Devices.FirstOrDefaultAsync(d => d.Code == deviceCode && !d.IsDeleted);
        if (entity == null)
        {
            return false;
        }

        var agent = Clip(userAgent, 400);
        var sniffed = PlayerAgentSniffer.Sniff(agent);
        var reported = Clip(platform?.Trim().ToLowerInvariant(), 20);

        string? newPlatform;
        string? newRuntime;
        if (reported is not null)
        {
            newPlatform = reported;
            // 브라우저판이 보내는 것은 브라우저 이름뿐이다 — 판과 OS 는 접속 UA 가 더 많이 안다.
            newRuntime = reported == "web" && sniffed is { Platform: "web" } web ? web.Runtime : Clip(runtime, 200);
        }
        else if (sniffed is { } s)
        {
            newPlatform = s.Platform;
            newRuntime = s.Runtime;
        }
        else if (PlayerAgentSniffer.IsNativeApp(agent) && entity.PlayerPlatform == "web")
        {
            // 브라우저로 돌던 장비코드가 설치본으로 옮겨 갔는데 그 설치본이 플랫폼을 안 보낸다.
            newPlatform = null;
            newRuntime = null;
        }
        else
        {
            // 플랫폼을 안 보내는 옛 플레이어는 상세도 모른다 — 남아 있던 값을 지우지 않는다.
            newPlatform = entity.PlayerPlatform;
            newRuntime = entity.PlayerRuntime;
        }

        var newVersion = Clip(version, 50) ?? entity.PlayerVersion;
        var newAgent = agent ?? entity.PlayerAgent;

        var now = AppTime.UtcNow;
        var same = newPlatform == entity.PlayerPlatform
            && newVersion == entity.PlayerVersion
            && newRuntime == entity.PlayerRuntime
            && newAgent == entity.PlayerAgent;
        if (same && entity.PlayerReportedAt is { } at && now - at < PlayerRuntimeRefresh)
        {
            return true;
        }

        entity.PlayerPlatform = newPlatform;
        entity.PlayerVersion = newVersion;
        entity.PlayerRuntime = newRuntime;
        entity.PlayerAgent = newAgent;
        entity.PlayerReportedAt = now;
        await _context.SaveChangesAsync();
        return true;
    }

    private static string? Clip(string? value, int max)
    {
        var v = value?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        return v.Length <= max ? v : v[..max];
    }

    /// <summary>
    /// 장비 상태 및 마지막 확인 시간 업데이트
    /// </summary>
    public async Task<bool> UpdateStatusAsync(string deviceCode, string status, string? ipAddress = null, string? macAddress = null, string? publicIpAddress = null)
    {
        _logger.LogInformation("장비 상태를 업데이트합니다. Code: {Code}, Status: {Status}, IP: {IP}, MAC: {MAC}, PublicIP: {PublicIP}", deviceCode, status, ipAddress, macAddress, publicIpAddress);

        var entity = await _context.Devices.FirstOrDefaultAsync(d => d.Code == deviceCode && !d.IsDeleted);
        if (entity == null)
        {
            _logger.LogWarning("상태를 업데이트할 장비를 찾을 수 없습니다. Code: {Code}", deviceCode);
            return false;
        }

        var now = AppTime.UtcNow;
        entity.Status = status;
        entity.LastSeenAt = now;
        entity.UpdatedAt = now;

        if (!string.IsNullOrEmpty(ipAddress))
        {
            entity.IpAddress = ipAddress;
        }
        if (!string.IsNullOrEmpty(macAddress))
        {
            entity.MacAddress = macAddress;
        }
        if (!string.IsNullOrEmpty(publicIpAddress) && publicIpAddress != "::1" && publicIpAddress != "127.0.0.1")
        {
            entity.PublicIpAddress = publicIpAddress;
        }

        try
        {
            _context.Entry(entity).State = EntityState.Modified;
            await _context.SaveChangesAsync();

            if (status == "ONLINE")
            {
                await ReleaseSameMachineAsync(entity, macAddress, ipAddress, now);
            }
            else
            {
                DeviceHub.ClearCpuTemperature(entity.Code);
            }

            // 실시간 변경 알림 송신
            try
            {
                await _deviceHubSender.SendDeviceStatusChangedAsync(entity.Code, status);
                await _deviceHubSender.SendDeviceChangedByDeviceIdAsync(entity.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 장비 상태 변경 알림 전송 중 에러 발생");
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "장비 상태 업데이트 중 오류 발생. Code: {Code}", deviceCode);
            throw;
        }
    }

    // ────────────────────────────────────────────────────────
    // private helper
    // ────────────────────────────────────────────────────────

    /// <summary>
    /// 한 기기가 장비코드를 바꿔 가며 등록하면 옛 코드 줄이 그 기기의 MAC·IP 를 계속 들고 있어
    /// 다음 등록 때 서로를 끈다. 지금 등록한 코드만 기기 식별값을 갖도록 다른 줄을 비운다.
    /// 플레이어 등록은 익명이라 다른 회사 장비는 건드리지 않는다.
    /// </summary>
    private async Task ReleaseSameMachineAsync(Device entity, string? reportedMac, string? reportedIp, DateTime now)
    {
        var sameCompany = _context.Devices.Where(d => d.Id != entity.Id && !d.IsDeleted && d.CompanyId == entity.CompanyId);
        // 줄에 남은 값이 아니라 이번에 기기가 보낸 값으로 견준다 — 남은 값은 다른 기기 것일 수 있다.
        var mac = NormalizeMac(reportedMac);
        List<Device> others;

        if (mac != null)
        {
            // 저장된 표기가 섞여 있어(9C-6B-…, dc:a6:…) 구분자를 걷고 대문자로 맞춰 견준다.
            others = await sameCompany
                .Where(d => d.MacAddress != null
                    && d.MacAddress.Replace("-", "").Replace(":", "").Replace(".", "").Replace(" ", "").ToUpper() == mac)
                .ToListAsync();

            foreach (var other in others)
            {
                // 같은 MAC 과 함께 찍힌 IP 는 그 기기가 보낸 것이라 함께 비운다.
                other.MacAddress = null;
                other.IpAddress = null;
            }
        }
        else if (IsUsableIp(reportedIp) && !string.IsNullOrEmpty(entity.PublicIpAddress))
        {
            // MAC 을 못 읽은 기기. 사설 IP 는 현장마다 겹치므로 공인 IP 까지 같아야 같은 망으로 본다.
            // 같은 망에서 한 IP 를 둘이 동시에 쥘 수는 없으니 ONLINE 만 끄고, 식별값은 확신이 없어 남긴다.
            others = await sameCompany
                .Where(d => d.Status == "ONLINE"
                    && d.IpAddress == reportedIp
                    && d.PublicIpAddress == entity.PublicIpAddress)
                .ToListAsync();
        }
        else
        {
            return;
        }

        if (others.Count == 0) return;

        var wasOnline = others.Where(d => d.Status == "ONLINE").Select(d => d.Id).ToHashSet();
        foreach (var other in others)
        {
            other.Status = "OFFLINE";
            other.UpdatedAt = now;
            DeviceHub.ClearCpuTemperature(other.Code);
            _logger.LogInformation("동일 기기 감지로 옛 장비코드를 비우고 오프라인 처리. OldCode: {OtherCode}, NewCode: {Code}", other.Code, entity.Code);
        }
        await _context.SaveChangesAsync();

        foreach (var other in others)
        {
            try
            {
                if (wasOnline.Contains(other.Id))
                {
                    await _deviceHubSender.SendDeviceStatusChangedAsync(other.Code, "OFFLINE");
                }
                await _deviceHubSender.SendDeviceChangedByDeviceIdAsync(other.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "이전 장비 상태 변경 알림 전송 실패. Code: {OtherCode}", other.Code);
            }
        }
    }

    /// <summary>
    /// MAC 을 구분자 없는 대문자 12자리로 맞춘다. 플레이어가 못 읽었을 때 보내는 「알 수 없음」·「조회 중...」이나
    /// 00…·FF… 처럼 기기를 가리키지 않는 값은 null 이다.
    /// </summary>
    internal static string? NormalizeMac(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return null;
        var hex = new string(mac.Where(c => c is not ('-' or ':' or '.' or ' ')).ToArray()).ToUpperInvariant();
        if (hex.Length != 12 || !hex.All(Uri.IsHexDigit)) return null;
        if (hex == "000000000000" || hex == "FFFFFFFFFFFF") return null;
        return hex;
    }

    private static bool IsUsableIp(string? ip) =>
        System.Net.IPAddress.TryParse(ip, out var addr)
        && !System.Net.IPAddress.IsLoopback(addr)
        && !addr.Equals(System.Net.IPAddress.Any);

    /// <summary>
    /// 장비 상세에 문구·리본을 싣는다. 고인 경로로만 주면 고인이 배정되지 않은 장비에서는
    /// 자리 설정이 통째로 안 내려가 「설정이 사라졌다」로 보인다.
    /// </summary>
    private async Task LoadOverlaysAndRibbonsAsync(DeviceDto dto)
    {
        dto.DeviceTextOverlays = await _context.DeviceTextOverlays
            .AsNoTracking()
            .Where(o => o.DeviceId == dto.Id && !o.IsDeleted)
            .OrderBy(o => o.SortOrder)
            .ThenBy(o => o.CreatedAt)
            .Select(o => new DeviceTextOverlayDto
            {
                Id = o.Id,
                DeviceId = o.DeviceId,
                SourceKind = o.SourceKind,
                TextContent = o.TextContent,
                FontSize = o.FontSize,
                FontColor = o.FontColor,
                BackgroundColor = o.BackgroundColor,
                TextAlign = o.TextAlign,
                FontWeight = o.FontWeight,
                PositionLeft = o.PositionLeft,
                PositionTop = o.PositionTop,
                Width = o.Width,
                Height = o.Height,
                FlipHorizontal = o.FlipHorizontal,
                FlipVertical = o.FlipVertical,
                SortOrder = o.SortOrder,
                Remark = o.Remark,
            })
            .ToListAsync();

        // 장식 그림이 지워져도 리본 자체는 내려보낸다(왼쪽 결합) — 안 그러면 자리 설정만 조용히 빈다.
        dto.DeviceRibbons = await (
            from r in _context.DeviceRibbons.AsNoTracking().Where(r => r.DeviceId == dto.Id && !r.IsDeleted)
            join m in _context.MediaSources on r.MediaSourceId equals m.Id into mj
            from m in mj.DefaultIfEmpty()
            orderby r.SortOrder, r.CreatedAt
            select new DeviceRibbonDto
            {
                Id = r.Id,
                DeviceId = r.DeviceId,
                MediaSourceId = r.MediaSourceId,
                MediaSourceName = m != null ? m.Name : null,
                MediaSourceUrl = m != null ? m.Url : null,
                MediaSourceThumbnailUrl = m != null ? m.ThumbnailUrl : null,
                PositionLeft = r.PositionLeft,
                PositionTop = r.PositionTop,
                Width = r.Width,
                Height = r.Height,
                FlipHorizontal = r.FlipHorizontal,
                FlipVertical = r.FlipVertical,
                SortOrder = r.SortOrder,
                Remark = r.Remark,
            }).ToListAsync();
    }

    private static string? MediaDisplayName(string? shortName, string? name)
    {
        if (!string.IsNullOrWhiteSpace(shortName))
        {
            return shortName.Trim();
        }

        return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
    }

    private static DeviceDto MapToDto(Device d)
    {
        var floor = d.Floor ?? d.Room?.Floor;
        var building = d.Building ?? floor?.Building;
        var cpuTemp = string.Equals(d.Status, "ONLINE", StringComparison.OrdinalIgnoreCase)
            ? DeviceHub.GetCpuTemperature(d.Code)
            : null;

        return new()
        {
            Id = d.Id,
            Name = d.Name,
            ShortName = d.ShortName,
            Code = d.Code,
            DeviceType = d.DeviceType,
            IpAddress = d.IpAddress,
            MacAddress = d.MacAddress,
            PublicIpAddress = d.PublicIpAddress,
            Status = d.Status,
            LastSeenAt = d.LastSeenAt,
            CpuTemperature = cpuTemp?.TemperatureCelsius,
            CpuTemperatureReportedAt = cpuTemp?.ReportedAt,
            PlayerPlatform = d.PlayerPlatform,
            PlayerVersion = d.PlayerVersion,
            PlayerRuntime = d.PlayerRuntime,
            PlayerReportedAt = d.PlayerReportedAt,
            PlayerAgent = d.PlayerAgent,
            SortOrder = d.SortOrder,
            BuildingId = d.BuildingId ?? building?.Id,
            FloorId = d.FloorId ?? floor?.Id,
            RoomId = d.RoomId,
            CompanyId = d.CompanyId,
            BuildingName = building?.Name,
            FloorName = floor?.Name,
            RoomName = d.Room?.Name,
            BuildingShortName = building?.ShortName ?? building?.Name,
            FloorShortName = floor?.Name,
            RoomShortName = d.Room?.ShortName ?? d.Room?.Name,
        };
    }
}
