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

    private string ConditionSummary =>
        SchSummary.NameOf(DeviceTypes, o => o.Value, o => o.Text, _deviceType);

    private string? _buildingId;
    private string? _floorId;
    private string? _roomId;
    private string? _deviceType;
    private IReadOnlyList<DevicePreview> _rows = [];

    // 매체 목록은 장비마다 같아서 쪽마다 한 번만 읽는다. 장비 열 대면 장비별로 묻는 길은 왕복 서른이다.
    private IReadOnlyList<MediaSource> _backgrounds = [];
    private IReadOnlyList<MediaSource> _videos = [];
    private IReadOnlyList<MediaSource> _decorations = [];

    protected override async Task OnInitializedAsync()
    {
        await LoadMediaAsync();
        await ReloadAsync();
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _rows = await Api.GetDevicePreviewsAsync(_buildingId, _floorId, _roomId, _deviceType);
        return _rows.Count;
    }, "조건에 맞는 장비가 없습니다.", "미리보기를 읽지 못했습니다");

    /// <summary>매체를 못 읽어도 화면은 선다 — 배경·영상만 빠진 모형이 아무것도 없는 카드보다 낫다.</summary>
    private async Task LoadMediaAsync()
    {
        try
        {
            var images = await Api.GetMediaSourcesAsync("IMAGE");
            _backgrounds = images;
            _decorations = images;
            _videos = await Api.GetMediaSourcesAsync("VIDEO");
        }
        catch (Exception)
        {
            _backgrounds = [];
            _decorations = [];
            _videos = [];
        }
    }

    /// <summary>영정사진이 걸려 있나. 편집한 사진이 있으면 그것이 나가므로 둘 중 하나만 있어도 참이다.</summary>
    private static bool HasPhoto(DevicePreview p) =>
        !string.IsNullOrWhiteSpace(p.Deceased?.MemorialPhotoUrl)
        || !string.IsNullOrWhiteSpace(p.Deceased?.MemorialEditedPhotoUrl)
        || p.GuideRooms.Any(r => !string.IsNullOrWhiteSpace(r.DeceasedDetail?.MemorialPhotoUrl)
                                 || !string.IsNullOrWhiteSpace(r.DeceasedDetail?.MemorialEditedPhotoUrl));

    /// <summary>코드값 → 이름. 모르는 값은 그대로 보여 준다 — 「종류 미지정」으로 덮으면 종류가 비어 있는 장비와 구분되지 않는다.</summary>
    private static string TypeName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "종류 미지정";
        return DeviceTypes.FirstOrDefault(o => o.Value == code)?.Text ?? code;
    }
}
