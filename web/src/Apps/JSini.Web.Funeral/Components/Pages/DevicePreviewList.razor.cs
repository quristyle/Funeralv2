using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DevicePreviewList
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>smfr.devices.device_type 은 제약 없는 문자열이라 목록에 없는 값이 들어 있을 수 있다. 고르개는 아는 여섯만 세우고, 모르는 값은 이름을 못 찾아 코드 그대로 보인다.</summary>
    private static readonly SchOption[] DeviceTypes =
    [
        new("FUNERAL_PORTRAIT", "영정사진"),
        new("MULTIMEDIA", "멀티미디어"),
        new("ROOM_GUIDE", "층별 안내"),
        new("ENTRANCE_GUIDE", "입구 안내"),
        new("KIOSK", "키오스크"),
        new("DID", "DID"),
    ];

    /// <summary>건물·층·호실 뒤에 이 화면만의 조건을 더 적는다(<c>BuildingFilter.SummaryExtra</c>).</summary>
    private string ConditionSummary =>
        SchSummary.NameOf(DeviceTypes, o => o.Value, o => o.Text, _deviceType);

    private string? _buildingId;
    private string? _floorId;
    private string? _roomId;
    private string? _deviceType;
    private IReadOnlyList<DevicePreview> _rows = [];

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _rows = await Api.GetDevicePreviewsAsync(_buildingId, _floorId, _roomId, _deviceType);
        return _rows.Count;
    }, "조건에 맞는 장비가 없습니다.", "미리보기를 읽지 못했습니다");

    /// <summary>코드값 → 이름. 모르는 값은 그대로 보여 준다 — 「종류 미지정」으로 덮으면 종류가 비어 있는 장비와 구분되지 않는다.</summary>
    private static string TypeName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "종류 미지정";

        return DeviceTypes.FirstOrDefault(o => o.Value == code)?.Text ?? code;
    }
}
