using funeralv2Api.Data;
using funeralv2Api.DTOs;
using funeralv2Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace funeralv2Api.Services;

/// <inheritdoc cref="IBuildingUserService"/>
public class BuildingUserService : IBuildingUserService
{
    private readonly AppDbContext _dbContext;

    public BuildingUserService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<List<BuildingUserMappingDto>> GetAllAsync(CancellationToken ct = default)
    {
        return await (
            from bu in _dbContext.BuildingUsers.AsNoTracking()
            join b in _dbContext.Buildings.AsNoTracking() on bu.BuildingId equals b.Id
            where !bu.IsDeleted && !b.IsDeleted
            orderby b.SortOrder, b.Name, bu.UserId
            select new BuildingUserMappingDto
            {
                Id = bu.Id,
                BuildingId = bu.BuildingId,
                BuildingName = b.Name,
                BuildingShortName = b.ShortName,
                UserId = bu.UserId,
                CreatedAt = bu.CreatedAt,
                CreatedBy = bu.CreatedBy,
            }
        ).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetUserIdsForBuildingAsync(string buildingId, CancellationToken ct = default)
    {
        return await _dbContext.BuildingUsers
            .AsNoTracking()
            .Where(bu => bu.BuildingId == buildingId && !bu.IsDeleted)
            .OrderBy(bu => bu.UserId)
            .Select(bu => bu.UserId)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetBuildingIdsForUserAsync(string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return [];
        }

        return await (
            from bu in _dbContext.BuildingUsers.AsNoTracking()
            join b in _dbContext.Buildings.AsNoTracking() on bu.BuildingId equals b.Id
            where bu.UserId == userId && !bu.IsDeleted && !b.IsDeleted
            orderby b.SortOrder, b.Name
            select bu.BuildingId
        ).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<string>> GetBuildingIdsInScopeAsync(UserContext user, CancellationToken ct = default)
    {
        if (!user.SeesAllBuildings)
        {
            return await GetBuildingIdsForUserAsync(user.UserId, ct);
        }

        return await _dbContext.Buildings
            .AsNoTracking()
            .Where(b => !b.IsDeleted)
            .OrderBy(b => b.SortOrder)
            .ThenBy(b => b.Name)
            .Select(b => b.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<BuildingUserMappingDto>?> SaveUsersForBuildingAsync(
        string actorUserId, string buildingId, List<string> userIds, CancellationToken ct = default)
    {
        var building = await _dbContext.Buildings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == buildingId && !b.IsDeleted, ct);

        if (building is null)
        {
            return null;
        }

        var wanted = NormalizeKeys(userIds);
        var now = DateTime.UtcNow;

        var rows = await _dbContext.BuildingUsers
            .Where(bu => bu.BuildingId == buildingId)
            .ToListAsync(ct);

        var byUser = rows.ToDictionary(r => r.UserId, StringComparer.Ordinal);

        // 목록에서 빠진 활성 배정은 지움 표시만 한다 — 나중에 다시 배정할 때 같은 행을 되살린다.
        foreach (var row in rows.Where(r => !r.IsDeleted && !wanted.Contains(r.UserId)))
        {
            row.IsDeleted = true;
            row.UpdatedBy = actorUserId;
            row.UpdatedAt = now;
        }

        foreach (var userId in wanted)
        {
            if (byUser.TryGetValue(userId, out var existing))
            {
                if (existing.IsDeleted)
                {
                    existing.IsDeleted = false;
                    existing.UpdatedBy = actorUserId;
                    existing.UpdatedAt = now;
                }
            }
            else
            {
                _dbContext.BuildingUsers.Add(new BuildingUser
                {
                    BuildingId = buildingId,
                    UserId = userId,
                    CreatedBy = actorUserId,
                    CreatedAt = now,
                });
            }
        }

        await _dbContext.SaveChangesAsync(ct);

        return await _dbContext.BuildingUsers
            .AsNoTracking()
            .Where(bu => bu.BuildingId == buildingId && !bu.IsDeleted)
            .OrderBy(bu => bu.UserId)
            .Select(bu => new BuildingUserMappingDto
            {
                Id = bu.Id,
                BuildingId = bu.BuildingId,
                BuildingName = building.Name,
                BuildingShortName = building.ShortName,
                UserId = bu.UserId,
                CreatedAt = bu.CreatedAt,
                CreatedBy = bu.CreatedBy,
            })
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<BuildingUserMappingDto>> SaveBuildingsForUserAsync(
        string actorUserId, string userId, List<string> buildingIds, CancellationToken ct = default)
    {
        var trimmedUserId = userId.Trim();
        var requested = NormalizeKeys(buildingIds);

        // 존재하는 활성 건물만 배정한다 — 삭제된 건물 ID 로 외래키 위반이 나지 않게 한다.
        var validBuildingIds = requested.Count == 0
            ? new HashSet<string>(StringComparer.Ordinal)
            : (await _dbContext.Buildings
                .AsNoTracking()
                .Where(b => !b.IsDeleted && requested.Contains(b.Id))
                .Select(b => b.Id)
                .ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        var now = DateTime.UtcNow;

        var rows = await _dbContext.BuildingUsers
            .Where(bu => bu.UserId == trimmedUserId)
            .ToListAsync(ct);

        var byBuilding = rows.ToDictionary(r => r.BuildingId, StringComparer.Ordinal);

        foreach (var row in rows.Where(r => !r.IsDeleted && !validBuildingIds.Contains(r.BuildingId)))
        {
            row.IsDeleted = true;
            row.UpdatedBy = actorUserId;
            row.UpdatedAt = now;
        }

        foreach (var buildingId in validBuildingIds)
        {
            if (byBuilding.TryGetValue(buildingId, out var existing))
            {
                if (existing.IsDeleted)
                {
                    existing.IsDeleted = false;
                    existing.UpdatedBy = actorUserId;
                    existing.UpdatedAt = now;
                }
            }
            else
            {
                _dbContext.BuildingUsers.Add(new BuildingUser
                {
                    BuildingId = buildingId,
                    UserId = trimmedUserId,
                    CreatedBy = actorUserId,
                    CreatedAt = now,
                });
            }
        }

        await _dbContext.SaveChangesAsync(ct);

        return await (
            from bu in _dbContext.BuildingUsers.AsNoTracking()
            join b in _dbContext.Buildings.AsNoTracking() on bu.BuildingId equals b.Id
            where bu.UserId == trimmedUserId && !bu.IsDeleted && !b.IsDeleted
            orderby b.SortOrder, b.Name
            select new BuildingUserMappingDto
            {
                Id = bu.Id,
                BuildingId = bu.BuildingId,
                BuildingName = b.Name,
                BuildingShortName = b.ShortName,
                UserId = bu.UserId,
                CreatedAt = bu.CreatedAt,
                CreatedBy = bu.CreatedBy,
            }
        ).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<BuildingUserBatchResultDto> ApplyBatchAsync(
        string actorUserId, BuildingUserBatchDto dto, CancellationToken ct = default)
    {
        var hasBuilding = !string.IsNullOrWhiteSpace(dto.BuildingId);
        var hasUser = !string.IsNullOrWhiteSpace(dto.UserId);

        if (hasBuilding == hasUser)
        {
            throw new ArgumentException("건물 또는 사용자 중 하나만 지정해야 합니다.");
        }

        var addKeys = NormalizeKeys(dto.Add);
        var removeKeys = NormalizeKeys(dto.Remove);

        // 같은 키가 추가와 해제에 동시에 들어오면 해제를 우선하거나 충돌을 막기 위해 추가에서 뺀다.
        addKeys.ExceptWith(removeKeys);

        if (addKeys.Count == 0 && removeKeys.Count == 0)
        {
            return new BuildingUserBatchResultDto();
        }

        var now = DateTime.UtcNow;
        var added = 0;
        var removed = 0;

        if (hasBuilding)
        {
            var buildingId = dto.BuildingId!.Trim();
            var exists = await _dbContext.Buildings
                .AsNoTracking()
                .AnyAsync(b => b.Id == buildingId && !b.IsDeleted, ct);

            if (!exists)
            {
                throw new KeyNotFoundException("건물을 찾을 수 없습니다.");
            }

            var targetUsers = addKeys.Union(removeKeys, StringComparer.Ordinal).ToList();
            var existingRows = await _dbContext.BuildingUsers
                .Where(bu => bu.BuildingId == buildingId && targetUsers.Contains(bu.UserId))
                .ToListAsync(ct);

            var byUser = existingRows.ToDictionary(r => r.UserId, StringComparer.Ordinal);

            foreach (var userId in removeKeys)
            {
                if (byUser.TryGetValue(userId, out var row) && !row.IsDeleted)
                {
                    row.IsDeleted = true;
                    row.UpdatedBy = actorUserId;
                    row.UpdatedAt = now;
                    removed++;
                }
            }

            foreach (var userId in addKeys)
            {
                if (byUser.TryGetValue(userId, out var row))
                {
                    if (row.IsDeleted)
                    {
                        row.IsDeleted = false;
                        row.UpdatedBy = actorUserId;
                        row.UpdatedAt = now;
                        added++;
                    }
                }
                else
                {
                    _dbContext.BuildingUsers.Add(new BuildingUser
                    {
                        BuildingId = buildingId,
                        UserId = userId,
                        CreatedBy = actorUserId,
                        CreatedAt = now,
                    });
                    added++;
                }
            }
        }
        else
        {
            var userId = dto.UserId!.Trim();

            var validAddBuildingIds = addKeys.Count == 0
                ? new HashSet<string>(StringComparer.Ordinal)
                : (await _dbContext.Buildings
                    .AsNoTracking()
                    .Where(b => !b.IsDeleted && addKeys.Contains(b.Id))
                    .Select(b => b.Id)
                    .ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

            var targetBuildings = validAddBuildingIds.Union(removeKeys, StringComparer.Ordinal).ToList();
            var existingRows = await _dbContext.BuildingUsers
                .Where(bu => bu.UserId == userId && targetBuildings.Contains(bu.BuildingId))
                .ToListAsync(ct);

            var byBuilding = existingRows.ToDictionary(r => r.BuildingId, StringComparer.Ordinal);

            foreach (var buildingId in removeKeys)
            {
                if (byBuilding.TryGetValue(buildingId, out var row) && !row.IsDeleted)
                {
                    row.IsDeleted = true;
                    row.UpdatedBy = actorUserId;
                    row.UpdatedAt = now;
                    removed++;
                }
            }

            foreach (var buildingId in validAddBuildingIds)
            {
                if (byBuilding.TryGetValue(buildingId, out var row))
                {
                    if (row.IsDeleted)
                    {
                        row.IsDeleted = false;
                        row.UpdatedBy = actorUserId;
                        row.UpdatedAt = now;
                        added++;
                    }
                }
                else
                {
                    _dbContext.BuildingUsers.Add(new BuildingUser
                    {
                        BuildingId = buildingId,
                        UserId = userId,
                        CreatedBy = actorUserId,
                        CreatedAt = now,
                    });
                    added++;
                }
            }
        }

        await _dbContext.SaveChangesAsync(ct);
        return new BuildingUserBatchResultDto { Added = added, Removed = removed };
    }

    private static HashSet<string> NormalizeKeys(IEnumerable<string>? keys)
    {
        if (keys is null) return new HashSet<string>(StringComparer.Ordinal);

        return keys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim())
            .ToHashSet(StringComparer.Ordinal);
    }
}
