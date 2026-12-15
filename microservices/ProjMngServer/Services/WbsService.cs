using Dapper;
using JSini.Shared.Infrastructure.Time;
using Npgsql;
using ProjMngServer.Models;

namespace ProjMngServer.Services;

/// <summary>
/// WBS · 일정표. sp_proj_wbs_exec · sp_proj_wbs_moniter 프로시저를 대신한다. 두 화면이 같은 표를 본다 — schedule_type 이 WBS 면 산출물 단위, 그 밖(Private · Public · Event)이면 날짜 단위다.
/// 조회는 표를 고치지 않고(빈 날짜는 읽을 때만 COALESCE 로 메운다), 수정은 고친 사람을 남기며, 담당이 비어도 기본값으로 저장한다.
/// </summary>
public sealed class WbsService(IConfiguration configuration) {

  private readonly string _connectionString =
      configuration.GetConnectionString("jsini")
      ?? throw new InvalidOperationException("ConnectionStrings:jsini 가 없습니다.");

  /// <summary>
  /// 표를 고치지 않는다 — 계획 날짜가 비어 있으면 개발 종료일로 보고 읽을 때만 메운다.
  /// </summary>
  private const string Dates = """
      COALESCE(a.plan_sdt, a.dev_edt) AS PlanSdt,
      COALESCE(a.plan_edt, a.dev_edt) AS PlanEdt,
      COALESCE(a.dev_sdt,  a.dev_edt) AS DevSdt
      """;

  private const string Columns = $"""
      a.wbs_id       AS WbsId,
      a.prj_rid      AS PrjRid,
      a.proc_id      AS ProcId,
      a.gb1          AS Gb1,
      a.gb2          AS Gb2,
      a.proc_nm      AS ProcNm,
      a.proc_tp      AS ProcTp,
      a.proc_lvl     AS ProcLvl,
      a.build_user   AS BuildUser,
      a.build_status AS BuildStatus,
      a.dev_user     AS DevUser,
      a.req_user     AS ReqUser,
      {Dates},
      a.dev_edt      AS DevEdt,
      a.dev_chk      AS DevChk,
      a.build_chk    AS BuildChk,
      a.build_chk_dt AS BuildChkDt,
      a.qc_user      AS QcUser,
      a.qc_chk       AS QcChk,
      a.qc_chk_dt    AS QcChkDt,
      a.cre_user     AS CreUser,
      a.cre_dt       AS CreDt,
      a.mod_user     AS ModUser,
      a.mod_dt       AS ModDt,
      a.comm         AS Comm,
      a.summary      AS Summary,
      a.body_text    AS BodyText,
      a.schedule_type AS ScheduleType,
      a.add_target   AS AddTarget,
      (a.discard_dt IS NOT NULL) AS Discarded,
      (COALESCE(a.plan_edt, a.dev_edt)::date - COALESCE(a.plan_sdt, a.dev_edt)::date) + 1 AS PlanGap,
      CASE WHEN a.discard_dt IS NOT NULL                THEN 'DISCARD'
           WHEN COALESCE(a.dev_sdt, a.dev_edt) IS NULL THEN 'READY'
           WHEN a.dev_edt IS NULL                      THEN 'RUNNING'
           ELSE 'COMP'
      END AS WbsState
      """;

  /// <summary>
  /// 목록을 읽는다.
  /// </summary>
  /// <param name="prjRid">프로젝트. 이 화면들은 프로젝트 없이 보지 않는다.</param>
  /// <param name="compStat">진행 상태로 좁힌다(READY · RUNNING · COMP · DISCOMP — 아직 안 끝난 것 전부 · DISCARD). 폐기한 줄은 DISCARD 로만 잡힌다.</param>
  /// <param name="scheduleTypes">구분으로 좁힌다. 여럿을 받고 비어 있으면 가리지 않는다.</param>
  /// <param name="from">계획 기간이 이 날 뒤에 걸치는 것만.</param>
  /// <param name="to">계획 기간이 이 날 앞에 걸치는 것만.</param>
  /// <param name="memberId">프로젝트를 안 골랐을 때 이 사람이 참여한 프로젝트로 좁힌다.</param>
  /// <param name="ct">취소 토큰</param>
  public async Task<IReadOnlyList<WbsItem>> ListAsync(
      int? prjRid = null, string? compStat = null,
      IReadOnlyCollection<string>? scheduleTypes = null,
      DateTime? from = null, DateTime? to = null, string? memberId = null,
      CancellationToken ct = default) {

    await using var db = new NpgsqlConnection(_connectionString);

    // 빈 글자는 걸러 낸다. 하나라도 섞이면 없는 구분을 찾느라 목록이 통째로 빈다.
    var types = scheduleTypes
        ?.Where(t => !string.IsNullOrWhiteSpace(t))
        .Distinct(StringComparer.Ordinal)
        .ToArray() ?? [];

    var parameters = new DynamicParameters(new {
      prjRid,
      compStat = compStat ?? string.Empty,
      from,
      to,
    });

    // **고른 것이 없으면 조건줄을 아예 안 붙인다.** 빈 목록을 넘기면 Dapper 가
    // 형을 알 수 없는 파라미터를 만들고 Npgsql 이 그 자리에서 던진다.
    var typeFilter = string.Empty;

    // 프로젝트를 안 고르고 사람을 주면 그 사람이 참여한 프로젝트 전부다 — projlist 와 같은 자.
    var memberFilter = string.Empty;

    if (prjRid is null && !string.IsNullOrWhiteSpace(memberId)) {
      memberFilter = """
          AND a.prj_rid IN (SELECT prj_rid FROM projmng.dev_proj_user_map
                             WHERE user_id = @memberId)
          """;
      parameters.Add("memberId", memberId);
    }

    if (types.Length > 0) {
      // IN @scheduleTypes 로 쓰면 안 된다 — DynamicParameters.Add 로 넣은 배열은 펼쳐지지 않아 PostgreSQL 이 문법 오류를 낸다. 배열 하나를 받는 = ANY(…) 를 쓴다(Npgsql 이 string[] 을 text[] 로 보낸다).
      typeFilter = "AND a.schedule_type = ANY(@scheduleTypes)";
      parameters.Add("scheduleTypes", types);
    }

    var rows = await db.QueryAsync<WbsItem>(new CommandDefinition($"""
        SELECT {Columns}
          FROM projmng.dev_wbs a
         WHERE (@prjRid::int IS NULL OR a.prj_rid = @prjRid)
           {typeFilter}
           {memberFilter}
           AND (@compStat = ''
                OR (@compStat = 'DISCARD' AND a.discard_dt IS NOT NULL)
                OR (@compStat <> 'DISCARD' AND a.discard_dt IS NULL AND (
                   (@compStat = 'READY'
                    AND COALESCE(a.plan_sdt, a.dev_edt) IS NOT NULL
                    AND COALESCE(a.plan_edt, a.dev_edt) IS NOT NULL
                    AND COALESCE(a.dev_sdt,  a.dev_edt) IS NULL)
                OR (@compStat = 'RUNNING'
                    AND COALESCE(a.plan_sdt, a.dev_edt) IS NOT NULL
                    AND COALESCE(a.plan_edt, a.dev_edt) IS NOT NULL
                    AND COALESCE(a.dev_sdt,  a.dev_edt) IS NOT NULL
                    AND a.dev_edt IS NULL)
                OR (@compStat = 'DISCOMP'
                    AND COALESCE(a.plan_sdt, a.dev_edt) IS NOT NULL
                    AND COALESCE(a.plan_edt, a.dev_edt) IS NOT NULL
                    AND a.dev_edt IS NULL)
                OR (@compStat = 'COMP'
                    AND COALESCE(a.plan_sdt, a.dev_edt) IS NOT NULL
                    AND COALESCE(a.plan_edt, a.dev_edt) IS NOT NULL
                    AND a.dev_edt IS NOT NULL))))
           -- 기간은 **겹침**으로 본다. 시작일만 보면 걸쳐 있는 긴 일감이
           -- 그 주에서 사라진다 — 그것이 일정표에서 제일 보고 싶은 줄이다.
           -- 한쪽만 적힌 줄은 그날 하루로 본다(화면의 Span 과 같은 자). 날짜가 하나도
           -- 없는 줄은 구간을 준 조회에서 뺀다 — 넣으면 어느 날을 골라도 그 줄들이
           -- 통째로 따라와 「고른 날」이 아니라 「전체 일정」을 읽게 된다.
           AND (@from::timestamptz IS NULL
                OR COALESCE(a.plan_edt, a.plan_sdt, a.dev_edt) >= @from)
           AND (@to::timestamptz   IS NULL
                OR COALESCE(a.plan_sdt, a.plan_edt, a.dev_edt) <= @to)
         ORDER BY a.proc_id, a.gb1, a.gb2, a.proc_tp, a.proc_nm, a.wbs_id
        """,
        parameters,
        cancellationToken: ct));

    return [.. rows];
  }

  /// <summary>부르는 사람의 개인일정(<c>Private</c>). 프로젝트 참여와 무관하다 — 등록자가 나이거나 담당자가 내 아이디·이름인 줄이다(담당자 칸에는 이름이 들어가는 일이 잦다).</summary>
  public async Task<IReadOnlyList<WbsItem>> ListPrivateAsync(
      string userId, string? userName, bool hideDone, int offset, int limit, CancellationToken ct = default) {

    await using var db = new NpgsqlConnection(_connectionString);

    // 완료·폐기 판정은 Columns 의 WbsState 와 같다 — 폐기 표시가 없고 개발 종료일이 비어야 「아직」이다.
    var rows = await db.QueryAsync<WbsItem>(new CommandDefinition($"""
        SELECT {Columns},
               COALESCE(NULLIF(p.prj_nick, ''), p.prj_name) AS PrjName
          FROM projmng.dev_wbs a
          LEFT JOIN projmng.dev_proj p ON p.prj_rid = a.prj_rid
         WHERE a.schedule_type = 'Private'
           AND (a.cre_user = @userId
                OR a.dev_user = @userId
                OR (@userName <> '' AND a.dev_user = @userName))
           AND (NOT @hideDone OR (a.discard_dt IS NULL AND a.dev_edt IS NULL))
         ORDER BY COALESCE(a.plan_sdt, a.plan_edt, a.dev_edt) NULLS LAST, a.wbs_id
         OFFSET @offset LIMIT @limit
        """,
        new { userId, userName = userName ?? string.Empty, hideDone, offset = Math.Max(0, offset), limit = Math.Clamp(limit, 1, 200) },
        cancellationToken: ct));

    return [.. rows];
  }

  /// <summary>부르는 사람의 대기 중인 개인일정 수(완료·폐기가 아닌 것). 헤더 「내 개인일정」 아이콘의 배지다 — 걸름은 <see cref="ListPrivateAsync"/> 의 hideDone 과 같아야 서랍을 열었을 때 숫자와 줄 수가 맞는다.</summary>
  public async Task<int> CountPrivatePendingAsync(string userId, string? userName, CancellationToken ct = default) {
    await using var db = new NpgsqlConnection(_connectionString);

    return await db.ExecuteScalarAsync<int>(new CommandDefinition("""
        SELECT COUNT(*)::int
          FROM projmng.dev_wbs a
         WHERE a.schedule_type = 'Private'
           AND (a.cre_user = @userId
                OR a.dev_user = @userId
                OR (@userName <> '' AND a.dev_user = @userName))
           AND a.discard_dt IS NULL AND a.dev_edt IS NULL
        """,
        new { userId, userName = userName ?? string.Empty },
        cancellationToken: ct));
  }

  /// <summary>한 건을 읽는다.</summary>
  public async Task<WbsItem?> GetAsync(int wbsId, CancellationToken ct = default) {
    await using var db = new NpgsqlConnection(_connectionString);

    return await db.QuerySingleOrDefaultAsync<WbsItem>(new CommandDefinition($"""
        SELECT {Columns} FROM projmng.dev_wbs a WHERE a.wbs_id = @wbsId
        """, new { wbsId }, cancellationToken: ct));
  }

  /// <summary>
  /// 새로 넣는다.
  /// 계획 날짜를 안 주면 개발 날짜로, 그것도 없으면 오늘로 메운다 — 계획이 빈 줄은 어떤 집계에도 안 잡힌다.
  /// </summary>
  public async Task<WbsItem?> CreateAsync(WbsItem item, string userId, CancellationToken ct = default) {
    await using var db = new NpgsqlConnection(_connectionString);

    var id = await db.ExecuteScalarAsync<int>(new CommandDefinition("""
        INSERT INTO projmng.dev_wbs
             ( prj_rid, wbs_id, proc_id, gb1, gb2, proc_nm, proc_tp, proc_lvl,
               build_user, build_status, dev_user, req_user,
               plan_sdt, plan_edt, dev_sdt, dev_edt,
               qc_user, cre_user, cre_dt, mod_user, mod_dt, schedule_type, comm,
               summary, body_text, add_target, discard_dt )
        SELECT @PrjRid, COALESCE(MAX(wbs_id), 0) + 1,
               @ProcId, @Gb1, @Gb2, @ProcNm, @ProcTp, @ProcLvl,
               @BuildUser, @BuildStatus, COALESCE(@DevUser, ''), @ReqUser,
               COALESCE(@PlanSdt, @DevSdt, now()),
               COALESCE(@PlanEdt, @DevEdt, now()),
               @DevSdt, @DevEdt,
               @QcUser, @userId, now(), @userId, now(),
               COALESCE(@ScheduleType, 'WBS'), @Comm,
               @Summary, @BodyText, NULLIF(@AddTarget, ''),
               CASE WHEN @Discarded THEN now() END
          FROM projmng.dev_wbs
        RETURNING wbs_id
        """,
        new {
          item.PrjRid, item.ProcId, item.Gb1, item.Gb2, item.ProcNm, item.ProcTp, item.ProcLvl,
          item.BuildUser, item.BuildStatus, item.DevUser, item.ReqUser,
          item.PlanSdt, item.PlanEdt, item.DevSdt, item.DevEdt,
          item.QcUser, item.ScheduleType, item.Comm, item.Summary, item.BodyText, item.AddTarget,
          item.Discarded,
          userId,
        },
        cancellationToken: ct));

    return await GetAsync(id, ct);
  }

  /// <summary>
  /// 고친 사람(mod_user)을 함께 남긴다.
  /// </summary>
  public async Task<WbsItem?> UpdateAsync(WbsItem item, string userId, CancellationToken ct = default) {
    await using var db = new NpgsqlConnection(_connectionString);

    await db.ExecuteAsync(new CommandDefinition("""
        UPDATE projmng.dev_wbs
           SET prj_rid       = @PrjRid,
               proc_id       = @ProcId,
               gb1           = @Gb1,
               gb2           = @Gb2,
               proc_nm       = @ProcNm,
               proc_tp       = @ProcTp,
               proc_lvl      = @ProcLvl,
               build_user    = @BuildUser,
               build_status  = @BuildStatus,
               dev_user      = COALESCE(@DevUser, ''),
               req_user      = @ReqUser,
               dev_sdt       = @DevSdt,
               dev_edt       = @DevEdt,
               plan_sdt      = COALESCE(@PlanSdt, @DevSdt, @DevEdt, now()),
               plan_edt      = COALESCE(@PlanEdt, @DevEdt, now()),
               qc_user       = @QcUser,
               schedule_type = COALESCE(@ScheduleType, 'WBS'),
               comm          = @Comm,
               summary       = COALESCE(@Summary, summary),
               body_text     = COALESCE(@BodyText, body_text),
               add_target    = NULLIF(COALESCE(@AddTarget, add_target), ''),
               discard_dt    = CASE WHEN @Discarded IS NULL THEN discard_dt
                                    WHEN @Discarded THEN COALESCE(discard_dt, now())
                                    ELSE NULL END,
               mod_user      = @userId,
               mod_dt        = now()
         WHERE wbs_id = @WbsId
        """,
        new {
          item.WbsId, item.PrjRid, item.ProcId, item.Gb1, item.Gb2, item.ProcNm,
          item.ProcTp, item.ProcLvl, item.BuildUser, item.BuildStatus, item.DevUser, item.ReqUser,
          item.PlanSdt, item.PlanEdt, item.DevSdt, item.DevEdt,
          item.QcUser, item.ScheduleType, item.Comm, item.Summary, item.BodyText, item.AddTarget,
          item.Discarded,
          userId,
        },
        cancellationToken: ct));

    return await GetAsync(item.WbsId, ct);
  }

  /// <summary>지운다.</summary>
  public async Task<bool> DeleteAsync(int wbsId, CancellationToken ct = default) {
    await using var db = new NpgsqlConnection(_connectionString);

    var rows = await db.ExecuteAsync(new CommandDefinition(
        "DELETE FROM projmng.dev_wbs WHERE wbs_id = @wbsId",
        new { wbsId }, cancellationToken: ct));

    return rows > 0;
  }

  /// <summary>
  /// 진척 집계. 프로시저의 셈법을 그대로 옮겼다.
  /// 세는 기준은 바꾸지 않았다. 비율의 분모는 전체 건수라 진행·미시작·지연을 더해도 100 이 되지 않는다 — 화면 숫자와 묶여 있다.
  /// </summary>
  public async Task<WbsSummary> SummaryAsync(int prjRid, CancellationToken ct = default) {
    await using var db = new NpgsqlConnection(_connectionString);

    var summary = await db.QuerySingleOrDefaultAsync<WbsSummary>(new CommandDefinition("""
        WITH base AS (
            SELECT * FROM projmng.dev_wbs WHERE prj_rid = @prjRid
        ),
        counts AS (
            SELECT
                COUNT(*)::decimal AS total_task_count,
                COUNT(*) FILTER (WHERE dev_edt IS NOT NULL) AS completed_task_count,
                COUNT(*) FILTER (WHERE dev_edt IS NOT NULL
                                   AND dev_edt <= plan_edt) AS completed_within_plan_count,
                COUNT(*) FILTER (WHERE dev_edt IS NULL
                                   AND plan_edt < projmng.today_kst()) AS delayed_task_count,
                COUNT(*) FILTER (WHERE dev_edt IS NULL
                                   AND plan_sdt <= projmng.today_kst()
                                   AND plan_edt >= projmng.today_kst()) AS in_progress_task_count,
                COUNT(*) FILTER (WHERE dev_edt IS NULL
                                   AND plan_sdt > projmng.today_kst()) AS not_started_yet_task_count,
                COUNT(*) FILTER (WHERE plan_sdt <= projmng.today_kst()) AS planneds_until_now_count,
                COUNT(*) FILTER (WHERE plan_edt <= projmng.today_kst()) AS planned_until_now_count
              FROM base
        )
        SELECT total_task_count             AS TotalTaskCount,
               completed_task_count         AS CompletedTaskCount,
               ROUND(completed_task_count * 100.0 / NULLIF(total_task_count, 0), 1) AS CompletedTaskPct,
               completed_task_count + in_progress_task_count AS CompAndIngCnt,
               completed_within_plan_count  AS CompletedWithinPlanCount,
               ROUND(completed_within_plan_count * 100.0 / NULLIF(total_task_count, 0), 1) AS CompletedWithinPlanPct,
               delayed_task_count           AS DelayedTaskCount,
               ROUND(delayed_task_count * 100.0 / NULLIF(total_task_count, 0), 1) AS DelayedTaskPct,
               in_progress_task_count       AS InProgressTaskCount,
               ROUND(in_progress_task_count * 100.0 / NULLIF(total_task_count, 0), 1) AS InProgressTaskPct,
               not_started_yet_task_count   AS NotStartedYetTaskCount,
               ROUND(not_started_yet_task_count * 100.0 / NULLIF(total_task_count, 0), 1) AS NotStartedYetPct,
               planneds_until_now_count     AS PlannedsUntilNowCount,
               ROUND(planneds_until_now_count * 100.0 / NULLIF(total_task_count, 0), 1) AS PlannedsUntilNowPct,
               planned_until_now_count      AS PlannedUntilNowCount,
               ROUND(planned_until_now_count * 100.0 / NULLIF(total_task_count, 0), 1) AS PlannedUntilNowPct
          FROM counts
        """, new { prjRid }, cancellationToken: ct));

    // 줄이 하나도 없는 프로젝트여도 빈 집계를 준다 — 화면의 타일이 자리를
    // 지키게 하려는 것이다. 0 행이면 화면이 빈칸을 그린다.
    return summary ?? new WbsSummary();
  }

  private sealed class ProjectDateRow {
    public int PrjRid { get; set; }
    public DateOnly? PrjSdt { get; set; }
    public DateOnly? PrjEdt { get; set; }
  }

  /// <summary>
  /// 선택한 프로젝트의 시작일·종료일을 기준으로 표준 WBS 기본 구성(56건)을 추가한다.
  /// 기존 WBS 항목은 지우거나 고치지 않고 그대로 유지한다.
  /// </summary>
  public async Task<WbsDefaultStructureResult?> CreateDefaultStructureAsync(
      int prjRid, string userId, CancellationToken ct = default) {

    await using var db = new NpgsqlConnection(_connectionString);
    await db.OpenAsync(ct);
    await using var tx = await db.BeginTransactionAsync(ct);

    var project = await db.QuerySingleOrDefaultAsync<ProjectDateRow>(new CommandDefinition("""
        SELECT prj_rid AS PrjRid,
               prj_sdt AS PrjSdt,
               prj_edt AS PrjEdt
          FROM projmng.dev_proj
         WHERE prj_rid = @prjRid
        """, new { prjRid }, tx, cancellationToken: ct));

    if (project is null) {
      return null;
    }

    var (startDate, endDate) = WbsDefaultStructure.ResolveRange(
        project.PrjSdt, project.PrjEdt, AppTime.TodayInKorea);
    var items = WbsDefaultStructure.Build(prjRid, startDate, endDate);

    // wbs_id 에 시퀀스가 없어 동시 호출 시 MAX(wbs_id)+1 충돌을 막기 위해 트랜잭션 잠금을 잡는다.
    await db.ExecuteAsync(new CommandDefinition(
        "SELECT pg_advisory_xact_lock(7324501)", transaction: tx, cancellationToken: ct));

    var nextId = await db.ExecuteScalarAsync<int>(new CommandDefinition(
        "SELECT COALESCE(MAX(wbs_id), 0) + 1 FROM projmng.dev_wbs",
        transaction: tx, cancellationToken: ct));

    const string insertSql = """
        INSERT INTO projmng.dev_wbs
             ( prj_rid, wbs_id, proc_id, gb1, gb2, proc_nm, proc_tp, proc_lvl,
               dev_user, plan_sdt, plan_edt,
               cre_user, cre_dt, mod_user, mod_dt, schedule_type )
        VALUES
             ( @PrjRid, @WbsId, @ProcId, @Gb1, @Gb2, @ProcNm, @ProcTp, @ProcLvl,
               @DevUser, @PlanSdt, @PlanEdt,
               @userId, now(), @userId, now(), @ScheduleType )
        """;

    foreach (var item in items) {
      item.WbsId = nextId++;

      await db.ExecuteAsync(new CommandDefinition(
          insertSql,
          new {
            item.PrjRid,
            item.WbsId,
            item.ProcId,
            item.Gb1,
            item.Gb2,
            item.ProcNm,
            item.ProcTp,
            item.ProcLvl,
            DevUser = item.DevUser ?? string.Empty,
            item.PlanSdt,
            item.PlanEdt,
            item.ScheduleType,
            userId,
          },
          transaction: tx,
          cancellationToken: ct));
    }

    await tx.CommitAsync(ct);

    return new WbsDefaultStructureResult {
      CreatedCount = items.Count,
      StartDate = startDate,
      EndDate = endDate,
    };
  }
}
