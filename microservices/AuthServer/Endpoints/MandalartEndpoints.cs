using System.Text.Json;
using AuthServer.Data;
using AuthServer.DTOs;
using AuthServer.Entities;
using JSini.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthServer.Endpoints;

/// <summary>
/// 사용자별 만다라트(9x9 목표 계획표) CRUD 엔드포인트.
/// 게이트웨이의 <c>/api/auth/**</c> 가 익명으로 열려 있으므로 모든 처리기에서
/// <see cref="UserContext"/> 를 확인하고 본인 계정(<c>account_id</c>)의 보드만 다룬다.
/// </summary>
public static class MandalartEndpoints
{
    private const int MaxTitleLength = 200;
    private const int MaxCellLength = 200;
    private const int MaxWishMemoLength = 2000;
    private const int MaxWishLinkLength = 500;
    private const int SubGoalCount = 8;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static void MapMandalartEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/mandalart").WithTags("Mandalart");

        group.MapGet("/", async (UserContext? user, [FromServices] AppDbContext db, CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var rows = await db.MandalartBoards
                .AsNoTracking()
                .Where(b => b.AccountId == accountId && !b.IsDeleted)
                .OrderByDescending(b => b.UpdatedAt)
                .ThenByDescending(b => b.CreatedAt)
                .ToListAsync(ct);

            var list = rows.Select(ToDto).ToList();
            return Results.Ok(ApiResponse<List<MandalartBoardDto>>.Ok(list));
        })
        .WithName("GetMandalartBoards");

        group.MapGet("/{id:guid}", async (Guid id, UserContext? user, [FromServices] AppDbContext db, CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var row = await db.MandalartBoards
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id && b.AccountId == accountId && !b.IsDeleted, ct);

            if (row is null)
            {
                return Results.NotFound(ApiResponse<MandalartBoardDto>.Fail("만다라트 보드를 찾을 수 없습니다.", "B404"));
            }

            return Results.Ok(ApiResponse<MandalartBoardDto>.Ok(ToDto(row)));
        })
        .WithName("GetMandalartBoard");

        group.MapPost("/", async (
            UserContext? user,
            [FromBody] MandalartSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var payload = NormalizePayload(request);
            var title = NormalizeTitle(request.Title, payload.Core);
            var now = DateTime.UtcNow;

            var entity = new MandalartBoard
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                Title = title,
                CellsJson = JsonSerializer.Serialize(payload, JsonOptions),
                CreatedAt = now,
                UpdatedAt = now,
                IsDeleted = false,
            };

            db.MandalartBoards.Add(entity);
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<MandalartBoardDto>.Ok(ToDto(entity), "만다라트를 저장했습니다."));
        })
        .WithName("CreateMandalartBoard");

        group.MapPut("/{id:guid}", async (
            Guid id,
            UserContext? user,
            [FromBody] MandalartSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var entity = await db.MandalartBoards
                .FirstOrDefaultAsync(b => b.Id == id && b.AccountId == accountId && !b.IsDeleted, ct);

            if (entity is null)
            {
                return Results.NotFound(ApiResponse<MandalartBoardDto>.Fail("만다라트 보드를 찾을 수 없습니다.", "B404"));
            }

            var payload = NormalizePayload(request);
            entity.Title = NormalizeTitle(request.Title, payload.Core);
            entity.CellsJson = JsonSerializer.Serialize(payload, JsonOptions);
            entity.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<MandalartBoardDto>.Ok(ToDto(entity), "만다라트를 저장했습니다."));
        })
        .WithName("UpdateMandalartBoard");

        group.MapDelete("/{id:guid}", async (
            Guid id,
            UserContext? user,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var entity = await db.MandalartBoards
                .FirstOrDefaultAsync(b => b.Id == id && b.AccountId == accountId && !b.IsDeleted, ct);

            if (entity is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("만다라트 보드를 찾을 수 없습니다.", "B404"));
            }

            var now = DateTime.UtcNow;
            entity.IsDeleted = true;
            entity.UpdatedAt = now;

            var linkedWishes = await db.MandalartWishlists
                .Where(w => w.BoardId == id && w.AccountId == accountId && !w.IsDeleted)
                .ToListAsync(ct);

            foreach (var wish in linkedWishes)
            {
                wish.IsDeleted = true;
                wish.UpdatedAt = now;
            }

            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { id }, "만다라트를 삭제했습니다."));
        })
        .WithName("DeleteMandalartBoard");

        group.MapGet("/{boardId:guid}/wishes", async (
            Guid boardId,
            [FromQuery] string? slotKey,
            UserContext? user,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var ownsBoard = await db.MandalartBoards
                .AsNoTracking()
                .AnyAsync(b => b.Id == boardId && b.AccountId == accountId && !b.IsDeleted, ct);

            if (!ownsBoard)
            {
                return Results.NotFound(ApiResponse<List<MandalartWishDto>>.Fail("만다라트 보드를 찾을 수 없습니다.", "B404"));
            }

            var query = db.MandalartWishlists
                .AsNoTracking()
                .Where(w => w.BoardId == boardId && w.AccountId == accountId && !w.IsDeleted);

            if (!string.IsNullOrWhiteSpace(slotKey))
            {
                var trimmedSlot = slotKey.Trim();
                if (!IsValidSlotKey(trimmedSlot))
                {
                    return Results.BadRequest(ApiResponse<List<MandalartWishDto>>.Fail("올바르지 않은 만다라트 항목 위치입니다.", "B400"));
                }

                query = query.Where(w => w.SlotKey == trimmedSlot);
            }

            var rows = await query
                .OrderBy(w => w.SortOrder)
                .ThenBy(w => w.CreatedAt)
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<List<MandalartWishDto>>.Ok(rows.Select(ToWishDto).ToList()));
        })
        .WithName("GetMandalartWishes");

        group.MapPost("/{boardId:guid}/wishes", async (
            Guid boardId,
            UserContext? user,
            [FromBody] MandalartWishSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var ownsBoard = await db.MandalartBoards
                .AsNoTracking()
                .AnyAsync(b => b.Id == boardId && b.AccountId == accountId && !b.IsDeleted, ct);

            if (!ownsBoard)
            {
                return Results.NotFound(ApiResponse<MandalartWishDto>.Fail("만다라트 보드를 찾을 수 없습니다.", "B404"));
            }

            var slotKey = request.SlotKey?.Trim() ?? string.Empty;
            if (!IsValidSlotKey(slotKey))
            {
                return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("올바르지 않은 만다라트 항목 위치입니다.", "B400"));
            }

            var title = Clip(request.Title, MaxTitleLength);
            if (string.IsNullOrWhiteSpace(title))
            {
                return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("위시리스트 항목 이름을 입력하세요.", "B400"));
            }

            if (request.TargetPrice is < 0)
            {
                return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("예상 금액은 0 이상이어야 합니다.", "B400"));
            }

            if (!TryNormalizeLinkUrl(request.LinkUrl, out var normalizedUrl))
            {
                return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("링크는 http:// 또는 https:// 주소만 등록할 수 있습니다.", "B400"));
            }

            var nextOrder = request.SortOrder ?? ((await db.MandalartWishlists
                .AsNoTracking()
                .Where(w => w.BoardId == boardId && w.AccountId == accountId && w.SlotKey == slotKey && !w.IsDeleted)
                .Select(w => (int?)w.SortOrder)
                .MaxAsync(ct) ?? -1) + 1);

            var now = DateTime.UtcNow;
            var entity = new MandalartWishlist
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                AccountId = accountId,
                SlotKey = slotKey,
                Title = title,
                Memo = Clip(request.Memo, MaxWishMemoLength),
                LinkUrl = normalizedUrl,
                TargetPrice = request.TargetPrice,
                IsCompleted = request.IsCompleted ?? false,
                SortOrder = nextOrder,
                CreatedAt = now,
                UpdatedAt = now,
                IsDeleted = false,
            };

            db.MandalartWishlists.Add(entity);
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<MandalartWishDto>.Ok(ToWishDto(entity), "위시리스트에 추가했습니다."));
        })
        .WithName("CreateMandalartWish");

        group.MapPut("/{boardId:guid}/wishes/{wishId:guid}", async (
            Guid boardId,
            Guid wishId,
            UserContext? user,
            [FromBody] MandalartWishSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var entity = await db.MandalartWishlists
                .FirstOrDefaultAsync(w => w.Id == wishId && w.BoardId == boardId && w.AccountId == accountId && !w.IsDeleted, ct);

            if (entity is null)
            {
                return Results.NotFound(ApiResponse<MandalartWishDto>.Fail("위시리스트 항목을 찾을 수 없습니다.", "B404"));
            }

            if (!string.IsNullOrWhiteSpace(request.SlotKey))
            {
                var nextSlot = request.SlotKey.Trim();
                if (!IsValidSlotKey(nextSlot))
                {
                    return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("올바르지 않은 만다라트 항목 위치입니다.", "B400"));
                }

                entity.SlotKey = nextSlot;
            }

            if (request.Title is not null)
            {
                var title = Clip(request.Title, MaxTitleLength);
                if (string.IsNullOrWhiteSpace(title))
                {
                    return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("위시리스트 항목 이름을 입력하세요.", "B400"));
                }

                entity.Title = title;
            }

            if (request.Memo is not null)
            {
                entity.Memo = Clip(request.Memo, MaxWishMemoLength);
            }

            if (request.LinkUrl is not null)
            {
                if (!TryNormalizeLinkUrl(request.LinkUrl, out var normalizedUrl))
                {
                    return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("링크는 http:// 또는 https:// 주소만 등록할 수 있습니다.", "B400"));
                }

                entity.LinkUrl = normalizedUrl;
            }

            if (request.TargetPrice is < 0)
            {
                return Results.BadRequest(ApiResponse<MandalartWishDto>.Fail("예상 금액은 0 이상이어야 합니다.", "B400"));
            }

            entity.TargetPrice = request.TargetPrice;

            if (request.IsCompleted.HasValue)
            {
                entity.IsCompleted = request.IsCompleted.Value;
            }

            if (request.SortOrder.HasValue)
            {
                entity.SortOrder = request.SortOrder.Value;
            }

            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<MandalartWishDto>.Ok(ToWishDto(entity), "위시리스트를 수정했습니다."));
        })
        .WithName("UpdateMandalartWish");

        group.MapDelete("/{boardId:guid}/wishes/{wishId:guid}", async (
            Guid boardId,
            Guid wishId,
            UserContext? user,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var accountId = await ResolveAccountIdAsync(db, user, ct);
            if (accountId is null) return Results.Unauthorized();

            var entity = await db.MandalartWishlists
                .FirstOrDefaultAsync(w => w.Id == wishId && w.BoardId == boardId && w.AccountId == accountId && !w.IsDeleted, ct);

            if (entity is null)
            {
                return Results.NotFound(ApiResponse<object>.Fail("위시리스트 항목을 찾을 수 없습니다.", "B404"));
            }

            entity.IsDeleted = true;
            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { id = wishId }, "위시리스트에서 삭제했습니다."));
        })
        .WithName("DeleteMandalartWish");
    }

    private static async Task<string?> ResolveAccountIdAsync(AppDbContext db, UserContext? user, CancellationToken ct)
    {
        if (user is null || string.IsNullOrWhiteSpace(user.UserId))
        {
            return null;
        }

        return await db.Accounts
            .AsNoTracking()
            .Where(a => !a.IsDeleted && (a.UserId == user.UserId || a.Id == user.UserId))
            .Select(a => a.Id)
            .FirstOrDefaultAsync(ct);
    }

    private static MandalartBoardDto ToDto(MandalartBoard entity)
    {
        MandalartCellsPayload? parsed = null;
        try
        {
            parsed = JsonSerializer.Deserialize<MandalartCellsPayload>(entity.CellsJson, JsonOptions);
        }
        catch (JsonException)
        {
            // 손상된 JSON 이 들어 있어도 화면이 열리도록 빈 격자로 복구한다.
        }

        var normalized = NormalizePayload(parsed?.Core, parsed?.SubGoals, parsed?.Actions);

        return new MandalartBoardDto
        {
            Id = entity.Id,
            Title = entity.Title,
            Core = normalized.Core,
            SubGoals = normalized.SubGoals,
            Actions = normalized.Actions,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
        };
    }

    private static MandalartCellsPayload NormalizePayload(MandalartSaveRequest request) =>
        NormalizePayload(request.Core, request.SubGoals, request.Actions);

    private static MandalartCellsPayload NormalizePayload(
        string? core,
        List<string>? subGoals,
        List<List<string>>? actions)
    {
        var normalizedSubGoals = new List<string>(SubGoalCount);
        for (var i = 0; i < SubGoalCount; i++)
        {
            var raw = subGoals is not null && i < subGoals.Count ? subGoals[i] : string.Empty;
            normalizedSubGoals.Add(Clip(raw, MaxCellLength));
        }

        var normalizedActions = new List<List<string>>(SubGoalCount);
        for (var b = 0; b < SubGoalCount; b++)
        {
            var srcRow = actions is not null && b < actions.Count ? actions[b] : null;
            var row = new List<string>(SubGoalCount);
            for (var c = 0; c < SubGoalCount; c++)
            {
                var raw = srcRow is not null && c < srcRow.Count ? srcRow[c] : string.Empty;
                row.Add(Clip(raw, MaxCellLength));
            }
            normalizedActions.Add(row);
        }

        return new MandalartCellsPayload
        {
            Core = Clip(core, MaxCellLength),
            SubGoals = normalizedSubGoals,
            Actions = normalizedActions,
        };
    }

    private static string NormalizeTitle(string? title, string core)
    {
        var candidate = !string.IsNullOrWhiteSpace(title)
            ? title
            : !string.IsNullOrWhiteSpace(core)
                ? core
                : "새 만다라트";

        return Clip(candidate, MaxTitleLength);
    }

    private static MandalartWishDto ToWishDto(MandalartWishlist entity) => new()
    {
        Id = entity.Id,
        BoardId = entity.BoardId,
        SlotKey = entity.SlotKey,
        Title = entity.Title,
        Memo = entity.Memo,
        LinkUrl = entity.LinkUrl,
        TargetPrice = entity.TargetPrice,
        IsCompleted = entity.IsCompleted,
        SortOrder = entity.SortOrder,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt,
    };

    private static bool IsValidSlotKey(string slotKey)
    {
        if (string.Equals(slotKey, "core", StringComparison.Ordinal))
        {
            return true;
        }

        if (slotKey.StartsWith("sub:", StringComparison.Ordinal))
        {
            return int.TryParse(slotKey.AsSpan(4), out var idx) && idx is >= 0 and < SubGoalCount;
        }

        if (slotKey.StartsWith("act:", StringComparison.Ordinal))
        {
            var parts = slotKey.Split(':');
            return parts.Length == 3
                && int.TryParse(parts[1], out var blockIdx) && blockIdx is >= 0 and < SubGoalCount
                && int.TryParse(parts[2], out var cellIdx) && cellIdx is >= 0 and < SubGoalCount;
        }

        return false;
    }

    private static bool TryNormalizeLinkUrl(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > MaxWishLinkLength)
        {
            trimmed = trimmed[..MaxWishLinkLength];
        }

        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            // 스킴이 없으면서 콜론(예: javascript:...)이 먼저 나오면 차단한다.
            var slash = trimmed.IndexOf('/');
            var colon = trimmed.IndexOf(':');
            if (colon >= 0 && (slash < 0 || colon < slash))
            {
                return false;
            }

            trimmed = "https://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        normalized = trimmed.Length <= MaxWishLinkLength ? trimmed : trimmed[..MaxWishLinkLength];
        return true;
    }

    private static string Clip(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var trimmed = text.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
