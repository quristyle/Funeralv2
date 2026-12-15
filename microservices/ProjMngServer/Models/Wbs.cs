namespace ProjMngServer.Models;

/// <summary>WBS 한 줄. 일정표와 <b>같은 표</b>다 — <see cref="ScheduleType"/> 하나로 갈린다.</summary>
public sealed class WbsItem {

  /// <summary>일감 번호. 표 전체에서 하나다(프로젝트 안에서가 아니다).</summary>
  public int WbsId { get; set; }

  public int? PrjRid { get; set; }

  /// <summary>프로젝트 이름(별칭이 있으면 별칭). <b>읽기 전용</b> — 개인일정 목록만 채운다.</summary>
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

  /// <summary>일정 요약. 일정 메모 화면이 채운다. null 로 보내면 저장된 값을 그대로 둔다 — 이 칸을 모르는 화면이 지우지 않게.</summary>
  public string? Summary { get; set; }

  /// <summary>일정 메모 화면에서 적은 본문 원문. null 이면 그대로 둔다(Summary 와 같다).</summary>
  public string? BodyText { get; set; }

  /// <summary>공통코드 SCHEDULE_TYPE(<c>WBS</c> · <c>Private</c> · <c>Public</c> · <c>Event</c>). WBS 화면과 일정표를 가르는 값이다.</summary>
  public string? ScheduleType { get; set; }

  /// <summary>추가대상 — 공통코드 ADD_TARGET(ADD · CHANGE · MOVE · ISSUE · NOTICE · REQUEST · DINNER · VACATION · OUTING · UNDESIGNED · OVERTIME). null 이면 저장된 값을 그대로 두고, 빈 글자면 지운다.</summary>
  public string? AddTarget { get; set; }

  /// <summary>폐기했나(discard_dt 유무). 저장 때 null 이면 그대로 두고, 참이면 폐기 시각을 찍고, 거짓이면 지운다.</summary>
  public bool? Discarded { get; set; }

  /// <summary>계획 기간(일). <b>읽기 전용</b> — 서버가 센다.</summary>
  public int? PlanGap { get; set; }

  /// <summary>
  /// 진행 상태(<c>READY</c> · <c>RUNNING</c> · <c>COMP</c> · <c>DISCARD</c>). <b>읽기 전용</b>.
  /// 폐기 시각이 있으면 폐기, 아니면 개발 시작·종료일로 정해진다.
  /// </summary>
  public string? WbsState { get; set; }
}

/// <summary>프로젝트 하나의 WBS 진척 집계. 모니터링 화면의 타일과 차트가 읽는다.</summary>
public sealed class WbsSummary {

  public int TotalTaskCount { get; set; }

  public int CompletedTaskCount { get; set; }
  public decimal CompletedTaskPct { get; set; }

  /// <summary>완료 + 진행 중.</summary>
  public int CompAndIngCnt { get; set; }

  /// <summary>계획 종료일 안에 끝낸 건수.</summary>
  public int CompletedWithinPlanCount { get; set; }
  public decimal CompletedWithinPlanPct { get; set; }

  /// <summary>계획 종료일이 지났는데 아직 안 끝난 건수.</summary>
  public int DelayedTaskCount { get; set; }
  public decimal DelayedTaskPct { get; set; }

  public int InProgressTaskCount { get; set; }
  public decimal InProgressTaskPct { get; set; }

  public int NotStartedYetTaskCount { get; set; }
  public decimal NotStartedYetPct { get; set; }

  /// <summary>오늘까지 <b>시작</b>하기로 했던 전체 건수.</summary>
  public int PlannedsUntilNowCount { get; set; }
  public decimal PlannedsUntilNowPct { get; set; }

  /// <summary>오늘까지 <b>끝내기로</b> 했던 전체 건수.</summary>
  public int PlannedUntilNowCount { get; set; }
  public decimal PlannedUntilNowPct { get; set; }
}

/// <summary>기본 WBS 구조 생성 요청.</summary>
public sealed class CreateDefaultWbsRequest {
  public int? PrjRid { get; set; }
}

/// <summary>기본 WBS 구조 생성 결과.</summary>
public sealed class WbsDefaultStructureResult {
  public int CreatedCount { get; set; }
  public DateOnly StartDate { get; set; }
  public DateOnly EndDate { get; set; }
}
