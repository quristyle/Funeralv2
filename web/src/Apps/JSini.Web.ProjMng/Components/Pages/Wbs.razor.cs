using DevExpress.Blazor;
using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using JSini.Web.ProjMng.Api;

namespace JSini.Web.ProjMng.Components.Pages;

public partial class Wbs
{
    [Inject] private WbsClient Api { get; set; } = default!;

    /// <summary>접힌 조회줄에 적을 지금 조건(<c>CommSch.MobileSummary</c>).</summary>
    private string ConditionSummary => SchSummary.Of(_projectName, _completeStateName);

    /// <summary>고른 프로젝트의 이름. 코드만 들고, 목록은 CodeSelect 가 쥐고 있다.</summary>
    private string? _projectName;

    /// <summary>고른 진행 상태의 이름.</summary>
    private string? _completeStateName;

    /// <summary>이 화면이 다루는 일정 종류. 일정표와 표를 나누는 유일한 값이다.</summary>
    private const string Kind = "WBS";

    private IReadOnlyList<WbsItemDto> _rows = [];

    private string? _projectCode;
    private string? _completeState;
    private ConfirmDialog? _confirm;
    private bool _creatingDefault;

    private int? ProjectRid => int.TryParse(_projectCode, out var rid) ? rid : null;

    private bool CanCreateDefault => ProjectRid is not null && !Loading && !_creatingDefault;

    private string Hint => $"{_rows.Count(w => w.WbsState == "COMP")} / {_rows.Count}건 완료";

    // 화면을 열 때 여기서 조회하지 않는다 — 프로젝트 고르개가 첫 항목을 고르며 조회를 건다. 둘 다 하면 늦게 돌아온 쪽이 남아 목록이 전체로 보인다.

    private Task SearchAsync() => LoadAsync(async () =>
    {
        _rows = await Api.ListAsync(ProjectRid, _completeState, [Kind]);
        return _rows.Count;
    }, "일감이 없습니다.", "WBS 를 읽지 못했습니다");

    /// <summary>새 일감은 고른 프로젝트와 이 화면의 종류에 붙는다 — 안 붙이면 저장은 되는데 어느 프로젝트 것인지 몰라 목록에서 사라진다.</summary>
    private void FillNew(WbsItemDto w)
    {
        w.PrjRid = ProjectRid;
        w.ScheduleType = Kind;
    }

    private async Task SaveAsync((WbsItemDto Item, bool IsNew) e)
    {
        if (e.IsNew)
        {
            await Api.CreateAsync(e.Item);
        }
        else
        {
            await Api.UpdateAsync(e.Item);
        }
    }

    private Task DeleteAsync(WbsItemDto w) => Api.DeleteAsync(w.WbsId);

    /// <summary>선택한 프로젝트의 시작일·종료일을 기준으로 기본 WBS 구성을 추가한다. 기존 항목은 유지한다.</summary>
    private async Task CreateDefaultStructureAsync()
    {
        if (ProjectRid is not int prjRid || _creatingDefault)
        {
            return;
        }

        var projectLabel = string.IsNullOrWhiteSpace(_projectName) ? "선택한 프로젝트" : $"「{_projectName}」";
        var message = _rows.Count > 0
            ? $"{projectLabel}에 기본 WBS 구조(56건)를 추가합니다.\n기존 항목({_rows.Count}건)은 유지됩니다.\n진행하시겠습니까?"
            : $"{projectLabel}에 기본 WBS 구조(56건)를 생성합니다.\n진행하시겠습니까?";

        if (_confirm is not null
            && !await _confirm.AskAsync(message, "기본구조 만들기", "만들기", ButtonRenderStyle.Primary))
        {
            return;
        }

        _creatingDefault = true;

        try
        {
            var result = await Api.CreateDefaultStructureAsync(prjRid);

            if (result is not null)
            {
                Say($"기본 WBS {result.CreatedCount}건을 추가했습니다 ({result.StartDate:yyyy-MM-dd} ~ {result.EndDate:yyyy-MM-dd}).");
            }
            else
            {
                Say("기본 WBS 구조를 추가했습니다.");
            }

            await SearchAsync();
        }
        catch (ApiException ex)
        {
            Say($"기본 WBS 구조를 만들지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _creatingDefault = false;
        }
    }
}
