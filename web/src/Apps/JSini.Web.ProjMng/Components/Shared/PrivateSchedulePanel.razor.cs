using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using JSini.Web.ProjMng.Api;

namespace JSini.Web.ProjMng.Components.Shared;

public sealed partial class PrivateSchedulePanel : IDisposable
{
    [Inject] private WbsClient Api { get; set; } = default!;
    [Inject] private WbsChangeFeed Feed { get; set; } = default!;
    [Inject] private CurrentUser Me { get; set; } = default!;

    /// <summary>권한을 따질 일정표 경로. 서랍 안에서 「지금 화면」은 사람이 보던 남의 화면이다.</summary>
    internal const string SchedulerPath = "/projmng/proj/scheduler";

    /// <summary>서랍이 펴져 있나. 거짓 → 참으로 갈리는 순간 다시 읽는다 — 서랍은 닫아도 이 부품을 안 지운다.</summary>
    [CascadingParameter(Name = PrivateScheduleReveal.OpenCascade)]
    private bool? DrawerOpen { get; set; }

    private bool? _shown;
    private DateOnly _month = FirstOfMonth(AppTime.Today);
    private IReadOnlyList<WbsItemDto> _rows = [];
    private bool _loading;
    private bool _hideDone;
    private string? _error;
    private ScheduleEditPopup? _popup;
    private int _generation;

    private sealed record DayGroup(DateOnly Day, IReadOnlyList<WbsItemDto> Items);

    /// <summary>시작일 기준으로 날짜마다 묶는다. 앞달에서 걸쳐 온 일정은 이 달 첫날에 선다.</summary>
    private IReadOnlyList<DayGroup> Groups =>
    [
        .. _rows
            .Where(w => !_hideDone || !Done(w))
            .GroupBy(w => Max(Start(w) ?? _month, _month))
            .OrderBy(g => g.Key)
            .Select(g => new DayGroup(g.Key, [.. g.OrderBy(w => w.PlanSdt).ThenBy(w => w.ProcNm, StringComparer.Ordinal)])),
    ];

    protected override async Task OnInitializedAsync()
    {
        Feed.Changed += OnFeedChanged;
        _shown = DrawerOpen is not false;
        await LoadAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        var shown = DrawerOpen is not false;

        if (_shown == false && shown)
        {
            _shown = shown;
            await LoadAsync();
            return;
        }

        _shown = shown;
    }

    private async Task LoadAsync()
    {
        var gen = ++_generation;
        _loading = true;
        _error = null;

        try
        {
            var rows = await Api.ListPrivateAsync(_month, _month.AddMonths(1).AddDays(-1));

            if (gen != _generation) return;
            _rows = rows;
        }
        catch (ApiException ex)
        {
            if (gen != _generation) return;
            _rows = [];
            _error = $"개인일정을 읽지 못했습니다 — {ex.Message}";
        }
        finally
        {
            if (gen == _generation) _loading = false;
        }
    }

    private Task MoveAsync(int months)
    {
        _month = _month.AddMonths(months);
        return LoadAsync();
    }

    private Task ThisMonthAsync()
    {
        _month = FirstOfMonth(AppTime.Today);
        return LoadAsync();
    }

    /// <summary>새 개인일정. 프로젝트는 최근에 쓴 것을 앞세운다 — 개인일정도 표 구조상 프로젝트 하나에 매여야 한다.</summary>
    private void OpenNew(DateOnly? day)
    {
        var start = day ?? (_month == FirstOfMonth(AppTime.Today) ? AppTime.Today : _month);

        _popup?.OpenNew(new WbsItemDto
        {
            PrjRid = _rows.Select(w => w.PrjRid).LastOrDefault(r => r is not null),
            ScheduleType = "Private",
            PlanSdt = start.ToDateTime(TimeOnly.MinValue),
            PlanEdt = start.ToDateTime(TimeOnly.MinValue),
            DevUser = string.IsNullOrWhiteSpace(Me.DisplayName) ? Me.Username : Me.DisplayName.Trim(),
        });
    }

    private void OpenEdit(WbsItemDto w) => _popup?.OpenEdit(w);

    /// <summary>다른 회로에서 일정이 바뀌었다. 펴져 있을 때만 다시 읽는다 — 닫힌 서랍은 열 때 읽는다.</summary>
    private void OnFeedChanged(WbsChange change)
    {
        if (DrawerOpen is false) return;

        _ = InvokeAsync(async () =>
        {
            await LoadAsync();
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

    private static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    public void Dispose() => Feed.Changed -= OnFeedChanged;
}
