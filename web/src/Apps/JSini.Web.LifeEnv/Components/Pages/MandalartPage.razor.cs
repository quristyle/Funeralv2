using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using JSini.Web.LifeEnv.Api;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.LifeEnv.Components.Pages;

public partial class MandalartPage : IDisposable
{
    private enum WishFilter
    {
        All,
        Open,
        Completed,
    }

    private readonly record struct SlotWishStat(int Total, int Completed)
    {
        public bool AllDone => Total > 0 && Completed == Total;
    }

    [Inject] private MandalartClient Api { get; set; } = default!;

    [Inject] private CurrentUser CurrentUser { get; set; } = default!;

    private List<MandalartUserModel> _users = [];
    private string? _selectedAccountId;

    private List<MandalartBoardModel> _boards = [];
    private MandalartBoardModel _draft = MandalartGrid.CreateBlank(DefaultBoardTitle());
    private Guid _selectedBoardId;

    private List<MandalartWishModel> _wishes = [];
    private string _selectedSlotKey = MandalartGrid.CoreSlotKey;
    private bool _showAllBoardWishes;
    private WishFilter _wishFilter = WishFilter.All;
    private bool _wishesLoading;
    private bool _wishBusy;
    private string _quickWishTitle = string.Empty;

    private bool _wishEditorVisible;
    private Guid? _editingWishId;
    private string _wishFormSlotKey = MandalartGrid.CoreSlotKey;
    private string _wishFormTitle = string.Empty;
    private string _wishFormMemo = string.Empty;
    private string _wishFormLinkUrl = string.Empty;
    private long? _wishFormTargetPrice;
    private bool _wishFormCompleted;

    private bool _wishDeleteConfirmVisible;
    private MandalartWishModel? _pendingDeleteWish;

    private bool _dirty;
    private bool _saving;
    private bool _saveFailed;
    private long _editVersion;
    private int _contextVersion;
    private Task? _activeSaveTask;
    private bool _disposed;

    private bool _focusMode;
    private bool _wishlistOpen = true;
    private int _focusBlockRow = 1;
    private int _focusBlockCol = 1;

    private int? _hoverSubGoalIndex;
    private int? _focusSubGoalIndex;
    private int? _activeSubGoalIndex => _focusSubGoalIndex ?? _hoverSubGoalIndex;

    private bool _deleteConfirmVisible;
    private bool _discardConfirmVisible;
    private Func<Task>? _pendingDiscardAction;

    /// <summary>시스템 관리자는 상단 조회부에서 사용자 목록을 선택해 해당 사용자의 보드를 보고 수정할 수 있다.</summary>
    private bool IsSystemAdmin => CurrentUser.IsSystemAdmin;

    private string? EffectiveAccountId => IsSystemAdmin ? _selectedAccountId : null;

    private MandalartUserModel? SelectedUser => IsSystemAdmin && !string.IsNullOrWhiteSpace(_selectedAccountId)
        ? _users.FirstOrDefault(u => string.Equals(u.AccountId, _selectedAccountId, StringComparison.Ordinal))
        : null;

    private bool IsViewingOtherUser => SelectedUser is { IsMe: false };

    private bool CanCreate => Can(MenuAction.Create);

    private bool CanEdit => _draft.Id == Guid.Empty
        ? Can(MenuAction.Create) || Can(MenuAction.Update)
        : Can(MenuAction.Update);

    private bool CanDeleteCurrent => _draft.Id != Guid.Empty && Can(MenuAction.Delete);

    private int FilledCount => MandalartGrid.CountFilledSlots(_draft);

    private MandalartSlotDisplay SelectedSlotDisplay =>
        MandalartGrid.GetSlotDisplay(_draft, _selectedSlotKey);

    private List<MandalartWishModel> ScopedWishes => _showAllBoardWishes
        ? _wishes
        : _wishes.Where(w => string.Equals(w.SlotKey, _selectedSlotKey, StringComparison.Ordinal)).ToList();

    private List<MandalartWishModel> FilteredWishes => _wishFilter switch
    {
        WishFilter.Open => ScopedWishes.Where(w => !w.IsCompleted).ToList(),
        WishFilter.Completed => ScopedWishes.Where(w => w.IsCompleted).ToList(),
        _ => ScopedWishes,
    };

    protected override Task OnInitializedAsync() => ReloadAsync();

    public void Dispose() => _disposed = true;

    private static string DefaultBoardTitle() => $"{AppTime.Today.Year}";

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (!CurrentUser.IsLoaded)
        {
            await CurrentUser.ReloadAsync();
        }

        if (IsSystemAdmin)
        {
            var users = await Api.GetUsersAsync();
            _users = users.ToList();

            if (string.IsNullOrWhiteSpace(_selectedAccountId)
                || !_users.Any(u => string.Equals(u.AccountId, _selectedAccountId, StringComparison.Ordinal)))
            {
                _selectedAccountId = _users.FirstOrDefault(u => u.IsMe)?.AccountId
                    ?? _users.FirstOrDefault()?.AccountId;
            }
        }
        else
        {
            _users = [];
            _selectedAccountId = null;
        }

        return await LoadBoardsForAccountAsync(EffectiveAccountId);
    }, "저장된 만다라트가 없습니다.", "만다라트를 읽지 못했습니다");

    private async Task<int> LoadBoardsForAccountAsync(string? accountId)
    {
        var list = await Api.GetBoardsAsync(accountId);
        return await ApplyLoadedBoardsAsync(list);
    }

    private async Task<int> ApplyLoadedBoardsAsync(IReadOnlyList<MandalartBoardModel> list)
    {
        _boards = list.Select(b =>
        {
            b.Normalize();
            return b;
        }).ToList();

        if (_boards.Count > 0)
        {
            var picked = _selectedBoardId != Guid.Empty
                ? _boards.FirstOrDefault(b => b.Id == _selectedBoardId) ?? _boards[0]
                : _boards[0];

            await LoadBoardIntoDraftAsync(picked);
            return _boards.Count;
        }

        StartBlankBoard();
        // 첫 방문이나 보드가 없는 사용자도 바로 입력할 수 있게 빈 보드를 띄우므로 「조회 결과 없음」 토스트는 생략한다.
        return 1;
    }

    private async Task LoadBoardIntoDraftAsync(MandalartBoardModel source, bool preserveSelection = false)
    {
        _contextVersion++;
        _draft = source.Clone();
        _selectedBoardId = source.Id;
        _dirty = false;
        _saveFailed = false;
        _quickWishTitle = string.Empty;

        if (!preserveSelection)
        {
            _selectedSlotKey = MandalartGrid.CoreSlotKey;
            _showAllBoardWishes = false;
            _wishFilter = WishFilter.All;
        }

        await LoadWishesAsync(source.Id);
    }

    private async Task LoadWishesAsync(Guid boardId)
    {
        if (boardId == Guid.Empty)
        {
            _wishes = [];
            return;
        }

        _wishesLoading = true;
        try
        {
            var list = await Api.GetWishesAsync(boardId);
            _wishes = list
                .OrderBy(w => w.SortOrder)
                .ThenBy(w => w.CreatedAt)
                .ToList();
        }
        catch (Exception ex)
        {
            _wishes = [];
            Say($"위시리스트를 읽지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _wishesLoading = false;
        }
    }

    private void StartBlankBoard()
    {
        _contextVersion++;
        _draft = MandalartGrid.CreateBlank(DefaultBoardTitle());
        _draft.AccountId = EffectiveAccountId ?? string.Empty;
        _selectedBoardId = Guid.Empty;
        _dirty = false;
        _saveFailed = false;
        _wishes = [];
        _selectedSlotKey = MandalartGrid.CoreSlotKey;
        _showAllBoardWishes = false;
        _wishFilter = WishFilter.All;
        _quickWishTitle = string.Empty;
    }

    private Task OnUserSelectedAsync(string? nextAccountId)
    {
        if (!IsSystemAdmin
            || string.IsNullOrWhiteSpace(nextAccountId)
            || string.Equals(nextAccountId, _selectedAccountId, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        if (!_users.Any(u => string.Equals(u.AccountId, nextAccountId, StringComparison.Ordinal)))
        {
            return Task.CompletedTask;
        }

        return RunWithAutoSaveFlushAsync(() => LoadAsync(async () =>
        {
            var list = await Api.GetBoardsAsync(nextAccountId);
            _selectedAccountId = nextAccountId;
            _selectedBoardId = Guid.Empty;
            return await ApplyLoadedBoardsAsync(list);
        }, "저장된 만다라트가 없습니다.", "선택한 사용자의 만다라트를 읽지 못했습니다"));
    }

    private Task OnBoardSelectedAsync(Guid nextId)
    {
        if (nextId == _selectedBoardId)
        {
            return Task.CompletedTask;
        }

        var target = _boards.FirstOrDefault(b => b.Id == nextId);
        if (target is null)
        {
            return Task.CompletedTask;
        }

        return RunWithAutoSaveFlushAsync(() => LoadBoardIntoDraftAsync(target));
    }

    private Task RequestNewBoardAsync()
        => RunWithAutoSaveFlushAsync(() =>
        {
            StartBlankBoard();
            return Task.CompletedTask;
        });

    /// <summary>
    /// 화면 전환(사용자 변경·보드 변경·새 보드) 전 진행 중이거나 남은 자동 저장을 먼저 마무리한다.
    /// 자동 저장에 실패한 경우에만 덮어쓰기 확인 팝업을 띄워 수정 내용이 조용히 사라지지 않게 한다.
    /// </summary>
    private async Task RunWithAutoSaveFlushAsync(Func<Task> action)
    {
        if (_activeSaveTask is { IsCompleted: false })
        {
            await _activeSaveTask;
        }

        if (_dirty && !_saveFailed && CanEdit)
        {
            await TriggerAutoSaveAsync();
        }

        if (!_dirty)
        {
            await action();
            return;
        }

        _pendingDiscardAction = action;
        _discardConfirmVisible = true;
    }

    private void CancelDiscard()
    {
        _discardConfirmVisible = false;
        _pendingDiscardAction = null;
    }

    private async Task ConfirmDiscardAsync()
    {
        var action = _pendingDiscardAction;
        _discardConfirmVisible = false;
        _pendingDiscardAction = null;
        if (action is not null)
        {
            await action();
        }
    }

    private Task OnTitleChangedAsync(string? value)
    {
        if (!CanEdit)
        {
            return Task.CompletedTask;
        }

        var next = value ?? string.Empty;
        if (string.Equals(_draft.Title, next, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        _draft.Title = next;
        MarkDirtyForAutoSave();
        return TriggerAutoSaveAsync();
    }

    private Task OnCellChangedAsync(int blockRow, int blockCol, int cellRow, int cellCol, string? value)
    {
        if (!CanEdit)
        {
            return Task.CompletedTask;
        }

        var prev = MandalartGrid.GetCellValue(_draft, blockRow, blockCol, cellRow, cellCol);
        var next = value ?? string.Empty;
        if (string.Equals(prev, next, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        var isCore = MandalartGrid.IsCenter(blockRow, blockCol) && MandalartGrid.IsCenter(cellRow, cellCol);
        var prevCore = _draft.Core;

        MandalartGrid.SetCellValue(_draft, blockRow, blockCol, cellRow, cellCol, next);

        // 새 보드에서 제목을 따로 적지 않았거나 직전 핵심 목표와 같았다면 핵심 목표를 제목에 함께 맞춘다.
        if (isCore && (string.IsNullOrWhiteSpace(_draft.Title)
            || string.Equals(_draft.Title, prevCore, StringComparison.Ordinal)
            || (_draft.Id == Guid.Empty && string.Equals(_draft.Title, DefaultBoardTitle(), StringComparison.Ordinal))))
        {
            if (!string.IsNullOrWhiteSpace(next))
            {
                _draft.Title = next.Trim();
            }
        }

        MarkDirtyForAutoSave();
        return TriggerAutoSaveAsync();
    }

    private void MarkDirtyForAutoSave()
    {
        _editVersion++;
        _dirty = true;
        _saveFailed = false;
    }

    /// <summary>
    /// 변경이 일어날 때마다 단일 직렬 루프로 즉시 저장한다.
    /// 이전 저장이 진행 중일 때 추가 수정이 들어와도 중복 POST/PUT 을 내지 않고 최신 상태를 이어서 반영한다.
    /// </summary>
    private Task TriggerAutoSaveAsync()
    {
        if (!CanEdit)
        {
            return Task.CompletedTask;
        }

        if (_activeSaveTask is { IsCompleted: false })
        {
            return _activeSaveTask;
        }

        _activeSaveTask = RunAutoSaveLoopAsync();
        return _activeSaveTask;
    }

    private async Task RunAutoSaveLoopAsync()
    {
        _saving = true;
        SafeStateHasChanged();

        try
        {
            while (_dirty && CanEdit)
            {
                var contextAtStart = _contextVersion;
                var versionAtStart = _editVersion;
                var targetAccountId = EffectiveAccountId;
                var boardIdAtStart = _draft.Id;
                var body = BuildSaveModel();

                MandalartBoardModel? saved = null;
                try
                {
                    saved = boardIdAtStart == Guid.Empty
                        ? await Api.CreateAsync(body, targetAccountId)
                        : await Api.UpdateAsync(boardIdAtStart, body);
                }
                catch (ApiException ex)
                {
                    if (!_disposed && _contextVersion == contextAtStart)
                    {
                        _saveFailed = true;
                        Say($"자동 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                    }

                    break;
                }

                if (saved is null)
                {
                    if (!_disposed && _contextVersion == contextAtStart)
                    {
                        _saveFailed = true;
                    }

                    break;
                }

                // 저장 왕복 중에 다른 사용자·보드로 전환되었다면 현재 편집 중인 _draft 를 덮어쓰지 않는다.
                if (_contextVersion != contextAtStart)
                {
                    break;
                }

                saved.Normalize();
                var wasNew = boardIdAtStart == Guid.Empty;
                UpsertBoardList(saved, wasNew, targetAccountId);

                // 새 보드가 방금 생성되었다면 즉시 Id 를 반영해 이어지는 저장이 PUT 으로 나가게 한다.
                _draft.Id = saved.Id;
                _draft.AccountId = saved.AccountId;
                _draft.CreatedAt = saved.CreatedAt;
                _draft.UpdatedAt = saved.UpdatedAt;
                _selectedBoardId = saved.Id;
                _saveFailed = false;

                if (_editVersion == versionAtStart)
                {
                    // 저장하는 동안 추가 입력이 없었을 때만 서버 정규화 제목을 맞추고 완료한다.
                    // 셀 본문은 다시 덮어쓰지 않아 사용자가 다음 칸에서 입력 중인 한글 IME 조합을 끊지 않는다.
                    _draft.Title = saved.Title;
                    _dirty = false;
                    break;
                }
            }
        }
        finally
        {
            _saving = false;
            _activeSaveTask = null;
            SafeStateHasChanged();
        }
    }

    private void SafeStateHasChanged()
    {
        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    private async Task SaveAsync()
    {
        if (!CanEdit)
        {
            return;
        }

        if (!_dirty)
        {
            MarkDirtyForAutoSave();
        }
        else
        {
            _saveFailed = false;
        }

        await TriggerAutoSaveAsync();

        if (!_dirty && !_saveFailed && _draft.Id != Guid.Empty)
        {
            Say("만다라트를 저장했습니다.");
        }
    }

    private MandalartSaveModel BuildSaveModel()
    {
        var body = _draft.ToSaveModel();
        if (string.IsNullOrWhiteSpace(body.Title))
        {
            body.Title = !string.IsNullOrWhiteSpace(body.Core)
                ? body.Core.Trim()
                : DefaultBoardTitle();
        }

        return body;
    }

    private void UpsertBoardList(MandalartBoardModel saved, bool wasNew, string? ownerAccountId)
    {
        var idx = _boards.FindIndex(b => b.Id == saved.Id);
        if (idx >= 0)
        {
            _boards[idx] = saved;
        }
        else
        {
            _boards.Insert(0, saved);
            if (wasNew)
            {
                AdjustUserBoardCount(string.IsNullOrWhiteSpace(saved.AccountId) ? ownerAccountId : saved.AccountId, +1);
            }
        }

        _boards = _boards
            .OrderByDescending(b => b.UpdatedAt)
            .ThenByDescending(b => b.CreatedAt)
            .ToList();
    }

    private void AdjustUserBoardCount(string? accountId, int delta)
    {
        if (!IsSystemAdmin || string.IsNullOrWhiteSpace(accountId) || delta == 0)
        {
            return;
        }

        var idx = _users.FindIndex(u => string.Equals(u.AccountId, accountId, StringComparison.Ordinal));
        if (idx < 0)
        {
            return;
        }

        var current = _users[idx];
        var nextCount = Math.Max(0, current.BoardCount + delta);
        if (nextCount == current.BoardCount)
        {
            return;
        }

        var nextUsers = new List<MandalartUserModel>(_users);
        nextUsers[idx] = new MandalartUserModel
        {
            AccountId = current.AccountId,
            UserId = current.UserId,
            DisplayName = current.DisplayName,
            CompanyName = current.CompanyName,
            DepartmentName = current.DepartmentName,
            BoardCount = nextCount,
            IsMe = current.IsMe,
        };
        _users = nextUsers;
    }

    /// <summary>
    /// 아직 저장하지 않은 새 보드에서 위시리스트를 추가하면 보드를 먼저 자동 생성한다.
    /// </summary>
    private async Task<bool> EnsureBoardExistsForWishAsync()
    {
        if (_activeSaveTask is { IsCompleted: false })
        {
            await _activeSaveTask;
        }

        if (_draft.Id != Guid.Empty)
        {
            return true;
        }

        MarkDirtyForAutoSave();
        await TriggerAutoSaveAsync();
        return _draft.Id != Guid.Empty && !_saveFailed;
    }

    private void OpenDeleteConfirm()
    {
        if (!CanDeleteCurrent)
        {
            return;
        }

        _deleteConfirmVisible = true;
    }

    private async Task ConfirmDeleteAsync()
    {
        _deleteConfirmVisible = false;
        if (!CanDeleteCurrent)
        {
            return;
        }

        if (_activeSaveTask is { IsCompleted: false })
        {
            await _activeSaveTask;
        }

        if (_saving || !CanDeleteCurrent)
        {
            return;
        }

        var targetId = _draft.Id;
        var ownerAccountId = string.IsNullOrWhiteSpace(_draft.AccountId) ? EffectiveAccountId : _draft.AccountId;
        _saving = true;
        try
        {
            var ok = await RunAsync(
                () => Api.DeleteAsync(targetId),
                "만다라트를 삭제했습니다.",
                "만다라트를 삭제하지 못했습니다");

            if (ok)
            {
                _boards.RemoveAll(b => b.Id == targetId);
                AdjustUserBoardCount(ownerAccountId, -1);

                if (_boards.Count > 0)
                {
                    await LoadBoardIntoDraftAsync(_boards[0]);
                }
                else
                {
                    StartBlankBoard();
                }
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private void SelectSlot(string slotKey)
    {
        _selectedSlotKey = slotKey;
        _showAllBoardWishes = false;
    }

    private void SetWishScope(bool showAll)
    {
        _showAllBoardWishes = showAll;
    }

    private void JumpToWishSlot(string slotKey)
    {
        _selectedSlotKey = slotKey;
        _showAllBoardWishes = false;

        if (_focusMode && MandalartGrid.TryParseSlotKey(slotKey, out var br, out var bc, out _, out _))
        {
            _focusBlockRow = br;
            _focusBlockCol = bc;
        }
    }

    private async Task AddQuickWishAsync()
    {
        if (!CanEdit || _wishBusy)
        {
            return;
        }

        var title = _quickWishTitle?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        _wishBusy = true;
        try
        {
            if (!await EnsureBoardExistsForWishAsync())
            {
                return;
            }

            MandalartWishModel? created = null;
            var ok = await RunAsync(async () =>
            {
                created = await Api.CreateWishAsync(_draft.Id, new MandalartWishSaveModel
                {
                    SlotKey = _selectedSlotKey,
                    Title = title,
                });
            }, "위시리스트에 추가했습니다.", "위시리스트를 추가하지 못했습니다");

            if (ok && created is not null)
            {
                _wishes.Add(created);
                _quickWishTitle = string.Empty;
            }
        }
        finally
        {
            _wishBusy = false;
        }
    }

    private void OpenCreateWishPopup()
    {
        if (!CanEdit || _wishBusy)
        {
            return;
        }

        _editingWishId = null;
        _wishFormSlotKey = _selectedSlotKey;
        _wishFormTitle = _quickWishTitle?.Trim() ?? string.Empty;
        _wishFormMemo = string.Empty;
        _wishFormLinkUrl = string.Empty;
        _wishFormTargetPrice = null;
        _wishFormCompleted = false;
        _wishEditorVisible = true;
    }

    private void OpenEditWishPopup(MandalartWishModel wish)
    {
        if (!CanEdit || _wishBusy)
        {
            return;
        }

        _editingWishId = wish.Id;
        _wishFormSlotKey = wish.SlotKey;
        _wishFormTitle = wish.Title;
        _wishFormMemo = wish.Memo;
        _wishFormLinkUrl = wish.LinkUrl;
        _wishFormTargetPrice = wish.TargetPrice;
        _wishFormCompleted = wish.IsCompleted;
        _wishEditorVisible = true;
    }

    private async Task SaveWishFormAsync()
    {
        if (!CanEdit || _wishBusy)
        {
            return;
        }

        var title = _wishFormTitle?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            Say("위시리스트 항목 이름을 입력하세요.", NoticeTone.Warning);
            return;
        }

        _wishBusy = true;
        try
        {
            if (!await EnsureBoardExistsForWishAsync())
            {
                return;
            }

            var payload = new MandalartWishSaveModel
            {
                SlotKey = _wishFormSlotKey,
                Title = title,
                Memo = _wishFormMemo?.Trim() ?? string.Empty,
                LinkUrl = _wishFormLinkUrl?.Trim() ?? string.Empty,
                TargetPrice = _wishFormTargetPrice,
                IsCompleted = _wishFormCompleted,
            };

            MandalartWishModel? saved = null;
            var isEdit = _editingWishId.HasValue;
            var ok = await RunAsync(async () =>
            {
                saved = isEdit
                    ? await Api.UpdateWishAsync(_draft.Id, _editingWishId!.Value, payload)
                    : await Api.CreateWishAsync(_draft.Id, payload);
            }, isEdit ? "위시리스트를 수정했습니다." : "위시리스트에 추가했습니다.", "위시리스트를 저장하지 못했습니다");

            if (ok && saved is not null)
            {
                if (isEdit)
                {
                    var idx = _wishes.FindIndex(w => w.Id == saved.Id);
                    if (idx >= 0)
                    {
                        _wishes[idx] = saved;
                    }
                }
                else
                {
                    _wishes.Add(saved);
                    _quickWishTitle = string.Empty;
                }

                _wishEditorVisible = false;
            }
        }
        finally
        {
            _wishBusy = false;
        }
    }

    private async Task ToggleWishCompletedAsync(MandalartWishModel wish, bool nextCompleted)
    {
        if (!CanEdit || _wishBusy || _draft.Id == Guid.Empty)
        {
            return;
        }

        _wishBusy = true;
        try
        {
            MandalartWishModel? updated = null;
            var ok = await RunAsync(async () =>
            {
                updated = await Api.UpdateWishAsync(_draft.Id, wish.Id, new MandalartWishSaveModel
                {
                    SlotKey = wish.SlotKey,
                    Title = wish.Title,
                    Memo = wish.Memo,
                    LinkUrl = wish.LinkUrl,
                    TargetPrice = wish.TargetPrice,
                    IsCompleted = nextCompleted,
                    SortOrder = wish.SortOrder,
                });
            }, string.Empty, "완료 상태를 바꾸지 못했습니다");

            if (ok && updated is not null)
            {
                var idx = _wishes.FindIndex(w => w.Id == updated.Id);
                if (idx >= 0)
                {
                    _wishes[idx] = updated;
                }
            }
        }
        finally
        {
            _wishBusy = false;
        }
    }

    private void OpenDeleteWishConfirm(MandalartWishModel wish)
    {
        if (!CanEdit || _wishBusy)
        {
            return;
        }

        _pendingDeleteWish = wish;
        _wishDeleteConfirmVisible = true;
    }

    private async Task ConfirmDeleteWishAsync()
    {
        _wishDeleteConfirmVisible = false;
        var target = _pendingDeleteWish;
        _pendingDeleteWish = null;

        if (target is null || !CanEdit || _wishBusy || _draft.Id == Guid.Empty)
        {
            return;
        }

        _wishBusy = true;
        try
        {
            var ok = await RunAsync(
                () => Api.DeleteWishAsync(_draft.Id, target.Id),
                "위시리스트에서 삭제했습니다.",
                "위시리스트를 삭제하지 못했습니다");

            if (ok)
            {
                _wishes.RemoveAll(w => w.Id == target.Id);
            }
        }
        finally
        {
            _wishBusy = false;
        }
    }

    private void ToggleWishlistPanel()
    {
        _wishlistOpen = !_wishlistOpen;
    }

    private void SetFocusMode(bool focus)
    {
        _focusMode = focus;
        if (focus && MandalartGrid.TryParseSlotKey(_selectedSlotKey, out var br, out var bc, out _, out _))
        {
            _focusBlockRow = br;
            _focusBlockCol = bc;
        }
    }

    private void ZoomBlock(int blockRow, int blockCol)
    {
        _focusBlockRow = blockRow;
        _focusBlockCol = blockCol;
        _focusMode = true;
        SelectSlot(MandalartGrid.GetSlotKey(blockRow, blockCol, 1, 1));
    }

    private void SelectFocusBlock(int blockRow, int blockCol)
    {
        _focusBlockRow = blockRow;
        _focusBlockCol = blockCol;
        SelectSlot(MandalartGrid.GetSlotKey(blockRow, blockCol, 1, 1));
    }

    private void OnBlockHover(int blockSubIndex)
    {
        _hoverSubGoalIndex = blockSubIndex >= 0 ? blockSubIndex : null;
    }

    private void OnCellHover(int blockRow, int blockCol, int cellRow, int cellCol)
    {
        var idx = MandalartGrid.LinkedSubGoalIndex(blockRow, blockCol, cellRow, cellCol);
        _hoverSubGoalIndex = idx >= 0 ? idx : null;
    }

    private void OnHoverClear()
    {
        _hoverSubGoalIndex = null;
    }

    private void OnCellFocus(int blockRow, int blockCol, int cellRow, int cellCol)
    {
        var idx = MandalartGrid.LinkedSubGoalIndex(blockRow, blockCol, cellRow, cellCol);
        _focusSubGoalIndex = idx >= 0 ? idx : null;
        SelectSlot(MandalartGrid.GetSlotKey(blockRow, blockCol, cellRow, cellCol));
    }

    private void OnCellBlur()
    {
        _focusSubGoalIndex = null;
    }

    private SlotWishStat GetSlotWishStat(string slotKey)
    {
        var total = 0;
        var completed = 0;
        foreach (var wish in _wishes)
        {
            if (string.Equals(wish.SlotKey, slotKey, StringComparison.Ordinal))
            {
                total++;
                if (wish.IsCompleted)
                {
                    completed++;
                }
            }
        }

        return new SlotWishStat(total, completed);
    }

    private string GetSlotFullLabel(string slotKey)
    {
        var display = MandalartGrid.GetSlotDisplay(_draft, slotKey);
        return string.IsNullOrEmpty(display.ParentLabel)
            ? $"{display.KindLabel} · {display.ItemLabel}"
            : $"{display.KindLabel} · {display.ParentLabel} › {display.ItemLabel}";
    }

    private static string GetCellSizerText(string value, string placeholder)
    {
        if (!string.IsNullOrEmpty(value))
        {
            return value + "\u200B";
        }

        return string.IsNullOrEmpty(placeholder) ? "\u200B" : placeholder + "\u200B";
    }

    private static string GetCellCssClass(bool isCenterBlock, bool isCenterCell, bool isLinked, bool isSelected)
    {
        var kind = (isCenterBlock, isCenterCell) switch
        {
            (true, true) => "md-cell--core",
            (false, true) => "md-cell--sub-center",
            (true, false) => "md-cell--sub-mirror",
            _ => "md-cell--action",
        };

        if (isLinked)
        {
            kind += " md-cell--linked";
        }

        if (isSelected)
        {
            kind += " md-cell--selected";
        }

        return kind;
    }

    private static string GetCellPlaceholder(bool isCenterBlock, bool isCenterCell, int blockSubIndex, int cellSubIndex)
    {
        if (isCenterBlock && isCenterCell)
        {
            return "핵심 목표";
        }

        if (isCenterBlock)
        {
            return $"세부 목표 {cellSubIndex + 1}";
        }

        if (isCenterCell)
        {
            return $"세부 목표 {blockSubIndex + 1}";
        }

        return string.Empty;
    }

    private string GetCellAriaLabel(int blockRow, int blockCol, int cellRow, int cellCol)
    {
        var blockIdx = MandalartGrid.OuterIndex(blockRow, blockCol);
        var cellIdx = MandalartGrid.OuterIndex(cellRow, cellCol);

        if (blockIdx < 0 && cellIdx < 0)
        {
            return "핵심 목표";
        }

        if (blockIdx < 0)
        {
            return $"세부 목표 {cellIdx + 1}";
        }

        var theme = string.IsNullOrWhiteSpace(_draft.SubGoals[blockIdx])
            ? $"세부 목표 {blockIdx + 1}"
            : _draft.SubGoals[blockIdx];

        return cellIdx < 0
            ? $"{theme} 중심"
            : $"{theme} 실천 항목 {cellIdx + 1}";
    }

    private string GetBlockTitle(int blockRow, int blockCol)
    {
        if (MandalartGrid.IsCenter(blockRow, blockCol))
        {
            return string.IsNullOrWhiteSpace(_draft.Core) ? "핵심 목표" : _draft.Core;
        }

        var idx = MandalartGrid.OuterIndex(blockRow, blockCol);
        return string.IsNullOrWhiteSpace(_draft.SubGoals[idx])
            ? $"세부 목표 {idx + 1}"
            : _draft.SubGoals[idx];
    }
}
