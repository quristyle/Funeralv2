using System.Text.Json.Serialization;
using JSini.Web.Components.Layout;
using JSini.Web.Http;

namespace JSini.Web.ProjMng.Api;

/// <summary>WBS · 일정표 REST 클라이언트. 옛 프로시저 둘(sp_proj_wbs_exec · sp_proj_wbs_moniter)을 대신한다. 등록·수정자는 서버가 채운다.</summary>
public sealed class WbsClient(GatewayClient gateway, WbsChangeFeed feed, CurrentUser me)
{
    private const string Url = "projmng/wbs";

    /// <summary>회로 밖(새 DI 스코프)에서 저장할 때 바꾼 사람을 대신 적는다. 그 스코프의 CurrentUser 는 읽힌 적이 없어 비어 있다.</summary>
    public (string? Login, string? Name)? ActingAs { get; set; }

    /// <summary>목록.</summary>
    /// <param name="prjRid">프로젝트</param>
    /// <param name="compStat"><c>READY</c> · <c>RUNNING</c> · <c>COMP</c> · <c>DISCOMP</c> · <c>DISCARD</c>. 폐기한 줄은 DISCARD 로만 잡힌다</param>
    /// <param name="scheduleTypes">구분(WBS · Public · Private · Event). 여럿이면 값마다 scheduleType= 을 따로 싣는다 — 쉼표로 잇면 구분값에 쉼표가 들어가는 날 갈라진다. 비면 전체.</param>
    /// <param name="from">계획 기간이 이 날 뒤에 걸치는 것만</param>
    /// <param name="to">계획 기간이 이 날 앞에 걸치는 것만</param>
    /// <param name="mine">프로젝트를 안 주었을 때 내가 참여한 프로젝트 전부로 좁힌다</param>
    /// <param name="ct">취소 토큰</param>
    public Task<IReadOnlyList<WbsItemDto>> ListAsync(
        int? prjRid = null, string? compStat = null, IEnumerable<string>? scheduleTypes = null,
        DateTime? from = null, DateTime? to = null, bool mine = false, CancellationToken ct = default)
    {
        var query = new List<string>();

        if (prjRid is not null) query.Add($"prjRid={prjRid}");
        else if (mine) query.Add("mine=true");
        if (!string.IsNullOrWhiteSpace(compStat)) query.Add($"compStat={Uri.EscapeDataString(compStat)}");
        if (from is not null) query.Add($"from={from:yyyy-MM-ddTHH:mm:ss}");
        if (to is not null) query.Add($"to={to:yyyy-MM-ddTHH:mm:ss}");

        foreach (var type in scheduleTypes ?? [])
        {
            if (!string.IsNullOrWhiteSpace(type))
            {
                query.Add($"scheduleType={Uri.EscapeDataString(type)}");
            }
        }

        return gateway.GetListAsync<WbsItemDto>(
            query.Count == 0 ? Url : $"{Url}?{string.Join('&', query)}", ct);
    }

    /// <summary>날짜(DateOnly)로 구간을 넘기는 호출용 오버로드.</summary>
    public Task<IReadOnlyList<WbsItemDto>> ListAsync(
        int? prjRid, string? compStat, IEnumerable<string>? scheduleTypes,
        DateOnly? from, DateOnly? to, bool mine = false, CancellationToken ct = default)
        => ListAsync(
            prjRid, compStat, scheduleTypes,
            from?.ToDateTime(TimeOnly.MinValue),
            to?.ToDateTime(new TimeOnly(23, 59, 59)), mine, ct);

    /// <summary>로그인한 사람의 개인일정(Private). 프로젝트 참여와 무관하고, 누구의 것인지는 서버가 로그인 신원으로 정한다.
    /// 기간 없이 시작일 오름차순으로 한 쪽씩 받는다 — 받은 줄이 <paramref name="limit"/> 보다 적으면 끝이다.</summary>
    public Task<IReadOnlyList<WbsItemDto>> ListPrivateAsync(bool hideDone, int offset, int limit, CancellationToken ct = default)
        => gateway.GetListAsync<WbsItemDto>(
            $"{Url}/private?hideDone={(hideDone ? "true" : "false")}&offset={offset}&limit={limit}", ct);

    /// <summary>로그인한 사람의 대기 중인(완료·폐기 아닌) 개인일정 수. 헤더 아이콘 배지가 쓴다.</summary>
    public async Task<int> CountPrivatePendingAsync(CancellationToken ct = default)
        => (await gateway.GetOneAsync<PrivatePendingCountDto>($"{Url}/private/pending-count", ct))?.Pending ?? 0;

    public async Task<WbsItemDto?> CreateAsync(WbsItemDto item, CancellationToken ct = default)
    {
        var saved = await gateway.PostAsync<WbsItemDto>(Url, item, ct);
        Announce(WbsChangeKind.Created, saved ?? item);
        return saved;
    }

    public async Task<WbsItemDto?> UpdateAsync(WbsItemDto item, CancellationToken ct = default)
    {
        var saved = await gateway.PutAsync<WbsItemDto>($"{Url}/{item.WbsId}", item, ct);
        Announce(WbsChangeKind.Updated, saved ?? item);
        return saved;
    }

    public async Task DeleteAsync(int wbsId, CancellationToken ct = default)
    {
        await gateway.DeleteAsync($"{Url}/{wbsId}", ct);
        Announce(WbsChangeKind.Deleted, new WbsItemDto { WbsId = wbsId });
    }

    private void Announce(WbsChangeKind kind, WbsItemDto item)
    {
        var login = ActingAs?.Login ?? me.Username;
        var name = ActingAs?.Name ?? me.DisplayName ?? login;

        feed.Publish(new WbsChange(kind, item.WbsId, item.PrjRid, item.ProcNm,
            item.PlanSdt, item.PlanEdt, this, login, name));
    }

    /// <summary>진척 집계. 프로젝트 하나를 본다.</summary>
    public Task<WbsSummaryDto?> SummaryAsync(int prjRid, CancellationToken ct = default)
        => gateway.GetOneAsync<WbsSummaryDto>($"{Url}/summary?prjRid={prjRid}", ct);

    /// <summary>선택한 프로젝트의 시작일·종료일을 기준으로 기본 WBS 구성을 추가한다.</summary>
    public async Task<WbsDefaultStructureResultDto?> CreateDefaultStructureAsync(
        int prjRid, CancellationToken ct = default)
    {
        var result = await gateway.PostAsync<WbsDefaultStructureResultDto>(
            $"{Url}/default-structure", new { prjRid }, ct);

        if (result is not null)
        {
            Announce(WbsChangeKind.Created, new WbsItemDto
            {
                PrjRid = prjRid,
                ProcNm = $"기본 WBS 구조 ({result.CreatedCount}건)",
            });
        }

        return result;
    }
}

/// <summary>WBS 한 줄. 일정표와 <b>같은 표</b>다 — <see cref="ScheduleType"/> 로 갈린다.</summary>
public sealed class WbsItemDto
{
    public int WbsId { get; set; }
    public int? PrjRid { get; set; }

    /// <summary>프로젝트 이름(별칭이 있으면 별칭). 개인일정 목록만 채운다 — 저장할 때 서버는 이 칸을 안 본다.</summary>
    public string? PrjName { get; set; }

    /// <summary>사람이 붙인 공정 번호. 목록 정렬의 첫 열쇠다.</summary>
    public string? ProcId { get; set; }

    public string? Gb1 { get; set; }
    public string? Gb2 { get; set; }
    public string? ProcNm { get; set; }
    public string? ProcTp { get; set; }
    public string? ProcLvl { get; set; }

    public string? BuildUser { get; set; }
    public string? BuildStatus { get; set; }
    public string? DevUser { get; set; }
    public string? ReqUser { get; set; }

    public DateTime? PlanSdt { get; set; }
    public DateTime? PlanEdt { get; set; }
    public DateTime? DevSdt { get; set; }
    public DateTime? DevEdt { get; set; }

    public string? DevChk { get; set; }
    public string? BuildChk { get; set; }
    public DateOnly? BuildChkDt { get; set; }

    public string? QcUser { get; set; }
    public string? QcChk { get; set; }
    public DateOnly? QcChkDt { get; set; }

    public string? CreUser { get; set; }
    public DateOnly? CreDt { get; set; }
    public string? ModUser { get; set; }
    public DateOnly? ModDt { get; set; }

    public string? Comm { get; set; }

    /// <summary>일정 요약. 일정 메모 화면이 채운다. null 로 보내면 서버가 저장된 값을 그대로 둔다.</summary>
    public string? Summary { get; set; }

    /// <summary>일정 메모 화면에서 적은 본문 원문. null 이면 그대로 둔다.</summary>
    public string? BodyText { get; set; }

    /// <summary><c>WBS</c> 또는 <c>SCHEDULE</c>.</summary>
    public string? ScheduleType { get; set; }

    /// <summary>
    /// 추가대상 — 공통코드 <see cref="AddTargets.CodeId"/>(ADD · CHANGE · MOVE · ISSUE · NOTICE · REQUEST · DINNER · VACATION · OUTING · UNDESIGNED · OVERTIME).
    /// null 로 보내면 서버가 저장된 값을 그대로 두고, 빈 글자면 지운다.
    /// </summary>
    public string? AddTarget { get; set; }

    /// <summary>폐기했나. null 로 보내면 서버가 그대로 두고, 참이면 폐기 시각을 찍고, 거짓이면 지운다.</summary>
    public bool? Discarded { get; set; }

    /// <summary>계획 기간(일). <b>읽기 전용</b> — 서버가 센다.</summary>
    public int? PlanGap { get; set; }

    /// <summary>
    /// 계획 기간(시간). 일정표의 「기간」 칸이 쓴다 — 하루를 24시간으로 센다.
    /// 시각이 없는 줄(둘 다 자정)은 종일 일정이라 걸친 날 수 × 24, 시각이 있으면
    /// 시작에서 종료까지의 실제 시간이다. 한쪽만 적힌 줄은 그날 하루로 본다.
    /// 서버로 보내지 않는다.
    /// </summary>
    [JsonIgnore]
    public double? PlanHours
    {
        get
        {
            if (PlanSdt is null && PlanEdt is null) return null;

            var start = PlanSdt ?? PlanEdt!.Value;
            var end = PlanEdt ?? start;
            if (end < start) end = start;

            return start.TimeOfDay == TimeSpan.Zero && end.TimeOfDay == TimeSpan.Zero
                ? ((end.Date - start.Date).Days + 1) * 24d
                : (end - start).TotalHours;
        }
    }

    /// <summary>
    /// 진행 상태(<c>READY</c> · <c>RUNNING</c> · <c>COMP</c> · <c>DISCARD</c>). <b>읽기 전용</b> —
    /// 폐기 시각이 있으면 폐기, 아니면 개발 시작·종료일로 정해진다.
    /// </summary>
    public string? WbsState { get; set; }

    /// <summary>화면에 보여 줄 상태 이름.</summary>
    public string StateName => WbsState switch
    {
        "DISCARD" => "폐기",
        "COMP" => "완료",
        "RUNNING" => "진행",
        "READY" => "대기",
        _ => string.Empty,
    };

    /// <summary>상태 딱지의 CSS 클래스. 화면이 아니라 여기 둔다 — WBS 와 일정표가 같은 표를 보므로 같은 색이어야 한다.</summary>
    public string StateClass => WbsState switch
    {
        "COMP" => "jsini-badge--on",
        "RUNNING" => "jsini-badge--warn",
        "DISCARD" => "jsini-badge--off pm-badge--discard",
        _ => "jsini-badge--off",
    };
}

/// <summary>일정의 추가대상. 목록의 정본은 공통코드이고, 이름은 메일처럼 코드를 못 읽는 자리에서 쓴다.</summary>
public static class AddTargets
{
    public const string CodeId = "ADD_TARGET";

    public static string? Name(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "ADD" => "추가",
        "CHANGE" => "변경",
        "MOVE" => "이동",
        "ISSUE" => "이슈",
        "NOTICE" => "공지",
        "REQUEST" => "요구",
        "DINNER" => "회식",
        "VACATION" => "휴가",
        "OUTING" => "외출",
        "UNDESIGNED" => "미설계",
        "OVERTIME" => "야근",
        _ => code.Trim(),
    };
}

/// <summary>프로젝트 하나의 진척 집계.</summary>
public sealed class PrivatePendingCountDto
{
    public int Pending { get; set; }
}

public sealed class WbsSummaryDto
{
    public int TotalTaskCount { get; set; }

    public int CompletedTaskCount { get; set; }
    public decimal CompletedTaskPct { get; set; }

    /// <summary>완료 + 진행 중.</summary>
    public int CompAndIngCnt { get; set; }

    public int CompletedWithinPlanCount { get; set; }
    public decimal CompletedWithinPlanPct { get; set; }

    /// <summary>계획 종료일이 지났는데 아직 안 끝난 건수.</summary>
    public int DelayedTaskCount { get; set; }
    public decimal DelayedTaskPct { get; set; }

    public int InProgressTaskCount { get; set; }
    public decimal InProgressTaskPct { get; set; }

    public int NotStartedYetTaskCount { get; set; }
    public decimal NotStartedYetPct { get; set; }

    public int PlannedsUntilNowCount { get; set; }
    public decimal PlannedsUntilNowPct { get; set; }

    public int PlannedUntilNowCount { get; set; }
    public decimal PlannedUntilNowPct { get; set; }
}

/// <summary>기본 WBS 구조 생성 결과.</summary>
public sealed class WbsDefaultStructureResultDto
{
    public int CreatedCount { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}
