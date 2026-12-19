using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceField
{
    [Parameter, EditorRequired] public string Label { get; set; } = string.Empty;

    /// <summary>한 줄을 통째로 쓰는 칸인가.</summary>
    [Parameter] public bool Wide { get; set; }

    /// <summary>안에 입력·단추가 여러 개 서는 묶음인가. label 대신 role="group" 으로 감싸 배경 클릭이 첫 칸으로 튀지 않게 한다.</summary>
    [Parameter] public bool Group { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
