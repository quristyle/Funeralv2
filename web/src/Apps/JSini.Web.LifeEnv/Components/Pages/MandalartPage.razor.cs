using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.LifeEnv.Api;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.LifeEnv.Components.Pages;

public partial class MandalartPage
{
    [Inject] private MandalartClient Api { get; set; } = default!;

    private List<MandalartBoardModel> _boards = [];
    private MandalartBoardModel _draft = MandalartGrid.CreateBlank(DefaultBoardTitle());
    private Guid _selectedBoardId;

    private bool _dirty;
    private bool _saving;
    private bool _focusMode;
    private int _focusBlockRow = 1;
    private int _focusBlockCol = 1;

    private int? _hoverSubGoalIndex;
    private int? _focusSubGoalIndex;
    private int? _activeSubGoalIndex => _focusSubGoalIndex ?? _hoverSubGoalIndex;

    private bool _deleteConfirmVisible;
    private bool _discardConfirmVisible;
    private Action? _pendingDiscardAction;

    private bool CanCreate => Can(MenuAction.Create);

    private bool CanEdit => _draft.Id == Guid.Empty
        ? Can(MenuAction.Create) || Can(MenuAction.Update)
        : Can(MenuAction.Update);

    private bool CanDeleteCurrent => _draft.Id != Guid.Empty && Can(MenuAction.Delete);

    private int FilledCount => MandalartGrid.CountFilledSlots(_draft);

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

            LoadBoardIntoDraft(picked);
            return _boards.Count;
        }

        StartBlankBoard();
        // 첫 방문에서도 바로 입력할 수 있게 빈 보드를 띄우므로 「조회 결과 없음」 토스트는 생략한다.
        return 1;
    }, "저장된 만다라트가 없습니다.", "만다라트를 읽지 못했습니다");

    private void LoadBoardIntoDraft(MandalartBoardModel source)
    {
        _draft = source.Clone();
        _selectedBoardId = source.Id;
        _dirty = false;
    }

    private void StartBlankBoard()
    {
        _draft = MandalartGrid.CreateBlank(DefaultBoardTitle());
        _selectedBoardId = Guid.Empty;
        _dirty = false;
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

        RunWithDirtyGuard(() => LoadBoardIntoDraft(target));
        return Task.CompletedTask;
    }

    private void RequestNewBoard()
    {
        RunWithDirtyGuard(StartBlankBoard);
    }

    private void RunWithDirtyGuard(Action action)
    {
        if (!_dirty)
        {
            action();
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

    private void ConfirmDiscard()
    {
        var action = _pendingDiscardAction;
        _discardConfirmVisible = false;
        _pendingDiscardAction = null;
        action?.Invoke();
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
            var body = _draft.ToSaveModel();
            if (string.IsNullOrWhiteSpace(body.Title))
            {
                body.Title = !string.IsNullOrWhiteSpace(body.Core)
                    ? body.Core.Trim()
                    : DefaultBoardTitle();
            }

            MandalartBoardModel? saved = null;
            var ok = await RunAsync(async () =>
            {
                saved = _draft.Id == Guid.Empty
                    ? await Api.CreateAsync(body)
                    : await Api.UpdateAsync(_draft.Id, body);
            }, "만다라트를 저장했습니다.", "만다라트를 저장하지 못했습니다");

            if (ok && saved is not null)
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

                LoadBoardIntoDraft(saved);
            }
        }
        finally
        {
            _saving = false;
        }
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
                    LoadBoardIntoDraft(_boards[0]);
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

    private void SetFocusMode(bool focus)
    {
        _focusMode = focus;
    }

    private void ZoomBlock(int blockRow, int blockCol)
    {
        _focusBlockRow = blockRow;
        _focusBlockCol = blockCol;
        _focusMode = true;
    }

    private void SelectFocusBlock(int blockRow, int blockCol)
    {
        _focusBlockRow = blockRow;
        _focusBlockCol = blockCol;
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
    }

    private void OnCellBlur()
    {
        _focusSubGoalIndex = null;
    }

    private static string GetCellCssClass(bool isCenterBlock, bool isCenterCell, bool isLinked)
    {
        var kind = (isCenterBlock, isCenterCell) switch
        {
            (true, true) => "md-cell--core",
            (false, true) => "md-cell--sub-center",
            (true, false) => "md-cell--sub-mirror",
            _ => "md-cell--action",
        };

        return isLinked ? $"{kind} md-cell--linked" : kind;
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
