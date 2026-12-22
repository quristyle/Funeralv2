using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace funeralv2Api.Services;

/// <inheritdoc cref="IInfoService"/>
public class InfoService : IInfoService
{
    private readonly AppDbContext _dbContext;

    // 고인·호실 점유 판정은 이쪽이 정본이다. 미리보기 모형도 같은 눈으로 봐야 플레이어와 어긋나지 않는다.
    private readonly IDeceasedService _deceasedService;

    public InfoService(AppDbContext dbContext, IDeceasedService deceasedService)
    {
        _dbContext = dbContext;
        _deceasedService = deceasedService;
    }

    // ── 호실 히스토리 ───────────────────────────────────────────

    /// <inheritdoc />
    public async Task<List<RoomHistoryDto>> GetRoomHistoriesAsync(
        string? buildingId, string? roomId, DateTime? from, DateTime? to,
        string? keyword, bool? inUse)
    {
        var roomQuery = _dbContext.Rooms.Where(r => !r.IsDeleted);

        if (!string.IsNullOrWhiteSpace(buildingId))
        {
            roomQuery = roomQuery.Where(r => r.BuildingId == buildingId);
        }

        if (!string.IsNullOrWhiteSpace(roomId))
        {
            roomQuery = roomQuery.Where(r => r.Id == roomId);
        }

        var rooms = await roomQuery.AsNoTracking().ToDictionaryAsync(r => r.Id);
        if (rooms.Count == 0)
        {
            return new List<RoomHistoryDto>();
        }

        var roomIds = rooms.Keys.ToList();

        var assignQuery = _dbContext.DeceasedRooms
            .Where(a => !a.IsDeleted && roomIds.Contains(a.RoomId));

        // 기간이 겹치는 것을 고른다 — 기간 안에 시작했거나 아직 안 끝난 것.
        if (from.HasValue)
        {
            assignQuery = assignQuery.Where(a => a.EndTime == null || a.EndTime >= from.Value);
        }

        if (to.HasValue)
        {
            assignQuery = assignQuery.Where(a => a.StartTime <= to.Value);
        }

        // 사용 중 / 출상. 끝난 시각이 있는지로 가린다 (DTO 의 InUse 와 같은 판정이다).
        if (inUse.HasValue)
        {
            assignQuery = inUse.Value
                ? assignQuery.Where(a => a.EndTime == null)
                : assignQuery.Where(a => a.EndTime != null);
        }

        // 성명 검색: 이름은 고인 쪽에 있으므로 먼저 고인 키를 구해 배정 질의에 넣는다(배정부터 읽으면 행이 불어난다).
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var trimmed = keyword.Trim();
            var matchedIds = await _dbContext.Deceaseds
                .Where(d => EF.Functions.ILike(d.Name, $"%{trimmed}%"))
                .Select(d => d.Id)
                .ToListAsync();

            if (matchedIds.Count == 0)
            {
                return new List<RoomHistoryDto>();
            }

            assignQuery = assignQuery.Where(a => matchedIds.Contains(a.DeceasedId));
        }

        var assignments = await assignQuery.AsNoTracking().ToListAsync();
        if (assignments.Count == 0)
        {
            return new List<RoomHistoryDto>();
        }

        var deceasedIds = assignments.Select(a => a.DeceasedId).Distinct().ToList();

        var deceaseds = await _dbContext.Deceaseds
            .Where(d => deceasedIds.Contains(d.Id))
            .AsNoTracking()
            .ToDictionaryAsync(d => d.Id);

        var buildings = await _dbContext.Buildings.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name);
        var floors = await _dbContext.Floors.AsNoTracking().ToDictionaryAsync(f => f.Id, f => f.Name);

        var now = DateTime.UtcNow;

        return assignments
            .Select(a =>
            {
                var room = rooms[a.RoomId];
                deceaseds.TryGetValue(a.DeceasedId, out var deceased);

                return new RoomHistoryDto
                {
                    Id = a.Id,
                    RoomId = room.Id,
                    RoomName = room.Name,
                    FloorName = floors.TryGetValue(room.FloorId, out var fn) ? fn : null,
                    BuildingId = room.BuildingId,
                    BuildingName = buildings.TryGetValue(room.BuildingId, out var bn) ? bn : null,
                    DeceasedId = a.DeceasedId,
                    DeceasedName = deceased?.Name ?? "(삭제된 고인)",
                    Gender = deceased?.Gender,
                    Age = deceased?.Age,
                    MemorialPhotoFileId = deceased?.MemorialEditedPhotoFileId ?? deceased?.MemorialPhotoFileId,
                    MemorialPhotoUrl = deceased?.MemorialEditedPhotoUrl ?? deceased?.MemorialPhotoUrl,
                    StartTime = a.StartTime,
                    EndTime = a.EndTime,
                    UseDays = StatusService.CountDays(a.StartTime, a.EndTime, now),
                    DepartureDate = deceased?.BurialDate,
                    BurialPlot = deceased?.BurialPlot,
                    InUse = a.EndTime == null,
                    Departed = a.EndTime != null,
                    Status = deceased?.Status ?? string.Empty,
                };
            })
            .OrderByDescending(h => h.StartTime)
            .ToList();
    }

    // ── 고인 정보 조회 ──────────────────────────────────────────

    /// <inheritdoc />
    public async Task<List<DeceasedLookupDto>> SearchDeceasedAsync(
        string? keyword, string? buildingId, string? roomId, DateTime? from, DateTime? to, string? status)
    {
        var query = _dbContext.Deceaseds.Where(d => !d.IsDeleted);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(d =>
                EF.Functions.ILike(d.Name, $"%{k}%")
                || (d.BurialPlot != null && EF.Functions.ILike(d.BurialPlot, $"%{k}%"))
                || (d.Remark != null && EF.Functions.ILike(d.Remark, $"%{k}%")));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(d => d.Status == status);
        }

        if (from.HasValue)
        {
            query = query.Where(d => d.DeathDate >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(d => d.DeathDate <= to.Value);
        }

        var deceaseds = await query
            .OrderByDescending(d => d.DeathDate)
            .AsNoTracking()
            .ToListAsync();

        if (deceaseds.Count == 0)
        {
            return new List<DeceasedLookupDto>();
        }

        var ids = deceaseds.Select(d => d.Id).ToList();

        var assignments = await _dbContext.DeceasedRooms
            .Where(a => !a.IsDeleted && ids.Contains(a.DeceasedId))
            .AsNoTracking()
            .ToListAsync();

        // 고인 한 명이 방을 옮겼을 수 있다. 가장 최근 배정을 대표로 삼는다.
        var latest = assignments
            .GroupBy(a => a.DeceasedId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.StartTime).First());

        var rooms = await _dbContext.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Id);
        var buildings = await _dbContext.Buildings.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name);
        var floors = await _dbContext.Floors.AsNoTracking().ToDictionaryAsync(f => f.Id, f => f.Name);

        var mourners = await _dbContext.DeceasedMourners
            .Where(m => !m.IsDeleted && ids.Contains(m.DeceasedId))
            .AsNoTracking()
            .ToListAsync();

        var mournerByDeceased = mourners
            .GroupBy(m => m.DeceasedId)
            .ToDictionary(
                g => g.Key,
                g => string.Join(", ", g.OrderByDescending(m => m.IsChief).ThenBy(m => m.SortOrder).Select(m => m.Name)));

        var result = new List<DeceasedLookupDto>(deceaseds.Count);

        foreach (var d in deceaseds)
        {
            latest.TryGetValue(d.Id, out var assign);
            Entities.Room? room = null;
            if (assign is not null)
            {
                rooms.TryGetValue(assign.RoomId, out room);
            }

            // 건물·호실로 좁히는 것은 배정이 있어야 판단할 수 있어 여기서 거른다.
            if (!string.IsNullOrWhiteSpace(buildingId) && room?.BuildingId != buildingId)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(roomId) && room?.Id != roomId)
            {
                continue;
            }

            result.Add(new DeceasedLookupDto
            {
                Id = d.Id,
                Name = d.Name,
                Gender = d.Gender,
                Age = d.Age,
                Religion = d.Religion,
                MemorialPhotoFileId = d.MemorialEditedPhotoFileId ?? d.MemorialPhotoFileId,
                MemorialPhotoUrl = d.MemorialEditedPhotoUrl ?? d.MemorialPhotoUrl,
                DeathDate = d.DeathDate,
                FuneralDate = d.FuneralDate,
                BurialDate = d.BurialDate,
                BurialPlot = d.BurialPlot,
                Status = d.Status,
                RoomId = room?.Id,
                RoomName = room?.Name,
                FloorName = room != null && floors.TryGetValue(room.FloorId, out var fn) ? fn : null,
                BuildingId = room?.BuildingId,
                BuildingName = room != null && buildings.TryGetValue(room.BuildingId, out var bn) ? bn : null,
                StartTime = assign?.StartTime,
                EndTime = assign?.EndTime,
                MournerNames = mournerByDeceased.TryGetValue(d.Id, out var mn) ? mn : null,
                CreatedAt = d.CreatedAt,
            });
        }

        return result;
    }

    // ── 나의 정보 ───────────────────────────────────────────────

    /// <inheritdoc />
    public async Task<MyInfoDto> GetMyInfoAsync(string userId, string? role)
    {
        var settings = await _dbContext.AccountSettings
            .Where(s => s.UserId == userId && !s.IsDeleted)
            .AsNoTracking()
            .ToListAsync();

        var buildingCount = await _dbContext.Buildings.CountAsync(b => !b.IsDeleted);
        var roomsInUse = await _dbContext.DeceasedRooms.CountAsync(a => !a.IsDeleted && a.EndTime == null);

        return new MyInfoDto
        {
            UserId = userId,
            Role = role,
            BuildingCount = buildingCount,
            RoomsInUse = roomsInUse,
            Settings = SettingCatalog.Merge(settings),
        };
    }

    // ── 미리보기 ────────────────────────────────────────────────

    /// <inheritdoc />
    public async Task<List<DevicePreviewDto>> GetDevicePreviewsAsync(
        string? buildingId, string? floorId, string? roomId, string? deviceType)
    {
        var query = _dbContext.Devices.Where(d => !d.IsDeleted);

        if (!string.IsNullOrWhiteSpace(buildingId))
        {
            query = query.Where(d => d.BuildingId == buildingId);
        }

        // 층은 장비에 직접 배정되기도 하고 호실을 통해 붙기도 한다. 장비의 floor_id 만 보면 호실에 든 장비가 통째로 빠진다(DeviceService.GetByFilterAsync 와 같은 판정).
        if (!string.IsNullOrWhiteSpace(floorId))
        {
            query = query.Where(d => d.FloorId == floorId || (d.Room != null && d.Room.FloorId == floorId));
        }

        if (!string.IsNullOrWhiteSpace(roomId))
        {
            query = query.Where(d => d.RoomId == roomId);
        }

        if (!string.IsNullOrWhiteSpace(deviceType))
        {
            query = query.Where(d => d.DeviceType == deviceType);
        }

        var devices = await query
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Name)
            .AsNoTracking()
            .ToListAsync();

        if (devices.Count == 0)
        {
            return new List<DevicePreviewDto>();
        }

        var rooms = await _dbContext.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name);
        var buildings = await _dbContext.Buildings.AsNoTracking()
            .ToDictionaryAsync(b => b.Id, b => new { b.Name, b.ShortName });
        var floors = await _dbContext.Floors.AsNoTracking()
            .ToDictionaryAsync(f => f.Id, f => f.Name);

        var deviceIds = devices.Select(d => d.Id).ToList();

        var attributes = await _dbContext.DeviceAttributes.AsNoTracking()
            .Where(a => deviceIds.Contains(a.DeviceId))
            .ToDictionaryAsync(a => a.DeviceId);

        var ribbons = await _dbContext.DeviceRibbons.AsNoTracking()
            .Where(r => deviceIds.Contains(r.DeviceId) && !r.IsDeleted)
            .OrderBy(r => r.SortOrder)
            .ToListAsync();

        var overlays = await _dbContext.DeviceTextOverlays.AsNoTracking()
            .Where(o => deviceIds.Contains(o.DeviceId) && !o.IsDeleted)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();

        // 장식 그림 주소와 음원·영상 약어를 한 번에 푼다.
        var mediaIds = ribbons.Select(r => r.MediaSourceId)
            .Concat(attributes.Values.Select(a => a.MusicId).OfType<string>())
            .Concat(attributes.Values.Select(a => a.VideoId).OfType<string>())
            .Distinct()
            .ToList();

        var media = await _dbContext.MediaSources.AsNoTracking()
            .Where(m => mediaIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id);

        var ribbonsByDevice = ribbons.GroupBy(r => r.DeviceId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var overlaysByDevice = overlays.GroupBy(o => o.DeviceId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<DevicePreviewDto>(devices.Count);

        foreach (var d in devices)
        {
            attributes.TryGetValue(d.Id, out var attr);

            var dto = new DevicePreviewDto
            {
                Id = d.Id,
                Name = d.Name,
                DeviceCode = d.Code,
                DeviceType = d.DeviceType,
                RoomId = d.RoomId,
                RoomName = d.RoomId != null && rooms.TryGetValue(d.RoomId, out var rn) ? rn : null,
                BuildingId = d.BuildingId,
                BuildingName = d.BuildingId != null && buildings.TryGetValue(d.BuildingId, out var b) ? b.Name : null,
                BuildingShortName = d.BuildingId != null && buildings.TryGetValue(d.BuildingId, out var b2) ? (b2.ShortName ?? b2.Name) : null,
                FloorShortName = d.FloorId != null && floors.TryGetValue(d.FloorId, out var fn) ? fn : null,
                IsOnline = d.Status == "ONLINE",
                LastConnectedAt = d.LastSeenAt,

                Attribute = attr is null ? null : DeviceAttributeService.MapToDto(attr),
                Ribbons = ribbonsByDevice.TryGetValue(d.Id, out var rl)
                    ? rl.Select(r => ToRibbonDto(r, media)).ToList()
                    : [],
                Overlays = overlaysByDevice.TryGetValue(d.Id, out var ol)
                    ? ol.Select(ToOverlayDto).ToList()
                    : [],

                MusicShortName = ShortNameOf(attr?.IsMusicEnabled == true ? attr.MusicId : null, media),
                VideoShortName = ShortNameOf(attr?.IsVideoEnabled == true ? attr.VideoId : null, media),
            };

            // 모형에 실을 실제 자료. 장비 종류마다 플레이어가 읽는 것이 다르다.
            // 장비마다 한 번씩 묻는다 — 점유 판정을 여기서 다시 쓰면 플레이어와 어긋날 자리가 하나 더 생긴다.
            // 그 값으로 장비 열 대에 질의 140여 개다(한 대에 열넷). 장비가 수십이 되면 조건으로 좁혀 보아야 한다.
            if (!string.IsNullOrWhiteSpace(d.Code))
            {
                if (string.Equals(d.DeviceType, "ENTRANCE_GUIDE", StringComparison.OrdinalIgnoreCase))
                {
                    dto.GuideRooms = await _deceasedService.GetEntranceGuideRoomsByDeviceCodeAsync(d.Code);
                }
                else if (string.Equals(d.DeviceType, "KIOSK", StringComparison.OrdinalIgnoreCase))
                {
                    dto.GuideRooms = (await _deceasedService.GetKioskRoomsByDeviceCodeAsync(d.Code)).Rooms;
                }
                else
                {
                    dto.Deceased = await _deceasedService.GetDeceasedDetailByDeviceCodeAsync(d.Code);
                }
            }

            result.Add(dto);
        }

        return result;
    }

    private static string? ShortNameOf(string? mediaId, IReadOnlyDictionary<string, MediaSource> media)
    {
        if (string.IsNullOrWhiteSpace(mediaId) || !media.TryGetValue(mediaId, out var m))
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(m.ShortName) ? m.Name : m.ShortName;
    }

    private static DeviceTextOverlayDto ToOverlayDto(DeviceTextOverlay o) => new()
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
    };

    private static DeviceRibbonDto ToRibbonDto(DeviceRibbon r, IReadOnlyDictionary<string, MediaSource> media)
    {
        media.TryGetValue(r.MediaSourceId, out var m);

        return new DeviceRibbonDto
        {
            Id = r.Id,
            DeviceId = r.DeviceId,
            MediaSourceId = r.MediaSourceId,
            MediaSourceName = m?.Name,
            MediaSourceUrl = m?.Url,
            MediaSourceThumbnailUrl = m?.ThumbnailUrl,
            PositionLeft = r.PositionLeft,
            PositionTop = r.PositionTop,
            Width = r.Width,
            Height = r.Height,
            FlipHorizontal = r.FlipHorizontal,
            FlipVertical = r.FlipVertical,
            SortOrder = r.SortOrder,
            Remark = r.Remark,
        };
    }
}
