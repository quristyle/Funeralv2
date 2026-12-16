using Microsoft.EntityFrameworkCore;
using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;

namespace funeralv2Api.Services;

public class FacilityService(AppDbContext context) : IFacilityService
{
    private static readonly HashSet<string> ChargeUnits = new(StringComparer.Ordinal) { "HOUR", "DAY", "ONCE" };

    public async Task<List<FacilityDto>> GetFacilitiesAsync(bool activeOnly, CancellationToken ct = default)
    {
        var query = context.Facilities.AsNoTracking().Where(f => !f.IsDeleted);
        if (activeOnly)
        {
            query = query.Where(f => f.IsActive);
        }

        var list = await query.OrderBy(f => f.SortOrder).ThenBy(f => f.Name).ToListAsync(ct);

        var counts = await context.BuildingFacilities.AsNoTracking()
            .Where(m => !m.IsDeleted)
            .GroupBy(m => m.FacilityId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return list.Select(f => ToDto(f, counts.GetValueOrDefault(f.Id))).ToList();
    }

    public async Task<FacilityDto> CreateAsync(FacilitySaveDto dto, string? userId, CancellationToken ct = default)
    {
        Validate(dto);
        await EnsureCodeFreeAsync(dto.Code.Trim(), null, ct);

        var entity = new Facility { CreatedBy = userId };
        Apply(entity, dto);
        context.Facilities.Add(entity);
        await context.SaveChangesAsync(ct);
        return ToDto(entity, 0);
    }

    public async Task<FacilityDto?> UpdateAsync(string id, FacilitySaveDto dto, string? userId, CancellationToken ct = default)
    {
        Validate(dto);
        var entity = await context.Facilities.FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted, ct);
        if (entity is null) return null;

        await EnsureCodeFreeAsync(dto.Code.Trim(), id, ct);
        Apply(entity, dto);
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = userId;
        await context.SaveChangesAsync(ct);

        var count = await context.BuildingFacilities.CountAsync(m => m.FacilityId == id && !m.IsDeleted, ct);
        return ToDto(entity, count);
    }

    /// <summary>지움 표시만 하고 건물 지정은 걷어낸다. 고인의 옛 사용 내역은 이름이 적혀 있어 그대로 읽힌다.</summary>
    public async Task<bool> DeleteAsync(string id, string? userId, CancellationToken ct = default)
    {
        var entity = await context.Facilities.FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted, ct);
        if (entity is null) return false;

        entity.IsDeleted = true;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = userId;
        context.BuildingFacilities.RemoveRange(context.BuildingFacilities.Where(m => m.FacilityId == id));
        await context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<List<BuildingFacilityDto>> GetForBuildingAsync(string buildingId, bool assignedOnly, CancellationToken ct = default)
    {
        var maps = await context.BuildingFacilities.AsNoTracking()
            .Where(m => m.BuildingId == buildingId && !m.IsDeleted)
            .ToDictionaryAsync(m => m.FacilityId, ct);

        var facilities = await context.Facilities.AsNoTracking()
            .Where(f => !f.IsDeleted && (f.IsActive || maps.Keys.Contains(f.Id)))
            .ToListAsync(ct);

        var rows = facilities
            .Where(f => !assignedOnly || (f.IsActive && maps.ContainsKey(f.Id)))
            .Select(f =>
            {
                maps.TryGetValue(f.Id, out var m);
                return new BuildingFacilityDto
                {
                    FacilityId = f.Id,
                    Code = f.Code,
                    Name = f.Name,
                    Category = f.Category,
                    ChargeUnit = f.ChargeUnit,
                    DefaultPrice = f.UnitPrice,
                    UnitPrice = m?.UnitPrice,
                    SortOrder = m?.SortOrder ?? f.SortOrder,
                    Assigned = m is not null,
                    Remark = m?.Remark,
                };
            });

        // 지정된 것을 위로, 그 안에서는 건물의 순서 → 시설의 순서.
        return rows
            .OrderByDescending(r => r.Assigned)
            .ThenBy(r => r.SortOrder)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<int> SaveForBuildingAsync(string buildingId, BuildingFacilitySaveDto dto, string? userId, CancellationToken ct = default)
    {
        if (!await context.Buildings.AnyAsync(b => b.Id == buildingId && !b.IsDeleted, ct))
        {
            throw new InvalidOperationException("건물을 찾을 수 없습니다.");
        }

        var wanted = dto.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.FacilityId))
            .GroupBy(i => i.FacilityId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var known = await context.Facilities
            .Where(f => !f.IsDeleted && wanted.Keys.Contains(f.Id))
            .Select(f => f.Id)
            .ToListAsync(ct);
        if (known.Count != wanted.Count)
        {
            throw new InvalidOperationException("없는 시설이 섞여 있습니다. 화면을 새로 읽으십시오.");
        }

        var existing = await context.BuildingFacilities.Where(m => m.BuildingId == buildingId).ToListAsync(ct);

        context.BuildingFacilities.RemoveRange(existing.Where(m => !wanted.ContainsKey(m.FacilityId)));

        foreach (var (facilityId, item) in wanted)
        {
            var row = existing.FirstOrDefault(m => m.FacilityId == facilityId);
            if (row is null)
            {
                context.BuildingFacilities.Add(new BuildingFacility
                {
                    BuildingId = buildingId,
                    FacilityId = facilityId,
                    UnitPrice = item.UnitPrice,
                    SortOrder = item.SortOrder,
                    Remark = item.Remark,
                    CreatedBy = userId,
                });
            }
            else
            {
                row.IsDeleted = false;
                row.UnitPrice = item.UnitPrice;
                row.SortOrder = item.SortOrder;
                row.Remark = item.Remark;
                row.UpdatedAt = DateTime.UtcNow;
                row.UpdatedBy = userId;
            }
        }

        await context.SaveChangesAsync(ct);
        return wanted.Count;
    }

    private static void Validate(FacilitySaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code)) throw new InvalidOperationException("시설 코드를 넣으십시오.");
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new InvalidOperationException("시설명을 넣으십시오.");
        if (!ChargeUnits.Contains(dto.ChargeUnit)) throw new InvalidOperationException("과금 단위는 HOUR · DAY · ONCE 중 하나입니다.");
        if (dto.UnitPrice < 0) throw new InvalidOperationException("단가는 0 이상이어야 합니다.");
    }

    private async Task EnsureCodeFreeAsync(string code, string? exceptId, CancellationToken ct)
    {
        if (await context.Facilities.AnyAsync(f => !f.IsDeleted && f.Code == code && f.Id != exceptId, ct))
        {
            throw new InvalidOperationException($"시설 코드 {code} 는 이미 있습니다.");
        }
    }

    private static void Apply(Facility entity, FacilitySaveDto dto)
    {
        entity.Code = dto.Code.Trim().ToUpperInvariant();
        entity.Name = dto.Name.Trim();
        entity.Category = string.IsNullOrWhiteSpace(dto.Category) ? null : dto.Category.Trim();
        entity.ChargeUnit = dto.ChargeUnit;
        entity.UnitPrice = dto.UnitPrice;
        entity.SortOrder = dto.SortOrder;
        entity.IsActive = dto.IsActive;
        entity.Remark = dto.Remark;
    }

    private static FacilityDto ToDto(Facility f, int buildingCount) => new()
    {
        Id = f.Id,
        Code = f.Code,
        Name = f.Name,
        Category = f.Category,
        ChargeUnit = f.ChargeUnit,
        UnitPrice = f.UnitPrice,
        SortOrder = f.SortOrder,
        IsActive = f.IsActive,
        Remark = f.Remark,
        BuildingCount = buildingCount,
    };
}
