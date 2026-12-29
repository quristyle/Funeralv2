using JSini.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NotificationServer.Data;
using NotificationServer.DTOs;
using NotificationServer.Entities;
using NotificationServer.Services;

namespace NotificationServer.Endpoints;

/// <summary>메일 추천 문구(/api/notification/mail-phrases/*). 읽기는 메일 보내기 화면 권한으로도 되고, 고치는 것은 관리 화면 권한이 있어야 한다.</summary>
public static class MailPhraseEndpoints
{
    public static void MapMailPhraseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/mail-phrases").WithTags("MailPhrases");

        // 목록 — all=true 면 내려 둔 것까지(관리 화면), 아니면 쓰는 것만(메일 보내기).
        group.MapGet("/", async (
            [FromQuery] bool? all,
            UserContext? user,
            [FromServices] AppDbContext db,
            [FromServices] MenuViewAccess access,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();

            var manage = all == true;
            var allowed = manage
                ? await CallerAccess.CanUseScreenAsync(user, http, access, ct, CallerAccess.MailPhraseScreen)
                : await CallerAccess.CanUseScreenAsync(user, http, access, ct,
                    CallerAccess.MailSendScreen, CallerAccess.MailPhraseScreen);

            if (!allowed) return CallerAccess.Forbidden();

            var query = db.MailPhrases.AsNoTracking().Where(p => !p.IsDeleted);
            if (!manage) query = query.Where(p => p.IsActive);

            var rows = await query
                .OrderBy(p => p.Category).ThenBy(p => p.SortOrder).ThenBy(p => p.Title)
                .Select(p => new MailPhraseDto
                {
                    Id = p.Id,
                    Category = p.Category,
                    Title = p.Title,
                    Body = p.Body,
                    SortOrder = p.SortOrder,
                    IsActive = p.IsActive,
                    UpdatedAt = p.UpdatedAt ?? p.CreatedAt,
                })
                .ToListAsync(ct);

            return Results.Ok(ApiResponse<List<MailPhraseDto>>.Ok(rows));
        })
        .WithName("ListMailPhrases");

        group.MapPost("/", async (
            [FromBody] MailPhraseDto request,
            UserContext? user,
            [FromServices] AppDbContext db,
            [FromServices] MenuViewAccess access,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            if (!await CallerAccess.CanUseScreenAsync(user, http, access, ct, CallerAccess.MailPhraseScreen))
                return CallerAccess.Forbidden();

            if (Invalid(request) is { } bad) return bad;

            var row = new MailPhrase { CreatedBy = user.UserId };
            Fill(row, request);

            db.MailPhrases.Add(row);
            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<string>.Ok(row.Id));
        })
        .WithName("CreateMailPhrase");

        group.MapPut("/{id}", async (
            string id,
            [FromBody] MailPhraseDto request,
            UserContext? user,
            [FromServices] AppDbContext db,
            [FromServices] MenuViewAccess access,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            if (!await CallerAccess.CanUseScreenAsync(user, http, access, ct, CallerAccess.MailPhraseScreen))
                return CallerAccess.Forbidden();

            if (Invalid(request) is { } bad) return bad;

            var row = await db.MailPhrases.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
            if (row is null)
                return Results.NotFound(ApiResponse<string>.Fail("문구를 찾지 못했습니다.", "NOT_FOUND"));

            Fill(row, request);
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedBy = user.UserId;

            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<string>.Ok(row.Id));
        })
        .WithName("UpdateMailPhrase");

        // 지움 표시만 한다.
        group.MapDelete("/{id}", async (
            string id,
            UserContext? user,
            [FromServices] AppDbContext db,
            [FromServices] MenuViewAccess access,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (user is null) return Results.Unauthorized();
            if (!await CallerAccess.CanUseScreenAsync(user, http, access, ct, CallerAccess.MailPhraseScreen))
                return CallerAccess.Forbidden();

            var row = await db.MailPhrases.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
            if (row is null)
                return Results.NotFound(ApiResponse<string>.Fail("문구를 찾지 못했습니다.", "NOT_FOUND"));

            row.IsDeleted = true;
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedBy = user.UserId;

            await db.SaveChangesAsync(ct);

            return Results.Ok(ApiResponse<string>.Ok(row.Id));
        })
        .WithName("DeleteMailPhrase");
    }

    private static IResult? Invalid(MailPhraseDto r)
    {
        if (string.IsNullOrWhiteSpace(r.Category) || string.IsNullOrWhiteSpace(r.Title) || string.IsNullOrWhiteSpace(r.Body))
        {
            return Results.BadRequest(ApiResponse<string>.Fail("갈래 · 이름 · 문구가 모두 필요합니다.", "INVALID"));
        }

        return null;
    }

    private static void Fill(MailPhrase row, MailPhraseDto r)
    {
        row.Category = r.Category.Trim();
        row.Title = r.Title.Trim();
        row.Body = r.Body.Replace("\r\n", "\n").Trim();
        row.SortOrder = r.SortOrder;
        row.IsActive = r.IsActive;
    }
}
