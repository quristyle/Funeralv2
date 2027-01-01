using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.LifeEnv.Api;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.LifeEnv.Components.Pages;

public partial class MandalartPage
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

    private static string DefaultBoardTitle() => $"{AppTime.Today.Year}";

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        var list = await Api.GetBoardsAsync();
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
        // 첫 방문에서도 바로 입력할 수 있게 빈 보드를 띄우므로 「조회 결과 없음」 토스트는 생략한다.
        return 1;
    }, "저장된 만다라트가 없습니다.", "만다라트를 읽지 못했습니다");

    private async Task LoadBoardIntoDraftAsync(MandalartBoardModel source, bool preserveSelection = false)
    {
        _draft = source.Clone();
        _selectedBoardId = source.Id;
        _dirty = false;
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
        _draft = MandalartGrid.CreateBlank(DefaultBoardTitle());
        _selectedBoardId = Guid.Empty;
        _dirty = false;
        _wishes = [];
        _selectedSlotKey = MandalartGrid.CoreSlotKey;
        _showAllBoardWishes = false;
        _wishFilter = WishFilter.All;
        _quickWishTitle = string.Empty;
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

        return RunWithDirtyGuardAsync(() => LoadBoardIntoDraftAsync(target));
    }

    private Task RequestNewBoardAsync()
        => RunWithDirtyGuardAsync(() =>
        {
            StartBlankBoard();
            return Task.CompletedTask;
        });

    private async Task RunWithDirtyGuardAsync(Func<Task> action)
    {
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

    private void OnTitleChanged(string? value)
    {
        var next = value ?? string.Empty;
        if (string.Equals(_draft.Title, next, StringComparison.Ordinal))
        {
            return;
        }

        _draft.Title = next;
        _dirty = true;
    }

    private void OnCellChanged(int blockRow, int blockCol, int cellRow, int cellCol, string? value)
    {
        if (!CanEdit)
        {
            return;
        }

        var prev = MandalartGrid.GetCellValue(_draft, blockRow, blockCol, cellRow, cellCol);
        var next = value ?? string.Empty;
        if (string.Equals(prev, next, StringComparison.Ordinal))
        {
            return;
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

        _dirty = true;
    }

    private async Task SaveAsync()
    {
        if (!CanEdit || _saving)
        {
            return;
        }

        _saving = true;
        try
        {
            var body = BuildSaveModel();

            MandalartBoardModel? saved = null;
            var ok = await RunAsync(async () =>
            {
                saved = _draft.Id == Guid.Empty
                    ? await Api.CreateAsync(body)
                    : await Api.UpdateAsync(_draft.Id, body);
            }, "만다라트를 저장했습니다.", "만다라트를 저장하지 못했습니다");

            if (ok && saved is not null)
            {
                ApplySavedBoard(saved);
            }
        }
        finally
        {
            _saving = false;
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

    private void ApplySavedBoard(MandalartBoardModel saved)
    {
        saved.Normalize();
        var idx = _boards.FindIndex(b => b.Id == saved.Id);
        if (idx >= 0)
        {
            _boards[idx] = saved;
        }
        else
        {
            _boards.Insert(0, saved);
        }

        _boards = _boards
            .OrderByDescending(b => b.UpdatedAt)
            .ThenByDescending(b => b.CreatedAt)
            .ToList();

        _draft = saved.Clone();
        _selectedBoardId = saved.Id;
        _dirty = false;
    }

    /// <summary>
    /// 아직 저장하지 않은 새 보드에서 위시리스트를 추가하면 보드를 먼저 자동 생성한다.
    /// </summary>
    private async Task<bool> EnsureBoardExistsForWishAsync()
    {
        if (_draft.Id != Guid.Empty)
        {
            return true;
        }

        var body = BuildSaveModel();
        MandalartBoardModel? created = null;
        var ok = await RunAsync(async () =>
        {
            created = await Api.CreateAsync(body);
        }, string.Empty, "만다라트 보드를 먼저 저장하지 못했습니다");

        if (!ok || created is null)
        {
            return false;
        }

        ApplySavedBoard(created);
        return true;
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
        if (!CanDeleteCurrent || _saving)
        {
            return;
        }

        var targetId = _draft.Id;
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
