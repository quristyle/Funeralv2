using AuthServer.Data;
using AuthServer.DTOs;
using AuthServer.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthServer.Services;

/// <summary>
/// 시스템 역할(Role) 관리 서비스 구현체
/// </summary>
public class RoleService : IRoleService
{
    private readonly AppDbContext _db;

    public RoleService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>역할 목록 조회</summary>
    public async Task<List<RoleDto>> GetRoleListAsync()
    {
        var roles = await _db.Roles
            .OrderBy(r => r.Category == null)
            .ThenBy(r => r.Category)
            .ThenBy(r => r.Name)
            .ToListAsync();
        return roles.Select(r => new RoleDto
        {
            Id = r.Id,
            Name = r.Name,
            Category = r.Category,
            Status = r.Status,
            Remark = r.Remark,
            Permissions = new List<string> { "all" }
        }).ToList();
    }

    /// <summary>역할 ID 중복 검사</summary>
    public async Task<bool> IsIdExistsAsync(string id)
    {
        return await _db.Roles.AnyAsync(r => r.Id == id);
    }

    /// <summary>역할 생성</summary>
    public async Task<RoleDto> CreateRoleAsync(CreateRoleDto request)
    {
        var roleId = request.Id?.Trim();
        if (string.IsNullOrEmpty(roleId))
        {
            roleId = Guid.NewGuid().ToString();
        }
        else
        {
            if (await IsIdExistsAsync(roleId))
            {
                throw new ArgumentException("이미 존재하는 역할 ID입니다.");
            }
        }

        var role = new Role
        {
            Id = roleId,
            Name = request.Name,
            Category = NormalizeCategory(request.Category),
            Status = request.Status,
            Remark = request.Remark
        };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync();

        return new RoleDto
        {
            Id = role.Id,
            Name = role.Name,
            Category = role.Category,
            Status = role.Status,
            Remark = role.Remark
        };
    }

    /// <summary>역할 정보 수정</summary>
    public async Task<bool> UpdateRoleAsync(string id, CreateRoleDto request)
    {
        var role = await _db.Roles.FindAsync(id);
        if (role == null) return false;

        role.Name = request.Name;
        role.Category = NormalizeCategory(request.Category);
        role.Status = request.Status;
        role.Remark = request.Remark;

        await _db.SaveChangesAsync();
        return true;
    }

    private static string? NormalizeCategory(string? category) =>
        string.IsNullOrWhiteSpace(category) ? null : category.Trim();

    /// <summary>역할 삭제</summary>
    public async Task<bool> DeleteRoleAsync(string id)
    {
        var role = await _db.Roles.FindAsync(id);
        if (role == null) return false;

        _db.Roles.Remove(role);
        await _db.SaveChangesAsync();
        return true;
    }
}
