using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class BuildingUserMapping : IAsyncDisposable
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private CurrentUser Me { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private const string JsModulePath = "./_content/JSini.Web.Funeral/js/assign-drag.js";

    /// <summary>놓는 자리 값(<c>data-bu-drop</c>). assign-drag.js 가 그대로 돌려준다.</summary>
    private const string DropOn = "on";

    private const string DropOff = "off";

    /// <summary>건물-사용자 배정 대상이 되는 권한 역할 카테고리.</summary>
    public const string TargetRoleCategory = "장례식장";

    /// <summary>어느 쪽을 기준으로 배정할지.</summary>
    public enum AssignAxis
    {
        /// <summary>왼쪽이 건물, 오른쪽이 사용자.</summary>
        Building,

        /// <summary>왼쪽이 사용자, 오른쪽이 건물.</summary>
        User,
    }

    /// <summary>좌우 그리드 공용 한 줄. 축을 뒤집으면 같은 자료가 반대편으로 이동한다.</summary>
    public sealed class AssignRow
    {
        /// <summary>건물이면 <c>Building.Id</c>, 사용자면 <c>PortalAccount.LoginId</c>.</summary>
        public required string Key { get; init; }

        public required string Name { get; init; }

        /// <summary>보조 정보 — 건물은 약칭·주소, 사용자는 회사·부서.</summary>
        public required string Sub { get; init; }

        /// <summary>검색에 함께 쓰는 숨은 메타(역할·이메일 등).</summary>
        public string SearchExtra { get; init; } = string.Empty;

        /// <summary>이 줄에 연결된 상대 수. 체크할 때 ±1 로 갱신한다.</summary>
        public int Count { get; set; }

        /// <summary>기준과 연결되어 있는지. 오른쪽 판에서만 뜻이 있다.</summary>
        public bool On { get; set; }

        /// <summary>저장 요청이 진행 중인지. 그 줄의 체크박스만 잠시 잠근다.</summary>
        public bool Saving { get; set; }
    }

    private readonly record struct AssignScope(string? BuildingId, string? UserId)
    {
        public (string BuildingId, string UserId) Pair(string otherKey) => BuildingId is not null
            ? (BuildingId, otherKey)
            : (otherKey, UserId!);
    }

    private sealed record UndoBatch(
        AssignScope Scope,
        string ScopeName,
        IReadOnlyList<string> Add,
        IReadOnlyList<string> Remove)
    {
        public int Count => Add.Count + Remove.Count;
    }

    private AssignAxis _axis = AssignAxis.Building;

    /// <summary>모든 건물·모든 사용자를 보는 관리자인지. 서버의 건물 범위 판정(SeesAllBuildings)과 같은 두 역할이다.</summary>
    private bool _seesAll;

    private IReadOnlyList<Building> _buildings = [];
    private IReadOnlyList<PortalAccount> _accounts = [];
    private readonly HashSet<(string BuildingId, string UserId)> _pairs = [];

    private List<AssignRow> _left = [];
    private List<AssignRow> _right = [];
    private AssignRow? _picked;

    private string _leftQuery = string.Empty;
    private string _rightQuery = string.Empty;

    private readonly Dictionary<string, bool> _queue = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _before = new(StringComparer.Ordinal);
    private bool _sending;
    private UndoBatch? _undo;

    /// <summary>고른 줄의 열쇠. 두 목록이 나눠 쓰고, 어느 목록인지는 그 줄의 <see cref="AssignRow.On"/> 이 정한다.</summary>
    private readonly HashSet<string> _picks = new(StringComparer.Ordinal);

    private IJSObjectReference? _module;
    private IJSObjectReference? _drag;
    private DotNetObjectReference<BuildingUserMapping>? _self;

    // ── 축에 따라 달라지는 문구 ──────────────────────────────────

    private bool ByBuilding => _axis == AssignAxis.Building;

    private string ConditionSummary => SchSummary.Of(
        ByBuilding ? "건물별 사용자" : "사용자별 건물",
        _picked?.Name);

    private string LeftTitle => ByBuilding ? "건물 목록" : "사용자 목록";
    private string LeftSearchHint => ByBuilding ? "건물명 · 약칭 · 주소" : "이름 · 아이디 · 소속";
    private string LeftCountCaption => ByBuilding ? "사용자" : "건물";
    private string LeftUnit => ByBuilding ? "곳" : "명";
    private string LeftEmptyText => ByBuilding
        ? (_seesAll ? "등록된 건물이 없습니다." : "관리할 수 있는 건물이 없습니다.")
        : NoAccountText;

    private string NoAccountText => _seesAll ? "사용자가 없습니다." : "장례식장 권한 역할이 부여된 사용자가 없습니다.";

    private string RightEmptyTitle => ByBuilding ? "배정 사용자" : "배정 건물";
    private string RightEmptyPrompt => ByBuilding ? "목록에서 건물을 고르세요." : "목록에서 사용자를 고르세요.";
    private string RightEmptySub => ByBuilding
        ? "고른 건물에 사용자를 배정하거나 해제할 수 있습니다."
        : "고른 사용자에게 건물을 배정하거나 해제할 수 있습니다.";

    private string RightTitle => _picked is null
        ? RightEmptyTitle
        : ByBuilding ? $"{_picked.Name} · 배정 사용자" : $"{_picked.Name} · 배정 건물";

    private string RightHint => _picked is null
        ? string.Empty
        : $"{_right.Count(r => r.On)} / {_right.Count}{(ByBuilding ? "명" : "곳")} 배정";

    private string RightExportName => _picked is null
        ? RightEmptyTitle
        : ByBuilding ? $"{_picked.Name}_배정사용자" : $"{_picked.Name}_배정건물";

    private string RightSearchHint => ByBuilding ? "이름 · 아이디 · 소속" : "건물명 · 약칭 · 주소";
    private string RightUnit => ByBuilding ? "명" : "곳";
    private string RightEmptyText => ByBuilding
        ? (_accounts.Count == 0 ? NoAccountText : "조건에 맞는 사용자가 없습니다.")
        : "조건에 맞는 건물이 없습니다.";
    private string OtherCountCaption => ByBuilding ? "배정 건물" : "배정 사용자";

    private AssignScope Scope => ByBuilding
        ? new AssignScope(_picked!.Key, null)
        : new AssignScope(null, _picked!.Key);

    private string ScopeName => _picked?.Name ?? string.Empty;

    private int Addable => _right.Count(r => !r.On);

    /// <summary>끌기·고른 뒤 단추를 열지. 단추는 PermissionView 가 감추지만 끌기는 속성이라 여기서 따로 본다 — 실제 통제는 서버가 한다.</summary>
    private bool CanAssign => Can(MenuAction.Update);

    private List<AssignRow> AssignedRows => [.. _right.Where(r => r.On)];
    private List<AssignRow> AvailableRows => [.. _right.Where(r => !r.On)];

    private string ListTitle(bool on) => (on, ByBuilding) switch
    {
        (true, true) => "배정된 사용자",
        (true, false) => "배정된 건물",
        (false, true) => "배정 가능한 사용자",
        (false, false) => "배정 가능한 건물",
    };

    private string ListEmptyText(bool on)
    {
        if (!string.IsNullOrWhiteSpace(_rightQuery)) return RightEmptyText;
        if (!on && ByBuilding && _accounts.Count == 0) return NoAccountText;
        return on
            ? (ByBuilding ? "배정된 사용자가 없습니다." : "배정된 건물이 없습니다.")
            : (ByBuilding ? "더 배정할 사용자가 없습니다." : "더 배정할 건물이 없습니다.");
    }

    private bool IsPicked(AssignRow row) => _picks.Contains(row.Key);

    private int PickedIn(bool on) => _right.Count(r => r.On == on && _picks.Contains(r.Key));
    private int Removable => _right.Count(r => r.On);

    private string LeftQuery
    {
        get => _leftQuery;
        set
        {
            _leftQuery = value ?? string.Empty;
            BuildLeft();
        }
    }

    private string RightQuery
    {
        get => _rightQuery;
        set
        {
            _rightQuery = value ?? string.Empty;
            BuildRight();
        }
    }

    // ── 조회 ────────────────────────────────────────────────────

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (!Me.IsLoaded)
        {
            await Me.ReloadAsync();
        }

        _seesAll = Me.IsAdmin;

        // 건물은 서버가 범위를 정한다(관리자는 전체, 그 밖은 배정된 건물). 사용자는 관리자만 역할 카테고리로 거르지 않는다.
        var buildingsTask = Api.GetMyBuildingsAsync();
        var accountsTask = Api.GetPortalAccountsAsync(_seesAll ? null : TargetRoleCategory);
        var linksTask = Api.GetBuildingUsersAsync();

        await Task.WhenAll(buildingsTask, accountsTask, linksTask);

        _buildings = buildingsTask.Result;

        var assignedUserIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var link in linksTask.Result)
        {
            if (!string.IsNullOrWhiteSpace(link.BuildingId) && !string.IsNullOrWhiteSpace(link.UserId))
            {
                assignedUserIds.Add(link.UserId);
            }
        }

        _accounts = FilterEligibleAccounts(accountsTask.Result, assignedUserIds, _seesAll ? null : TargetRoleCategory);

        // 화면에 보이는 건물·사용자 범위의 배정만 집계해 배정 수 배지와 체크 목록이 어긋나지 않게 한다.
        var visibleBuildings = _buildings
            .Select(b => b.Id)
            .ToHashSet(StringComparer.Ordinal);
        var visibleUsers = _accounts
            .Select(a => a.LoginId)
            .ToHashSet(StringComparer.Ordinal);

        _pairs.Clear();
        foreach (var link in linksTask.Result)
        {
            if (visibleBuildings.Contains(link.BuildingId) && visibleUsers.Contains(link.UserId))
            {
                _pairs.Add((link.BuildingId, link.UserId));
            }
        }

        Rebuild();
        return _left.Count;
    }, "건물 또는 사용자 목록이 비어 있습니다.", "건물-사용자 배정 정보를 읽지 못했습니다");

    /// <summary>
    /// 배정 대상 사용자만 추린다. <paramref name="roleCategory"/> 가 있으면 그 카테고리의 권한 역할을 가진 계정만이고, null 이면(관리자) 역할과 무관하다.
    /// 활성 계정을 기본 대상으로 삼되, 이미 건물에 배정된 비활성 계정도 해제할 수 있게 남겨 둔다.
    /// </summary>
    internal static List<PortalAccount> FilterEligibleAccounts(
        IEnumerable<PortalAccount> accounts,
        IReadOnlySet<string> assignedUserIds,
        string? roleCategory = TargetRoleCategory)
    {
        return accounts
            .Where(a => !string.IsNullOrWhiteSpace(a.LoginId)
                        && (roleCategory is null || HasRoleCategory(a, roleCategory))
                        && (string.Equals(a.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase)
                            || assignedUserIds.Contains(a.LoginId)))
            .GroupBy(a => a.LoginId, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(a => string.IsNullOrWhiteSpace(a.UserName) ? a.LoginId : a.UserName, StringComparer.CurrentCulture)
            .ToList();
    }

    internal static bool HasRoleCategory(PortalAccount account, string category) =>
        account.RoleCategories.Any(c => string.Equals(c?.Trim(), category, StringComparison.OrdinalIgnoreCase));

    // ── 목록 구성 ───────────────────────────────────────────────

    private void Rebuild()
    {
        BuildLeft();
        _picked ??= _left.FirstOrDefault();
        BuildRight();
    }

    private void BuildLeft()
    {
        _left = (ByBuilding ? BuildingRows() : UserRows())
            .Where(r => Matches(r, _leftQuery))
            .ToList();

        if (_picked is not null && _left.FirstOrDefault(r => r.Key == _picked.Key) is { } again)
        {
            _picked = again;
        }
    }

    private void BuildRight()
    {
        if (_picked is null)
        {
            _right = [];
            return;
        }

        _right = (ByBuilding ? UserRows() : BuildingRows())
            .Where(r => Matches(r, _rightQuery))
            .Select(r =>
            {
                r.On = _pairs.Contains(Scope.Pair(r.Key));
                return r;
            })
            .OrderBy(r => r.Name, StringComparer.CurrentCulture)
            .ToList();

        // 찾기로 가려진 줄은 고른 채로 남기지 않는다 — 안 보이는 줄이 단추에 섞여 옮겨진다.
        _picks.IntersectWith(_right.Select(r => r.Key));
    }

    private List<AssignRow> BuildingRows() =>
    [
        .. _buildings.Select(b => new AssignRow
        {
            Key = b.Id,
            Name = b.Name,
            Sub = BuildingSub(b),
            SearchExtra = string.Join(' ', new[] { b.Abbreviation, b.Remark }.Where(x => !string.IsNullOrWhiteSpace(x))),
            Count = _pairs.Count(p => string.Equals(p.BuildingId, b.Id, StringComparison.Ordinal)),
        })
    ];

    private List<AssignRow> UserRows() =>
    [
        .. _accounts.Select(a => new AssignRow
        {
            Key = a.LoginId,
            Name = string.IsNullOrWhiteSpace(a.UserName) ? a.LoginId : a.UserName,
            Sub = UserSub(a),
            SearchExtra = string.Join(' ', new[] { a.LoginId, a.Email, string.Join(' ', a.RoleNames) }
                .Where(x => !string.IsNullOrWhiteSpace(x))),
            Count = _pairs.Count(p => string.Equals(p.UserId, a.LoginId, StringComparison.Ordinal)),
        })
    ];

    private static string BuildingSub(Building b) =>
        string.Join(" · ", new[] { b.ShortName, b.Address }.Where(x => !string.IsNullOrWhiteSpace(x)));

    private static string UserSub(PortalAccount a)
    {
        var org = string.Join(" · ", new[] { a.CompanyName, a.DeptName }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (!string.Equals(a.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(a.Status))
        {
            return string.IsNullOrEmpty(org) ? $"[{a.Status}]" : $"{org} · [{a.Status}]";
        }
        return org;
    }

    private static bool Matches(AssignRow row, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var q = query.Trim();
        return row.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.Key.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.Sub.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.SearchExtra.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    // ── 사용자 조작 ─────────────────────────────────────────────

    private async Task SetAxisAsync(AssignAxis axis)
    {
        if (_axis == axis) return;

        await WaitForSendAsync();

        _axis = axis;
        _picked = null;
        _leftQuery = string.Empty;
        _rightQuery = string.Empty;
        _picks.Clear();
        _undo = null;

        Rebuild();
    }

    private async Task PickAsync(AssignRow? row)
    {
        await WaitForSendAsync();

        _picked = row;
        _rightQuery = string.Empty;
        _picks.Clear();
        _undo = null;

        BuildRight();
    }

    private async Task DrillAsync(AssignRow row)
    {
        await WaitForSendAsync();

        var key = row.Key;
        _axis = ByBuilding ? AssignAxis.User : AssignAxis.Building;
        _picked = null;
        _leftQuery = string.Empty;
        _rightQuery = string.Empty;
        _picks.Clear();
        _undo = null;

        BuildLeft();
        _picked = _left.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.Ordinal));
        BuildRight();
    }

    private void TogglePick(AssignRow row)
    {
        if (!CanAssign) return;
        if (!_picks.Remove(row.Key)) _picks.Add(row.Key);
    }

    private void ClearPicked(bool on) =>
        _picks.ExceptWith(_right.Where(r => r.On == on).Select(r => r.Key));

    /// <summary>두 번 누르기 — 그 한 줄을 반대 목록으로 보낸다.</summary>
    private Task MoveOneAsync(AssignRow row)
    {
        if (!CanAssign) return Task.CompletedTask;
        _picks.Remove(row.Key);
        return QueueAsync([row], !row.On);
    }

    /// <summary>한 목록에서 고른 줄을 모두 반대 목록으로 보낸다.</summary>
    private Task MovePickedAsync(bool fromOn)
    {
        var rows = _right.Where(r => r.On == fromOn && _picks.Contains(r.Key)).ToList();
        ClearPicked(fromOn);
        return QueueAsync(rows, !fromOn);
    }

    /// <summary>
    /// assign-drag.js 가 줄을 다른 목록에 놓았을 때 부른다. 끈 줄이 고른 줄이면 그 목록에서 고른 것이 함께 가고,
    /// 아니면 끈 줄 하나만 간다.
    /// </summary>
    [JSInvokable]
    public async Task DropFromJs(string key, string target)
    {
        if (!CanAssign || _picked is null) return;
        if (target is not (DropOn or DropOff)) return;

        var on = target == DropOn;
        var row = _right.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.Ordinal));
        if (row is null || row.On == on) return;

        List<AssignRow> rows;
        if (_picks.Contains(row.Key))
        {
            rows = [.. _right.Where(r => r.On == row.On && _picks.Contains(r.Key))];
            ClearPicked(row.On);
        }
        else
        {
            rows = [row];
        }

        var pending = QueueAsync(rows, on);
        StateHasChanged();
        await pending;
        StateHasChanged();
    }

    private Task BulkAsync(bool on) => QueueAsync(_right.Where(r => r.On != on), on);

    private async Task UndoAsync()
    {
        if (_undo is not { } batch) return;

        _undo = null;

        var ok = await SendAsync(batch.Scope, batch.Add, batch.Remove,
            $"{batch.ScopeName} 의 배정 변경 {batch.Count}건을 되돌렸습니다.");

        if (!ok)
        {
            _undo = batch;
            return;
        }

        foreach (var key in batch.Add)
        {
            _pairs.Add(batch.Scope.Pair(key));
        }

        foreach (var key in batch.Remove)
        {
            _pairs.Remove(batch.Scope.Pair(key));
        }

        Rebuild();
    }

    // ── 저장 대기열 ─────────────────────────────────────────────

    private Task QueueAsync(IEnumerable<AssignRow> rows, bool on)
    {
        if (_picked is null) return Task.CompletedTask;

        var scope = Scope;
        var queued = false;

        foreach (var row in rows)
        {
            if (row.On == on) continue;

            if (!_before.ContainsKey(row.Key))
            {
                _before[row.Key] = row.On;
            }

            Apply(row, on);
            row.Saving = true;
            _queue[row.Key] = on;
            queued = true;
        }

        if (!queued || _sending) return Task.CompletedTask;

        return PumpAsync(scope);
    }

    private async Task PumpAsync(AssignScope scope)
    {
        _sending = true;

        try
        {
            while (_queue.Count > 0)
            {
                var batch = new Dictionary<string, bool>(_queue, StringComparer.Ordinal);
                _queue.Clear();

                var add = batch.Where(p => p.Value).Select(p => p.Key).ToList();
                var remove = batch.Where(p => !p.Value).Select(p => p.Key).ToList();

                var ok = await SendAsync(scope, add, remove, SummaryMessage(add.Count, remove.Count));

                foreach (var key in batch.Keys)
                {
                    if (_right.FirstOrDefault(r => r.Key == key) is { } row)
                    {
                        row.Saving = false;
                    }
                }

                if (!ok)
                {
                    Revert(scope, batch);

                    foreach (var key in batch.Keys)
                    {
                        _before.Remove(key);
                    }

                    _queue.Clear();
                    break;
                }
            }
        }
        finally
        {
            _sending = false;

            _undo = _before.Count == 0
                ? _undo
                : new UndoBatch(
                    scope,
                    ScopeName,
                    [.. _before.Where(p => p.Value).Select(p => p.Key)],
                    [.. _before.Where(p => !p.Value).Select(p => p.Key)]);

            _before.Clear();
        }
    }

    private Task<bool> SendAsync(
        AssignScope scope, IReadOnlyList<string> add, IReadOnlyList<string> remove, string okMessage) =>
        RunAsync(
            () => Api.ApplyBuildingUsersAsync(scope.BuildingId, scope.UserId, add, remove),
            okMessage,
            "배정을 저장하지 못했습니다");

    private static string SummaryMessage(int added, int removed) =>
        (added, removed) switch
        {
            (0, 0) => "변경된 배정이 없습니다.",
            (> 0, 0) => $"{added}건 배정했습니다.",
            (0, > 0) => $"{removed}건 배정을 해제했습니다.",
            _ => $"{added}건 배정하고 {removed}건 해제했습니다.",
        };

    private void Revert(AssignScope scope, Dictionary<string, bool> batch)
    {
        foreach (var (key, on) in batch)
        {
            var pair = scope.Pair(key);
            if (on) _pairs.Remove(pair);
            else _pairs.Add(pair);
        }

        Rebuild();
    }

    private async Task WaitForSendAsync()
    {
        while (_sending)
        {
            await Task.Delay(30);
        }
    }

    private void Apply(AssignRow row, bool on)
    {
        var pair = Scope.Pair(row.Key);

        if (on) _pairs.Add(pair);
        else _pairs.Remove(pair);

        var delta = on ? 1 : -1;
        row.On = on;
        row.Count += delta;

        if (_picked is not null)
        {
            _picked.Count += delta;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        try
        {
            _module = await Js.InvokeAsync<IJSObjectReference>("import", JsModulePath);
            _self = DotNetObjectReference.Create(this);
            _drag = await _module.InvokeAsync<IJSObjectReference>("attach", _self);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        // 회로가 이미 끊겼으면 JS 를 부를 수 없다. 화면을 옮기며 늘 지나는 길이라 예외를 남기지 않는다.
        try
        {
            if (_drag is not null)
            {
                await _drag.InvokeVoidAsync("dispose");
                await _drag.DisposeAsync();
            }

            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
        }

        _self?.Dispose();
    }
}
