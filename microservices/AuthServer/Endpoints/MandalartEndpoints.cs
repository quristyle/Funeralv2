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

            entity.IsDeleted = true;
            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<object>.Ok(new { id }, "만다라트를 삭제했습니다."));
        })
        .WithName("DeleteMandalartBoard");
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
