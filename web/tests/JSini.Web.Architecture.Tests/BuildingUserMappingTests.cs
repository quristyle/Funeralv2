using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 건물별 사용자 배정 화면(/funeral/building/user)이 건물→사용자 · 사용자→건물
/// 양방향 배정, 장례식장 역할 카테고리 필터링, 메뉴·시스템관리자 권한 SQL을 갖추고 있는지 검증한다.
/// </summary>
public sealed class BuildingUserMappingTests
{
    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string RepoRoot() => Directory.GetParent(WebRoot())!.FullName;

    private static string PageRazorPath => Path.Combine(
        WebRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "BuildingUserMapping.razor");

    private static string PageCodeBehindPath => Path.Combine(
        WebRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "BuildingUserMapping.razor.cs");

    private static string AuthEndpointsPath => Path.Combine(
        RepoRoot(), "microservices", "AuthServer", "Endpoints", "SystemEndpoints.cs");

    private static string AuthUserServicePath => Path.Combine(
        RepoRoot(), "microservices", "AuthServer", "Services", "UserService.cs");

    private static string MenuSqlPath => Path.Combine(
        RepoRoot(), "deploy", "sql", "building-users-menu-2026-12-13.sql");

    [Fact]
    public void 건물별_사용자_화면은_양방향_배정과_좌우_분할을_제공한다()
    {
        var razor = RazorSource.Read(PageRazorPath);

        Assert.Contains("@page \"/funeral/building/user\"", razor, StringComparison.Ordinal);
        Assert.Contains("@attribute [RouteKey(\"funeral.building.user\")]", razor, StringComparison.Ordinal);
        Assert.Contains("AssignAxis.Building", razor, StringComparison.Ordinal);
        Assert.Contains("AssignAxis.User", razor, StringComparison.Ordinal);
        Assert.Matches(@"<DxSplitter\b[^>]*CssClass=""fn-vsplit fn-bu-board""[^>]*>", razor);
        Assert.Contains("<Panes>", razor, StringComparison.Ordinal);

        var panes = Regex.Matches(razor, @"<DxSplitterPane\b[\s\S]*?</DxSplitterPane>");
        Assert.Equal(2, panes.Count);

        Assert.Contains(@"<PermissionView Action=""MenuAction.Update"">", razor, StringComparison.Ordinal);
        Assert.Contains("DrillAsync", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void 오른쪽_판은_배정된_목록과_배정가능_목록_사이를_끌어놓아_배정한다()
    {
        var razor = RazorSource.Read(PageRazorPath);
        var cs = File.ReadAllText(PageCodeBehindPath);
        var js = File.ReadAllText(Path.Combine(
            WebRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "js", "assign-drag.js"));

        // 체크박스 대신 두 목록이다 — 놓는 자리 둘과 끄는 줄.
        Assert.DoesNotContain("<DxCheckBox", razor, StringComparison.Ordinal);
        Assert.Contains("@AssignList(true)", razor, StringComparison.Ordinal);
        Assert.Contains("@AssignList(false)", razor, StringComparison.Ordinal);
        Assert.Contains("data-bu-drop=", razor, StringComparison.Ordinal);
        Assert.Contains("data-bu-drag=", razor, StringComparison.Ordinal);

        // JS 와 C# 이 글자로 맞잡은 자리 — 어긋나면 오류 없이 놓아도 아무 일이 없다.
        Assert.Contains("\"./_content/JSini.Web.Funeral/js/assign-drag.js\"", cs, StringComparison.Ordinal);
        Assert.Contains("[JSInvokable]", cs, StringComparison.Ordinal);
        Assert.Contains("public async Task DropFromJs(string key, string target)", cs, StringComparison.Ordinal);
        Assert.Contains("'DropFromJs'", js, StringComparison.Ordinal);
        Assert.Contains("private const string DropOn = \"on\";", cs, StringComparison.Ordinal);
        Assert.Contains("private const string DropOff = \"off\";", cs, StringComparison.Ordinal);
        Assert.Contains("data-bu-drop", js, StringComparison.Ordinal);
        Assert.Contains("data-bu-drag", js, StringComparison.Ordinal);
        Assert.Contains("fn-bu-item--picked", js, StringComparison.Ordinal);
        Assert.Contains("fn-bu-item--picked", razor, StringComparison.Ordinal);

        // 크롬에서만 도는 HTML5 끌기를 쓰지 않는다.
        Assert.DoesNotContain("draggable", razor, StringComparison.Ordinal);
        Assert.Contains("pointerdown", js, StringComparison.Ordinal);
    }

    [Fact]
    public void 건물별_사용자_코드비하인드는_관리할_건물만_읽고_관리자는_모든_사용자를_본다()
    {
        var cs = File.ReadAllText(PageCodeBehindPath);

        Assert.Equal("장례식장", BuildingUserMapping.TargetRoleCategory);
        // 건물은 서버의 「내 건물」 범위(관리자는 전체)를 따른다 — 전체 목록을 직접 읽지 않는다.
        Assert.Contains("Api.GetMyBuildingsAsync()", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("Api.GetBuildingsAsync()", cs, StringComparison.Ordinal);
        Assert.Contains("_seesAll = Me.IsAdmin", cs, StringComparison.Ordinal);
        Assert.Contains("Api.GetPortalAccountsAsync(_seesAll ? null : TargetRoleCategory)", cs, StringComparison.Ordinal);
        Assert.Contains("Api.GetBuildingUsersAsync()", cs, StringComparison.Ordinal);
        Assert.Contains("Api.ApplyBuildingUsersAsync(", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterEligibleAccounts는_장례식장_카테고리_권한롤_보유_사용자만_추린다()
    {
        var accounts = new List<PortalAccount>
        {
            new() { LoginId = "f_active", UserName = "나장례", Status = "ACTIVE", RoleCategories = ["장례식장"] },
            new() { LoginId = "f_multi", UserName = "가장례", Status = "ACTIVE", RoleCategories = ["공통", " 장례식장 "] },
            new() { LoginId = "f_multi", UserName = "가장례중복", Status = "ACTIVE", RoleCategories = ["장례식장"] },
            new() { LoginId = "f_inactive_assigned", UserName = "다퇴사", Status = "INACTIVE", RoleCategories = ["장례식장"] },
            new() { LoginId = "f_inactive_unassigned", UserName = "라퇴사", Status = "INACTIVE", RoleCategories = ["장례식장"] },
            new() { LoginId = "sys_admin", UserName = "관리자", Status = "ACTIVE", RoleCategories = ["시스템", "공통"] },
            new() { LoginId = "sys_assigned", UserName = "배정된비장례", Status = "ACTIVE", RoleCategories = ["헬프데스크"] },
            new() { LoginId = "no_cat", UserName = "무분류", Status = "ACTIVE", RoleCategories = [] },
            new() { LoginId = " ", UserName = "공백아이디", Status = "ACTIVE", RoleCategories = ["장례식장"] },
        };

        var assigned = new HashSet<string>(StringComparer.Ordinal) { "f_inactive_assigned", "sys_assigned" };

        var filtered = BuildingUserMapping.FilterEligibleAccounts(accounts, assigned);

        Assert.Equal(["f_multi", "f_active", "f_inactive_assigned"], filtered.Select(a => a.LoginId));
    }

    [Fact]
    public void FilterEligibleAccounts는_카테고리가_없으면_역할과_무관하게_추린다()
    {
        var accounts = new List<PortalAccount>
        {
            new() { LoginId = "f_active", UserName = "나장례", Status = "ACTIVE", RoleCategories = ["장례식장"] },
            new() { LoginId = "sys_admin", UserName = "관리자", Status = "ACTIVE", RoleCategories = ["시스템"] },
            new() { LoginId = "no_cat", UserName = "무분류", Status = "ACTIVE", RoleCategories = [] },
            new() { LoginId = "gone", UserName = "퇴사", Status = "INACTIVE", RoleCategories = [] },
        };

        var filtered = BuildingUserMapping.FilterEligibleAccounts(
            accounts, new HashSet<string>(StringComparer.Ordinal), roleCategory: null);

        Assert.Equal(["sys_admin", "f_active", "no_cat"], filtered.Select(a => a.LoginId));
    }

    [Fact]
    public void AuthServer_계정목록_API는_역할_카테고리_필터와_카테고리_목록을_지원한다()
    {
        var endpoints = File.ReadAllText(AuthEndpointsPath);
        var service = File.ReadAllText(AuthUserServicePath);

        Assert.Contains("[FromQuery] string? roleCategory", endpoints, StringComparison.Ordinal);
        Assert.Contains("GetAccountsAsync(roleCategory)", endpoints, StringComparison.Ordinal);
        Assert.Contains("RoleCategories = roleCategories", service, StringComparison.Ordinal);
        Assert.Contains("RoleCompanies", service, StringComparison.Ordinal);
        Assert.Contains("RoleDepartments", service, StringComparison.Ordinal);
    }

    [Fact]
    public void 메뉴_SQL은_건물별_사용자_메뉴와_시스템관리자_권한을_등록한다()
    {
        Assert.True(File.Exists(MenuSqlPath), $"메뉴 SQL 파일이 없습니다: {MenuSqlPath}");

        var sql = File.ReadAllText(MenuSqlPath);

        Assert.Contains("'BUILDING_USER'", sql, StringComparison.Ordinal);
        Assert.Contains("'/funeral/building/user'", sql, StringComparison.Ordinal);
        Assert.Contains("'funeral.building.user'", sql, StringComparison.Ordinal);
        Assert.Contains("'SYSTEM_ADMINISTRATOR'", sql, StringComparison.Ordinal);
    }
}
