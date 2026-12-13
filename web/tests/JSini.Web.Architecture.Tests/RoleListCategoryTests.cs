using JSini.Web.Admin.Api;
using JSini.Web.Admin.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /admin/auth/role 화면의 역할 카테고리 속성, 카테고리별 보기·필터링 기능 검증.
/// </summary>
public sealed class RoleListCategoryTests
{
    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string RoleListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Admin", "Components", "Pages", "RoleList.razor");

    [Fact]
    public void RoleDto_카테고리_표시문구는_비어있으면_미분류를_돌려준다()
    {
        var named = new RoleDto { Id = "A", Name = "관리자", Category = "  시스템  " };
        var empty = new RoleDto { Id = "B", Name = "미지정", Category = "   " };
        var nullCat = new RoleDto { Id = "C", Name = "없음", Category = null };

        Assert.Equal("시스템", named.CategoryLabel);
        Assert.Equal("미분류", empty.CategoryLabel);
        Assert.Equal("미분류", nullCat.CategoryLabel);
    }

    [Fact]
    public void FilterRoles_카테고리별_필터링과_미분류_검색어_정렬이_동작한다()
    {
        IReadOnlyList<RoleDto> roles =
        [
            new() { Id = "Z_NONE", Name = "분류없음", Category = null },
            new() { Id = "FUNERAL_OP", Name = "장례 운영자", Category = "장례식장" },
            new() { Id = "SYS_ADMIN", Name = "시스템관리자", Category = "시스템" },
            new() { Id = "ADMIN", Name = "관리자", Category = "시스템" },
            new() { Id = "BLANK_CAT", Name = "공백분류", Category = "  " },
        ];

        var all = RoleList.FilterRoles(roles, null, null);
        Assert.Equal(["ADMIN", "SYS_ADMIN", "FUNERAL_OP", "BLANK_CAT", "Z_NONE"], all.Select(r => r.Id));

        var systemOnly = RoleList.FilterRoles(roles, "시스템", null);
        Assert.Equal(["ADMIN", "SYS_ADMIN"], systemOnly.Select(r => r.Id));

        var uncategorized = RoleList.FilterRoles(roles, RoleList.UncategorizedFilter, null);
        Assert.Equal(["BLANK_CAT", "Z_NONE"], uncategorized.Select(r => r.Id));

        var byCategoryKeyword = RoleList.FilterRoles(roles, null, "장례식장");
        Assert.Equal(["FUNERAL_OP"], byCategoryKeyword.Select(r => r.Id));

        var combined = RoleList.FilterRoles(roles, "시스템", "SYS_");
        Assert.Equal(["SYS_ADMIN"], combined.Select(r => r.Id));
    }

    [Fact]
    public void RoleList_화면에_카테고리_필터_칩_컬럼_편집입력이_정의되어_있다()
    {
        var text = File.ReadAllText(RoleListRazorPath);

        Assert.Contains("Label=\"카테고리\"", text);
        Assert.Contains("ad-rolecat", text);
        Assert.Contains("nameof(RoleDto.CategoryLabel)", text);
        Assert.Contains("Caption=\"카테고리\"", text);
        Assert.Contains("_editRole.Category", text);
        Assert.Contains("AllowUserInput=\"true\"", text);
    }
}
