using AuthServer.Data;
using AuthServer.DTOs;
using AuthServer.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthServer.Services;

/// <summary>F.A.Q 서비스 구현체. 쓰기 권한은 화면을 믿지 않고 시스템 관리자(SYSTEM_ADMINISTRATOR) 역할을 직접 확인한다.</summary>
public class FaqService : IFaqService
{
    public const string SystemAdminRole = "SYSTEM_ADMINISTRATOR";

    private readonly AppDbContext _db;
    private readonly IRoleAssignmentService _roleAssignments;

    public FaqService(AppDbContext db, IRoleAssignmentService roleAssignments)
    {
        _db = db;
        _roleAssignments = roleAssignments;
    }

    public async Task<bool> CanManageAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;

        var accountId = await _db.Accounts
            .AsNoTracking()
            .Where(a => !a.IsDeleted && (a.UserId == userId || a.Id == userId))
            .Select(a => a.Id)
            .FirstOrDefaultAsync();

        if (accountId is null) return false;

        // 회사·부서·계정 단계에 배정된 활성 역할을 모두 합쳐 시스템 관리자 여부를 판정한다.
        var effective = await _roleAssignments.ResolveEffectiveRolesAsync(accountId);
        return effective.RoleIds.Contains(SystemAdminRole, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<FaqListDto> GetListAsync(string userId, string? keyword, string? category)
    {
        var canManage = await CanManageAsync(userId);

        var query = _db.Faqs.Where(f => !f.IsDeleted);

        // 비활성 항목은 시스템 관리자에게만 보인다.
        if (!canManage) query = query.Where(f => f.Status == 1);

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim();
            query = query.Where(f => f.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            query = query.Where(f =>
                EF.Functions.ILike(f.Question, $"%{kw}%") ||
                (f.Answer != null && EF.Functions.ILike(f.Answer, $"%{kw}%")));
        }

        var list = await query
            .OrderBy(f => f.Category)
            .ThenBy(f => f.OrderNo)
            .ThenByDescending(f => f.CreatedAt)
            .ToListAsync();

        // 분류 추천 목록은 검색 조건과 무관하게 전체에서 뽑는다. 일반 사용자에게는 활성 항목이 있는 분류만 내려준다.
        var categories = await _db.Faqs
            .Where(f => !f.IsDeleted && (canManage || f.Status == 1) && f.Category != null && f.Category != "")
            .Select(f => f.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync();

        return new FaqListDto
        {
            Items = list.Select(ToDto).ToList(),
            CanManage = canManage,
            Categories = categories
        };
    }

    public async Task<FaqDto?> GetByIdAsync(string userId, string id)
    {
        var canManage = await CanManageAsync(userId);

        var faq = await _db.Faqs
            .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted && (canManage || f.Status == 1));

        return faq is null ? null : ToDto(faq);
    }

    public async Task<FaqDto?> CreateAsync(SaveFaqDto request, string userId)
    {
        if (!await CanManageAsync(userId)) return null;

        var faq = new Faq
        {
            Category = Trim(request.Category),
            Question = request.Question.Trim(),
            // 본문은 화면을 믿지 않고 저장 전에 세탁한다.
            // F.A.Q 는 시스템 관리자만 쓰므로 영상 넣기를 허용한다.
            Answer = RichTextSanitizer.Sanitize(request.Answer, allowEmbeds: true),
            OrderNo = request.OrderNo,
            Status = request.Status,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        _db.Faqs.Add(faq);
        await _db.SaveChangesAsync();

        return ToDto(faq);
    }

    public async Task<FaqSaveResult> UpdateAsync(string id, SaveFaqDto request, string userId)
    {
        if (!await CanManageAsync(userId)) return FaqSaveResult.Forbidden;

        var faq = await _db.Faqs.FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        if (faq is null) return FaqSaveResult.NotFound;

        faq.Category = Trim(request.Category);
        faq.Question = request.Question.Trim();
        faq.Answer = RichTextSanitizer.Sanitize(request.Answer, allowEmbeds: true);
        faq.OrderNo = request.OrderNo;
        faq.Status = request.Status;
        faq.UpdatedAt = DateTime.UtcNow;
        faq.UpdatedBy = userId;

        await _db.SaveChangesAsync();
        return FaqSaveResult.Ok;
    }

    public async Task<FaqSaveResult> DeleteAsync(string id, string userId)
    {
        if (!await CanManageAsync(userId)) return FaqSaveResult.Forbidden;

        var faq = await _db.Faqs.FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        if (faq is null) return FaqSaveResult.NotFound;

        faq.IsDeleted = true;
        faq.UpdatedAt = DateTime.UtcNow;
        faq.UpdatedBy = userId;

        await _db.SaveChangesAsync();
        return FaqSaveResult.Ok;
    }

    /// <summary>빈 문자열은 null 로 모은다. 분류가 '' 와 null 로 갈리지 않게 한다.</summary>
    private static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static FaqDto ToDto(Faq f) => new()
    {
        Id = f.Id,
        Category = f.Category,
        Question = f.Question,
        Answer = f.Answer,
        OrderNo = f.OrderNo,
        Status = f.Status,
        CreatedAt = f.CreatedAt,
        UpdatedAt = f.UpdatedAt
    };
}
