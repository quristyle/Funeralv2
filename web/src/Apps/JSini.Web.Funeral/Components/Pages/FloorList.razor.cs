using Microsoft.AspNetCore.Components;
using JSini.Web.Http;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class FloorList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private CommonCodeClient Codes { get; set; } = default!;

    private string? _buildingId;

    private IReadOnlyList<Floor> _floors = [];
    private IReadOnlyList<Building> _buildings = [];
    private IReadOnlyList<CommonCode> _roomTypes = [];

    /// <summary>층별 호실 수. 지우기 전에 비어 있는지 본다.</summary>
    private Dictionary<string, int> _roomCount = [];

    private Floor? _selected;
    private IReadOnlyList<Room> _selectedRooms = [];

    /// <summary>코드값 → 이름. 호실 표가 쓴다.</summary>
    private Func<string?, string> _roomTypeLabel = v => v ?? string.Empty;

    private int ActiveRoomCount => _selectedRooms.Count(r => string.Equals(r.Status, "ACTIVE", StringComparison.Ordinal));

    private int InactiveRoomCount => _selectedRooms.Count - ActiveRoomCount;

    private string SelectedFloorHint => _selected?.BuildingName ?? string.Empty;

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        // 넷을 나란히 받는다. 건물·층 목록은 로그인 사용자에게 할당된 건물 범위만 조회하고, 구분 코드는 오른쪽 호실 표가 쓴다.
        var buildings = Api.GetMyBuildingsAsync();
        var floors = Api.GetMyFloorsAsync(_buildingId);
        var roomsTask = Api.GetRoomsAsync(buildingId: _buildingId);
        var types = Codes.GetAsync("ROOM_TYPE");

        await Task.WhenAll(buildings, floors, roomsTask, types);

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
        _roomCount = rooms
            .Where(r => r.FloorId is not null)
            .GroupBy(r => r.FloorId!)
            .ToDictionary(g => g.Key, g => g.Count());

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

        _selected = floor;
        _selectedRooms = [];

        if (floor is not null)
        {
            await ReloadRoomsAsync();
        }
    }

    private Task ReloadRoomsAsync()
    {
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
        var list = await Api.GetRoomsAsync(floorId: targetId);

        // 읽는 사이 다른 층을 골랐으면 늦게 온 응답을 버린다.
        if (!string.Equals(_selected?.Id, targetId, StringComparison.Ordinal))
        {
            return;
        }

        var assignedBuildingIds = _buildings
            .Select(b => b.Id)
            .ToHashSet(StringComparer.Ordinal);
        var scoped = list
            .Where(r => r.BuildingId is not null && assignedBuildingIds.Contains(r.BuildingId))
            .ToList();

        _selectedRooms = scoped;
        _roomCount[targetId] = scoped.Count;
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
}
