using JSini.Web.Admin.Api;
using JSini.Web.Admin.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /admin/auth/role 지정 사용자 탭의 미지정 조직도 트리(미소속부서·하위부서·미소속 사용자 포함,
/// 이미 지정된 사용자 제외)와 좌우 분할 그리드/트리 높이 채움 레이아웃 규칙을 검증한다.
/// </summary>
public sealed class RoleListOrgTreeTests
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

    private static string AdminCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Admin", "wwwroot", "admin.css");

    private static List<OrgNode> FlattenUsers(IEnumerable<OrgNode> nodes)
    {
        var result = new List<OrgNode>();
        void Walk(IEnumerable<OrgNode> list)
        {
            foreach (var n in list)
            {
                if (n.IsUser) result.Add(n);
                if (n.Children.Count > 0) Walk(n.Children);
            }
        }
        Walk(nodes);
        return result;
    }

    [Fact]
    public void BuildOrgTree_선택한_롤에_지정된_사용자를_제외하고_미지정_전체_사용자를_표시한다()
    {
        IReadOnlyList<CompanyDto> companies =
        [
            new() { Id = "c1", Name = "미르포토" },
            new() { Id = "c2", Name = "진네트워크" },
            new() { Id = "c3", Name = "전원지정회사" },
        ];

        IReadOnlyList<DeptDto> depts =
        [
            new()
            {
                Id = "d1",
                Name = "본부",
                CompanyId = "c1",
                Children =
                [
                    new() { Id = "d1-1", Pid = "d1", Name = "운영팀", CompanyId = "c1" },
                ],
            },
            new() { Id = "d3", Name = "개발팀", CompanyId = "c3" },
        ];

        IReadOnlyList<AccountDto> accounts =
        [
            // c1 > d1 > d1-1 (이미 지정됨 -> 제외)
            new() { Id = "u1", LoginId = "admin", UserName = "미르작은사장님", CompanyId = "c1", DeptId = "d1-1" },
            // c1 > d1 > d1-1 (미지정 -> 하위 부서에 표시)
            new() { Id = "u2", LoginId = "pub_8", UserName = "미러포토공통", CompanyId = "c1", DeptId = "d1-1" },
            // c1 회사 소속, 부서 미소속 (미지정 -> c1 아래 '미소속부서'에 표시)
            new() { Id = "u3", LoginId = "nodept1", UserName = "부서없는사람", CompanyId = "c1", DeptId = null },
            // c2 부서가 아예 없는 회사, 부서 미소속 (미지정 -> c2 아래 '미소속부서'에 표시)
            new() { Id = "u4", LoginId = "jin1", UserName = "진직원", CompanyId = "c2", DeptId = null },
            // c3 소속 유일 사용자지만 이미 지정됨 -> c3와 d3는 빈 가지이므로 제외
            new() { Id = "u5", LoginId = "c3user", UserName = "지정완료자", CompanyId = "c3", DeptId = "d3" },
            // 회사·부서 모두 미소속 (미지정 -> 최상위 '미소속 사용자'에 표시)
            new() { Id = "u6", LoginId = "free1", UserName = "외부인", CompanyId = null, DeptId = null },
        ];

        var tree = RoleList.BuildOrgTree(companies, depts, accounts, ["u1", "u5"]);

        // c3 는 미지정 사용자가 없어 제외, c1 · c2 · 미소속 사용자 세 루트가 생성된다.
        Assert.Equal(["c1", "c2", RoleList.UnassignedCompanyId], tree.Select(n => n.Id));

        // 1) 미르포토: 본부 > 운영팀 > u2, 그리고 미소속부서 > u3
        var c1 = tree[0];
        Assert.Equal(2, c1.Children.Count);

        var d1 = c1.Children[0];
        Assert.Equal("d1", d1.Id);
        var d1Sub = Assert.Single(d1.Children);
        Assert.Equal("d1-1", d1Sub.Id);
        var u2Node = Assert.Single(d1Sub.Children);
        Assert.Equal("u2", u2Node.Id);
        Assert.True(u2Node.IsUser);

        var c1NoDept = c1.Children[1];
        Assert.Equal(RoleList.NoDeptIdPrefix + "c1", c1NoDept.Id);
        Assert.Equal(RoleList.NoDeptName, c1NoDept.Name);
        Assert.True(c1NoDept.IsVirtual);
        Assert.False(c1NoDept.IsUser);
        var u3Node = Assert.Single(c1NoDept.Children);
        Assert.Equal("u3", u3Node.Id);
        Assert.Equal(RoleList.NoDeptName, u3Node.DeptName);

        // 2) 진네트워크: 미소속부서 > u4
        var c2 = tree[1];
        var c2NoDept = Assert.Single(c2.Children);
        Assert.Equal(RoleList.NoDeptName, c2NoDept.Name);
        Assert.True(c2NoDept.IsVirtual);
        Assert.Equal("u4", Assert.Single(c2NoDept.Children).Id);

        // 3) 회사 미소속 사용자: u6
        var unassigned = tree[2];
        Assert.Equal(RoleList.UnassignedCompanyName, unassigned.Name);
        Assert.True(unassigned.IsVirtual);
        Assert.Equal("u6", Assert.Single(unassigned.Children).Id);

        // 전체 리프 사용자 수 = 미지정 사용자 수(4명)와 정확히 일치하고, 지정자(u1, u5)는 없다.
        var allUsers = FlattenUsers(tree);
        Assert.Equal(4, allUsers.Count);
        Assert.DoesNotContain(allUsers, u => u.Id is "u1" or "u5");
    }

    [Fact]
    public void BuildOrgTree_지정_해제된_사용자는_다시_조직도_트리에_나타난다()
    {
        IReadOnlyList<CompanyDto> companies = [new() { Id = "c1", Name = "회사" }];
        IReadOnlyList<DeptDto> depts = [];
        IReadOnlyList<AccountDto> accounts =
        [
            new() { Id = "u1", LoginId = "a", UserName = "가", CompanyId = "c1", DeptId = null },
        ];

        Assert.Empty(RoleList.BuildOrgTree(companies, depts, accounts, ["u1"]));

        var afterRemove = RoleList.BuildOrgTree(companies, depts, accounts, []);
        var company = Assert.Single(afterRemove);
        var noDept = Assert.Single(company.Children);
        Assert.Equal(RoleList.NoDeptName, noDept.Name);
        Assert.Equal("u1", Assert.Single(noDept.Children).Id);
    }

    [Fact]
    public void RoleList_지정사용자_탭의_좌우분할_그리드와_트리가_화면_아래까지_채우고_넘치지_않도록_CSS가_정의되어_있다()
    {
        var css = File.ReadAllText(AdminCssPath);

        Assert.Contains(".ad-roletabs__body > .ad-hsplit {", css);
        Assert.Contains(".ad-roletabs__body > .ad-hsplit > .dxbl-splitter-pane {", css);
        Assert.Contains(".ad-roletabs__body > .ad-hsplit > .dxbl-splitter-pane > .dxbl-splitter-pane-content {", css);
        Assert.Contains(".ad-roletabs__body > .ad-hsplit > .dxbl-splitter-pane > .dxbl-splitter-pane-content > .commgrd,", css);
        Assert.Contains(".ad-roletabs__body > .ad-hsplit > .dxbl-splitter-pane > .dxbl-splitter-pane-content > .commgrd > .dxbl-grid,", css);
        Assert.Contains(".ad-roletabs__body .commtree > .commgrd__foot {", css);
        Assert.Contains(".ad-orgnode--virtual {", css);

        var razor = File.ReadAllText(RoleListRazorPath);
        Assert.Contains("Reload=\"@ReloadOrgTreeAsync\"", razor);
        Assert.Contains("ad-orgnode--virtual", razor);
        Assert.Contains("지정되지 않은 사용자가 없습니다.", razor);
    }
}
