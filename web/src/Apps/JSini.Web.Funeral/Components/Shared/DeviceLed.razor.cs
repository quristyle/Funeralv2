using JSini.Web.Components.Data;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceLed
{
    /// <summary>서버가 준 장비 상태 — ONLINE · OFFLINE · UNKNOWN.</summary>
    [Parameter] public string? Status { get; set; }

    /// <summary>서버가 마지막으로 이 장비의 등록·해제를 받은 시각(UTC). 색은 바꾸지 않고 이름에만 붙인다 —
    /// 「켰는데 꺼져 보인다」는 신고가 장비가 서버에 아예 못 닿는 것인지를 화면에서 바로 가르게 한다.</summary>
    [Parameter] public DateTime? LastSeenAt { get; set; }

    /// <summary>덧붙일 클래스. 머리줄은 점을 한 치수 키운다.</summary>
    [Parameter] public string? CssClass { get; set; }

    /// <summary>등의 모양을 가르는 글자. 아는 둘 밖은 모두 「모름」으로 떨어진다 —
    /// 장비를 등록하면 Status 가 UNKNOWN 이고 플레이어가 한 번도 붙지 않으면 그대로다. 그것을 꺼진 등으로 그리면 설치 전 장비가 고장 난 장비로 읽힌다.</summary>
    private string State =>
        string.Equals(Status, "ONLINE", StringComparison.OrdinalIgnoreCase) ? "on"
        : string.Equals(Status, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "off"
        : "unknown";

    private string StateLabel => State switch
    {
        "on" => "온라인",
        "off" => "오프라인",
        _ => "상태 모름",
    };

    private string Label => LastSeenAt is null
        ? StateLabel
        : $"{StateLabel} · {(State == "on" ? "최근 확인" : "마지막 접속")} {LastSeenAt.Kst("yyyy-MM-dd HH:mm")}";
}
