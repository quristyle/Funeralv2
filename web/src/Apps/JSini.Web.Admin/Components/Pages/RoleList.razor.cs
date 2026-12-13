using Microsoft.AspNetCore.Components;
using JSini.Web.Abstractions;
using JSini.Web.Http;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Admin.Api;

namespace JSini.Web.Admin.Components.Pages;

public partial class RoleList
{
    [Inject] private AdminClient Api { get; set; } = default!;

    /// <summary>카테고리가 비어 있는 역할만 거를 때 쓰는 구분 값.</summary>
    public const string UncategorizedFilter = "__UNCATEGORIZED__";

    private const string UncategorizedLabel = "미분류";

    private sealed record CategoryOption(string Value, string Label);

    private sealed record CategoryChip(string? Value, string Label, int Count);

    /// <summary>접힌 조회줄에 적을 지금 조건(<c>CommSch.MobileSummary</c>).</summary>
    private string ConditionSummary => SchSummary.Of(SelectedCategoryLabel, _keyword);

    private string? SelectedCategoryLabel => _category switch
    {
        null or "" => null,
        UncategorizedFilter => UncategorizedLabel,
        _ => _category,
    };

    private IReadOnlyList<RoleDto> _all = [];
    private IReadOnlyList<string> _categories = [];
    private IReadOnlyList<CategoryOption> _filterCategories = [];
    private IReadOnlyList<CategoryChip> _categoryChips = [];
    private string? _category;
    private string? _keyword;

    /// <summary>고른 역할. 오른쪽 판이 전부 이 값에 딸려 있다.</summary>
    private RoleDto? _role;

    /// <summary>편집 창이 등록으로 열렸는가. 식별자를 잠글지 정한다.</summary>
    private bool _isNew;

    private bool _roleEditOpen;
    private RoleDto _editRole = new();

    /// <summary>회사 소속이지만 부서가 없는 사용자를 묶는 가상 부서 이름과 식별자 앞머리.</summary>
    public const string NoDeptName = "미소속부서";

    public const string NoDeptIdPrefix = "__NODEPT__:";

    /// <summary>회사에도 소속되지 않은 사용자를 묶는 가상 최상위 노드.</summary>
    public const string UnassignedCompanyId = "__NO_COMPANY__";

    public const string UnassignedCompanyName = "미소속 사용자";

    // ── 지정 사용자 ────────────────────────────────────────
    private IReadOnlyList<RoleUserDto> _users = [];

    private IReadOnlyList<CompanyDto> _orgCompanies = [];
    private IReadOnlyList<DeptDto> _orgDepts = [];
    private IReadOnlyList<AccountDto> _orgAccounts = [];
    private bool _orgLoaded;

    private IReadOnlyList<OrgNode> _orgTree = Array.Empty<OrgNode>();

    private async Task LoadOrgTreeAsync(bool force = false)
    {
        if (_orgLoaded && !force) return;

        try
        {
            var companiesTask = Api.GetCompaniesAsync();
            var deptsTask = Api.GetAllDeptsAsync();
            var accountsTask = Api.GetAccountsAsync();

            await Task.WhenAll(companiesTask, deptsTask, accountsTask);

            _orgCompanies = companiesTask.Result;
            _orgDepts = deptsTask.Result;
            _orgAccounts = accountsTask.Result;
            _orgLoaded = true;
            RebuildOrgTree();
        }
        catch (ApiException ex)
        {
            Say($"조직도를 불러오지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
    }

    private Task ReloadOrgTreeAsync() => LoadOrgTreeAsync(force: true);

    private void RebuildOrgTree()
    {
        if (!_orgLoaded)
        {
            _orgTree = Array.Empty<OrgNode>();
            return;
        }

        var assignedIds = _users.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        _orgTree = BuildOrgTree(_orgCompanies, _orgDepts, _orgAccounts, assignedIds);

        if (_pickedNode is not null)
        {
            _pickedNode = FindOrgNode(_orgTree, _pickedNode.Id);
        }
    }

    private static OrgNode? FindOrgNode(IEnumerable<OrgNode> nodes, string id)
    {
        foreach (var node in nodes)
        {
            if (string.Equals(node.Id, id, StringComparison.Ordinal))
            {
                return node;
            }

            if (node.Children.Count > 0)
            {
                var found = FindOrgNode(node.Children, id);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>선택된 역할에 지정되지 않은 전체 사용자를 회사·부서(하위 부서 포함)·미소속부서·미소속 사용자 트리로 구성한다.</summary>
    public static IReadOnlyList<OrgNode> BuildOrgTree(
        IReadOnlyList<CompanyDto> companies,
        IReadOnlyList<DeptDto> depts,
        IReadOnlyList<AccountDto> accounts,
        IReadOnlyCollection<string> assignedUserIds)
    {
        var assigned = assignedUserIds is HashSet<string> set
            ? set
            : new HashSet<string>(assignedUserIds, StringComparer.Ordinal);

        var eligible = accounts
            .Where(a => !string.IsNullOrEmpty(a.Id) && !assigned.Contains(a.Id))
            .ToList();

        var companyMap = companies.ToDictionary(c => c.Id, StringComparer.Ordinal);

        var deptsByCompany = depts
            .Where(d => !string.IsNullOrEmpty(d.CompanyId))
            .GroupBy(d => d.CompanyId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var validDeptsByCompany = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var (cid, rootDepts) in deptsByCompany)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            void CollectDeptIds(IEnumerable<DeptDto> list)
            {
                foreach (var d in list)
                {
                    ids.Add(d.Id);
                    if (d.Children is { Count: > 0 })
                    {
                        CollectDeptIds(d.Children);
                    }
                }
            }

            CollectDeptIds(rootDepts);
            validDeptsByCompany[cid] = ids;
        }

        var usersByDept = new Dictionary<string, List<AccountDto>>(StringComparer.Ordinal);
        var noDeptUsersByCompany = new Dictionary<string, List<AccountDto>>(StringComparer.Ordinal);
        var noCompanyUsers = new List<AccountDto>();

        foreach (var u in eligible)
        {
            if (string.IsNullOrEmpty(u.CompanyId) || !companyMap.ContainsKey(u.CompanyId))
            {
                noCompanyUsers.Add(u);
                continue;
            }

            if (!string.IsNullOrEmpty(u.DeptId)
                && validDeptsByCompany.TryGetValue(u.CompanyId, out var companyDeptIds)
                && companyDeptIds.Contains(u.DeptId))
            {
                if (!usersByDept.TryGetValue(u.DeptId, out var list))
                {
                    list = [];
                    usersByDept[u.DeptId] = list;
                }
                list.Add(u);
            }
            else
            {
                if (!noDeptUsersByCompany.TryGetValue(u.CompanyId, out var list))
                {
                    list = [];
                    noDeptUsersByCompany[u.CompanyId] = list;
                }
                list.Add(u);
            }
        }

        static string DisplayUserName(AccountDto u) =>
            string.IsNullOrWhiteSpace(u.UserName) ? u.LoginId : u.UserName;

        static OrgNode CreateUserNode(AccountDto u, string parentId, string? companyName, string? deptName) =>
            new()
            {
                Id = u.Id,
                ParentId = parentId,
                Name = DisplayUserName(u),
                LoginId = u.LoginId,
                CompanyName = companyName,
                DeptName = deptName,
                IsUser = true,
            };

        OrgNode? BuildDeptNode(DeptDto d, string parentId, string companyName)
        {
            var deptNode = new OrgNode
            {
                Id = d.Id,
                ParentId = parentId,
                Name = d.Name,
                CompanyName = companyName,
                DeptName = d.Name,
                IsUser = false,
            };

            if (d.Children is { Count: > 0 })
            {
                foreach (var childDept in d.Children)
                {
                    var childNode = BuildDeptNode(childDept, d.Id, companyName);
                    if (childNode is not null)
                    {
                        deptNode.Children.Add(childNode);
                    }
                }
            }

            if (usersByDept.TryGetValue(d.Id, out var deptUsers))
            {
                foreach (var u in deptUsers
                    .OrderBy(DisplayUserName, StringComparer.Ordinal)
                    .ThenBy(x => x.LoginId, StringComparer.Ordinal))
                {
                    deptNode.Children.Add(CreateUserNode(u, d.Id, companyName, d.Name));
                }
            }

            return deptNode.Children.Count > 0 ? deptNode : null;
        }

        var roots = new List<OrgNode>();

        foreach (var c in companies)
        {
            var companyNode = new OrgNode
            {
                Id = c.Id,
                ParentId = null,
                Name = c.Name,
                CompanyName = c.Name,
                IsUser = false,
            };

            if (deptsByCompany.TryGetValue(c.Id, out var companyDepts))
            {
                foreach (var d in companyDepts)
                {
                    var deptNode = BuildDeptNode(d, c.Id, c.Name);
                    if (deptNode is not null)
                    {
                        companyNode.Children.Add(deptNode);
                    }
                }
            }

            if (noDeptUsersByCompany.TryGetValue(c.Id, out var noDeptUsers) && noDeptUsers.Count > 0)
            {
                var noDeptNode = new OrgNode
                {
                    Id = NoDeptIdPrefix + c.Id,
                    ParentId = c.Id,
                    Name = NoDeptName,
                    CompanyName = c.Name,
                    DeptName = NoDeptName,
                    IsUser = false,
                    IsVirtual = true,
                };

                foreach (var u in noDeptUsers
                    .OrderBy(DisplayUserName, StringComparer.Ordinal)
                    .ThenBy(x => x.LoginId, StringComparer.Ordinal))
                {
                    noDeptNode.Children.Add(CreateUserNode(u, noDeptNode.Id, c.Name, NoDeptName));
                }

                companyNode.Children.Add(noDeptNode);
            }

            if (companyNode.Children.Count > 0)
            {
                roots.Add(companyNode);
            }
        }

        if (noCompanyUsers.Count > 0)
        {
            var unassignedNode = new OrgNode
            {
                Id = UnassignedCompanyId,
                ParentId = null,
                Name = UnassignedCompanyName,
                IsUser = false,
                IsVirtual = true,
            };

            foreach (var u in noCompanyUsers
                .OrderBy(DisplayUserName, StringComparer.Ordinal)
                .ThenBy(x => x.LoginId, StringComparer.Ordinal))
            {
                unassignedNode.Children.Add(CreateUserNode(u, unassignedNode.Id, null, NoDeptName));
            }

            roots.Add(unassignedNode);
        }

        return roots;
    }

    /// <summary>
    /// 조직도 노드(사용자 · 부서 · 하위 부서 · 회사 · 미소속 묶음)에서
    /// 이미 지정된 사용자를 제외하고 역할에 추가할 사용자 목록을 중복 없이(트리 순서대로) 모은다.
    /// </summary>
    public static IReadOnlyList<OrgNode> CollectAssignableUsers(
        IEnumerable<OrgNode> nodes,
        IReadOnlyCollection<string> assignedUserIds)
    {
        var assigned = assignedUserIds is HashSet<string> set
            ? set
            : new HashSet<string>(assignedUserIds, StringComparer.Ordinal);

        var result = new List<OrgNode>();
        var seenUsers = new HashSet<string>(StringComparer.Ordinal);
        var visitedBranches = new HashSet<OrgNode>(ReferenceEqualityComparer.Instance);

        void Walk(OrgNode node)
        {
            if (node.IsUser)
            {
                if (!string.IsNullOrWhiteSpace(node.Id)
                    && !assigned.Contains(node.Id)
                    && seenUsers.Add(node.Id))
                {
                    result.Add(node);
                }

                return;
            }

            if (!visitedBranches.Add(node))
            {
                return;
            }

            foreach (var child in node.Children)
            {
                Walk(child);
            }
        }

        foreach (var node in nodes)
        {
            Walk(node);
        }

        return result;
    }

    /// <summary>지정 완료 안내 문구를 만든다. 단일 사용자·부서(그룹) 일괄·복수 드롭을 구분한다.</summary>
    public static string FormatAssignMessage(
        IReadOnlyList<OrgNode> sourceNodes,
        IReadOnlyList<OrgNode> assignedUsers,
        string roleName)
    {
        if (sourceNodes.Count == 1)
        {
            var source = sourceNodes[0];
            if (source.IsUser && assignedUsers.Count == 1)
            {
                return $"{assignedUsers[0].Name}에게 「{roleName}」 을(를) 걸었습니다.";
            }

            if (!source.IsUser)
            {
                return $"{source.Name}의 사용자 {assignedUsers.Count}명에게 「{roleName}」 을(를) 걸었습니다.";
            }
        }

        return $"{assignedUsers.Count}명에게 「{roleName}」 을(를) 걸었습니다.";
    }

    private Task OnGridItemsDroppedAsync(DevExpress.Blazor.GridItemsDroppedEventArgs e)
    {
        var nodes = e.DroppedItems.OfType<OrgNode>().ToList();
        return nodes.Count > 0 ? AddNodesAsync(nodes) : Task.CompletedTask;
    }

    /// <summary>위 표에서 고른 사람(빼기 단추).</summary>
    private RoleUserDto? _pickedUser;

    /// <summary>아래 조직도에서 고른 줄(넣기 단추). 부서·회사 줄일 수도 있다.</summary>
    private OrgNode? _pickedNode;

    private bool CanAddPicked
    {
        get
        {
            if (_pickedNode is null)
            {
                return false;
            }

            var assignedIds = _users.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
            return CollectAssignableUsers([_pickedNode], assignedIds).Count > 0;
        }
    }

    /// <summary>조직도 두 번 누르기 — 사용자 줄만 즉시 지정한다(부서 줄 두 번 누르기는 트리 펼침 손짓과 겹친다).</summary>
    private Task OnTreeRowDoubleClickAsync(OrgNode node) =>
        node.IsUser ? AddNodeAsync(node) : Task.CompletedTask;

    /// <summary>조직도의 사용자 하나 또는 부서(하위 부서 포함)·회사 묶음의 모든 미지정 사용자에게 이 역할을 건다.</summary>
    private Task AddNodeAsync(OrgNode node) => AddNodesAsync([node]);

    /// <summary>조직도에서 끌어 놓은 노드들(사용자·부서·회사)의 미지정 사용자를 모두 이 역할에 지정한다.</summary>
    private async Task AddNodesAsync(IReadOnlyList<OrgNode> nodes)
    {
        if (_role is null || !_canEdit || nodes.Count == 0)
        {
            return;
        }

        var assignedIds = _users.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        var targets = CollectAssignableUsers(nodes, assignedIds);
        if (targets.Count == 0)
        {
            return;
        }

        var accountIds = targets.Select(u => u.Id).ToList();
        var message = FormatAssignMessage(nodes, targets, _role.Name);

        var ok = await RunAsync(
            () => Api.AssignRoleUsersAsync(_role.Id, accountIds),
            message,
            "사용자를 지정하지 못했습니다");

        if (ok)
        {
            _pickedNode = null;
            await LoadUsersAsync();
        }
    }

    private async Task OnTreeItemsDroppedAsync(DevExpress.Blazor.TreeListItemsDroppedEventArgs e)
    {
        if (e.DroppedItems.FirstOrDefault() is RoleUserDto user)
        {
            await RemoveUserAsync(user);
        }
    }

    private bool _pickerOpen;
    private IReadOnlyList<RoleUserDto> _pickable = [];
    private readonly HashSet<string> _picked = new(StringComparer.Ordinal);

    // ── 메뉴 권한 ──────────────────────────────────────────
    private IReadOnlyList<RoleMenuDto> _menus = [];
    private IReadOnlyList<RoleMenuRow> _menuTree = [];
    private CommTree<RoleMenuRow>? _menuTreeRef;
    private RoleMenuRow? _selectedMenuRow;

    /// <summary>이 화면에서 권한을 고칠 수 있는가. 체크박스를 열지 정한다.</summary>
    private bool _canEdit;

    /// <summary>저장을 한 줄로 세운다 — 빨리 여러 번 누르면 먼저 보낸 것이 나중에 닿아 옛 값이 마지막으로 남는다.</summary>
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    /// <summary>보내는 중이거나 차례를 기다리는 저장 수. 아래 띠의 「저장 중…」.</summary>
    private int _pendingSaves;

    /// <summary>나무 한 줄. 원본 RoleMenuDto 를 그대로 들고 체크박스가 직접 고친다 — 값을 복사하면 두 벌이 되어 어긋난다.</summary>
    private sealed class RoleMenuRow
    {
        public required RoleMenuDto Source { get; init; }

        public string MenuId => Source.MenuId;
        public string MenuName => Source.MenuName;

        /// <summary>이름 아래 작게 적을 꼬리표(개발용 이름과 주소). 이름과 코드가 같으면 코드를 뺀다.</summary>
        public string Stamp
        {
            get
            {
                var code = Source.MenuCode?.Trim() ?? string.Empty;
                var path = Source.MenuPath?.Trim() ?? string.Empty;

                if (string.Equals(code, MenuName, StringComparison.Ordinal))
                {
                    code = string.Empty;
                }

                return string.Join(" · ", new[] { code, path }.Where(s => s.Length > 0));
            }
        }

        public List<RoleMenuRow> Children { get; } = [];
    }

    /// <summary>권한 항목 하나. 어느 칸을 읽고 쓰는지, 그 메뉴가 쓰는지, 칸 제목을 함께 들고 있다. 마크업에 늘어놓으면 빠뜨린 칸이 저장 때 꺼져 나가므로 목록으로 둔다.</summary>
    private sealed record PermItem(
        string Caption,
        Func<RoleMenuDto, bool> Used,
        Func<RoleMenuDto, bool> Get,
        Action<RoleMenuDto, bool> Set,
        bool IsCustom = false,
        Func<RoleMenuDto, string?>? Name = null)
    {
        /// <summary>셀에 달아 줄 안내. 잠긴 이유나 이 칸의 진짜 이름을 알려 준다.</summary>
        public string Hint(object row, bool used)
        {
            var source = ((RoleMenuRow)row).Source;

            if (!used)
            {
                return $"「{source.MenuName}」 메뉴는 이 권한을 쓰지 않습니다. [메뉴 관리]에서 켤 수 있습니다.";
            }

            var custom = Name?.Invoke(source);
            return string.IsNullOrWhiteSpace(custom) ? Caption : custom!;
        }
    }

    private static readonly PermItem[] BaseItems =
    [
        new("열람", m => m.UseView, m => m.CanView, (m, v) => m.CanView = v),
        new("조회", m => m.UseSearch, m => m.CanSearch, (m, v) => m.CanSearch = v),
        new("등록", m => m.UseCreate, m => m.CanCreate, (m, v) => m.CanCreate = v),
        new("수정", m => m.UseUpdate, m => m.CanUpdate, (m, v) => m.CanUpdate = v),
        new("삭제", m => m.UseDelete, m => m.CanDelete, (m, v) => m.CanDelete = v),
        new("출력", m => m.UsePrint, m => m.CanPrint, (m, v) => m.CanPrint = v),
        new("엑셀", m => m.UseExcel, m => m.CanExcel, (m, v) => m.CanExcel = v),
    ];

    /// <summary>사용자 정의 여덟 개. 쓰는 메뉴가 있을 때만 칸이 선다.</summary>
    private static readonly PermItem[] CustomItems =
    [
        new("C1", m => m.UseCust1, m => m.CanCust1, (m, v) => m.CanCust1 = v, true, m => m.Cust1Name),
        new("C2", m => m.UseCust2, m => m.CanCust2, (m, v) => m.CanCust2 = v, true, m => m.Cust2Name),
        new("C3", m => m.UseCust3, m => m.CanCust3, (m, v) => m.CanCust3 = v, true, m => m.Cust3Name),
        new("C4", m => m.UseCust4, m => m.CanCust4, (m, v) => m.CanCust4 = v, true, m => m.Cust4Name),
        new("C5", m => m.UseCust5, m => m.CanCust5, (m, v) => m.CanCust5 = v, true, m => m.Cust5Name),
        new("C6", m => m.UseCust6, m => m.CanCust6, (m, v) => m.CanCust6 = v, true, m => m.Cust6Name),
        new("C7", m => m.UseCust7, m => m.CanCust7, (m, v) => m.CanCust7 = v, true, m => m.Cust7Name),
        new("C8", m => m.UseCust8, m => m.CanCust8, (m, v) => m.CanCust8 = v, true, m => m.Cust8Name),
    ];

    /// <summary>실제로 그릴 칸. 사용자 정의는 쓰는 메뉴가 있을 때만 서고, 제목이 서로 다르면 C1 로 두고 각자의 이름은 셀 안내에 적는다.</summary>
    private List<PermItem> ShownItems
    {
        get
        {
            var items = new List<PermItem>(BaseItems);

            foreach (var item in CustomItems)
            {
                var users = _menus.Where(m => item.Used(m)).ToList();

                if (users.Count == 0)
                {
                    continue;
                }

                var names = users
                    .Select(m => item.Name?.Invoke(m)?.Trim())
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                items.Add(names.Count == 1 ? item with { Caption = names[0]! } : item);
            }

            return items;
        }
    }

    /// <summary>권한이 한 칸이라도 걸린 메뉴 수. 탭 이름에 붙는다.</summary>
    private int GrantedMenuCount =>
        _menus.Count(m => BaseItems.Concat(CustomItems).Any(i => i.Get(m)));

    private IReadOnlyList<RoleDto> Shown => FilterRoles(_all, _category, _keyword);

    /// <summary>카테고리와 검색어 조건으로 역할을 거르고 카테고리·이름 순으로 정렬한다.</summary>
    public static IReadOnlyList<RoleDto> FilterRoles(
        IReadOnlyList<RoleDto> all,
        string? category,
        string? keyword)
    {
        IEnumerable<RoleDto> rows = all;

        if (string.Equals(category, UncategorizedFilter, StringComparison.Ordinal))
        {
            rows = rows.Where(r => string.IsNullOrWhiteSpace(r.Category));
        }
        else if (!string.IsNullOrWhiteSpace(category))
        {
            var c = category.Trim();
            rows = rows.Where(r => string.Equals(r.Category?.Trim(), c, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            rows = rows.Where(r =>
                r.Name.Contains(k, StringComparison.OrdinalIgnoreCase)
                || r.Id.Contains(k, StringComparison.OrdinalIgnoreCase)
                || (r.Category?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return
        [
            .. rows
                .OrderBy(r => string.IsNullOrWhiteSpace(r.Category))
                .ThenBy(r => r.Category?.Trim() ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(r => r.Name, StringComparer.Ordinal)
        ];
    }

    protected override async Task OnInitializedAsync()
    {
        // PermissionView 와 같이 묻는다 — 체크박스는 그릴지가 아니라 켜고 끌 수 있는지를 직접 판정한다.
        _canEdit = Can(MenuAction.Update);

        await ReloadAsync();

        // 조직도는 역할 목록 뒤에 읽는다 — 왼쪽 목록이 먼저 뜨게 한다.
        await LoadOrgTreeAsync();
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _all = await Api.GetRolesAsync();
        RebuildCategories();

        var shown = Shown;
        if (_role is not null && shown.All(r => r.Id != _role.Id))
        {
            if (shown.Count > 0)
            {
                await SelectRoleAsync(shown[0]);
            }
            else
            {
                ClearRole();
            }
        }

        return _all.Count;
    }, "등록된 역할이 없습니다.", "역할 목록을 읽지 못했습니다");

    private void RebuildCategories()
    {
        var named = _all
            .Select(r => r.Category?.Trim())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .Cast<string>()
            .ToList();

        var uncategorizedCount = _all.Count(r => string.IsNullOrWhiteSpace(r.Category));

        _categories = named;

        var options = named.Select(c => new CategoryOption(c, c)).ToList();
        if (uncategorizedCount > 0)
        {
            options.Add(new CategoryOption(UncategorizedFilter, UncategorizedLabel));
        }
        _filterCategories = options;

        var chips = new List<CategoryChip> { new(null, "전체", _all.Count) };
        foreach (var c in named)
        {
            var count = _all.Count(r => string.Equals(r.Category?.Trim(), c, StringComparison.Ordinal));
            chips.Add(new CategoryChip(c, c, count));
        }

        if (uncategorizedCount > 0)
        {
            chips.Add(new CategoryChip(UncategorizedFilter, UncategorizedLabel, uncategorizedCount));
        }
        _categoryChips = chips;

        // 선택해 둔 카테고리가 더 이상 비어 있으면 전체로 되돌린다.
        if (_category == UncategorizedFilter && uncategorizedCount == 0)
        {
            _category = null;
        }
        else if (!string.IsNullOrWhiteSpace(_category)
            && _category != UncategorizedFilter
            && !named.Contains(_category, StringComparer.Ordinal))
        {
            _category = null;
        }
    }

    private async Task SelectCategoryAsync(string? category)
    {
        _category = string.IsNullOrWhiteSpace(category) ? null : category;

        var shown = Shown;
        if (_role is not null && shown.Any(r => r.Id == _role.Id))
        {
            return;
        }

        await SelectRoleAsync(shown.FirstOrDefault());
    }

    private Task ResetAsync()
    {
        _category = null;
        _keyword = null;
        return ReloadAsync();
    }

    /// <summary>역할을 골랐다. 사람과 메뉴를 함께 읽는다 — 탭을 옮길 때마다 읽으면 그대로 왕복이 된다.</summary>
    private Task SelectRoleAsync(RoleDto? role)
    {
        _role = role;
        _pickedUser = null;

        if (role is null)
        {
            ClearRole();
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            _users = await Api.GetRoleUsersAsync(role.Id);
            _menus = await Api.GetRoleMenusAsync(role.Id);
            _menuTree = BuildTree(_menus);
            _pickedNode = null;
            RebuildOrgTree();

            return _menus.Count;
        }, "이 역할에 걸 수 있는 메뉴가 없습니다.", "역할 권한을 읽지 못했습니다");
    }

    private void ClearRole()
    {
        _role = null;
        _users = [];
        _menus = [];
        _menuTree = [];
        _selectedMenuRow = null;
        _pickedNode = null;
        RebuildOrgTree();
    }

    private Task LoadUsersAsync() => _role is null ? Task.CompletedTask : LoadAsync(async () =>
    {
        _users = await Api.GetRoleUsersAsync(_role.Id);
        RebuildOrgTree();
        return _users.Count;
    }, "지정된 사용자가 없습니다.", "지정 사용자를 읽지 못했습니다");

    private Task LoadMenusAsync() => _role is null ? Task.CompletedTask : LoadAsync(async () =>
    {
        _menus = await Api.GetRoleMenusAsync(_role.Id);
        _menuTree = BuildTree(_menus);
        return _menus.Count;
    }, "메뉴가 없습니다.", "메뉴 권한을 읽지 못했습니다");

    // ── 지정 사용자 ────────────────────────────────────────

    private async Task OpenPickerAsync()
    {
        _picked.Clear();
        _pickerOpen = true;

        await LoadPickableAsync();
    }

    private Task LoadPickableAsync() => _role is null ? Task.CompletedTask : LoadAsync(async () =>
    {
        _pickable = await Api.GetRoleEligibleUsersAsync(_role.Id);
        return _pickable.Count;
    }, "추가할 수 있는 사용자가 없습니다.", "사용자 목록을 읽지 못했습니다");

    private void Pick(string id, bool on)
    {
        if (on)
        {
            _picked.Add(id);
            return;
        }

        _picked.Remove(id);
    }

    private async Task AssignAsync()
    {
        if (_role is null || _picked.Count == 0)
        {
            return;
        }

        var ok = await RunAsync(
            () => Api.AssignRoleUsersAsync(_role.Id, [.. _picked]),
            $"{_picked.Count}명에게 「{_role.Name}」 을(를) 걸었습니다.",
            "사용자를 지정하지 못했습니다");

        if (!ok)
        {
            return;
        }

        _pickerOpen = false;
        await LoadUsersAsync();
    }

    /// <summary>이 사람에게서 역할을 뗀다. 회사·부서에 걸린 역할은 그 단계(사람롤 화면)에서 풀어야 해서 여기서는 사람에게 직접 건 것만 다룬다.</summary>
    private async Task RemoveUserAsync(RoleUserDto user)
    {
        if (_role is null || !_canEdit)
        {
            return;
        }

        var ok = await RunAsync(
            () => Api.RemoveRoleUserAsync(_role.Id, user.Id),
            $"{user.UserName} 에게서 「{_role.Name}」 을(를) 뗐습니다.",
            "역할을 떼지 못했습니다");

        if (ok)
        {
            _pickedUser = null;
            await LoadUsersAsync();
        }
    }

    // ── 메뉴 권한 ──────────────────────────────────────────

    /// <summary>평평한 목록을 나무로 세운다. 부모가 목록에 없으면 뿌리로 올린다 — 빠뜨리면 그 메뉴가 화면에서 사라지고 권한이 저장 때 함께 나간다.</summary>
    private static IReadOnlyList<RoleMenuRow> BuildTree(IReadOnlyList<RoleMenuDto> menus)
    {
        var rows = menus.ToDictionary(
            m => m.MenuId,
            m => new RoleMenuRow { Source = m },
            StringComparer.Ordinal);

        var roots = new List<RoleMenuRow>();

        foreach (var menu in menus)
        {
            var row = rows[menu.MenuId];

            if (!string.IsNullOrWhiteSpace(menu.ParentId)
                && rows.TryGetValue(menu.ParentId!, out var parent))
            {
                parent.Children.Add(row);
                continue;
            }

            roots.Add(row);
        }

        return roots;
    }

    /// <summary>이 줄과 그 하위 전부. 하위 일괄 단추의 범위다.</summary>
    private static List<RoleMenuRow> Subtree(RoleMenuRow row)
    {
        var all = new List<RoleMenuRow>();

        void Walk(RoleMenuRow node)
        {
            all.Add(node);

            foreach (var child in node.Children)
            {
                Walk(child);
            }
        }

        Walk(row);
        return all;
    }

    /// <summary>그리드(트리)의 모든 노드를 펼친다 (모두확장).</summary>
    public void ExpandAll()
    {
        _menuTreeRef?.ExpandAll();
    }

    public void ExpandAllMenus() => ExpandAll();

    /// <summary>그리드(트리)의 모든 노드를 접는다 (모두축소).</summary>
    public void CollapseAll()
    {
        _menuTreeRef?.CollapseAll();
    }

    public void CollapseAllMenus() => CollapseAll();

    /// <summary>선택한 메뉴와 그 하위 노드를 모두 펼친다 (선택하위모두열기).</summary>
    public void ExpandSelectedSubtree()
    {
        var target = _selectedMenuRow ?? _menuTreeRef?.Tree?.GetFocusedDataItem() as RoleMenuRow;
        if (target is null)
        {
            Say("하위를 열 메뉴를 먼저 선택해 주세요.", NoticeTone.Warning);
            return;
        }

        if (_menuTreeRef?.Tree is null)
        {
            return;
        }

        EnsureAncestorsExpanded(target);

        var targetSubtree = Subtree(target);
        var targetBranchIds = targetSubtree
            .Where(r => r.Children.Count > 0)
            .Select(r => r.MenuId)
            .ToHashSet(StringComparer.Ordinal);

        if (targetBranchIds.Count == 0)
        {
            return;
        }

        bool expanded;
        int safety = 0;
        do
        {
            expanded = false;
            int count = _menuTreeRef.Tree.GetVisibleRowCount();
            for (int i = 0; i < count; i++)
            {
                if (_menuTreeRef.Tree.GetDataItem(i) is RoleMenuRow r && targetBranchIds.Contains(r.MenuId))
                {
                    if (!_menuTreeRef.Tree.IsRowExpanded(i))
                    {
                        _menuTreeRef.Tree.ExpandRow(i);
                        expanded = true;
                        break;
                    }
                }
            }
        } while (expanded && ++safety < 500);
    }

    public void ExpandSelectedMenuSubtree() => ExpandSelectedSubtree();

    private void EnsureAncestorsExpanded(RoleMenuRow target)
    {
        if (_menuTreeRef?.Tree is null) return;

        var parentMap = _menus.ToDictionary(m => m.MenuId, m => m.ParentId, StringComparer.Ordinal);
        var chain = new List<string>();
        var currentId = target.Source.ParentId;
        int hops = 0;
        while (!string.IsNullOrWhiteSpace(currentId) && ++hops <= _menus.Count)
        {
            chain.Insert(0, currentId);
            currentId = parentMap.GetValueOrDefault(currentId);
        }

        foreach (var ancestorId in chain)
        {
            int count = _menuTreeRef.Tree.GetVisibleRowCount();
            for (int i = 0; i < count; i++)
            {
                if (_menuTreeRef.Tree.GetDataItem(i) is RoleMenuRow r && string.Equals(r.MenuId, ancestorId, StringComparison.Ordinal))
                {
                    if (!_menuTreeRef.Tree.IsRowExpanded(i))
                    {
                        _menuTreeRef.Tree.ExpandRow(i);
                    }
                    break;
                }
            }
        }
    }

    /// <summary>범위 안의 권한을 한 번에 켜거나 끈다. 모두 켜져 있으면 끄고 아니면 켠다. 잠긴 칸은 건너뛴다 — 켜 두면 서버가 꺼서 저장해 화면과 어긋난다.</summary>
    private Task ToggleAsync(IReadOnlyList<RoleMenuRow> rows)
    {
        var items = ShownItems;

        var usable = 0;
        var on = 0;

        foreach (var row in rows)
        {
            foreach (var item in items.Where(i => i.Used(row.Source)))
            {
                usable++;

                if (item.Get(row.Source))
                {
                    on++;
                }
            }
        }

        if (!_canEdit || usable == 0)
        {
            return Task.CompletedTask;
        }

        var next = on != usable;
        var changed = new List<RoleMenuDto>();

        foreach (var row in rows)
        {
            var touched = false;

            foreach (var item in items.Where(i => i.Used(row.Source)))
            {
                if (item.Get(row.Source) != next)
                {
                    item.Set(row.Source, next);
                    touched = true;
                }
            }

            if (touched)
            {
                changed.Add(row.Source);
            }
        }

        return SaveRowsAsync(changed);
    }

    /// <summary>체크박스 하나를 바꾸고 그 메뉴를 곧바로 저장한다.</summary>
    private Task SetAsync(RoleMenuRow row, PermItem item, bool value)
    {
        if (!_canEdit || item.Get(row.Source) == value)
        {
            return Task.CompletedTask;
        }

        item.Set(row.Source, value);
        return SaveRowsAsync([row.Source]);
    }

    /// <summary>바뀐 메뉴만 저장한다. 서버는 받은 메뉴만 upsert 하므로 한 줄에는 열다섯 칸을 전부 싣는다. 보내는 값은 차례가 왔을 때의 값이고, 실패하면 서버 값으로 되돌린다. 성공은 토스트로 알리지 않는다.</summary>
    private async Task SaveRowsAsync(IReadOnlyList<RoleMenuDto> rows)
    {
        if (_role is null || rows.Count == 0)
        {
            return;
        }

        var role = _role;
        _pendingSaves++;
        StateHasChanged();

        await _saveGate.WaitAsync();

        try
        {
            await Api.SaveRoleMenusAsync(role.Id, rows);
        }
        catch (ApiException ex)
        {
            Say($"「{role.Name}」 의 메뉴 권한을 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);

            if (_role?.Id == role.Id)
            {
                await LoadMenusAsync();
            }
        }
        finally
        {
            _saveGate.Release();
            _pendingSaves--;
        }
    }

    // ── 역할 CRUD ──────────────────────────────────────────

    private void OpenNew()
    {
        _isNew = true;
        _editRole = new RoleDto
        {
            Category = !string.IsNullOrWhiteSpace(_category) && _category != UncategorizedFilter
                ? _category
                : null,
            Status = 1,
            Permissions = [],
        };
        _roleEditOpen = true;
    }

    private void OpenEdit(RoleDto r)
    {
        _isNew = false;
        _editRole = new RoleDto
        {
            Id = r.Id,
            Name = r.Name,
            Category = r.Category,
            Remark = r.Remark,
            Status = r.Status,
            Permissions = [.. r.Permissions],
        };
        _roleEditOpen = true;
    }

    /// <summary>삭제 확인 문구. 고른 역할이면 지정 사용자 수를 함께 말한다 — 안 고른 역할은 그 수를 몰라서 말하지 않는다.</summary>
    private string DeleteMessage(RoleDto r)
    {
        var scope = _role is not null && _role.Id == r.Id && _users.Count > 0
            ? $"\n이 역할이 걸린 사람 {_users.Count}명의 권한이 함께 사라집니다."
            : string.Empty;

        return $"역할 「{r.Name}」({r.Id}) 을(를) 지웁니다.{scope}\n되돌릴 수 없습니다.";
    }

    private async Task SaveRoleAsync()
    {
        if (string.IsNullOrWhiteSpace(_editRole.Name))
        {
            Say("역할 이름을 적어 주십시오.", NoticeTone.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(_editRole.Id))
        {
            Say("식별자를 적어 주십시오.", NoticeTone.Warning);
            return;
        }

        var id = _editRole.Id.Trim();
        var body = new SaveRoleDto
        {
            Id = id,
            Name = _editRole.Name.Trim(),
            Category = string.IsNullOrWhiteSpace(_editRole.Category) ? null : _editRole.Category.Trim(),
            Remark = _editRole.Remark?.Trim(),
            Status = _editRole.Status,
            Permissions = _editRole.Permissions,
        };

        var ok = await RunAsync(async () =>
        {
            if (_isNew)
            {
                await Api.CreateRoleAsync(body);
            }
            else
            {
                await Api.UpdateRoleAsync(id, body);
            }
        },
        _isNew ? $"역할 「{body.Name}」 을(를) 등록했습니다." : $"역할 「{body.Name}」 을(를) 저장했습니다.",
        "역할을 저장하지 못했습니다");

        if (!ok)
        {
            return;
        }

        _roleEditOpen = false;
        await ReloadAsync();

        if (_role is not null && _role.Id == body.Id)
        {
            var updated = _all.FirstOrDefault(r => r.Id == body.Id);
            if (updated is not null)
            {
                _role = updated;
            }
        }
    }

    private Task DeleteAsync(RoleDto r) => Api.DeleteRoleAsync(r.Id);
}
