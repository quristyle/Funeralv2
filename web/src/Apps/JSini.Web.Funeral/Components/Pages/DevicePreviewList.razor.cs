using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DevicePreviewList
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>smfr.devices.device_type 은 제약 없는 문자열이라 목록에 없는 값이 들어 있을 수 있다. 고르개는 아는 다섯만 세우고, 모르는 값은 이름을 못 찾아 코드 그대로 보인다.</summary>
    private static readonly SchOption[] DeviceTypes =
    [
        new("FUNERAL_PORTRAIT", "영정사진"),
        new("MULTIMEDIA", "멀티미디어"),
        new("ROOM_GUIDE", "층별 안내"),
        new("ENTRANCE_GUIDE", "입구 안내"),
        new("KIOSK", "키오스크"),
    ];

    private string ConditionSummary =>
        SchSummary.NameOf(DeviceTypes, o => o.Value, o => o.Text, _deviceType);

    private string? _buildingId;
    private string? _floorId;
    private string? _roomId;
    private string? _deviceType;
    private IReadOnlyList<DevicePreview> _rows = [];
    private IReadOnlyList<PreviewSection> _sections = [];

    // 접어 둔 건물. 다시 조회해도 남긴다 — 조건을 바꿀 때마다 접어 둔 건물이 도로 펴지면 다시 접어야 한다.
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);

    internal const string UnassignedBuildingKey = "__unassigned__";

    /// <summary>건물 하나의 미리보기 — 호실에 매인 장비와 그외 장비(입구 안내·키오스크 등)로 가른다.</summary>
    internal sealed record PreviewSection(
        string Key,
        string Name,
        IReadOnlyList<DevicePreview> Rooms,
        IReadOnlyList<DevicePreview> Others)
    {
        public int TotalCount => Rooms.Count + Others.Count;
        public int OfflineCount => Rooms.Count(p => !p.IsOnline) + Others.Count(p => !p.IsOnline);
    }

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
        _sections = BuildSections(_rows);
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

    /// <summary>호실에 매인 장비인가. 호실 이름만 있고 아이디가 빈 줄도 호실 장비로 본다.</summary>
    internal static bool IsRoomDevice(DevicePreview p) =>
        !string.IsNullOrWhiteSpace(p.RoomId) || !string.IsNullOrWhiteSpace(p.RoomName);

    /// <summary>서버가 준 차례를 지키며 건물별로 묶는다. 건물을 모르는 장비는 맨 끝 「건물 미지정」에 모은다.
    /// 묶음 안의 차례는 서버가 준 장비 정렬순서 그대로다.</summary>
    internal static IReadOnlyList<PreviewSection> BuildSections(IEnumerable<DevicePreview> rows)
    {
        var groups = new Dictionary<string, List<DevicePreview>>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var p in rows)
        {
            var key = BuildingKeyOf(p);
            if (!groups.TryGetValue(key, out var list))
            {
                groups[key] = list = [];
                order.Add(key);
            }

            list.Add(p);
        }

        if (order.Remove(UnassignedBuildingKey))
        {
            order.Add(UnassignedBuildingKey);
        }

        return order.Select(key =>
        {
            var list = groups[key];
            var name = list.Select(p => p.BuildingName?.Trim()).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                       ?? "건물 미지정";
            var rooms = list.Where(IsRoomDevice).ToList();
            var others = list.Where(p => !IsRoomDevice(p)).ToList();
            return new PreviewSection(key, name, rooms, others);
        }).ToList();
    }

    private static string BuildingKeyOf(DevicePreview p)
    {
        if (!string.IsNullOrWhiteSpace(p.BuildingId)) return p.BuildingId.Trim();
        if (!string.IsNullOrWhiteSpace(p.BuildingName)) return $"name:{p.BuildingName.Trim()}";
        return UnassignedBuildingKey;
    }

    private bool AllCollapsed => _sections.Count > 0 && _sections.All(s => _collapsed.Contains(s.Key));

    private void Toggle(string key)
    {
        if (!_collapsed.Remove(key)) _collapsed.Add(key);
    }

    private void ExpandAll() => _collapsed.Clear();

    private void CollapseAll()
    {
        foreach (var s in _sections) _collapsed.Add(s.Key);
    }
}
