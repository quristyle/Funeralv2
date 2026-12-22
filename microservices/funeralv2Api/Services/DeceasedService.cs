using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;

namespace funeralv2Api.Services;

/// <summary>
/// 고인 관리 서비스 구현 클래스
/// </summary>
public class DeceasedService : IDeceasedService
{
    private readonly AppDbContext _context;
    private readonly ILogger<DeceasedService> _logger;
    private readonly IDeviceHubSender _deviceHubSender;
    private readonly IConfiguration _configuration;

    private readonly IMemoryCache _cache;
    private readonly IHttpClientFactory _httpClientFactory;

    /// FAM_TYPE 공통코드 캐시 키
    private const string FamTypeCacheKey = "common-code:FAM_TYPE";

    /// 공통코드는 거의 바뀌지 않으므로 넉넉히 캐시한다.
    private static readonly TimeSpan FamTypeCacheDuration = TimeSpan.FromMinutes(30);

    public DeceasedService(
        AppDbContext context,
        ILogger<DeceasedService> logger,
        IDeviceHubSender deviceHubSender,
        IConfiguration configuration,
        IMemoryCache cache,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _logger = logger;
        _deviceHubSender = deviceHubSender;
        _configuration = configuration;
        _cache = cache;
        _httpClientFactory = httpClientFactory;
    }

    /// <inheritdoc />
    public async Task<List<DeceasedDto>> GetDeceasedListAsync(DeceasedSearchDto searchDto)
    {
        _logger.LogInformation("Fetching deceased list with filters");

        // 1. 기본 고인 쿼리 시작 (삭제되지 않은 고인)
        var query = _context.Deceaseds.AsNoTracking().Where(x => !x.IsDeleted);

        // 2. 회사, 건물, 층, 호실 필터 적용
        // DeceasedRoom 배정 이력 테이블과 조인하여 조건에 맞는 이력이 하나라도 존재하는 고인만 골라냄
        if (!string.IsNullOrEmpty(searchDto.CompanyId) || 
            !string.IsNullOrEmpty(searchDto.BuildingId) || 
            !string.IsNullOrEmpty(searchDto.FloorId) || 
            !string.IsNullOrEmpty(searchDto.RoomId))
        {
            var matchedDeceasedIdsQuery = from dr in _context.DeceasedRooms.Where(x => !x.IsDeleted)
                                         join r in _context.Rooms.Where(x => !x.IsDeleted) on dr.RoomId equals r.Id
                                         join b in _context.Buildings.Where(x => !x.IsDeleted) on r.BuildingId equals b.Id
                                         select new { dr.DeceasedId, dr.RoomId, r.BuildingId, r.FloorId, b.CompanyId };

            if (!string.IsNullOrEmpty(searchDto.CompanyId))
                matchedDeceasedIdsQuery = matchedDeceasedIdsQuery.Where(x => x.CompanyId == searchDto.CompanyId);
            if (!string.IsNullOrEmpty(searchDto.BuildingId))
                matchedDeceasedIdsQuery = matchedDeceasedIdsQuery.Where(x => x.BuildingId == searchDto.BuildingId);
            if (!string.IsNullOrEmpty(searchDto.FloorId))
                matchedDeceasedIdsQuery = matchedDeceasedIdsQuery.Where(x => x.FloorId == searchDto.FloorId);
            if (!string.IsNullOrEmpty(searchDto.RoomId))
                matchedDeceasedIdsQuery = matchedDeceasedIdsQuery.Where(x => x.RoomId == searchDto.RoomId);

            var matchedIds = await matchedDeceasedIdsQuery.Select(x => x.DeceasedId).Distinct().ToListAsync();
            query = query.Where(x => matchedIds.Contains(x.Id));
        }

        // 3. 인적 정보 필터링 적용
        if (!string.IsNullOrEmpty(searchDto.Name))
            query = query.Where(x => x.Name.Contains(searchDto.Name));
        if (!string.IsNullOrEmpty(searchDto.Gender))
            query = query.Where(x => x.Gender == searchDto.Gender);
        if (searchDto.MinAge.HasValue)
            query = query.Where(x => x.Age >= searchDto.MinAge.Value);
        if (searchDto.MaxAge.HasValue)
            query = query.Where(x => x.Age <= searchDto.MaxAge.Value);
        if (!string.IsNullOrEmpty(searchDto.Religion))
            query = query.Where(x => x.Religion == searchDto.Religion);

        // 4. 기간 검색 필터 적용
        if (searchDto.RoomEnterStartDate.HasValue)
            query = query.Where(x => x.FuneralDate >= SpecifyUtc(searchDto.RoomEnterStartDate.Value));
        if (searchDto.RoomEnterEndDate.HasValue)
            query = query.Where(x => x.FuneralDate <= SpecifyUtc(searchDto.RoomEnterEndDate.Value));
        if (searchDto.FuneralStartDate.HasValue)
            query = query.Where(x => x.BurialDate >= SpecifyUtc(searchDto.FuneralStartDate.Value));
        if (searchDto.FuneralEndDate.HasValue)
            query = query.Where(x => x.BurialDate <= SpecifyUtc(searchDto.FuneralEndDate.Value));

        // 5. 장례 상태 필터 적용
        if (!string.IsNullOrEmpty(searchDto.Status))
            query = query.Where(x => x.Status == searchDto.Status);

        // 6. 고인 목록 순서 정렬 및 1차 로드
        var deceasedList = await query
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        if (!deceasedList.Any())
        {
            return new List<DeceasedDto>();
        }

        // 7. 배정된 호실 이력을 메모리 조인을 통해 텍스트로 합성하기 위해 모든 배정 이력, 호실, 건물, 층 정보를 일괄 로드
        var deceasedIds = deceasedList.Select(x => x.Id).ToList();
        
        var deceasedRooms = await (from dr in _context.DeceasedRooms.Where(x => !x.IsDeleted && deceasedIds.Contains(x.DeceasedId))
                                   join r in _context.Rooms.Where(x => !x.IsDeleted) on dr.RoomId equals r.Id
                                   join b in _context.Buildings.Where(x => !x.IsDeleted) on r.BuildingId equals b.Id
                                   join f in _context.Floors.Where(x => !x.IsDeleted) on r.FloorId equals f.Id into floors
                                   from floor in floors.DefaultIfEmpty()
                                   select new
                                   {
                                       dr.DeceasedId,
                                       dr.StartTime,
                                       RoomId = r.Id,
                                       BuildingId = b.Id,
                                       BuildingName = b.Name,
                                       BuildingShortName = b.ShortName,
                                       FloorId = r.FloorId,
                                       FloorName = floor != null ? floor.Name : "",
                                       RoomName = r.Name,
                                       RoomShortName = r.ShortName
                                   }).ToListAsync();

        // 7-2. 대표상주 목록 일괄 로드 (N+1 성능 저하 방지)
        var chiefMourners = await _context.DeceasedMourners
            .Where(x => !x.IsDeleted && x.IsChief && deceasedIds.Contains(x.DeceasedId))
            .Select(x => new { x.DeceasedId, x.Name })
            .ToListAsync();

        // 8. DTO 매핑 및 배정된 건물, 층, 호실 정보 문자열 결합 (예: "본관 2층 201호, 신관 3층 302호")
        var dtoList = deceasedList.Select(d =>
        {
            var roomsInfo = deceasedRooms
                .Where(r => r.DeceasedId == d.Id)
                .OrderByDescending(r => r.StartTime)
                .ToList();
            var primaryRoom = roomsInfo.FirstOrDefault();
            var roomNamesCombined = string.Join(",", roomsInfo.Select(r => !string.IsNullOrEmpty(r.RoomShortName) ? r.RoomShortName : r.RoomName).Where(name => !string.IsNullOrEmpty(name)));

            var chief = chiefMourners.FirstOrDefault(c => c.DeceasedId == d.Id);

            return new DeceasedDto
            {
                Id = d.Id,
                Name = d.Name,
                Gender = d.Gender,
                Age = d.Age,
                Religion = d.Religion,
                DeathDate = d.DeathDate,
                FuneralDate = d.FuneralDate,
                BurialDate = d.BurialDate,
                RoomId = primaryRoom?.RoomId,
                RoomName = string.IsNullOrEmpty(roomNamesCombined) ? null : roomNamesCombined,
                BuildingId = primaryRoom?.BuildingId,
                BuildingName = primaryRoom?.BuildingName,
                BuildingShortName = primaryRoom?.BuildingShortName ?? primaryRoom?.BuildingName,
                FloorId = primaryRoom?.FloorId,
                FloorName = string.IsNullOrWhiteSpace(primaryRoom?.FloorName) ? null : primaryRoom.FloorName,
                Status = d.Status,
                MemorialPhotoUrl = d.MemorialPhotoUrl,
                MemorialPhotoFileId = d.MemorialPhotoFileId,
                MemorialEditedPhotoUrl = d.MemorialEditedPhotoUrl,
                MemorialEditedPhotoFileId = d.MemorialEditedPhotoFileId,
                MemorialPhotoGroupId = d.MemorialPhotoGroupId,
                FamilyPhotoGroupId = d.FamilyPhotoGroupId,
                ChiefMourner = chief?.Name
            };
        }).ToList();

        return dtoList;
    }

    /// <inheritdoc />
    public async Task<DeceasedDto> CreateDeceasedAsync(DeceasedCreateDto dto, string? actor = null)
    {
        _logger.LogInformation("Creating deceased: {Name}", dto.Name);

        var status = ValidateStatus(dto.Status);

        if (!string.IsNullOrEmpty(dto.RoomId))
        {
            await EnsureRoomAssignableAsync(dto.RoomId, deceasedId: null);
        }

        var id = Guid.NewGuid().ToString();
        var deceased = new Deceased
        {
            Id = id,
            Name = dto.Name,
            Gender = dto.Gender,
            Age = dto.Age,
            Religion = dto.Religion,
            DeathDate = SpecifyUtc(dto.DeathDate),
            FuneralDate = SpecifyUtc(dto.FuneralDate),
            BurialDate = SpecifyUtc(dto.BurialDate),
            // RoomId = dto.RoomId, // 직접 할당 대신 DeceasedRooms 테이블 사용
            Status = status,
            Remark = dto.Remark,
            CreatedBy = actor ?? "System",
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };

        _context.Deceaseds.Add(deceased);

        if (!string.IsNullOrEmpty(dto.RoomId))
        {
            var newRoomAssignment = new DeceasedRoom
            {
                Id = Guid.NewGuid().ToString(),
                DeceasedId = id,
                RoomId = dto.RoomId,
                StartTime = DateTime.UtcNow,
                IsDeleted = false
            };
            _context.DeceasedRooms.Add(newRoomAssignment);
        }

        await _context.SaveChangesAsync();

        if (!string.IsNullOrEmpty(dto.RoomId))
        {
            try { await _deviceHubSender.SendDeviceChangedByRoomIdAsync(dto.RoomId); } catch (Exception ex) { _logger.LogError(ex, "SignalR 알림 전송 중 에러"); }
        }

        // 룸 이름 조회를 위한 개별 바인딩
        string? roomName = null;
        if (!string.IsNullOrEmpty(dto.RoomId))
        {
            var r = await _context.Rooms.FirstOrDefaultAsync(x => x.Id == dto.RoomId && !x.IsDeleted);
            roomName = r?.Name;
        }

        return new DeceasedDto
        {
            Id = deceased.Id,
            Name = deceased.Name,
            Gender = deceased.Gender,
            Age = deceased.Age,
            Religion = deceased.Religion,
            DeathDate = deceased.DeathDate,
            FuneralDate = deceased.FuneralDate,
            BurialDate = deceased.BurialDate,
            RoomId = dto.RoomId,
            RoomName = roomName,
            Status = deceased.Status,
            Remark = deceased.Remark
        };
    }

    /// <inheritdoc />
    public async Task<DeceasedDto?> UpdateDeceasedAsync(string id, DeceasedUpdateDto dto, string? actor = null)
    {
        _logger.LogInformation("Updating deceased: {Id}", id);

        var status = ValidateStatus(dto.Status);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (deceased == null)
        {
            return null;
        }

        var currentRoomAssignment = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == id && !dr.IsDeleted)
            .OrderByDescending(dr => dr.StartTime)
            .FirstOrDefaultAsync();

        var oldRoomId = currentRoomAssignment?.RoomId;

        // 호실 변경 감지 및 처리
        if (oldRoomId != dto.RoomId)
        {
            if (!string.IsNullOrEmpty(dto.RoomId))
            {
                await EnsureRoomAssignableAsync(dto.RoomId, deceasedId: id);
            }

            if (currentRoomAssignment != null)
            {
                currentRoomAssignment.EndTime = DateTime.UtcNow;
                currentRoomAssignment.IsDeleted = true; // 이전 배정은 비활성화
            }

            if (!string.IsNullOrEmpty(dto.RoomId))
            {
                var newRoomAssignment = new DeceasedRoom
                {
                    Id = Guid.NewGuid().ToString(),
                    DeceasedId = id,
                    RoomId = dto.RoomId,
                    StartTime = DateTime.UtcNow,
                    IsDeleted = false
                };
                _context.DeceasedRooms.Add(newRoomAssignment);
            }
        }

        deceased.Name = dto.Name;
        deceased.Gender = dto.Gender;
        deceased.Age = dto.Age;
        deceased.Religion = dto.Religion;
        deceased.DeathDate = SpecifyUtc(dto.DeathDate);
        deceased.FuneralDate = SpecifyUtc(dto.FuneralDate);
        deceased.BurialDate = SpecifyUtc(dto.BurialDate);
        // deceased.RoomId = dto.RoomId; // 직접 업데이트 대신 DeceasedRooms 사용
        deceased.Status = status;
        deceased.Remark = dto.Remark;
        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        try 
        { 
            if (!string.IsNullOrEmpty(oldRoomId)) await _deviceHubSender.SendDeviceChangedByRoomIdAsync(oldRoomId);
            if (!string.IsNullOrEmpty(dto.RoomId) && dto.RoomId != oldRoomId) await _deviceHubSender.SendDeviceChangedByRoomIdAsync(dto.RoomId);
        } 
        catch (Exception ex) { _logger.LogError(ex, "SignalR 알림 전송 중 에러"); }

        string? roomName = null;
        if (!string.IsNullOrEmpty(dto.RoomId))
        {
            var r = await _context.Rooms.FirstOrDefaultAsync(x => x.Id == dto.RoomId && !x.IsDeleted);
            roomName = r?.Name;
        }

        return new DeceasedDto
        {
            Id = deceased.Id,
            Name = deceased.Name,
            Gender = deceased.Gender,
            Age = deceased.Age,
            Religion = deceased.Religion,
            DeathDate = deceased.DeathDate,
            FuneralDate = deceased.FuneralDate,
            BurialDate = deceased.BurialDate,
            RoomId = dto.RoomId,
            RoomName = roomName,
            Status = deceased.Status,
            Remark = deceased.Remark
        };
    }

    /// <inheritdoc />
    public async Task<bool> DeleteDeceasedAsync(string id, string? actor = null)
    {
        _logger.LogInformation("Soft deleting deceased: {Id}", id);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (deceased == null)
        {
            return false;
        }

        deceased.IsDeleted = true;
        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc />
    public async Task<DeceasedDetailDto?> GetDeceasedDetailAsync(string deceased_id)
    {
        _logger.LogInformation("Fetching deceased detail info: {Id}", deceased_id);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceased_id && !x.IsDeleted);

        



        if (deceased == null) return null;

        var effectiveRoomAssignment = await ResolveLastRoomAssignmentAsync(deceased_id);
        var roomId = effectiveRoomAssignment?.RoomId;
        var room = roomId != null ? await _context.Rooms.FirstOrDefaultAsync(r => r.Id == roomId && !r.IsDeleted) : null;

        var detail = new DeceasedDetailDto
        {
            Id = deceased.Id,
            Name = deceased.Name,
            Gender = deceased.Gender,
            Age = deceased.Age,
            Religion = deceased.Religion,
            DeathDate = deceased.DeathDate,
            FuneralDate = deceased.FuneralDate,
            BurialDate = deceased.BurialDate,
            RoomId = roomId, // 올바른 RoomId 사용
            RoomName = room?.Name,
            BuildingId = room?.BuildingId,
            Status = deceased.Status,
            Remark = deceased.Remark,
            Ssn = deceased.Ssn,
            CauseOfDeath = deceased.CauseOfDeath,
            BurialPlot = deceased.BurialPlot,
            MemorialPhotoUrl = deceased.MemorialPhotoUrl,
            MemorialPhotoFileId = deceased.MemorialPhotoFileId,
            MemorialEditedPhotoUrl = deceased.MemorialEditedPhotoUrl,
            MemorialEditedPhotoFileId = deceased.MemorialEditedPhotoFileId,
            MemorialPhotoGroupId = deceased.MemorialPhotoGroupId,
            FamilyPhotoGroupId = deceased.FamilyPhotoGroupId
        };

        detail.FamilyPhotos = await GetFileUrlsFromGroupAsync(deceased.FamilyPhotoGroupId);

        // ... (상주, 계약자, 담당자, 시설이용, 호실이력 등 나머지 조회 로직은 동일)

        // 1. 상주 목록 조회
        var mourners = await _context.DeceasedMourners
            .AsNoTracking()
            .Where(m => m.DeceasedId == deceased_id && !m.IsDeleted)
            .OrderBy(m => m.SortOrder)
            .Select(m => new DeceasedMournerDto
            {
                Id = m.Id,
                Name = m.Name,
                Relation = m.Relation,
                Contact = m.Contact,
                Email = m.Email,
                Address = m.Address,
                IsChief = m.IsChief,
                SortOrder = m.SortOrder
            }).ToListAsync();

        var famTypes = await GetFamTypeRelationNamesAsync();
        foreach (var m in mourners)
        {
            if (famTypes.TryGetValue(m.Relation, out var codeName))
            {
                m.RelationName = codeName;
            }
            else
            {
                m.RelationName = m.Relation;
            }
        }

        detail.Mourners = mourners;

        detail.ChiefMourner = detail.Mourners.FirstOrDefault(m => m.IsChief)?.Name;

        // 2. 계약자 조회
        var contractor = await _context.DeceasedContractors.FirstOrDefaultAsync(c => c.DeceasedId == deceased_id);
        if (contractor != null)
        {
            detail.Contractor = new DeceasedContractorDto
            {
                Name = contractor.Name,
                Contact = contractor.Contact,
                Relation = contractor.Relation,
                Address = contractor.Address,
                Remark = contractor.Remark,
                SignatureFileId = contractor.SignatureFileId
            };
        }

        // 3. 담당자 조회
        var manager = await _context.DeceasedManagers.FirstOrDefaultAsync(m => m.DeceasedId == deceased_id);
        if (manager != null)
        {
            detail.Manager = new DeceasedManagerDto
            {
                DirectorName = manager.DirectorName,
                DirectorContact = manager.DirectorContact,
                MutualAidCompany = manager.MutualAidCompany,
                StaffName = manager.StaffName,
                StaffContact = manager.StaffContact
            };
        }

        // 4. 시설이용 목록 조회
        detail.Facilities = await _context.DeceasedFacilities
            .Where(f => f.DeceasedId == deceased_id)
            .Select(f => new DeceasedFacilityDto
            {
                Id = f.Id,
                FacilityId = f.FacilityId,
                FacilityType = f.FacilityType,
                StartTime = f.StartTime,
                EndTime = f.EndTime,
                UseHours = f.UseHours,
                UnitPrice = f.UnitPrice,
                TotalPrice = f.TotalPrice,
                Remark = f.Remark
            }).ToListAsync();

        // 5. 호실지정 이력 조회
        detail.Rooms = await (from dr in _context.DeceasedRooms.Where(dr => dr.DeceasedId == deceased_id && !dr.IsDeleted)
                             join r in _context.Rooms on dr.RoomId equals r.Id into rooms
                             from roomInfo in rooms.DefaultIfEmpty()
                             orderby dr.StartTime descending
                             select new DeceasedRoomDto
                             {
                                 Id = dr.Id,
                                 RoomId = dr.RoomId,
                                 RoomName = roomInfo != null ? roomInfo.Name : null,
                                 StartTime = dr.StartTime,
                                 EndTime = dr.EndTime
                             }).ToListAsync();


        return detail;
    }

    /// <inheritdoc />
    public async Task<bool> SetPortraitAsync(string id, DeceasedPortraitDto dto, string? actor)
    {
        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (deceased == null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(dto.GroupId)) deceased.MemorialPhotoGroupId = dto.GroupId;
        deceased.MemorialPhotoFileId = string.IsNullOrWhiteSpace(dto.FileId) ? null : dto.FileId;
        deceased.MemorialPhotoUrl = deceased.MemorialPhotoFileId is null ? null
            : string.IsNullOrWhiteSpace(dto.Url) ? $"/api/file/download/{deceased.MemorialPhotoFileId}" : dto.Url;
        // 빈소 화면은 편집본을 앞세운다(InfoService). 사람이 대표를 골랐으면 그것이 보여야 한다.
        deceased.MemorialEditedPhotoFileId = null;
        deceased.MemorialEditedPhotoUrl = null;
        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var roomIds = await _context.DeceasedRooms
            .Where(x => x.DeceasedId == id && !x.IsDeleted && x.EndTime == null)
            .Select(x => x.RoomId)
            .ToListAsync();
        foreach (var roomId in roomIds.Distinct())
        {
            try
            {
                await _deviceHubSender.SendDeviceChangedByRoomIdAsync(roomId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 알림 전송 중 에러");
            }
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<DeceasedDetailDto?> SaveDeceasedDetailAsync(string id, DeceasedDetailDto dto, string? actor = null)
    {
        _logger.LogInformation("Saving integrated deceased detail: {Id}", id);

        var actorName = actor ?? "System";
        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        var isNew = deceased == null;
        var oldStatus = isNew ? null : DeceasedStatus.Normalize(deceased!.Status);
        var newStatus = ValidateStatus(dto.Status);

        if (deceased == null)
        {
            id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id;
            deceased = new Deceased
            {
                Id = id,
                CreatedBy = actorName,
                CreatedAt = DateTime.UtcNow,
                IsDeleted = false
            };
            _context.Deceaseds.Add(deceased);
        }

        // 1. 고인 기본 정보 갱신
        deceased.Name = dto.Name;
        deceased.Gender = dto.Gender;
        deceased.Age = dto.Age;
        deceased.Religion = dto.Religion;
        deceased.DeathDate = SpecifyUtc(dto.DeathDate);
        deceased.FuneralDate = SpecifyUtc(dto.FuneralDate);
        deceased.BurialDate = SpecifyUtc(dto.BurialDate);
        deceased.Status = newStatus;
        deceased.Remark = dto.Remark;
        deceased.Ssn = dto.Ssn;
        deceased.CauseOfDeath = dto.CauseOfDeath;
        deceased.BurialPlot = dto.BurialPlot;
        deceased.MemorialPhotoUrl = dto.MemorialPhotoUrl;
        deceased.MemorialPhotoFileId = dto.MemorialPhotoFileId;
        deceased.MemorialEditedPhotoUrl = dto.MemorialEditedPhotoUrl;
        deceased.MemorialEditedPhotoFileId = dto.MemorialEditedPhotoFileId;
        // 보관함은 화면이 사진을 올리는 즉시 따로 저장한다(SetPortraitAsync). 그 값을 모르는 옛 화면이 비워 보내도 지우지 않는다.
        if (!string.IsNullOrWhiteSpace(dto.MemorialPhotoGroupId)) deceased.MemorialPhotoGroupId = dto.MemorialPhotoGroupId;
        deceased.FamilyPhotoGroupId = dto.FamilyPhotoGroupId;
        deceased.UpdatedBy = actorName;
        deceased.UpdatedAt = DateTime.UtcNow;

        // 2. 상주 정보 병합 (Merge)
        var existingMourners = await _context.DeceasedMourners.Where(m => m.DeceasedId == id).ToListAsync();
        // 삭제 처리 (DTO에 존재하지 않는 기존 항목)
        var dtoMournerIds = dto.Mourners.Where(m => !string.IsNullOrEmpty(m.Id)).Select(m => m.Id).ToList();
        foreach (var em in existingMourners.Where(em => !em.IsDeleted && !dtoMournerIds.Contains(em.Id)))
        {
            em.IsDeleted = true;
        }
        // 추가 및 수정 처리
        foreach (var mDto in dto.Mourners)
        {
            if (string.IsNullOrEmpty(mDto.Id))
            {
                var newMourner = new DeceasedMourner
                {
                    Id = Guid.NewGuid().ToString(),
                    DeceasedId = id,
                    Name = mDto.Name,
                    Relation = mDto.Relation,
                    Contact = mDto.Contact,
                    Email = mDto.Email,
                    Address = mDto.Address,
                    IsChief = mDto.IsChief,
                    SortOrder = mDto.SortOrder,
                    IsDeleted = false
                };
                _context.DeceasedMourners.Add(newMourner);
            }
            else
            {
                var existing = existingMourners.FirstOrDefault(x => x.Id == mDto.Id);
                if (existing != null)
                {
                    existing.Name = mDto.Name;
                    existing.Relation = mDto.Relation;
                    existing.Contact = mDto.Contact;
                    existing.Email = mDto.Email;
                    existing.Address = mDto.Address;
                    existing.IsChief = mDto.IsChief;
                    existing.SortOrder = mDto.SortOrder;
                    existing.IsDeleted = false; // 혹시 복구되는 경우 대비
                }
            }
        }

        // 3. 계약자 정보 병합 (1:1)
        var contractor = await _context.DeceasedContractors.FirstOrDefaultAsync(c => c.DeceasedId == id);
        if (dto.Contractor != null)
        {
            if (contractor == null)
            {
                contractor = new DeceasedContractor
                {
                    Id = Guid.NewGuid().ToString(),
                    DeceasedId = id,
                    Name = dto.Contractor.Name,
                    Contact = dto.Contractor.Contact,
                    Relation = dto.Contractor.Relation,
                    Address = dto.Contractor.Address,
                    Remark = dto.Contractor.Remark,
                    SignatureFileId = dto.Contractor.SignatureFileId
                };
                _context.DeceasedContractors.Add(contractor);
            }
            else
            {
                contractor.Name = dto.Contractor.Name;
                contractor.Contact = dto.Contractor.Contact;
                contractor.Relation = dto.Contractor.Relation;
                contractor.Address = dto.Contractor.Address;
                contractor.Remark = dto.Contractor.Remark;
                contractor.SignatureFileId = dto.Contractor.SignatureFileId;
            }
        }
        else if (contractor != null)
        {
            _context.DeceasedContractors.Remove(contractor);
        }

        // 4. 담당자 정보 병합 (1:1)
        var manager = await _context.DeceasedManagers.FirstOrDefaultAsync(m => m.DeceasedId == id);
        if (dto.Manager != null)
        {
            if (manager == null)
            {
                manager = new DeceasedManager
                {
                    Id = Guid.NewGuid().ToString(),
                    DeceasedId = id,
                    DirectorName = dto.Manager.DirectorName,
                    DirectorContact = dto.Manager.DirectorContact,
                    MutualAidCompany = dto.Manager.MutualAidCompany,
                    StaffName = dto.Manager.StaffName,
                    StaffContact = dto.Manager.StaffContact
                };
                _context.DeceasedManagers.Add(manager);
            }
            else
            {
                manager.DirectorName = dto.Manager.DirectorName;
                manager.DirectorContact = dto.Manager.DirectorContact;
                manager.MutualAidCompany = dto.Manager.MutualAidCompany;
                manager.StaffName = dto.Manager.StaffName;
                manager.StaffContact = dto.Manager.StaffContact;
            }
        }
        else if (manager != null)
        {
            _context.DeceasedManagers.Remove(manager);
        }

        // 5. 시설이용 목록 병합 (1:N)
        var existingFacilities = await _context.DeceasedFacilities.Where(f => f.DeceasedId == id).ToListAsync();
        var dtoFacilityIds = dto.Facilities.Where(f => !string.IsNullOrEmpty(f.Id)).Select(f => f.Id).ToList();
        // 삭제 대상 제거
        foreach (var ef in existingFacilities.Where(ef => !dtoFacilityIds.Contains(ef.Id)))
        {
            _context.DeceasedFacilities.Remove(ef);
        }
        // 추가 및 수정
        foreach (var fDto in dto.Facilities)
        {
            if (string.IsNullOrEmpty(fDto.Id))
            {
                var newFac = new DeceasedFacility
                {
                    Id = Guid.NewGuid().ToString(),
                    DeceasedId = id,
                    FacilityId = string.IsNullOrWhiteSpace(fDto.FacilityId) ? null : fDto.FacilityId,
                    FacilityType = fDto.FacilityType,
                    StartTime = SpecifyUtc(fDto.StartTime),
                    EndTime = SpecifyUtc(fDto.EndTime),
                    UseHours = fDto.UseHours,
                    UnitPrice = fDto.UnitPrice,
                    TotalPrice = fDto.TotalPrice,
                    Remark = fDto.Remark
                };
                _context.DeceasedFacilities.Add(newFac);
            }
            else
            {
                var existing = existingFacilities.FirstOrDefault(x => x.Id == fDto.Id);
                if (existing != null)
                {
                    existing.FacilityId = string.IsNullOrWhiteSpace(fDto.FacilityId) ? null : fDto.FacilityId;
                    existing.FacilityType = fDto.FacilityType;
                    existing.StartTime = SpecifyUtc(fDto.StartTime);
                    existing.EndTime = SpecifyUtc(fDto.EndTime);
                    existing.UseHours = fDto.UseHours;
                    existing.UnitPrice = fDto.UnitPrice;
                    existing.TotalPrice = fDto.TotalPrice;
                    existing.Remark = fDto.Remark;
                }
            }
        }

        // 6. 호실 배정 및 상태 전환. RoomId 가 비어 있으면 진행 중 고인의 현재 호실은 건드리지 않는다 — 화면은 바꾼 때만 보낸다.
        // 열어 둔 사이 목록에서 옮긴 호실을 되돌리지 않으려는 것이다. 이력(Rooms)은 받지 않는다.
        var now = DateTime.UtcNow;
        var activeAssignments = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == id && !dr.IsDeleted)
            .OrderByDescending(dr => dr.StartTime)
            .ToListAsync();
        var actives = activeAssignments
            .Where(dr => dr.EndTime == null || dr.EndTime > now)
            .ToList();
        var roomIdsToNotify = new List<string>();

        if (!DeceasedStatus.IsOccupying(newStatus))
        {
            var lastRoomId = (activeAssignments.FirstOrDefault()
                ?? await _context.DeceasedRooms
                    .Where(dr => dr.DeceasedId == id)
                    .OrderByDescending(dr => dr.StartTime)
                    .FirstOrDefaultAsync())?.RoomId;

            if (!string.IsNullOrWhiteSpace(dto.RoomId)
                && !string.Equals(dto.RoomId, lastRoomId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("장례 진행중인 고인만 호실을 정할 수 있습니다.");
            }

            foreach (var assignment in activeAssignments)
            {
                assignment.EndTime = now;
                assignment.IsDeleted = true;
                roomIdsToNotify.Add(assignment.RoomId);
            }
        }
        else
        {
            var lastAssignment = activeAssignments.FirstOrDefault()
                ?? await _context.DeceasedRooms
                    .Where(dr => dr.DeceasedId == id)
                    .OrderByDescending(dr => dr.StartTime)
                    .FirstOrDefaultAsync();

            var wasOccupying = !isNew && DeceasedStatus.IsOccupying(oldStatus);
            var targetRoomId = !string.IsNullOrWhiteSpace(dto.RoomId)
                ? dto.RoomId
                : (!wasOccupying ? lastAssignment?.RoomId : null);

            if (!string.IsNullOrWhiteSpace(targetRoomId) && actives.All(a => a.RoomId != targetRoomId))
            {
                await GetActiveRoomOrThrowAsync(targetRoomId);
                var occupants = await FindRoomOccupantsAsync(targetRoomId, id, now);

                if (occupants.Count > 0)
                {
                    if (!dto.DepartExistingOccupant)
                    {
                        throw new InvalidOperationException(
                            $"해당 호실에 이미 고인 [{occupants[0].Name}] 님이 입실 중입니다.");
                    }

                    await DepartOccupantsAsync(occupants, actorName, now, roomIdsToNotify);
                }

                foreach (var assignment in actives)
                {
                    assignment.EndTime = now;
                    assignment.IsDeleted = true;
                    roomIdsToNotify.Add(assignment.RoomId);
                }

                if (lastAssignment != null && lastAssignment.RoomId == targetRoomId)
                {
                    lastAssignment.IsDeleted = false;
                    lastAssignment.EndTime = null;
                }
                else
                {
                    _context.DeceasedRooms.Add(new DeceasedRoom
                    {
                        Id = Guid.NewGuid().ToString(),
                        DeceasedId = id,
                        RoomId = targetRoomId,
                        StartTime = now,
                        IsDeleted = false,
                    });
                }

                roomIdsToNotify.Add(targetRoomId);
            }
            else
            {
                // 인적 사항·사진이 바뀌었을 수 있다 — 지금 호실의 화면은 다시 그리게 한다.
                roomIdsToNotify.AddRange(actives.Select(a => a.RoomId));
            }
        }

        await _context.SaveChangesAsync();

        foreach (var rId in roomIdsToNotify.Distinct())
        {
            try
            {
                await _deviceHubSender.SendDeviceChangedByRoomIdAsync(rId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 알림 전송 중 에러");
            }
        }

        return await GetDeceasedDetailAsync(id);
    }

    /// <inheritdoc />
    public async Task<DeceasedDetailDto?> ReplaceDeceasedAsync(string departingDeceasedId, DeceasedDetailDto dto, string? actor = null)
    {
        _logger.LogInformation("Replacing deceased {DepartingId} with {NewName}", departingDeceasedId, dto.Name);

        var existing = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == departingDeceasedId && !x.IsDeleted);
        if (existing == null)
        {
            return null;
        }

        if (!DeceasedStatus.IsOccupying(existing.Status))
        {
            throw new InvalidOperationException("이미 출상 처리된 고인입니다. 화면을 새로 고친 뒤 다시 확인하십시오.");
        }

        var now = DateTime.UtcNow;
        var oldAssignments = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == departingDeceasedId && !dr.IsDeleted)
            .ToListAsync();

        var targetRoomId = !string.IsNullOrWhiteSpace(dto.RoomId)
            ? dto.RoomId
            : oldAssignments.OrderByDescending(a => a.StartTime).FirstOrDefault()?.RoomId;

        if (string.IsNullOrWhiteSpace(targetRoomId))
        {
            throw new InvalidOperationException("새 고인을 배정할 호실이 지정되지 않았습니다.");
        }

        var newStatus = ValidateStatus(dto.Status);
        if (!DeceasedStatus.IsOccupying(newStatus))
        {
            throw new InvalidOperationException("장례 진행중인 고인만 호실을 정할 수 있습니다.");
        }

        // 기존 고인은 같은 트랜잭션에서 출상하므로 본인 점유만 예외로 두고 대상 호실 유효성을 먼저 확인한다.
        await EnsureRoomAssignableAsync(targetRoomId, departingDeceasedId);

        var actorName = actor ?? "System";

        // 1. 기존 고인 출상 처리 및 활성 호실 배정 종료.
        // 다른 호실에도 함께 모신 고인이면 이 호실에서만 내려온다 — 출상시키면 나머지 호실이 함께 빈다.
        var stillServed = oldAssignments
            .Where(a => (a.EndTime == null || a.EndTime > now) && a.RoomId != targetRoomId)
            .Select(a => a.RoomId)
            .Distinct()
            .Any();
        var leaving = stillServed
            ? oldAssignments.Where(a => a.RoomId == targetRoomId).ToList()
            : oldAssignments;

        if (!stillServed)
        {
            existing.Status = DeceasedStatus.Departed;
        }
        existing.UpdatedBy = actorName;
        existing.UpdatedAt = now;

        var roomIdsToNotify = new List<string>();
        foreach (var assignment in leaving)
        {
            assignment.EndTime = now;
            assignment.IsDeleted = true;
            roomIdsToNotify.Add(assignment.RoomId);
        }

        // 2. 새 고인 및 부속 정보 일괄 등록
        var newId = Guid.NewGuid().ToString();
        var created = new Deceased
        {
            Id = newId,
            Name = dto.Name,
            Gender = dto.Gender,
            Age = dto.Age,
            Religion = dto.Religion,
            DeathDate = SpecifyUtc(dto.DeathDate),
            FuneralDate = SpecifyUtc(dto.FuneralDate),
            BurialDate = SpecifyUtc(dto.BurialDate),
            Status = newStatus,
            Remark = dto.Remark,
            Ssn = dto.Ssn,
            CauseOfDeath = dto.CauseOfDeath,
            BurialPlot = dto.BurialPlot,
            MemorialPhotoUrl = dto.MemorialPhotoUrl,
            MemorialPhotoFileId = dto.MemorialPhotoFileId,
            MemorialEditedPhotoUrl = dto.MemorialEditedPhotoUrl,
            MemorialEditedPhotoFileId = dto.MemorialEditedPhotoFileId,
            MemorialPhotoGroupId = string.IsNullOrWhiteSpace(dto.MemorialPhotoGroupId) ? null : dto.MemorialPhotoGroupId,
            FamilyPhotoGroupId = dto.FamilyPhotoGroupId,
            CreatedBy = actorName,
            CreatedAt = now,
            UpdatedBy = actorName,
            UpdatedAt = now,
            IsDeleted = false,
        };
        _context.Deceaseds.Add(created);

        foreach (var mDto in dto.Mourners)
        {
            _context.DeceasedMourners.Add(new DeceasedMourner
            {
                Id = Guid.NewGuid().ToString(),
                DeceasedId = newId,
                Name = mDto.Name,
                Relation = mDto.Relation,
                Contact = mDto.Contact,
                Email = mDto.Email,
                Address = mDto.Address,
                IsChief = mDto.IsChief,
                SortOrder = mDto.SortOrder,
                IsDeleted = false,
            });
        }

        if (dto.Contractor != null)
        {
            _context.DeceasedContractors.Add(new DeceasedContractor
            {
                Id = Guid.NewGuid().ToString(),
                DeceasedId = newId,
                Name = dto.Contractor.Name,
                Contact = dto.Contractor.Contact,
                Relation = dto.Contractor.Relation,
                Address = dto.Contractor.Address,
                Remark = dto.Contractor.Remark,
                SignatureFileId = dto.Contractor.SignatureFileId,
            });
        }

        if (dto.Manager != null)
        {
            _context.DeceasedManagers.Add(new DeceasedManager
            {
                Id = Guid.NewGuid().ToString(),
                DeceasedId = newId,
                DirectorName = dto.Manager.DirectorName,
                DirectorContact = dto.Manager.DirectorContact,
                MutualAidCompany = dto.Manager.MutualAidCompany,
                StaffName = dto.Manager.StaffName,
                StaffContact = dto.Manager.StaffContact,
            });
        }

        foreach (var fDto in dto.Facilities)
        {
            _context.DeceasedFacilities.Add(new DeceasedFacility
            {
                Id = Guid.NewGuid().ToString(),
                DeceasedId = newId,
                FacilityId = string.IsNullOrWhiteSpace(fDto.FacilityId) ? null : fDto.FacilityId,
                FacilityType = fDto.FacilityType,
                StartTime = SpecifyUtc(fDto.StartTime),
                EndTime = SpecifyUtc(fDto.EndTime),
                UseHours = fDto.UseHours,
                UnitPrice = fDto.UnitPrice,
                TotalPrice = fDto.TotalPrice,
                Remark = fDto.Remark,
            });
        }

        _context.DeceasedRooms.Add(new DeceasedRoom
        {
            Id = Guid.NewGuid().ToString(),
            DeceasedId = newId,
            RoomId = targetRoomId,
            StartTime = now,
            IsDeleted = false,
        });
        roomIdsToNotify.Add(targetRoomId);

        await _context.SaveChangesAsync();

        foreach (var rId in roomIdsToNotify.Distinct())
        {
            try
            {
                await _deviceHubSender.SendDeviceChangedByRoomIdAsync(rId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 알림 전송 중 에러");
            }
        }

        return await GetDeceasedDetailAsync(newId);
    }

    /// <inheritdoc />
    public async Task<DeceasedDetailDto?> GetDeceasedDetailByDeviceCodeAsync(string deviceCode)
    {
        _logger.LogInformation("GetDeceasedDetailByDeviceCodeAsync ID: {DeviceCode}", deviceCode);

        if (string.IsNullOrEmpty(deviceCode))
        {
            return null;
        }

// 1. 장비 코드로 장비 조회
        var device = await _context.Devices
            .Where(d => d.Code == deviceCode )
            .FirstOrDefaultAsync();


        _logger.LogInformation("1111111111111111device: {device}", device);
        if (device == null)
        {
        _logger.LogInformation(" 2222222222 device: {device}", device);
            return null;
        }



        // DeceasedRooms 이력 테이블을 기준으로 현재 호실에 배정된 고인을 찾습니다.
        // 점유 판정은 현황 화면과 같은 기준이다 — 배정이 살아 있고(`RoomOccupancy`) 장례 진행중.
        var occupancyNow = DateTime.UtcNow;
        var deceasedId = await (from dr in _context.DeceasedRooms
                                join d in _context.Deceaseds on dr.DeceasedId equals d.Id
                                where dr.RoomId == device.RoomId && !dr.IsDeleted
                                      && (dr.EndTime == null || dr.EndTime > occupancyNow)
                                      && !d.IsDeleted && d.Status == DeceasedStatus.InProgress
                                orderby dr.StartTime descending
                                select d.Id).FirstOrDefaultAsync();

                                
        _logger.LogInformation("33333333333333: {deceasedId}", deceasedId);




        // 2. 고인 상세 정보 조회
        // 배정된 고인이 없으면 여기서 끝낸다. 뒤의 조회 두 번을 아낀다.
        if (string.IsNullOrEmpty(deceasedId)) return null;

        var deceased = await _context.Deceaseds.AsNoTracking()
            .Where(d => d.Id == deceasedId)
            .FirstOrDefaultAsync();

                               
        _logger.LogInformation("444444444444: {deceased}", deceased);





        
        if (deceased == null) return null;

        // 기존 GetDeceasedDetailAsync를 재사용하면 불필요한 쿼리가 많으므로,
        // 이 엔드포인트에 최적화된 DTO를 직접 구성합니다.
        var detailDto = await GetDeceasedDetailAsync(deceasedId);

        
        _logger.LogInformation("55555555555: {detailDto}", detailDto);




        if (detailDto == null) return null;

        // 상주 목록을 명시적으로 조회하여 채워줍니다.
        var mourners = await _context.DeceasedMourners
            .AsNoTracking()
            .Where(m => m.DeceasedId == deceased.Id && !m.IsDeleted)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Name)
            .Select(m => new DeceasedMournerDto
            {
                Name = m.Name,
                Relation = m.Relation,
                IsChief = m.IsChief,
            }).ToListAsync();

        var famTypes = await GetFamTypeRelationNamesAsync();
        foreach (var m in mourners)
        {
            if (famTypes.TryGetValue(m.Relation, out var codeName))
            {
                m.RelationName = codeName;
            }
            else
            {
                m.RelationName = m.Relation;
            }
        }

        detailDto.Mourners = mourners;




        // 6. 현재 호실의 장비에 설정된 장식 정보 조회
   
      
        _logger.LogInformation("ㅇㅇㅇㅇㅇㅇㅇㅇㅇㅇdevice: {device}", device);




            if (device != null)
            {
        _logger.LogInformation("ㅇㅇㅇㅇㅇㅇㅇㅇㅇㅇdevice: {device.Code}", device.Code);

                detailDto.DeviceRibbons = await (from dr in _context.DeviceRibbons.Where(r => r.DeviceId == device.Id && !r.IsDeleted)
                                              join ms in _context.MediaSources on dr.MediaSourceId equals ms.Id
                                              orderby dr.SortOrder
                                              select new DeviceRibbonDto
                                              {
                                                  Id = dr.Id,
                                                  DeviceId = dr.DeviceId,
                                                  MediaSourceId = dr.MediaSourceId,
                                                  MediaSourceName = ms.Name,
                                                  MediaSourceUrl = ms.Url,
                                                  MediaSourceThumbnailUrl = ms.ThumbnailUrl,
                                                  PositionLeft = dr.PositionLeft,
                                                  PositionTop = dr.PositionTop,
                                                  Width = dr.Width,
                                                  Height = dr.Height,
                                                  FlipHorizontal = dr.FlipHorizontal,
                                                  FlipVertical = dr.FlipVertical,
                                                  SortOrder = dr.SortOrder,
                                                  Remark = dr.Remark
                                              }).ToListAsync();

                // 7. 현재 호실의 장비에 설정된 글자(텍스트 오버레이) 정보 조회
                detailDto.DeviceTextOverlays = await _context.DeviceTextOverlays
                    .Where(t => t.DeviceId == device.Id && !t.IsDeleted)
                    .OrderBy(t => t.SortOrder)
                    .Select(t => new DeviceTextOverlayDto
                    {
                        Id = t.Id,
                        DeviceId = t.DeviceId,
                        SourceKind = t.SourceKind,
                        TextContent = t.TextContent,
                        FontSize = t.FontSize,
                        FontColor = t.FontColor,
                        BackgroundColor = t.BackgroundColor,
                        TextAlign = t.TextAlign,
                        FontWeight = t.FontWeight,
                        PositionLeft = t.PositionLeft,
                        PositionTop = t.PositionTop,
                        Width = t.Width,
                        Height = t.Height,
                        FlipHorizontal = t.FlipHorizontal,
                        FlipVertical = t.FlipVertical,
                        SortOrder = t.SortOrder,
                        Remark = t.Remark
                    })
                    .ToListAsync();
            }
        








        return detailDto;
    }

    /// <inheritdoc />
    public async Task<List<EntranceGuideRoomDto>> GetEntranceGuideRoomsByDeviceCodeAsync(string deviceCode)
    {
        _logger.LogInformation("GetEntranceGuideRoomsByDeviceCodeAsync: {DeviceCode}", deviceCode);

        if (string.IsNullOrEmpty(deviceCode))
        {
            return new List<EntranceGuideRoomDto>();
        }

        // 1. 장비 코드로 장비 조회
        var device = await _context.Devices
            .Where(d => d.Code == deviceCode)
            .FirstOrDefaultAsync();

        if (device == null)
        {
            _logger.LogWarning("Device not found for code: {DeviceCode}", deviceCode);
            return new List<EntranceGuideRoomDto>();
        }

        // 2. 장비의 층 ID 또는 건물 ID에 속한 모든 호실 조회
        List<Room> rooms = new List<Room>();
        if (!string.IsNullOrEmpty(device.FloorId))
        {
            _logger.LogInformation("Fetching rooms for FloorId: {FloorId}", device.FloorId);
            rooms = await _context.Rooms
                .Include(r => r.Floor)
                .Where(r => r.FloorId == device.FloorId && r.Status == "ACTIVE" && !r.IsDeleted)
                .OrderBy(r => r.SortOrder)
                .ToListAsync();
        }
        else if (!string.IsNullOrEmpty(device.BuildingId))
        {
            _logger.LogInformation("Fetching rooms for BuildingId: {BuildingId}", device.BuildingId);
            rooms = await _context.Rooms
                .Include(r => r.Floor)
                .Where(r => r.BuildingId == device.BuildingId && r.Status == "ACTIVE" && !r.IsDeleted)
                .OrderBy(r => r.SortOrder)
                .ToListAsync();
        }

        var result = new List<EntranceGuideRoomDto>();

        // 3. 각 호실별로 현재 배정된 고인 정보 조회
        var occupancyNow = DateTime.UtcNow;
        foreach (var room in rooms)
        {
            var deceasedId = await (from dr in _context.DeceasedRooms
                                    join d in _context.Deceaseds on dr.DeceasedId equals d.Id
                                    // 점유 판정은 현황 화면과 같은 기준 — 배정이 살아 있고(`RoomOccupancy`) 장례 진행중
                                    where dr.RoomId == room.Id && !dr.IsDeleted
                                          && (dr.EndTime == null || dr.EndTime > occupancyNow)
                                          && !d.IsDeleted && d.Status == DeceasedStatus.InProgress
                                    orderby dr.StartTime descending
                                    select d.Id).FirstOrDefaultAsync();

            DeceasedDetailDto? detailDto = null;
            if (deceasedId != null)
            {
                detailDto = await GetDeceasedDetailAsync(deceasedId);
                if (detailDto != null)
                {
                    // 상주 목록 채우기 (GetDeceasedDetailByDeviceCodeAsync 와 동일한 스펙)
                    var mourners = await _context.DeceasedMourners
                        .AsNoTracking()
                        .Where(m => m.DeceasedId == deceasedId && !m.IsDeleted)
                        .OrderBy(m => m.SortOrder)
                        .ThenBy(m => m.Name)
                        .Select(m => new DeceasedMournerDto
                        {
                            Name = m.Name,
                            Relation = m.Relation,
                            IsChief = m.IsChief,
                        }).ToListAsync();

                    var famTypes = await GetFamTypeRelationNamesAsync();
                    foreach (var m in mourners)
                    {
                        if (famTypes.TryGetValue(m.Relation, out var codeName))
                        {
                            m.RelationName = codeName;
                        }
                        else
                        {
                            m.RelationName = m.Relation;
                        }
                    }

                    detailDto.Mourners = mourners;
                }
            }

            result.Add(new EntranceGuideRoomDto
            {
                RoomId = room.Id,
                RoomName = room.Name,
                FloorName = room.Floor?.Name ?? string.Empty,
                SortOrder = room.SortOrder,
                DeceasedDetail = detailDto
            });
        }

        return result;
    }

    /// <inheritdoc />
    /// <inheritdoc />
    public async Task<KioskGuideResponseDto> GetKioskRoomsByDeviceCodeAsync(string deviceCode)
    {
        _logger.LogInformation("GetKioskRoomsByDeviceCodeAsync: {DeviceCode}", deviceCode);
        var responseDto = new KioskGuideResponseDto();

        if (string.IsNullOrEmpty(deviceCode))
        {
            return responseDto;
        }

        // 1. 장비 코드로 장비 조회
        var device = await _context.Devices
            .Where(d => d.Code == deviceCode)
            .FirstOrDefaultAsync();

        if (device == null)
        {
            _logger.LogWarning("Device not found for code: {DeviceCode}", deviceCode);
            return responseDto;
        }

        // 2. 장비가 속한 건물 ID 파악
        var buildingId = device.BuildingId;
        if (string.IsNullOrEmpty(buildingId) && !string.IsNullOrEmpty(device.FloorId))
        {
            // FloorId가 있으면 Floor 엔티티를 조회하여 BuildingId를 구함
            var floor = await _context.Floors.FindAsync(device.FloorId);
            if (floor != null)
            {
                buildingId = floor.BuildingId;
            }
        }

        if (string.IsNullOrEmpty(buildingId))
        {
            _logger.LogWarning("BuildingId not found for device: {DeviceCode}", deviceCode);
            return responseDto;
        }

        // 3. 건물의 전경 이미지 및 주차장 이미지 URL 목록 가져오기
        var building = await _context.Buildings
            .Where(b => b.Id == buildingId && !b.IsDeleted)
            .FirstOrDefaultAsync();
        if (building != null)
        {
            responseDto.BuildingPhotos = await GetFileUrlsFromGroupAsync(building.BuildingPhotoGroupId);
            responseDto.ParkingPhotos = await GetFileUrlsFromGroupAsync(building.ParkingPhotoGroupId);
        }

        // 4. 해당 건물의 모든 호실 조회 (층 필터링 없음, 오직 건물 기준)
        _logger.LogInformation("Fetching rooms for BuildingId: {BuildingId}", buildingId);
        var rooms = await _context.Rooms
            .Include(r => r.Floor)
            .Where(r => r.BuildingId == buildingId && r.Status == "ACTIVE" && !r.IsDeleted)
            .OrderBy(r => r.SortOrder)
            .ToListAsync();

        var roomList = new List<EntranceGuideRoomDto>();

        // 5. 각 호실별로 현재 배정된 고인 정보 조회 및 DTO 매핑
        var occupancyNow = DateTime.UtcNow;
        foreach (var room in rooms)
        {
            var deceasedId = await (from dr in _context.DeceasedRooms
                                    join d in _context.Deceaseds on dr.DeceasedId equals d.Id
                                    // 점유 판정은 현황 화면과 같은 기준 — 배정이 살아 있고(`RoomOccupancy`) 장례 진행중
                                    where dr.RoomId == room.Id && !dr.IsDeleted
                                          && (dr.EndTime == null || dr.EndTime > occupancyNow)
                                          && !d.IsDeleted && d.Status == DeceasedStatus.InProgress
                                    orderby dr.StartTime descending
                                    select d.Id).FirstOrDefaultAsync();

            DeceasedDetailDto? detailDto = null;
            if (deceasedId != null)
            {
                detailDto = await GetDeceasedDetailAsync(deceasedId);
                if (detailDto != null)
                {
                    // 상주 목록 채우기 (GetDeceasedDetailByDeviceCodeAsync 와 동일한 스펙)
                    var mourners = await _context.DeceasedMourners
                        .AsNoTracking()
                        .Where(m => m.DeceasedId == deceasedId && !m.IsDeleted)
                        .OrderBy(m => m.SortOrder)
                        .ThenBy(m => m.Name)
                        .Select(m => new DeceasedMournerDto
                        {
                            Name = m.Name,
                            Relation = m.Relation,
                            IsChief = m.IsChief,
                        }).ToListAsync();

                    var famTypes = await GetFamTypeRelationNamesAsync();
                    foreach (var m in mourners)
                    {
                        if (famTypes.TryGetValue(m.Relation, out var codeName))
                        {
                            m.RelationName = codeName;
                        }
                        else
                        {
                            m.RelationName = m.Relation;
                        }
                    }

                    detailDto.Mourners = mourners;
                }
            }

            roomList.Add(new EntranceGuideRoomDto
            {
                RoomId = room.Id,
                RoomName = room.Name,
                FloorName = room.Floor?.Name ?? string.Empty,
                SortOrder = room.SortOrder,
                DeceasedDetail = detailDto
            });
        }

        responseDto.Rooms = roomList;
        return responseDto;
    }

    private async Task<List<string>> GetFileUrlsFromGroupAsync(string? groupId)
    {
        var urls = new List<string>();
        if (string.IsNullOrEmpty(groupId) || !Guid.TryParse(groupId, out _))
        {
            return urls;
        }

        var fileServerUrl = !string.IsNullOrWhiteSpace(_configuration["Services:FileServer"])
            ? _configuration["Services:FileServer"]!
            : !string.IsNullOrWhiteSpace(_configuration["FileServer:BaseUrl"])
                ? _configuration["FileServer:BaseUrl"]!
                : "http://localhost:5350";
        var requestUrl = $"{fileServerUrl.TrimEnd('/')}/group/{groupId}";

        // 호출마다 new HttpClient() 를 만들면 소켓이 TIME_WAIT 로 쌓여 결국 고갈된다.
        // 같은 파일의 GetFamTypeRelationNamesAsync 처럼 팩토리로 풀링한다.
        var client = _httpClientFactory.CreateClient();
        try
        {
            var response = await client.GetAsync(requestUrl);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                var jsonNode = System.Text.Json.Nodes.JsonNode.Parse(body);
                var success = jsonNode?["success"]?.GetValue<bool>() ?? false;
                if (success)
                {
                    var dataArray = jsonNode?["data"] switch
                    {
                        System.Text.Json.Nodes.JsonObject dataObj => dataObj["result"] as System.Text.Json.Nodes.JsonArray,
                        System.Text.Json.Nodes.JsonArray arr => arr,
                        _ => null
                    };
                    if (dataArray != null)
                    {
                        foreach (var item in dataArray)
                        {
                            var downloadUrl = item?["downloadUrl"]?.GetValue<string>();
                            if (!string.IsNullOrEmpty(downloadUrl))
                            {
                                urls.Add(downloadUrl);
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch file urls for groupId: {GroupId} ({RequestUrl})", groupId, requestUrl);
        }

        return urls;
    }

    /// <summary>상주 관계코드(FAM_TYPE) 목록. 호실 루프에서 반복 호출되므로 메모리에 캐시한다.</summary>
    private async Task<Dictionary<string, string>> GetFamTypeRelationNamesAsync()
    {
        if (_cache.TryGetValue(FamTypeCacheKey, out Dictionary<string, string>? cached) && cached != null)
        {
            return cached;
        }

        var relationNames = new Dictionary<string, string>();
        var authServerUrl = _configuration["Services:AuthServer"] ?? "http://localhost:5264";
        var requestUrl = $"{authServerUrl.TrimEnd('/')}/system/common-code/FAM_TYPE?hierarchical=false";

        var client = _httpClientFactory.CreateClient();
        try
        {
            _logger.LogInformation("Requesting FAM_TYPE codes from AuthServer: {RequestUrl}", requestUrl);
            var response = await client.GetAsync(requestUrl);
            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                var jsonNode = System.Text.Json.Nodes.JsonNode.Parse(responseContent);
                if (jsonNode != null && jsonNode["success"]?.GetValue<bool>() == true)
                {
                    var dataArray = jsonNode["data"]?["result"]?.AsArray();
                    if (dataArray != null)
                    {
                        foreach (var item in dataArray)
                        {
                            var codeValue = item?["codeValue"]?.GetValue<string>() ?? item?["CodeValue"]?.GetValue<string>();
                            var codeName = item?["codeName"]?.GetValue<string>() ?? item?["CodeName"]?.GetValue<string>();
                            if (!string.IsNullOrEmpty(codeValue) && !string.IsNullOrEmpty(codeName))
                            {
                                relationNames[codeValue] = codeName;
                            }
                        }
                    }
                }
            }
            else
            {
                _logger.LogWarning("Failed to fetch FAM_TYPE codes. Status: {Status}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching FAM_TYPE codes from AuthServer");
        }

        // 조회에 성공한 경우에만 캐시한다.
        // (AuthServer 가 잠시 죽었을 때 빈 목록이 30분간 고정되는 것을 막는다)
        if (relationNames.Count > 0)
        {
            _cache.Set(FamTypeCacheKey, relationNames, FamTypeCacheDuration);
        }

        return relationNames;
    }

    /// <summary>상태 값을 정본으로 바꾸고 허용 값이 아니면 거부한다. 옛 값(IN_HOSPITAL 등)은 정본으로 고쳐 받는다.</summary>
    private static string ValidateStatus(string? status)
    {
        var normalized = DeceasedStatus.Normalize(status);
        if (!DeceasedStatus.IsValid(normalized))
        {
            throw new InvalidOperationException($"허용되지 않는 장례 상태입니다: {status}");
        }

        return normalized;
    }

    /// <summary>활성 배정이 있으면 그것을, 없으면 발인 등으로 종료된 가장 최근 호실 배정을 돌려준다.</summary>
    private async Task<DeceasedRoom?> ResolveLastRoomAssignmentAsync(string deceasedId)
    {
        var active = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == deceasedId && !dr.IsDeleted)
            .OrderByDescending(dr => dr.StartTime)
            .FirstOrDefaultAsync();

        if (active != null)
        {
            return active;
        }

        return await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == deceasedId)
            .OrderByDescending(dr => dr.StartTime)
            .FirstOrDefaultAsync();
    }

    /// <summary>배정 대상 호실이 존재하고 사용 중(ACTIVE)인지 확인한다.</summary>
    private async Task<Room> GetActiveRoomOrThrowAsync(string roomId)
    {
        var room = await _context.Rooms.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == roomId && !r.IsDeleted);
        if (room == null)
        {
            throw new InvalidOperationException("배정할 호실을 찾을 수 없습니다.");
        }

        if (room.Status != "ACTIVE")
        {
            throw new InvalidOperationException($"사용 중지된 호실입니다: {room.Name}");
        }

        return room;
    }

    /// <summary>대상 호실에 현재 입실 중인 다른 고인 목록을 조회한다(점유 판정은 RoomOccupancy 기준).</summary>
    private async Task<List<Deceased>> FindRoomOccupantsAsync(string roomId, string? excludeDeceasedId, DateTime now)
    {
        var occupyingIds = await (from dr in _context.DeceasedRooms
                                  join d in _context.Deceaseds on dr.DeceasedId equals d.Id
                                  where dr.RoomId == roomId && !dr.IsDeleted
                                        && (dr.EndTime == null || dr.EndTime > now)
                                        && !d.IsDeleted && d.Status == DeceasedStatus.InProgress
                                        && (excludeDeceasedId == null || d.Id != excludeDeceasedId)
                                  orderby dr.StartTime descending
                                  select d.Id)
            .Distinct()
            .ToListAsync();

        if (occupyingIds.Count == 0)
        {
            return new List<Deceased>();
        }

        return await _context.Deceaseds
            .Where(d => occupyingIds.Contains(d.Id) && !d.IsDeleted)
            .ToListAsync();
    }

    /// <summary>호실에 입실 중인 기존 고인들을 발인 처리하고 활성 호실 배정을 종료한다.</summary>
    private async Task<string?> DepartOccupantsAsync(
        List<Deceased> occupants,
        string actorName,
        DateTime now,
        List<string> roomIdsToNotify)
    {
        if (occupants.Count == 0)
        {
            return null;
        }

        var occupantIds = occupants.Select(o => o.Id).ToList();
        foreach (var occ in occupants)
        {
            occ.Status = DeceasedStatus.Departed;
            occ.UpdatedBy = actorName;
            occ.UpdatedAt = now;
        }

        var occAssignments = await _context.DeceasedRooms
            .Where(dr => occupantIds.Contains(dr.DeceasedId) && !dr.IsDeleted)
            .ToListAsync();

        foreach (var assignment in occAssignments)
        {
            assignment.EndTime = now;
            assignment.IsDeleted = true;
            roomIdsToNotify.Add(assignment.RoomId);
        }

        return string.Join(", ", occupants.Select(o => o.Name));
    }

    /// <inheritdoc />
    public async Task<DeceasedStatusConflictDto?> CheckRoomConflictAsync(string deceasedId, string? roomId = null)
    {
        var targetRoomId = !string.IsNullOrWhiteSpace(roomId)
            ? roomId
            : (await ResolveLastRoomAssignmentAsync(deceasedId))?.RoomId;

        if (string.IsNullOrWhiteSpace(targetRoomId))
        {
            return null;
        }

        var room = await _context.Rooms.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == targetRoomId && !r.IsDeleted);
        if (room == null)
        {
            return null;
        }

        var occupants = await FindRoomOccupantsAsync(targetRoomId, deceasedId, DateTime.UtcNow);
        if (occupants.Count == 0)
        {
            return null;
        }

        var primary = occupants[0];
        return new DeceasedStatusConflictDto
        {
            RoomId = room.Id,
            RoomName = room.Name,
            OccupyingDeceasedId = primary.Id,
            OccupyingDeceasedName = string.Join(", ", occupants.Select(o => o.Name)),
        };
    }

    /// <inheritdoc />
    public async Task<DeceasedStatusChangeResultDto?> ChangeStatusAsync(
        string deceasedId, DeceasedStatusChangeDto dto, string? actor = null)
    {
        _logger.LogInformation("Changing status for deceased {DeceasedId} to {Status} (DepartExistingOccupant={DepartExisting})",
            deceasedId, dto.Status, dto.DepartExistingOccupant);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceasedId && !x.IsDeleted);
        if (deceased == null)
        {
            return null;
        }

        var newStatus = ValidateStatus(dto.Status);
        var now = DateTime.UtcNow;
        var actorName = actor ?? "System";
        var roomIdsToNotify = new List<string>();

        var activeAssignments = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == deceasedId && !dr.IsDeleted)
            .OrderByDescending(dr => dr.StartTime)
            .ToListAsync();

        var lastAssignment = activeAssignments.FirstOrDefault()
            ?? await _context.DeceasedRooms
                .Where(dr => dr.DeceasedId == deceasedId)
                .OrderByDescending(dr => dr.StartTime)
                .FirstOrDefaultAsync();

        var targetRoomId = !string.IsNullOrWhiteSpace(dto.RoomId)
            ? dto.RoomId
            : lastAssignment?.RoomId;

        Room? targetRoom = null;
        string? departedOccupantName = null;

        if (DeceasedStatus.IsOccupying(newStatus))
        {
            if (!string.IsNullOrWhiteSpace(targetRoomId))
            {
                targetRoom = await GetActiveRoomOrThrowAsync(targetRoomId);
                var occupants = await FindRoomOccupantsAsync(targetRoomId, deceasedId, now);

                if (occupants.Count > 0)
                {
                    if (!dto.DepartExistingOccupant)
                    {
                        var primary = occupants[0];
                        return new DeceasedStatusChangeResultDto
                        {
                            Changed = false,
                            Status = deceased.Status,
                            RoomId = targetRoom.Id,
                            RoomName = targetRoom.Name,
                            Conflict = new DeceasedStatusConflictDto
                            {
                                RoomId = targetRoom.Id,
                                RoomName = targetRoom.Name,
                                OccupyingDeceasedId = primary.Id,
                                OccupyingDeceasedName = string.Join(", ", occupants.Select(o => o.Name)),
                            },
                        };
                    }

                    departedOccupantName = await DepartOccupantsAsync(occupants, actorName, now, roomIdsToNotify);
                }

                foreach (var active in activeAssignments.Where(a => a.RoomId != targetRoomId))
                {
                    active.EndTime = now;
                    active.IsDeleted = true;
                    roomIdsToNotify.Add(active.RoomId);
                }

                var activeInTarget = activeAssignments.FirstOrDefault(a => a.RoomId == targetRoomId);
                if (activeInTarget != null)
                {
                    if (activeInTarget.EndTime.HasValue && activeInTarget.EndTime <= now)
                    {
                        activeInTarget.EndTime = null;
                    }
                }
                else if (lastAssignment != null && lastAssignment.RoomId == targetRoomId)
                {
                    lastAssignment.IsDeleted = false;
                    lastAssignment.EndTime = null;
                }
                else
                {
                    _context.DeceasedRooms.Add(new DeceasedRoom
                    {
                        Id = Guid.NewGuid().ToString(),
                        DeceasedId = deceasedId,
                        RoomId = targetRoomId,
                        StartTime = now,
                        IsDeleted = false,
                    });
                }

                roomIdsToNotify.Add(targetRoomId);
            }
        }
        else
        {
            foreach (var assignment in activeAssignments)
            {
                assignment.EndTime = now;
                assignment.IsDeleted = true;
                roomIdsToNotify.Add(assignment.RoomId);
            }

            if (!string.IsNullOrWhiteSpace(targetRoomId))
            {
                targetRoom = await _context.Rooms.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == targetRoomId && !r.IsDeleted);
            }
        }

        deceased.Status = newStatus;
        deceased.UpdatedBy = actorName;
        deceased.UpdatedAt = now;

        await _context.SaveChangesAsync();

        foreach (var rId in roomIdsToNotify.Distinct())
        {
            try
            {
                await _deviceHubSender.SendDeviceChangedByRoomIdAsync(rId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 알림 전송 중 에러");
            }
        }

        return new DeceasedStatusChangeResultDto
        {
            Changed = true,
            Status = deceased.Status,
            RoomId = targetRoomId,
            RoomName = targetRoom?.Name,
            DepartedOccupantName = departedOccupantName,
        };
    }

    /// <summary>호실이 살아 있고(ACTIVE) 다른 고인이 점유 중이 아니어야 배정할 수 있다. 점유 판정은 RoomOccupancy 기준.</summary>
    private async Task EnsureRoomAssignableAsync(string roomId, string? deceasedId)
    {
        await GetActiveRoomOrThrowAsync(roomId);

        // 점유 판정은 `RoomOccupancy` — 종료 예정일이 적힌 배정도 아직 점유다.
        var occupants = await FindRoomOccupantsAsync(roomId, deceasedId, DateTime.UtcNow);
        if (occupants.Count > 0)
        {
            throw new InvalidOperationException($"해당 호실에 이미 고인 [{occupants[0].Name}] 님이 입실 중입니다.");
        }
    }

    private static DateTime SpecifyUtc(DateTime dt)
    {
        return dt.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : dt;
    }

    private static DateTime? SpecifyUtc(DateTime? dt)
    {
        if (!dt.HasValue) return null;
        return dt.Value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc) : dt;
    }
    /// <inheritdoc />
    public async Task<bool> MoveRoomAsync(
        string deceasedId, string newRoomId, string? actor = null, bool sameBuildingOnly = false, string? fromRoomId = null)
    {
        _logger.LogInformation("Moving deceased {DeceasedId} to room {RoomId} (from {FromRoomId})", deceasedId, newRoomId, fromRoomId);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceasedId && !x.IsDeleted);
        if (deceased == null)
        {
            return false;
        }

        if (!DeceasedStatus.IsOccupying(deceased.Status))
        {
            throw new InvalidOperationException("장례 진행중인 고인만 호실을 옮길 수 있습니다.");
        }

        await EnsureRoomAssignableAsync(newRoomId, deceasedId);

        // 점유는 RoomOccupancy 기준 — 종료 예정일만 적힌 배정도 끝내야 한 고인이 옛 호실을 물고 남지 않는다.
        var now = DateTime.UtcNow;
        var actives = await LoadActiveAssignmentsAsync(deceasedId, now);

        if (actives.Any(a => a.RoomId == newRoomId))
        {
            throw new InvalidOperationException("이미 해당 호실에 입실 중입니다.");
        }

        // 여러 호실에 함께 모신 고인은 「이 호실에서」 옮기는 것이라, 그 배정 하나만 끝낸다. 나머지 호실은 그대로 모신다.
        var leaving = actives;
        if (!string.IsNullOrWhiteSpace(fromRoomId))
        {
            leaving = actives.Where(a => a.RoomId == fromRoomId).ToList();
            if (leaving.Count == 0)
            {
                throw new InvalidOperationException("고인이 지금 그 호실에 모셔져 있지 않습니다. 화면을 새로 고친 뒤 다시 확인하십시오.");
            }
        }

        if (sameBuildingOnly)
        {
            var baseRoomIds = (leaving.Count > 0 ? leaving : actives).Select(a => a.RoomId).Distinct().ToList();
            if (baseRoomIds.Count == 0)
            {
                throw new InvalidOperationException("현재 배정된 호실이 없어 같은 건물의 호실로 변경할 수 없습니다.");
            }

            await EnsureSameBuildingAsync(baseRoomIds, newRoomId, "같은 건물의 빈 호실로만 변경할 수 있습니다.");
        }

        var oldRoomIds = new List<string>();
        foreach (var assignment in leaving)
        {
            assignment.EndTime = now;
            assignment.IsDeleted = true;
            oldRoomIds.Add(assignment.RoomId);
        }

        _context.DeceasedRooms.Add(new DeceasedRoom
        {
            Id = Guid.NewGuid().ToString(),
            DeceasedId = deceasedId,
            RoomId = newRoomId,
            StartTime = now,
            IsDeleted = false,
        });

        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = now;

        await _context.SaveChangesAsync();

        // 옛 호실과 새 호실의 장비 모두에 알린다 — 플레이어가 즉시 갱신된다.
        await NotifyRoomsAsync(oldRoomIds.Append(newRoomId));

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> LinkRoomAsync(string deceasedId, string roomId, string? actor = null)
    {
        _logger.LogInformation("Linking deceased {DeceasedId} to additional room {RoomId}", deceasedId, roomId);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceasedId && !x.IsDeleted);
        if (deceased == null)
        {
            return false;
        }

        if (!DeceasedStatus.IsOccupying(deceased.Status))
        {
            throw new InvalidOperationException("장례 진행중인 고인만 다른 호실에 함께 모실 수 있습니다.");
        }

        await EnsureRoomAssignableAsync(roomId, deceasedId);

        var now = DateTime.UtcNow;
        var actives = await LoadActiveAssignmentsAsync(deceasedId, now);
        if (actives.Count == 0)
        {
            throw new InvalidOperationException("지금 모셔진 호실이 없는 고인입니다. 호실변경이나 고인 수정으로 호실을 정하십시오.");
        }

        if (actives.Any(a => a.RoomId == roomId))
        {
            throw new InvalidOperationException("이미 해당 호실에 함께 모셔져 있습니다.");
        }

        await EnsureSameBuildingAsync(
            actives.Select(a => a.RoomId).Distinct().ToList(), roomId, "같은 건물의 호실에만 함께 모실 수 있습니다.");

        _context.DeceasedRooms.Add(new DeceasedRoom
        {
            Id = Guid.NewGuid().ToString(),
            DeceasedId = deceasedId,
            RoomId = roomId,
            StartTime = now,
            IsDeleted = false,
        });

        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = now;

        await _context.SaveChangesAsync();

        await NotifyRoomsAsync([roomId]);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> UnlinkRoomAsync(string deceasedId, string roomId, string? actor = null)
    {
        _logger.LogInformation("Unlinking deceased {DeceasedId} from room {RoomId}", deceasedId, roomId);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceasedId && !x.IsDeleted);
        if (deceased == null)
        {
            return false;
        }

        var now = DateTime.UtcNow;
        var actives = await LoadActiveAssignmentsAsync(deceasedId, now);
        var target = actives.Where(a => a.RoomId == roomId).ToList();
        if (target.Count == 0)
        {
            throw new InvalidOperationException("고인이 지금 그 호실에 모셔져 있지 않습니다. 화면을 새로 고친 뒤 다시 확인하십시오.");
        }

        // 마지막 한 호실을 떼면 고인이 「진행 중인데 호실이 없는」 상태가 된다 — 그것은 출상이다.
        if (actives.Select(a => a.RoomId).Distinct().Count() <= 1)
        {
            throw new InvalidOperationException("모셔진 호실이 하나뿐입니다. 이 호실을 비우려면 고인출상을 하십시오.");
        }

        foreach (var assignment in target)
        {
            assignment.EndTime = now;
            assignment.IsDeleted = true;
        }

        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = now;

        await _context.SaveChangesAsync();

        await NotifyRoomsAsync([roomId]);
        return true;
    }

    private Task<List<DeceasedRoom>> LoadActiveAssignmentsAsync(string deceasedId, DateTime now)
        => _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == deceasedId && !dr.IsDeleted
                         && (dr.EndTime == null || dr.EndTime > now))
            .OrderByDescending(dr => dr.StartTime)
            .ToListAsync();

    /// <summary>대상 호실이 기준 호실들과 같은 건물인지 본다. 기준이 여러 건물에 걸쳐 있으면 그중 하나와 같으면 된다.</summary>
    private async Task EnsureSameBuildingAsync(IReadOnlyCollection<string> baseRoomIds, string targetRoomId, string message)
    {
        var ids = baseRoomIds.Append(targetRoomId).Distinct().ToList();
        var roomBuildings = await _context.Rooms.AsNoTracking()
            .Where(r => !r.IsDeleted && ids.Contains(r.Id))
            .Select(r => new { r.Id, r.BuildingId })
            .ToDictionaryAsync(r => r.Id, r => r.BuildingId);

        if (!roomBuildings.TryGetValue(targetRoomId, out var targetBuildingId)
            || !baseRoomIds.Any(id => roomBuildings.TryGetValue(id, out var b)
                                      && string.Equals(b, targetBuildingId, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(message);
        }
    }

    private async Task NotifyRoomsAsync(IEnumerable<string> roomIds)
    {
        foreach (var roomId in roomIds.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct())
        {
            try
            {
                await _deviceHubSender.SendDeviceChangedByRoomIdAsync(roomId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 알림 전송 중 에러");
            }
        }
    }

    /// <inheritdoc />
    public async Task<bool> DepartAsync(string deceasedId, string? actor = null)
    {
        _logger.LogInformation("Departing deceased: {DeceasedId}", deceasedId);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceasedId && !x.IsDeleted);
        if (deceased == null)
        {
            return false;
        }

        // 1. 상태만 출상 완료로. 인적 사항은 건드리지 않는다.
        deceased.Status = DeceasedStatus.Departed;
        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = DateTime.UtcNow;

        // 2. 활성 배정을 끝낸다. 출상 취소가 이 행을 되살린다.
        var assignments = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == deceasedId && !dr.IsDeleted)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var assignment in assignments)
        {
            assignment.EndTime = now;
            assignment.IsDeleted = true;
        }

        await _context.SaveChangesAsync();

        // 3. 호실의 장비들에 알린다 — 플레이어가 즉시 화면을 비운다.
        foreach (var roomId in assignments.Select(a => a.RoomId).Distinct())
        {
            try
            {
                await _deviceHubSender.SendDeviceChangedByRoomIdAsync(roomId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SignalR 알림 전송 중 에러");
            }
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> CancelDepartureAsync(string deceasedId, string? actor = null, string? roomId = null)
    {
        _logger.LogInformation("Cancelling departure for deceased: {DeceasedId}", deceasedId);

        var deceased = await _context.Deceaseds.FirstOrDefaultAsync(x => x.Id == deceasedId && !x.IsDeleted);
        if (deceased == null)
        {
            _logger.LogWarning("Deceased not found for cancelling departure: {DeceasedId}", deceasedId);
            return false;
        }

        // 1. 출상이 끝낸 배정을 되살린다. 여러 호실에 함께 모셨으면 출상이 같은 시각으로 모두 끝냈으므로 그 묶음을 함께 되살린다.
        // 시작 시각이 아니라 끝난 시각으로 고른다 — 예전에 옮겨 나온 호실은 이력에 남은 채 시작이 더 늦을 수 있어,
        // 그 호실을 되살리려다 지금 그 방을 쓰는 다른 고인 때문에 거절되었다.
        var lastRoomAssignment = await _context.DeceasedRooms
            .Where(dr => dr.DeceasedId == deceasedId && dr.IsDeleted
                         && (roomId == null || dr.RoomId == roomId))
            .OrderByDescending(dr => dr.EndTime != null)
            .ThenByDescending(dr => dr.EndTime)
            .ThenByDescending(dr => dr.StartTime)
            .FirstOrDefaultAsync();

        if (lastRoomAssignment == null && roomId != null)
        {
            throw new InvalidOperationException("이 호실에서 출상한 기록을 찾을 수 없습니다.");
        }

        var restoring = new List<DeceasedRoom>();
        if (lastRoomAssignment != null)
        {
            restoring.Add(lastRoomAssignment);
            if (lastRoomAssignment.EndTime is { } endedAt)
            {
                var siblings = await _context.DeceasedRooms
                    .Where(dr => dr.DeceasedId == deceasedId && dr.IsDeleted
                                 && dr.Id != lastRoomAssignment.Id && dr.EndTime == endedAt)
                    .ToListAsync();
                restoring.AddRange(siblings.Where(x => x.RoomId != lastRoomAssignment.RoomId));
            }
        }

        // 2. 되돌아갈 호실에 그 사이 다른 고인이 들어왔으면 거부한다.
        foreach (var assignment in restoring)
        {
            await EnsureRoomAssignableAsync(assignment.RoomId, deceasedId);
        }

        // 3. 고인 상태를 장례 진행중으로 복구
        deceased.Status = DeceasedStatus.InProgress;
        deceased.UpdatedBy = actor ?? "System";
        deceased.UpdatedAt = DateTime.UtcNow;

        foreach (var assignment in restoring)
        {
            assignment.IsDeleted = false;
            assignment.EndTime = null;
        }

        await _context.SaveChangesAsync();

        if (restoring.Count > 0)
        {
            await NotifyRoomsAsync(restoring.Select(a => a.RoomId));
        }
        else
        {
            _logger.LogWarning("No deleted room assignment history found to restore for deceased: {DeceasedId}", deceasedId);
        }

        return true;
    }
}
