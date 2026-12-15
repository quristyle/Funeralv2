using Microsoft.AspNetCore.Mvc;
using JSini.Shared.DTOs;
using ProjMngServer.Models;
using ProjMngServer.Services;

namespace ProjMngServer.Controllers;

/// <summary>WBS · 일정표.</summary>
[ApiController]
[Route("api/wbs")]
public sealed class WbsController(WbsService service) : ControllerBase {

  /// <summary>등록·수정자로 남길 이름. 게이트웨이가 붙여 준다.</summary>
  private string UserId {
    get {
      var id = Request.Headers["X-User-Id"].ToString();
      return string.IsNullOrWhiteSpace(id) ? "system" : id;
    }
  }

  /// <summary>목록. <c>scheduleType</c> 은 여러 번 실어도 된다 — 체크로 여럿 고른 구분을 그대로 받는다. 한 번만 실은 옛 호출도 한 칸짜리 배열로 들어온다.
  /// <c>mine</c> 이면 프로젝트 대신 부르는 사람이 참여한 프로젝트 전부를 본다(일정표의 「전체」).</summary>
  [HttpGet]
  public async Task<ActionResult<ApiResponse<IReadOnlyList<WbsItem>>>> List(
      [FromQuery] int? prjRid, [FromQuery] string? compStat, [FromQuery] string[]? scheduleType,
      [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] bool mine, CancellationToken ct)
    => Ok(ApiResponse<IReadOnlyList<WbsItem>>.Ok(
        await service.ListAsync(prjRid, compStat, scheduleType, from, to,
            mine ? Request.Headers["X-User-Id"].ToString() : null, ct)));

  /// <summary>부르는 사람의 개인일정. 신원은 게이트웨이가 붙인 머리로만 받는다 — 남의 아이디를 실어 물을 길을 두지 않는다.
  /// 기간 없이 시작일 오름차순으로 <c>offset</c> 부터 <c>limit</c> 줄씩 준다.</summary>
  [HttpGet("private")]
  public async Task<ActionResult<ApiResponse<IReadOnlyList<WbsItem>>>> ListPrivate(
      [FromQuery] bool hideDone, [FromQuery] int offset, [FromQuery] int? limit, CancellationToken ct) {

    var userId = Request.Headers["X-User-Id"].ToString();

    if (string.IsNullOrWhiteSpace(userId)) {
      return Unauthorized(ApiResponse<object>.Fail("로그인이 필요합니다.", "UNAUTHORIZED"));
    }

    var userName = Uri.UnescapeDataString(Request.Headers["X-User-Name"].ToString());

    return Ok(ApiResponse<IReadOnlyList<WbsItem>>.Ok(
        await service.ListPrivateAsync(userId, userName, hideDone, offset, limit ?? 30, ct)));
  }

  /// <summary>부르는 사람의 대기 중인 개인일정 수. 신원은 <see cref="ListPrivate"/> 와 같이 게이트웨이 머리로만 받는다.</summary>
  [HttpGet("private/pending-count")]
  public async Task<ActionResult<ApiResponse<PrivatePendingCount>>> CountPrivatePending(CancellationToken ct) {
    var userId = Request.Headers["X-User-Id"].ToString();

    if (string.IsNullOrWhiteSpace(userId)) {
      return Unauthorized(ApiResponse<object>.Fail("로그인이 필요합니다.", "UNAUTHORIZED"));
    }

    var userName = Uri.UnescapeDataString(Request.Headers["X-User-Name"].ToString());

    return Ok(ApiResponse<PrivatePendingCount>.Ok(
        new PrivatePendingCount(await service.CountPrivatePendingAsync(userId, userName, ct))));
  }

  /// <summary>한 건.</summary>
  [HttpGet("{wbsId:int}")]
  public async Task<ActionResult<ApiResponse<WbsItem>>> Get(int wbsId, CancellationToken ct) {
    var item = await service.GetAsync(wbsId, ct);

    return item is null
      ? NotFound(ApiResponse<object>.Fail("없는 일감입니다.", "NOT_FOUND"))
      : Ok(ApiResponse<WbsItem>.Ok(item));
  }

  /// <summary>등록.</summary>
  [HttpPost]
  public async Task<ActionResult<ApiResponse<WbsItem>>> Create(
      [FromBody] WbsItem item, CancellationToken ct) {

    if (item.PrjRid is null) {
      return BadRequest(ApiResponse<object>.Fail("프로젝트를 고르세요.", "INVALID"));
    }

    return Ok(ApiResponse<WbsItem>.Ok(await service.CreateAsync(item, UserId, ct)));
  }

  /// <summary>수정.</summary>
  [HttpPut("{wbsId:int}")]
  public async Task<ActionResult<ApiResponse<WbsItem>>> Update(
      int wbsId, [FromBody] WbsItem item, CancellationToken ct) {

    item.WbsId = wbsId;

    var saved = await service.UpdateAsync(item, UserId, ct);

    return saved is null
      ? NotFound(ApiResponse<object>.Fail("없는 일감입니다.", "NOT_FOUND"))
      : Ok(ApiResponse<WbsItem>.Ok(saved));
  }

  /// <summary>삭제.</summary>
  [HttpDelete("{wbsId:int}")]
  public async Task<ActionResult<ApiResponse<bool>>> Delete(int wbsId, CancellationToken ct)
    => await service.DeleteAsync(wbsId, ct)
       ? Ok(ApiResponse<bool>.Ok(true))
       : NotFound(ApiResponse<object>.Fail("없는 일감입니다.", "NOT_FOUND"));

  /// <summary>진척 집계. 프로젝트 하나를 본다.</summary>
  [HttpGet("summary")]
  public async Task<ActionResult<ApiResponse<WbsSummary>>> Summary(
      [FromQuery] int prjRid, CancellationToken ct)
    => Ok(ApiResponse<WbsSummary>.Ok(await service.SummaryAsync(prjRid, ct)));

  /// <summary>선택한 프로젝트의 시작일·종료일을 기준으로 기본 WBS 구성을 추가한다. 기존 항목은 유지한다.</summary>
  [HttpPost("default-structure")]
  public async Task<ActionResult<ApiResponse<WbsDefaultStructureResult>>> CreateDefaultStructure(
      [FromBody] CreateDefaultWbsRequest request, CancellationToken ct) {

    if (request.PrjRid is null) {
      return BadRequest(ApiResponse<object>.Fail("프로젝트를 고르세요.", "INVALID"));
    }

    var result = await service.CreateDefaultStructureAsync(request.PrjRid.Value, UserId, ct);

    return result is null
      ? NotFound(ApiResponse<object>.Fail("없는 프로젝트입니다.", "NOT_FOUND"))
      : Ok(ApiResponse<WbsDefaultStructureResult>.Ok(result));
  }
}

/// <summary>대기 중인 개인일정 수.</summary>
public sealed record PrivatePendingCount(int Pending);
