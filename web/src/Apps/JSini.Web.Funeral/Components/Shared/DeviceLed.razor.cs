using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceLed
{
    /// <summary>서버가 준 장비 상태 — ONLINE · OFFLINE · UNKNOWN.</summary>
    [Parameter] public string? Status { get; set; }

    /// <summary>덧붙일 클래스. 머리줄은 점을 한 치수 키운다.</summary>
    [Parameter] public string? CssClass { get; set; }

    /// <summary>등의 모양을 가르는 글자. 아는 둘 밖은 모두 「모름」으로 떨어진다 —
    /// 장비를 등록하면 Status 가 UNKNOWN 이고 플레이어가 한 번도 붙지 않으면 그대로다. 그것을 꺼진 등으로 그리면 설치 전 장비가 고장 난 장비로 읽힌다.</summary>
    private string State =>
        string.Equals(Status, "ONLINE", StringComparison.OrdinalIgnoreCase) ? "on"
        : string.Equals(Status, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "off"
        : "unknown";

    private string Label => State switch
    {
        "on" => "온라인",
        "off" => "오프라인",
        _ => "상태 모름",
    };
}
