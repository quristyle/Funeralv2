using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 건물별 사용자 배정 화면(/funeral/building/user)이 건물→사용자 · 사용자→건물
/// 양방향 배정과 메뉴·시스템관리자 권한 SQL을 갖추고 있는지 검증한다.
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
    public void 건물별_사용자_코드비하인드는_건물_사용자_배정목록을_함께_읽고_증분_저장한다()
    {
        var cs = File.ReadAllText(PageCodeBehindPath);

        Assert.Contains("Api.GetBuildingsAsync()", cs, StringComparison.Ordinal);
        Assert.Contains("Api.GetPortalAccountsAsync()", cs, StringComparison.Ordinal);
        Assert.Contains("Api.GetBuildingUsersAsync()", cs, StringComparison.Ordinal);
        Assert.Contains("Api.ApplyBuildingUsersAsync(", cs, StringComparison.Ordinal);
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
