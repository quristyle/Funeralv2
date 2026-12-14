using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class FloorList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private CommonCodeClient Codes { get; set; } = default!;
    [Inject] private ImagePreview ImgPreview { get; set; } = default!;
    [Inject] private DeviceStatusRelay Status { get; set; } = default!;

    /// <summary>호실 칸 마우스 오버 툴팁에 담을 정보(건물·층·호실·연결된 장비 목록).</summary>
    internal sealed record RoomTooltipInfo(
        string RoomName,
        string BuildingName,
        string FloorName,
        IReadOnlyList<Device> Devices);

    private static readonly Dictionary<string, string> DeviceTypeNames = new(StringComparer.Ordinal)
    {
        ["FUNERAL_PORTRAIT"] = "영정사진",
        ["MULTIMEDIA"] = "멀티미디어",
        ["ROOM_GUIDE"] = "층별 안내",
        ["ENTRANCE_GUIDE"] = "입구 안내",
        ["KIOSK"] = "키오스크",
        ["DID"] = "DID",
    };

    private string? _buildingId;

    private IReadOnlyList<Floor> _floors = [];
    private IReadOnlyList<Building> _buildings = [];
    private IReadOnlyList<CommonCode> _roomTypes = [];
    private IReadOnlyList<Device> _devices = [];

    /// <summary>층별 호실 수. 지우기 전에 비어 있는지 본다.</summary>
    private Dictionary<string, int> _roomCount = [];

    /// <summary>호실별 현재 빈소 현황. 오른쪽 호실 표의 고인 영정사진 썸네일과 미리보기가 쓴다.</summary>
    private Dictionary<string, FuneralStatus> _roomStatuses = new(StringComparer.OrdinalIgnoreCase);

    private Floor? _selected;
    private IReadOnlyList<Room> _selectedRooms = [];

    /// <summary>코드값 → 이름. 호실 표가 쓴다.</summary>
    private Func<string?, string> _roomTypeLabel = v => v ?? string.Empty;

    private readonly string _roomTipUid = "fn-frt-" + Guid.NewGuid().ToString("N")[..8];
    private bool _roomTipOpen;
    private string? _roomTipTarget;
    private RoomTooltipInfo? _roomTip;
    private CancellationTokenSource? _roomTipCts;
    private IDisposable? _statusWatch;

    private int ActiveRoomCount => _selectedRooms.Count(r => string.Equals(r.Status, "ACTIVE", StringComparison.Ordinal));

    private int InactiveRoomCount => _selectedRooms.Count - ActiveRoomCount;

    private string SelectedFloorHint => _selected?.BuildingName ?? string.Empty;

    protected override void OnInitialized()
    {
        _statusWatch = Status.Subscribe(OnStatusChanged);
    }

    protected override Task OnInitializedAsync() => ReloadAsync();

    private void OnStatusChanged(string deviceCode, string status)
    {
        var device = _devices.FirstOrDefault(d =>
            string.Equals(d.Code, deviceCode, StringComparison.OrdinalIgnoreCase));

        if (device is null)
        {
            return;
        }

        device.Status = status;
        _ = InvokeAsync(StateHasChanged);
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        CloseRoomTooltip();

        // 건물·층·호실·구분 코드·장비·호실 현황을 나란히 받는다. 건물·층은 로그인 사용자에게 할당된 건물 범위만 조회하고, 장비와 현황은 오른쪽 호실 표의 툴팁과 고인 썸네일이 쓴다.
        var buildings = Api.GetMyBuildingsAsync();
        var floors = Api.GetMyFloorsAsync(_buildingId);
        var roomsTask = Api.GetRoomsAsync(buildingId: _buildingId);
        var types = Codes.GetAsync("ROOM_TYPE");
        var devicesTask = Api.GetDevicesAsync(buildingId: _buildingId);
        var statusesTask = Api.GetFuneralStatusesAsync(buildingId: _buildingId);

        await Task.WhenAll(buildings, floors, roomsTask, types, devicesTask, statusesTask);

        _buildings = buildings.Result;
        var assignedBuildingIds = _buildings
            .Select(b => b.Id)
            .ToHashSet(StringComparer.Ordinal);

        if (!string.IsNullOrEmpty(_buildingId) && !assignedBuildingIds.Contains(_buildingId))
        {
            _buildingId = null;
        }

        _floors = [.. floors.Result.Where(f => assignedBuildingIds.Contains(f.BuildingId))];
        _roomTypes = types.Result;
        _roomTypeLabel = CommonCodeClient.Labeler(_roomTypes);

        var rooms = roomsTask.Result
            .Where(r => r.BuildingId is not null && assignedBuildingIds.Contains(r.BuildingId))
            .ToList();
        var scopedRoomIds = rooms
            .Select(r => r.Id)
            .ToHashSet(StringComparer.Ordinal);

        _roomCount = rooms
            .Where(r => r.FloorId is not null)
            .GroupBy(r => r.FloorId!)
            .ToDictionary(g => g.Key, g => g.Count());

        _devices = devicesTask.Result
            .Where(d => (d.BuildingId is not null && assignedBuildingIds.Contains(d.BuildingId))
                        || (d.RoomId is not null && scopedRoomIds.Contains(d.RoomId)))
            .ToList();

        _roomStatuses = statusesTask.Result
            .Where(s => !string.IsNullOrWhiteSpace(s.RoomId)
                        && (s.BuildingId is null || assignedBuildingIds.Contains(s.BuildingId)))
            .GroupBy(s => s.RoomId.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // 고른 층이 목록에 남아 있으면 새 줄로 갈아 끼우고, 사라졌으면 첫 층으로 옮긴다.
        if (_selected is not null)
        {
            _selected = _floors.FirstOrDefault(f =>
                string.Equals(f.Id, _selected.Id, StringComparison.Ordinal));
        }

        _selected ??= _floors.FirstOrDefault();

        _selectedRooms = _selected is not null
            ? rooms.Where(r => string.Equals(r.FloorId, _selected.Id, StringComparison.Ordinal)).ToList()
            : [];

        return _floors.Count;
    }, "조건에 맞는 층이 없습니다.", "층 목록을 읽지 못했습니다");

    private async Task OnFloorSelectedAsync(Floor? floor)
    {
        if (floor is not null && string.Equals(floor.Id, _selected?.Id, StringComparison.Ordinal))
        {
            _selected = floor;
            return;
        }

        CloseRoomTooltip();
        _selected = floor;
        _selectedRooms = [];

        if (floor is not null)
        {
            await ReloadRoomsAsync();
        }
    }

    private Task ReloadRoomsAsync()
    {
        CloseRoomTooltip();

        if (_selected is null)
        {
            _selectedRooms = [];
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            await LoadRoomsForSelectedAsync();
            return _selectedRooms.Count;
        }, string.Empty, "소속 호실 목록을 읽지 못했습니다");
    }

    private async Task LoadRoomsForSelectedAsync()
    {
        if (_selected is not { } floor)
        {
            _selectedRooms = [];
            return;
        }

        var targetId = floor.Id;
        var roomsTask = Api.GetRoomsAsync(floorId: targetId);
        var devicesTask = Api.GetDevicesAsync(floorId: targetId);
        var statusesTask = Api.GetFuneralStatusesAsync(floorId: targetId);

        await Task.WhenAll(roomsTask, devicesTask, statusesTask);

        // 읽는 사이 다른 층을 골랐으면 늦게 온 응답을 버린다.
        if (!string.Equals(_selected?.Id, targetId, StringComparison.Ordinal))
        {
            return;
        }

        var assignedBuildingIds = _buildings
            .Select(b => b.Id)
            .ToHashSet(StringComparer.Ordinal);
        var scoped = roomsTask.Result
            .Where(r => r.BuildingId is not null && assignedBuildingIds.Contains(r.BuildingId))
            .ToList();
        var scopedRoomIds = scoped
            .Select(r => r.Id)
            .ToHashSet(StringComparer.Ordinal);

        _selectedRooms = scoped;
        _roomCount[targetId] = scoped.Count;

        // 선택한 층의 장비 목록을 최신 값으로 갈아 끼운다.
        var floorDevices = devicesTask.Result
            .Where(d => (d.BuildingId is not null && assignedBuildingIds.Contains(d.BuildingId))
                        || (d.RoomId is not null && scopedRoomIds.Contains(d.RoomId)))
            .ToList();
        var keptDevices = _devices
            .Where(d => !string.Equals(d.FloorId, targetId, StringComparison.Ordinal)
                        && (d.RoomId is null || !scopedRoomIds.Contains(d.RoomId)))
            .ToList();
        keptDevices.AddRange(floorDevices);
        _devices = keptDevices;

        foreach (var roomId in scopedRoomIds)
        {
            _roomStatuses.Remove(roomId.Trim());
        }

        foreach (var status in statusesTask.Result)
        {
            if (!string.IsNullOrWhiteSpace(status.RoomId)
                && (status.BuildingId is null || assignedBuildingIds.Contains(status.BuildingId)))
            {
                _roomStatuses[status.RoomId.Trim()] = status;
            }
        }
    }

    /// <summary>새 층의 기본값. 조건줄의 건물을 넣고(빼면 목록에서 사라진다), 정렬은 마지막 뒤에 붙인다(0 이면 맨 앞에 끼어든다).</summary>
    private void FillNew(Floor f)
    {
        f.BuildingId = _buildingId ?? _buildings.FirstOrDefault()?.Id ?? string.Empty;
        f.SortOrder = _floors.Count == 0 ? 1 : _floors.Max(x => x.SortOrder) + 1;
    }

    private Task SaveAsync((Floor Item, bool IsNew) e)
    {
        if (string.IsNullOrWhiteSpace(e.Item.BuildingId))
        {
            throw new ApiException("건물을 고르십시오.");
        }

        if (!_buildings.Any(b => string.Equals(b.Id, e.Item.BuildingId, StringComparison.Ordinal)))
        {
            throw new ApiException("할당된 건물만 사용할 수 있습니다.");
        }

        return e.IsNew
            ? Api.CreateFloorAsync(e.Item)
            : Api.UpdateFloorAsync(e.Item.Id, e.Item);
    }

    private async Task DeleteAsync(Floor f)
    {
        if (_roomCount.GetValueOrDefault(f.Id) is > 0 and var rooms)
        {
            throw new ApiException($"이 층에 호실이 {rooms}개 있습니다. 호실을 먼저 정리하십시오.");
        }

        await Api.DeleteFloorAsync(f.Id);
    }

    // ── 고인 영정사진 썸네일 ─────────────────────────────────

    private FuneralStatus? RoomStatusOf(string? roomId) =>
        !string.IsNullOrWhiteSpace(roomId) && _roomStatuses.TryGetValue(roomId.Trim(), out var status)
            ? status
            : null;

    internal static string? DeceasedNameOf(FuneralStatus? status) =>
        status is { Occupied: true } && !string.IsNullOrWhiteSpace(status.DeceasedName)
            ? status.DeceasedName.Trim()
            : null;

    private static string DeceasedLabelOf(FuneralStatus? status) =>
        DeceasedNameOf(status) is { } name
            ? $"故 {name}"
            : "고인";

    /// <summary>엑셀에 담을 그 호실 고인의 영정사진.</summary>
    private string? RoomPhotoOf(Room room) => ThumbnailUrlOf(RoomStatusOf(room.Id));

    /// <summary>호실에 모셔진 고인의 그리드 썸네일 주소. 빈 호실이거나 영정사진이 없으면 <c>null</c>.</summary>
    internal static string? ThumbnailUrlOf(FuneralStatus? status)
    {
        if (status is null || !status.Occupied)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(status.PhotoFileId))
        {
            return FileDownload.ThumbnailUrlFor(status.PhotoFileId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(status.PhotoUrl))
        {
            var photoUrl = status.PhotoUrl.Trim();
            return FileDownload.FileIdOf(photoUrl) is { Length: > 0 } id
                ? FileDownload.ThumbnailUrlFor(id)
                : FileDownload.RelayUrl(photoUrl);
        }

        return null;
    }

    /// <summary>호실에 모셔진 고인의 원본 영정사진 주소. 썸네일을 눌러 크게 볼 때 쓴다.</summary>
    internal static string? PortraitUrlOf(FuneralStatus? status)
    {
        if (status is null || !status.Occupied)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(status.PhotoFileId))
        {
            return FileDownload.UrlFor(status.PhotoFileId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(status.PhotoUrl))
        {
            var photoUrl = status.PhotoUrl.Trim();
            return FileDownload.FileIdOf(photoUrl) is { Length: > 0 } id
                ? FileDownload.UrlFor(id)
                : FileDownload.RelayUrl(photoUrl);
        }

        return null;
    }

    /// <summary>고인 영정사진을 공통 미리보기 창으로 연다. 같은 층의 다른 고인 사진도 이어서 넘겨 볼 수 있다.</summary>
    private void OpenPortraitPreview(Room room)
    {
        var entries = new List<(string RoomId, ImagePreviewItem Item)>(_selectedRooms.Count);

        foreach (var item in _selectedRooms)
        {
            var status = RoomStatusOf(item.Id);
            var url = PortraitUrlOf(status);
            if (!string.IsNullOrWhiteSpace(url))
            {
                entries.Add((item.Id, new ImagePreviewItem(url, $"{DeceasedLabelOf(status)} 영정사진 ({item.Name})")));
            }
        }

        var index = entries.FindIndex(e => string.Equals(e.RoomId, room.Id, StringComparison.Ordinal));
        if (index >= 0)
        {
            ImgPreview.OpenAll(entries.Select(e => e.Item), index);
            return;
        }

        var fallbackStatus = RoomStatusOf(room.Id);
        var fallbackUrl = PortraitUrlOf(fallbackStatus);
        if (!string.IsNullOrWhiteSpace(fallbackUrl))
        {
            ImgPreview.Open(fallbackUrl, $"{DeceasedLabelOf(fallbackStatus)} 영정사진 ({room.Name})");
        }
    }

    // ── 호실 툴팁 ───────────────────────────────────────────

    private string RoomTipAnchorId(int visibleIndex) => $"{_roomTipUid}-{visibleIndex}";

    /// <summary>호실 칸에 마우스를 올렸을 때 툴팁을 연다. 행을 빠르게 훑을 때 깜빡이지 않도록 짧게 기다린 뒤 연다.</summary>
    private async Task OnRoomMouseEnterAsync(Room room, string anchorId)
    {
        var target = "#" + anchorId;
        var preview = BuildRoomTooltip(room, _selected, _buildings, _devices);

        if (preview is null)
        {
            CloseRoomTooltip();
            return;
        }

        if (_roomTipOpen && string.Equals(_roomTipTarget, target, StringComparison.Ordinal))
        {
            _roomTip = preview;
            return;
        }

        CancelRoomTipTimer();
        var cts = new CancellationTokenSource();
        _roomTipCts = cts;

        // DxFlyout 은 열린 채 PositionTarget 만 바꾸면 옛 줄 곁에 남으므로 먼저 닫고 새 줄에 연다.
        if (_roomTipOpen)
        {
            _roomTipOpen = false;
            StateHasChanged();
        }

        try
        {
            await Task.Delay(120, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested)
        {
            return;
        }

        _roomTip = BuildRoomTooltip(room, _selected, _buildings, _devices);
        if (_roomTip is null)
        {
            return;
        }

        _roomTipTarget = target;
        _roomTipOpen = true;
        StateHasChanged();
    }

    private void OnRoomMouseLeave() => CloseRoomTooltip();

    private void OnRoomTipOpenChanged(bool open)
    {
        if (!open)
        {
            CloseRoomTooltip();
        }
    }

    private void CloseRoomTooltip()
    {
        CancelRoomTipTimer();

        if (_roomTipOpen || _roomTip is not null || _roomTipTarget is not null)
        {
            _roomTipOpen = false;
            _roomTip = null;
            _roomTipTarget = null;
        }
    }

    private void CancelRoomTipTimer()
    {
        if (_roomTipCts is null)
        {
            return;
        }

        _roomTipCts.Cancel();
        _roomTipCts.Dispose();
        _roomTipCts = null;
    }

    /// <summary>호실 칸 툴팁에 담을 건물·층·연결 장비 목록을 조합한다. 호실명이 비어 있으면 <c>null</c>.</summary>
    internal static RoomTooltipInfo? BuildRoomTooltip(
        Room room,
        Floor? selectedFloor,
        IReadOnlyList<Building> buildings,
        IReadOnlyList<Device> allDevices)
    {
        if (string.IsNullOrWhiteSpace(room.Name))
        {
            return null;
        }

        IReadOnlyList<Device> connected = !string.IsNullOrWhiteSpace(room.Id)
            ? allDevices
                .Where(x => string.Equals(x.RoomId, room.Id, StringComparison.Ordinal))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name, StringComparer.CurrentCulture)
                .ToList()
            : [];

        var matchedFloor = selectedFloor is not null
            && (string.Equals(selectedFloor.Id, room.FloorId, StringComparison.Ordinal)
                || string.Equals(selectedFloor.BuildingId, room.BuildingId, StringComparison.Ordinal))
            ? selectedFloor
            : null;

        var matchedBuilding = !string.IsNullOrWhiteSpace(room.BuildingId)
            ? buildings.FirstOrDefault(b => string.Equals(b.Id, room.BuildingId, StringComparison.Ordinal))
            : null;

        var building = FirstNonBlank(matchedFloor?.BuildingName, matchedBuilding?.Name, matchedBuilding?.ShortName)
            ?? connected.Select(x => FirstNonBlank(x.BuildingName, x.BuildingShortName)).FirstOrDefault(x => x is not null)
            ?? "-";

        var floor = FirstNonBlank(room.FloorName, matchedFloor?.Name)
            ?? connected.Select(x => FirstNonBlank(x.FloorName, x.FloorShortName)).FirstOrDefault(x => x is not null)
            ?? "-";

        return new RoomTooltipInfo(
            room.Name.Trim(),
            building,
            floor,
            connected);
    }

    private static string DeviceTypeName(string? code) =>
        code is not null && DeviceTypeNames.TryGetValue(code, out var name) ? name : code ?? string.Empty;

    private static string? FirstNonBlank(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    public void Dispose()
    {
        CancelRoomTipTimer();
        _statusWatch?.Dispose();
    }
}
