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
        Assert.Contains("OnRowDoubleClick=\"@OnTreeRowDoubleClickAsync\"", razor);
    }

    [Fact]
    public void CollectAssignableUsers_부서_하위부서_회사_미소속부서_드롭시_모든_미지정_사용자를_중복없이_수집한다()
    {
        IReadOnlyList<CompanyDto> companies =
        [
            new() { Id = "c1", Name = "미르포토" },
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
                    new() { Id = "d1-2", Pid = "d1", Name = "디자인팀", CompanyId = "c1" },
                ],
            },
            new() { Id = "d2", Name = "사장실", CompanyId = "c1" },
        ];

        IReadOnlyList<AccountDto> accounts =
        [
            new() { Id = "u1", LoginId = "op1", UserName = "운영1", CompanyId = "c1", DeptId = "d1-1" },
            new() { Id = "u2", LoginId = "op2", UserName = "운영2", CompanyId = "c1", DeptId = "d1-1" },
            new() { Id = "u3", LoginId = "des1", UserName = "디자인1", CompanyId = "c1", DeptId = "d1-2" },
            new() { Id = "u4", LoginId = "hq1", UserName = "본부장", CompanyId = "c1", DeptId = "d1" },
            new() { Id = "u5", LoginId = "ceo", UserName = "사장", CompanyId = "c1", DeptId = "d2" },
            new() { Id = "u6", LoginId = "nodept", UserName = "미소속1", CompanyId = "c1", DeptId = null },
            new() { Id = "u7", LoginId = "free", UserName = "외부1", CompanyId = null, DeptId = null },
        ];

        var tree = RoleList.BuildOrgTree(companies, depts, accounts, []);
        var company = tree[0];
        var hqDept = company.Children.Single(n => n.Id == "d1");
        var opTeam = hqDept.Children.Single(n => n.Id == "d1-1");
        var noDept = company.Children.Single(n => n.Id == RoleList.NoDeptIdPrefix + "c1");
        var unassignedRoot = tree.Single(n => n.Id == RoleList.UnassignedCompanyId);
        var singleUser = opTeam.Children.Single(n => n.Id == "u1");

        // 1) 단일 사용자 드롭
        Assert.Equal(["u1"], RoleList.CollectAssignableUsers([singleUser], []).Select(u => u.Id));
        Assert.Empty(RoleList.CollectAssignableUsers([singleUser], ["u1"]));

        // 2) 단일 부서(운영팀) 드롭 -> 해당 부서의 모든 미지정 사용자
        Assert.Equal(["u1", "u2"], RoleList.CollectAssignableUsers([opTeam], []).Select(u => u.Id));

        // 3) 상위 부서(본부) 드롭 -> 하위 부서(운영팀·디자인팀) + 본부 직속 사용자 모두 포함, 이미 지정된 u2 는 제외
        Assert.Equal(["u1", "u3", "u4"], RoleList.CollectAssignableUsers([hqDept], ["u2"]).Select(u => u.Id));

        // 4) 가상 부서(미소속부서) · 회사 미소속 사용자 노드 드롭
        Assert.Equal(["u6"], RoleList.CollectAssignableUsers([noDept], []).Select(u => u.Id));
        Assert.Equal(["u7"], RoleList.CollectAssignableUsers([unassignedRoot], []).Select(u => u.Id));

        // 5) 회사 노드(미르포토) 드롭 -> 회사 아래 모든 부서·미소속부서 사용자 전체
        Assert.Equal(
            ["u1", "u2", "u3", "u4", "u5", "u6"],
            RoleList.CollectAssignableUsers([company], []).Select(u => u.Id));

        // 6) 부서와 그 하위 사용자가 함께 드롭되어도 중복 없이 한 번씩만 수집
        Assert.Equal(["u1", "u2"], RoleList.CollectAssignableUsers([opTeam, singleUser], []).Select(u => u.Id));
    }

    [Fact]
    public void FormatAssignMessage_사용자_단일_부서_일괄_복수_노드_안내문구를_구분한다()
    {
        var user1 = new OrgNode { Id = "u1", Name = "미르", IsUser = true };
        var user2 = new OrgNode { Id = "u2", Name = "미러포토공통", IsUser = true };
        var dept = new OrgNode { Id = "d1", Name = "운영팀", IsUser = false, Children = [user1, user2] };

        Assert.Equal(
            "미르에게 「장례 사진 관리자」 을(를) 걸었습니다.",
            RoleList.FormatAssignMessage([user1], [user1], "장례 사진 관리자"));

        Assert.Equal(
            "운영팀의 사용자 2명에게 「장례 사진 관리자」 을(를) 걸었습니다.",
            RoleList.FormatAssignMessage([dept], [user1, user2], "장례 사진 관리자"));

        Assert.Equal(
            "2명에게 「장례 사진 관리자」 을(를) 걸었습니다.",
            RoleList.FormatAssignMessage([user1, user2], [user1, user2], "장례 사진 관리자"));
    }
}
