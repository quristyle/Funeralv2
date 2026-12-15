using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using JSini.Web.ProjMng.Api;

namespace JSini.Web.ProjMng.Components.Shared;

public sealed partial class PrivateSchedulePanel : IAsyncDisposable
{
    [Inject] private WbsClient Api { get; set; } = default!;
    [Inject] private WbsChangeFeed Feed { get; set; } = default!;
    [Inject] private CurrentUser Me { get; set; } = default!;
    [Inject] private IPermissionContext Permissions { get; set; } = default!;
    [Inject] private Toasts Toasts { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private PrivateScheduleCounter Counter { get; set; } = default!;

    /// <summary>권한을 따질 일정표 경로. 서랍 안에서 「지금 화면」은 사람이 보던 남의 화면이다.</summary>
    internal const string SchedulerPath = "/projmng/proj/scheduler";

    /// <summary>한 번에 받는 줄 수.</summary>
    private const int PageSize = 30;

    /// <summary>서랍이 펴져 있나. 거짓 → 참으로 갈리는 순간 다시 읽는다 — 서랍은 닫아도 이 부품을 안 지운다.</summary>
    [CascadingParameter(Name = PrivateScheduleReveal.OpenCascade)]
    private bool? DrawerOpen { get; set; }

    private bool? _shown;
    private List<WbsItemDto> _rows = [];
    private bool _hasMore;
    private bool _loading;
    private bool _hideDone = true;
    private string? _error;
    private ScheduleEditPopup? _popup;
    private ConfirmDialog? _confirm;
    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<PrivateSchedulePanel>? _self;
    private int _generation;

    /// <summary>이 서랍이 방금 고친 줄. 그 변경 알림으로 목록 전체를 다시 읽지 않는다 — 고친 줄은 이미 제자리에서 바꿔 두었다.</summary>
    private readonly HashSet<int> _selfChanged = [];

    private sealed record DayGroup(DateOnly? Day, IReadOnlyList<WbsItemDto> Items);

    /// <summary>시작일마다 묶는다. 서버가 시작일 차례로 주므로 순서는 받은 그대로 둔다(날짜 없는 줄이 맨 뒤다).</summary>
    private IReadOnlyList<DayGroup> Groups =>
    [
        .. _rows
            .Where(w => !_hideDone || !Done(w))
            .GroupBy(Start)
            .Select(g => new DayGroup(g.Key, [.. g])),
    ];

    private bool CanRemove => Permissions.Can(SchedulerPath, MenuAction.Delete);

    private bool CanComplete(WbsItemDto w) => !Done(w) && Permissions.Can(SchedulerPath, MenuAction.Update);

    protected override async Task OnInitializedAsync()
    {
        Feed.Changed += OnFeedChanged;
        _shown = DrawerOpen is not false;
        await ReloadAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        var shown = DrawerOpen is not false;

        if (_shown == false && shown)
        {
            _shown = shown;
            await ReloadAsync();
            return;
        }

        _shown = shown;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        try
        {
            _module ??= await JS.InvokeAsync<IJSObjectReference>(
                "import", "./_content/JSini.Web.ProjMng/js/private-schedule.js");
            _self ??= DotNetObjectReference.Create(this);

            await _module.InvokeVoidAsync("attach", _root, _self);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
            // 손짓을 못 걸었다. 밀기·이어 받기만 못 하고 목록은 살아 있다 — 누르면 수정 창에서 완료·삭제할 수 있다.
        }
    }

    /// <summary>처음부터 다시 받는다. 이미 펼쳐 둔 만큼은 한 번에 받아 굴려 둔 자리가 비지 않게 한다.</summary>
    private async Task ReloadAsync()
    {
        var gen = ++_generation;
        var take = Math.Max(PageSize, _rows.Count);
        _loading = true;
        _error = null;

        try
        {
            var rows = await Api.ListPrivateAsync(_hideDone, 0, take);

            if (gen != _generation) return;
            _rows = [.. rows];
            _hasMore = rows.Count >= take;
        }
        catch (ApiException ex)
        {
            if (gen != _generation) return;
            _rows = [];
            _hasMore = false;
            _error = $"개인일정을 읽지 못했습니다 — {ex.Message}";
        }
        finally
        {
            if (gen == _generation) _loading = false;
        }

        await ResetScrollAsync();
    }

    private async Task ResetScrollAsync()
    {
        if (_module is null) return;

        try
        {
            await _module.InvokeVoidAsync("reset", _root, _hasMore);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException)
        {
        }
    }

    /// <summary>바닥에 닿았다. 받은 줄 뒤를 한 쪽 더 받는다. 더 있으면 참.</summary>
    [JSInvokable]
    public async Task<bool> LoadMoreAsync()
    {
        var more = false;

        await InvokeAsync(async () =>
        {
            if (!_hasMore || _loading || _error is not null) return;

            var gen = _generation;
            _loading = true;
            StateHasChanged();

            try
            {
                var rows = await Api.ListPrivateAsync(_hideDone, _rows.Count, PageSize);

                if (gen != _generation) return;

                var known = _rows.Select(w => w.WbsId).ToHashSet();
                _rows.AddRange(rows.Where(w => known.Add(w.WbsId)));
                _hasMore = rows.Count >= PageSize;
            }
            catch (ApiException ex)
            {
                if (gen != _generation) return;
                _hasMore = false;
                Toasts.Show($"개인일정을 더 읽지 못했습니다 — {ex.Message}", NoticeTone.Error);
            }
            finally
            {
                if (gen == _generation) _loading = false;
                more = _hasMore;
                StateHasChanged();
            }
        });

        return more;
    }

    /// <summary>새로고침 단추. 첫 쪽부터 다시 받고 헤더 배지도 다시 세게 한다 — 남이 나를 담당자로 넣은 일정은 바뀜 알림 없이 들어올 수 있다.</summary>
    private async Task RefreshAsync()
    {
        _rows = [];
        Counter.Invalidate();
        await ReloadAsync();
    }

    private async Task OnHideDoneChangedAsync(ChangeEventArgs e)
    {
        _hideDone = e.Value is true;
        _rows = [];
        await ReloadAsync();
    }

    /// <summary>민 카드를 처리한다. 번호로 다시 찾고, 상태와 권한을 한 번 더 본다(data-* 는 브라우저에서 고칠 수 있다).</summary>
    [JSInvokable]
    public async Task<bool> SwipedAsync(int id, string way)
    {
        var done = false;

        await InvokeAsync(async () =>
        {
            if (_rows.FirstOrDefault(w => w.WbsId == id) is not { } row) return;

            done = way switch
            {
                "done" when CanComplete(row) => await CompleteAsync(row),
                "remove" when CanRemove => await RemoveAsync(row),
                _ => false,
            };

            StateHasChanged();
        });

        return done;
    }

    /// <summary>완료로 바꾼다 — 수정 창에서 「완료」를 고르고 저장한 것과 같은 값이 들어간다.</summary>
    private async Task<bool> CompleteAsync(WbsItemDto row)
    {
        var form = ScheduleEditPopup.Copy(row);
        ScheduleEditPopup.ApplyState(form, "COMP", AppTime.TodayDate);

        try
        {
            _selfChanged.Add(row.WbsId);
            var saved = await Api.UpdateAsync(form);
            var next = saved ?? form;
            next.WbsState = "COMP";

            var i = _rows.FindIndex(w => w.WbsId == row.WbsId);
            if (_hideDone) _rows.RemoveAt(i);
            else if (i >= 0) _rows[i] = next;

            Toasts.Show($"「{row.ProcNm}」 완료했습니다.");
            return true;
        }
        catch (ApiException ex)
        {
            _selfChanged.Remove(row.WbsId);
            Toasts.Show($"완료하지 못했습니다 — {ex.Message}", NoticeTone.Error);
            return false;
        }
    }

    /// <summary>지운다. 서버는 줄을 진짜로 지우므로 한 번 묻는다.</summary>
    private async Task<bool> RemoveAsync(WbsItemDto row)
    {
        if (_confirm is null || !await _confirm.AskAsync($"「{row.ProcNm}」 을(를) 지웁니다.\n되돌릴 수 없습니다."))
        {
            return false;
        }

        try
        {
            _selfChanged.Add(row.WbsId);
            await Api.DeleteAsync(row.WbsId);
            _rows.RemoveAll(w => w.WbsId == row.WbsId);
            Toasts.Show("지웠습니다.");
            return true;
        }
        catch (ApiException ex)
        {
            _selfChanged.Remove(row.WbsId);
            Toasts.Show($"지우지 못했습니다 — {ex.Message}", NoticeTone.Error);
            return false;
        }
    }

    /// <summary>새 개인일정. 프로젝트는 최근에 쓴 것을 앞세운다 — 개인일정도 표 구조상 프로젝트 하나에 매여야 한다.</summary>
    private void OpenNew()
    {
        var start = AppTime.Today.ToDateTime(TimeOnly.MinValue);

        _popup?.OpenNew(new WbsItemDto
        {
            PrjRid = _rows.Select(w => w.PrjRid).LastOrDefault(r => r is not null),
            ScheduleType = "Private",
            PlanSdt = start,
            PlanEdt = start,
            DevUser = string.IsNullOrWhiteSpace(Me.DisplayName) ? Me.Username : Me.DisplayName.Trim(),
        });
    }

    private void OpenEdit(WbsItemDto w) => _popup?.OpenEdit(w);

    /// <summary>다른 곳에서 일정이 바뀌었다. 펴져 있을 때만 다시 읽는다 — 닫힌 서랍은 열 때 읽는다.</summary>
    private void OnFeedChanged(WbsChange change)
    {
        if (DrawerOpen is false) return;

        _ = InvokeAsync(async () =>
        {
            if (_selfChanged.Remove(change.WbsId)) return;

            await ReloadAsync();
            StateHasChanged();
        });
    }

    private static bool Done(WbsItemDto w) => w.WbsState is "COMP" or "DISCARD";

    private static DateOnly? Start(WbsItemDto w) =>
        (w.PlanSdt ?? w.PlanEdt ?? w.DevEdt) is { } d ? DateOnly.FromDateTime(d) : null;

    private static DateOnly? End(WbsItemDto w) =>
        (w.PlanEdt ?? w.PlanSdt ?? w.DevEdt) is { } d ? DateOnly.FromDateTime(d) : null;

    /// <summary>기간 글자. 하루짜리는 시각이 있을 때만 시각을, 여러 날이면 끝 날을 적는다.</summary>
    private static string Span(WbsItemDto w)
    {
        var s = Start(w);
        var e = End(w);

        if (s is null) return string.Empty;

        if (e is null || e == s)
        {
            var t = w.PlanSdt?.TimeOfDay ?? TimeSpan.Zero;
            return t == TimeSpan.Zero ? "종일" : $"{t:hh\\:mm}";
        }

        return $"{s:M.d} ~ {e:M.d} ({e.Value.DayNumber - s.Value.DayNumber + 1}일)";
    }

    /// <summary>요약이 있으면 요약, 없으면 메모 첫 줄.</summary>
    private static string? Note(WbsItemDto w)
    {
        var text = string.IsNullOrWhiteSpace(w.Summary) ? w.Comm : w.Summary;

        if (string.IsNullOrWhiteSpace(text)) return null;

        var line = text.Trim().Split('\n', 2)[0].Trim();
        return line.Length > 80 ? line[..80] + "…" : line;
    }

    private static string DayName(DateOnly d) => "일월화수목금토"[(int)d.DayOfWeek].ToString();

    public async ValueTask DisposeAsync()
    {
        Feed.Changed -= OnFeedChanged;

        if (_module is not null)
        {
            try
            {
                await _module.InvokeVoidAsync("detach", _root);
                await _module.DisposeAsync();
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException)
            {
            }
        }

        _self?.Dispose();
    }
}
