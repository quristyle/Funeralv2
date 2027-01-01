using System.Text.Json;
using AuthServer.Data;
using AuthServer.DTOs;
using AuthServer.Entities;
using AuthServer.Services;
using JSini.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthServer.Endpoints;

/// <summary>
/// 사용자별 만다라트(9x9 목표 계획표) CRUD 엔드포인트.
/// 게이트웨이의 <c>/api/auth/**</c> 가 익명으로 열려 있으므로 모든 처리기에서
/// <see cref="UserContext"/> 를 확인한다.
/// 일반 사용자는 본인 계정(<c>account_id</c>)의 보드만 다루고,
/// 시스템 관리자(<c>SYSTEM_ADMINISTRATOR</c>)는 사용자 목록을 조회해 선택한 사용자의 보드도 조회·편집할 수 있다.
/// </summary>
public static class MandalartEndpoints
{
    private const string SystemAdminRole = "SYSTEM_ADMINISTRATOR";
    private const int MaxTitleLength = 200;
    private const int MaxCellLength = 200;
    private const int MaxWishMemoLength = 2000;
    private const int MaxWishLinkLength = 500;
    private const int SubGoalCount = 8;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static void MapMandalartEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/mandalart").WithTags("Mandalart");

        group.MapGet("/users", async (
            UserContext? user,
            HttpContext http,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var callerAccountId = await ResolveAccountIdAsync(db, user, ct);
            if (callerAccountId is null) return Results.Unauthorized();

            if (!IsSystemAdmin(user!, http))
            {
                return Results.Json(
                    ApiResponse<object>.Fail("시스템 관리자만 사용자 목록을 조회할 수 있습니다.", "B403"),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var boardCounts = await db.MandalartBoards
                .AsNoTracking()
                .Where(b => !b.IsDeleted)
                .GroupBy(b => b.AccountId)
                .Select(g => new { AccountId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AccountId, x => x.Count, ct);

            var statusRows = await db.AccountProfileDetails
                .AsNoTracking()
                .Where(d => !d.IsDeleted && d.DetailType == SignupService.StatusDetail)
                .Select(d => new { d.AccountId, d.Content })
                .ToListAsync(ct);

            var statusMap = statusRows
                .GroupBy(x => x.AccountId)
                .ToDictionary(g => g.Key, g => g.First().Content ?? string.Empty);

            var accounts = await db.Accounts
                .AsNoTracking()
                .Where(a => !a.IsDeleted)
                .Select(a => new
                {
                    a.Id,
                    a.UserId,
                    a.RealName,
                    a.UserName,
                    CompanyName = a.Company != null ? a.Company.Name : null,
                    DepartmentName = a.Department != null ? a.Department.Name : null,
                })
                .ToListAsync(ct);

            var list = accounts
                .Where(a =>
                {
                    if (string.Equals(a.Id, callerAccountId, StringComparison.Ordinal)
                        || boardCounts.ContainsKey(a.Id))
                    {
                        return true;
                    }

                    if (!statusMap.TryGetValue(a.Id, out var status) || string.IsNullOrWhiteSpace(status))
                    {
                        return true;
                    }

                    return string.Equals(status, SignupService.StatusActive, StringComparison.OrdinalIgnoreCase);
                })
                .Select(a =>
                {
                    var displayName = !string.IsNullOrWhiteSpace(a.RealName)
                        ? a.RealName.Trim()
                        : !string.IsNullOrWhiteSpace(a.UserName)
                            ? a.UserName.Trim()
                            : a.UserId;

                    return new MandalartUserDto
                    {
                        AccountId = a.Id,
                        UserId = a.UserId,
                        DisplayName = displayName,
                        CompanyName = a.CompanyName,
                        DepartmentName = a.DepartmentName,
                        BoardCount = boardCounts.TryGetValue(a.Id, out var cnt) ? cnt : 0,
                        IsMe = string.Equals(a.Id, callerAccountId, StringComparison.Ordinal),
                    };
                })
                .OrderByDescending(u => u.IsMe)
                .ThenByDescending(u => u.BoardCount > 0)
                .ThenBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(u => u.UserId, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return Results.Ok(ApiResponse<List<MandalartUserDto>>.Ok(list));
        })
        .WithName("GetMandalartUsers");

        group.MapGet("/", async (
            [FromQuery] string? accountId,
            UserContext? user,
            HttpContext http,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (targetAccountId, error) = await ResolveTargetAccountAsync(db, user, http, accountId, ct);
            if (error is not null) return error;

            var rows = await db.MandalartBoards
                .AsNoTracking()
                .Where(b => b.AccountId == targetAccountId && !b.IsDeleted)
                .OrderByDescending(b => b.UpdatedAt)
                .ThenByDescending(b => b.CreatedAt)
                .ToListAsync(ct);

            var list = rows.Select(ToDto).ToList();
            return Results.Ok(ApiResponse<List<MandalartBoardDto>>.Ok(list));
        })
        .WithName("GetMandalartBoards");

        group.MapGet("/{id:guid}", async (
            Guid id,
            UserContext? user,
            HttpContext http,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (row, error) = await FindAccessibleBoardAsync(db, id, user, http, asNoTracking: true, ct);
            if (error is not null) return error;

            return Results.Ok(ApiResponse<MandalartBoardDto>.Ok(ToDto(row!)));
        })
        .WithName("GetMandalartBoard");

        group.MapPost("/", async (
            [FromQuery] string? accountId,
            UserContext? user,
            HttpContext http,
            [FromBody] MandalartSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var requestedAccountId = !string.IsNullOrWhiteSpace(accountId) ? accountId : request.AccountId;
            var (targetAccountId, error) = await ResolveTargetAccountAsync(db, user, http, requestedAccountId, ct);
            if (error is not null) return error;

            var payload = NormalizePayload(request);
            var title = NormalizeTitle(request.Title, payload.Core);
            var now = DateTime.UtcNow;

            var entity = new MandalartBoard
            {
                Id = Guid.NewGuid(),
                AccountId = targetAccountId!,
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
            HttpContext http,
            [FromBody] MandalartSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (entity, error) = await FindAccessibleBoardAsync(db, id, user, http, asNoTracking: false, ct);
            if (error is not null) return error;

            var payload = NormalizePayload(request);
            entity!.Title = NormalizeTitle(request.Title, payload.Core);
            entity.CellsJson = JsonSerializer.Serialize(payload, JsonOptions);
            entity.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<MandalartBoardDto>.Ok(ToDto(entity), "만다라트를 저장했습니다."));
        })
        .WithName("UpdateMandalartBoard");

        group.MapDelete("/{id:guid}", async (
            Guid id,
            UserContext? user,
            HttpContext http,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (entity, error) = await FindAccessibleBoardAsync(db, id, user, http, asNoTracking: false, ct);
            if (error is not null) return error;

            var now = DateTime.UtcNow;
            entity!.IsDeleted = true;
            entity.UpdatedAt = now;

            var linkedWishes = await db.MandalartWishlists
                .Where(w => w.BoardId == id && w.AccountId == entity.AccountId && !w.IsDeleted)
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
            HttpContext http,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (board, error) = await FindAccessibleBoardAsync(db, boardId, user, http, asNoTracking: true, ct);
            if (error is not null) return error;

            var query = db.MandalartWishlists
                .AsNoTracking()
                .Where(w => w.BoardId == boardId && w.AccountId == board!.AccountId && !w.IsDeleted);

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
            HttpContext http,
            [FromBody] MandalartWishSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (board, error) = await FindAccessibleBoardAsync(db, boardId, user, http, asNoTracking: true, ct);
            if (error is not null) return error;

            var ownerAccountId = board!.AccountId;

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
                .Where(w => w.BoardId == boardId && w.AccountId == ownerAccountId && w.SlotKey == slotKey && !w.IsDeleted)
                .Select(w => (int?)w.SortOrder)
                .MaxAsync(ct) ?? -1) + 1);

            var now = DateTime.UtcNow;
            var entity = new MandalartWishlist
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                AccountId = ownerAccountId,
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
            HttpContext http,
            [FromBody] MandalartWishSaveRequest request,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (board, error) = await FindAccessibleBoardAsync(db, boardId, user, http, asNoTracking: true, ct);
            if (error is not null) return error;

            var entity = await db.MandalartWishlists
                .FirstOrDefaultAsync(w => w.Id == wishId && w.BoardId == boardId && w.AccountId == board!.AccountId && !w.IsDeleted, ct);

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
            HttpContext http,
            [FromServices] AppDbContext db,
            CancellationToken ct) =>
        {
            var (board, error) = await FindAccessibleBoardAsync(db, boardId, user, http, asNoTracking: true, ct);
            if (error is not null) return error;

            var entity = await db.MandalartWishlists
                .FirstOrDefaultAsync(w => w.Id == wishId && w.BoardId == boardId && w.AccountId == board!.AccountId && !w.IsDeleted, ct);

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

    private static bool IsSystemAdmin(UserContext user, HttpContext http)
    {
        var roles = http.Request.Headers["X-User-Roles"].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return roles.Contains(SystemAdminRole, StringComparer.OrdinalIgnoreCase)
            || string.Equals(user.Role, SystemAdminRole, StringComparison.OrdinalIgnoreCase);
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

    private static async Task<(string? AccountId, IResult? Error)> ResolveTargetAccountAsync(
        AppDbContext db,
        UserContext? user,
        HttpContext http,
        string? requestedAccountId,
        CancellationToken ct)
    {
        var callerAccountId = await ResolveAccountIdAsync(db, user, ct);
        if (callerAccountId is null)
        {
            return (null, Results.Unauthorized());
        }

        if (string.IsNullOrWhiteSpace(requestedAccountId))
        {
            return (callerAccountId, null);
        }

        var trimmed = requestedAccountId.Trim();
        if (string.Equals(trimmed, callerAccountId, StringComparison.Ordinal)
            || string.Equals(trimmed, user!.UserId, StringComparison.OrdinalIgnoreCase))
        {
            return (callerAccountId, null);
        }

        if (!IsSystemAdmin(user!, http))
        {
            return (null, Results.Json(
                ApiResponse<object>.Fail("다른 사용자의 만다라트에 접근할 권한이 없습니다.", "B403"),
                statusCode: StatusCodes.Status403Forbidden));
        }

        var targetAccountId = await db.Accounts
            .AsNoTracking()
            .Where(a => !a.IsDeleted && (a.Id == trimmed || a.UserId == trimmed))
            .Select(a => a.Id)
            .FirstOrDefaultAsync(ct);

        if (targetAccountId is null)
        {
            return (null, Results.NotFound(ApiResponse<object>.Fail("사용자를 찾을 수 없습니다.", "B404")));
        }

        return (targetAccountId, null);
    }

    private static async Task<(MandalartBoard? Board, IResult? Error)> FindAccessibleBoardAsync(
        AppDbContext db,
        Guid boardId,
        UserContext? user,
        HttpContext http,
        bool asNoTracking,
        CancellationToken ct)
    {
        var callerAccountId = await ResolveAccountIdAsync(db, user, ct);
        if (callerAccountId is null)
        {
            return (null, Results.Unauthorized());
        }

        var isSystemAdmin = IsSystemAdmin(user!, http);
        IQueryable<MandalartBoard> query = db.MandalartBoards;
        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        var board = await query.FirstOrDefaultAsync(
            b => b.Id == boardId && !b.IsDeleted && (isSystemAdmin || b.AccountId == callerAccountId),
            ct);

        if (board is null)
        {
            return (null, Results.NotFound(ApiResponse<object>.Fail("만다라트 보드를 찾을 수 없습니다.", "B404")));
        }

        return (board, null);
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
            AccountId = entity.AccountId,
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
