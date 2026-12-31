using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Http;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class RoomList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private CommonCodeClient Codes { get; set; } = default!;
    [Inject] private DeviceStatusRelay Status { get; set; } = default!;

    private static readonly Dictionary<string, string> DeviceTypeNames = new(StringComparer.Ordinal)
    {
        ["FUNERAL_PORTRAIT"] = "영정사진",
        ["MULTIMEDIA"] = "멀티미디어",
        ["ROOM_GUIDE"] = "층별 안내",
        ["ENTRANCE_GUIDE"] = "입구 안내",
        ["KIOSK"] = "키오스크",
    };

    private string? _buildingId;
    private string? _floorId;

    private IReadOnlyList<Room> _rooms = [];
    private IReadOnlyList<Building> _buildings = [];
    private IReadOnlyList<Floor> _floors = [];
    private IReadOnlyList<CommonCode> _roomTypes = [];

    private Room? _selected;
    private IReadOnlyList<Device> _devices = [];
    private IDisposable? _statusWatch;
    private bool _creatingDevice;

    /// <summary>코드값 → 이름. 표가 쓴다.</summary>
    private Func<string?, string> _roomTypeLabel = v => v ?? string.Empty;

    private int OnlineDeviceCount => _devices.Count(IsOnline);

    private int OfflineDeviceCount => _devices.Count - OnlineDeviceCount;

    private string SelectedRoomHint
    {
        get
        {
            if (_selected is null)
            {
                return string.Empty;
            }

            var parts = new List<string>(2);

            if (!string.IsNullOrWhiteSpace(_selected.FloorName))
            {
                parts.Add(_selected.FloorName);
            }

            var typeLabel = _roomTypeLabel(_selected.RoomType);
            if (!string.IsNullOrWhiteSpace(typeLabel))
            {
                parts.Add(typeLabel);
            }

            return string.Join(" · ", parts);
        }
    }

    protected override async Task OnInitializedAsync()
    {
        _statusWatch = Status.Subscribe(OnStatusChanged);
        await ReloadAsync();
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        // 넷을 나란히 부른다. 건물 목록은 로그인 사용자에게 할당된 건물만 받아 편집 폼 고르개에 쓴다.
        var buildings = Api.GetMyBuildingsAsync();
        var floors = Api.GetFloorsAsync();
        var types = Codes.GetAsync("ROOM_TYPE");
        var rooms = Api.GetRoomsAsync(buildingId: _buildingId, floorId: _floorId);
        var devices = Api.GetDevicesAsync(buildingId: _buildingId, floorId: _floorId);

        await Task.WhenAll(buildings, floors, types, rooms, devices);

        _buildings = buildings.Result;
        _floors = floors.Result;
        _roomTypes = types.Result;
        _rooms = rooms.Result;
        CountDevices(devices.Result);

        // 옮기개(LabelerAsync)는 같은 목록을 다시 받으므로 따로 부르지 않는다. 나란히 부르면 두 번 받는다.
        _roomTypeLabel = CommonCodeClient.Labeler(_roomTypes);

        // 고른 호실이 목록에 남아 있으면 새 줄로 갈아 끼우고, 사라졌으면 첫 호실로 옮긴다.
        if (_selected is not null)
        {
            _selected = _rooms.FirstOrDefault(r =>
                string.Equals(r.Id, _selected.Id, StringComparison.Ordinal));
        }

        _selected ??= _rooms.FirstOrDefault();

        if (_selected is not null)
        {
            await LoadDevicesForSelectedAsync();
        }
        else
        {
            _devices = [];
        }

        return _rooms.Count;
    }, "조건에 맞는 호실이 없습니다.", "호실 목록을 읽지 못했습니다");

    private async Task OnRoomSelectedAsync(Room? room)
    {
        if (room is not null && string.Equals(room.Id, _selected?.Id, StringComparison.Ordinal))
        {
            _selected = room;
            return;
        }

        _selected = room;
        _devices = [];

        if (room is not null)
        {
            await ReloadDevicesAsync();
        }
    }

    private Task ReloadDevicesAsync()
    {
        if (_selected is null)
        {
            _devices = [];
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            await LoadDevicesForSelectedAsync();
            return _devices.Count;
        }, string.Empty, "연결된 장비 목록을 읽지 못했습니다");
    }

    private async Task LoadDevicesForSelectedAsync()
    {
        if (_selected is not { } room)
        {
            _devices = [];
            return;
        }

        var targetId = room.Id;
        var list = await Api.GetDevicesAsync(roomId: targetId);

        // 읽는 사이 다른 호실을 골랐으면 늦게 온 응답을 버린다.
        if (!string.Equals(_selected?.Id, targetId, StringComparison.Ordinal))
        {
            return;
        }

        _devices = list;

        // 기기를 더하거나 옮긴 뒤 오른쪽만 다시 읽어도 왼쪽 장비수가 따라오게 한다.
        room.DeviceCount = list.Count;
    }

    /// <summary>호실별 장비 수를 채운다. 호실 목록과 같은 건물·층 조건·같은 건물 범위로 받은 장비 목록을 센다.</summary>
    private void CountDevices(IReadOnlyList<Device> devices)
    {
        var counts = devices
            .Where(d => !string.IsNullOrEmpty(d.RoomId))
            .GroupBy(d => d.RoomId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        foreach (var r in _rooms)
        {
            r.DeviceCount = counts.GetValueOrDefault(r.Id);
        }
    }

    /// <summary>장비가 붙거나 떨어졌다. 허브 스레드에서 불린다 — <c>InvokeAsync</c> 로 회로에 넘긴다.</summary>
    private void OnStatusChanged(string deviceCode, string status)
    {
        var device = _devices.FirstOrDefault(d =>
            string.Equals(d.Code, deviceCode, StringComparison.OrdinalIgnoreCase));

        if (device is null)
        {
            return;
        }

        device.Status = status;

        if (string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase))
        {
            device.LastSeenAt = AppTime.UtcNow;
        }

        _ = InvokeAsync(StateHasChanged);
    }

    private void OpenNewDevice()
    {
        if (_selected is not null)
        {
            _creatingDevice = true;
        }
    }

    /// <summary>고른 호실 자리를 새 기기에 넣는다. 등록 창에서 바꿀 수도 있다.</summary>
    private void FillNewDevice(Device d)
    {
        if (_selected is not { } room)
        {
            return;
        }

        d.BuildingId = room.BuildingId;
        d.FloorId = room.FloorId;
        d.RoomId = room.Id;
    }

    private static bool IsOnline(Device d) =>
        string.Equals(d.Status, "ONLINE", StringComparison.OrdinalIgnoreCase);

    private static string DeviceTypeName(string? code) =>
        code is not null && DeviceTypeNames.TryGetValue(code, out var name) ? name : code ?? string.Empty;

    /// <summary>고른 건물의 층만. 건물을 안 골랐으면 할당된 건물의 층만.</summary>
    private IReadOnlyList<Floor> FloorsOf(string? buildingId) =>
        string.IsNullOrEmpty(buildingId)
            ? [.. _floors.Where(f => _buildings.Any(b => string.Equals(b.Id, f.BuildingId, StringComparison.Ordinal)))]
            : [.. _floors.Where(f => string.Equals(f.BuildingId, buildingId, StringComparison.Ordinal))];

    private void FillNew(Room r)
    {
        // 조건줄에서 고른 층을 그대로 넣는다. 빼면 어느 층에도 속하지 않은 호실이 만들어져 목록에서 사라진다.
        r.BuildingId = _buildingId;
        r.FloorId = _floorId;
        r.Status = "ACTIVE";
        r.RoomType = _roomTypes.FirstOrDefault()?.CodeValue ?? string.Empty;

        // 마지막 뒤에 붙인다. 0 으로 두면 새 호실이 목록 맨 앞에 끼어든다.
        r.SortOrder = _rooms.Count == 0 ? 1 : _rooms.Max(x => x.SortOrder) + 1;
    }

    private Task SaveAsync((Room Item, bool IsNew) e)
    {
        if (string.IsNullOrWhiteSpace(e.Item.BuildingId)
            || !_buildings.Any(b => string.Equals(b.Id, e.Item.BuildingId, StringComparison.Ordinal)))
        {
            throw new ApiException("할당된 건물을 고르십시오.");
        }

        if (string.IsNullOrWhiteSpace(e.Item.FloorId))
        {
            throw new ApiException("층을 고르십시오. 층이 없으면 목록에 나오지 않습니다.");
        }

        return e.IsNew
            ? Api.CreateRoomAsync(e.Item)
            : Api.UpdateRoomAsync(e.Item.Id, e.Item);
    }

    private Task DeleteAsync(Room r) => Api.DeleteRoomAsync(r.Id);

    public void Dispose() => _statusWatch?.Dispose();
}
