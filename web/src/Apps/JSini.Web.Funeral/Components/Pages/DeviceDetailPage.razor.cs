using JSini.Web.Components.Data;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DeviceDetailPage
{
    /// <summary>주소에서 받는 장비 id. 읽고 고치는 일은 모두 상세 판이 한다.</summary>
    [Parameter] public string DeviceId { get; set; } = string.Empty;
}
