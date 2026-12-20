using DevExpress.Blazor;
using Microsoft.AspNetCore.Components;
using JSini.Web.Http;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeceasedEditor
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>성별 스위치 상태. false = 남(MALE), true = 여(FEMALE).</summary>
    private bool IsFemale => string.Equals(_form?.Gender, "FEMALE", StringComparison.OrdinalIgnoreCase);

    private void OnGenderSwitchChanged(bool female) => SetGender(female ? "FEMALE" : "MALE");

    private void SetGender(string code)
    {
        if (_form is not null)
        {
            _form.Gender = code;
        }
    }

    [Parameter] public bool Visible { get; set; }

    [Parameter] public EventCallback<bool> VisibleChanged { get; set; }

    /// <summary>고칠 고인. <c>null</c> 이면 새로 등록한다.</summary>
    [Parameter] public string? DeceasedId { get; set; }

    /// <summary>신규 등록·고인 변경 시 미리 선택해 둘 호실 ID.</summary>
    [Parameter] public string? PresetRoomId { get; set; }

    /// <summary>고인 변경 시 동시에 출상 처리할 기존 고인 ID. 값이 있으면 저장 시 기존 고인을 출상하고 새 고인을 등록한다.</summary>
    [Parameter] public string? ReplaceDeceasedId { get; set; }

    /// <summary>고인 변경 안내 문구에 표시할 기존 고인명.</summary>
    [Parameter] public string? ReplaceDeceasedName { get; set; }

    /// <summary>고인 변경 안내 문구에 표시할 호실명.</summary>
    [Parameter] public string? ReplaceRoomName { get; set; }

    /// <summary>저장했다. 목록을 다시 읽는 것은 부모가 한다.</summary>
    [Parameter] public EventCallback OnSaved { get; set; }

    /// <summary>팝업이 아니라 화면 본문으로 선다. 그때는 <see cref="Visible"/> 을 보지 않고, 저장해도 닫히지 않는다.</summary>
    [Parameter] public bool Inline { get; set; }

    /// <summary>고인 자료를 읽었다(저장 뒤 다시 읽었을 때도 온다). 화면이 탭 이름을 고인명으로 바꾸는 데 쓴다.</summary>
    [Parameter] public EventCallback<DeceasedDetail?> OnLoaded { get; set; }

    /// <summary>Inline 에서 「목록으로」를 눌렀다.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    private DeceasedDetail? _form;
    private string? _loadedFor;
    private ConfirmDialog? _confirm;
    private bool _statusChanging;

    /// <summary>열었을 때의 장례 상태. 상태 변경 여부와 발인 복구 판정에 쓴다.</summary>
    private string? _originalStatus;

    internal sealed record StatusOption(string Code, string Name);

    internal static readonly StatusOption[] StatusOptions =
    [
        new("FUNERAL_IN_PROGRESS", "진행 중"),
        new("FUNERAL_DEPARTURE_COMPLETED", "발인 완료"),
        new("COMPLETED", "종료"),
    ];

    internal static bool IsOccupyingStatus(string? status) =>
        string.Equals(status, "FUNERAL_IN_PROGRESS", StringComparison.Ordinal);

    internal static string StatusText(string? status) => status switch
    {
        "FUNERAL_IN_PROGRESS" => "진행 중",
        "FUNERAL_DEPARTURE_COMPLETED" => "발인 완료",
        "COMPLETED" => "종료",
        _ => status ?? "-",
    };

    internal static string StatusBadgeClass(string? status) => status switch
    {
        "FUNERAL_IN_PROGRESS" => "jsini-badge--warn",
        "FUNERAL_DEPARTURE_COMPLETED" or "COMPLETED" => "jsini-badge--on",
        _ => string.Empty,
    };

    internal static string BuildRoomConflictConfirmMessage(
        DeceasedStatusConflict conflict, string? targetDeceasedName, string targetStatus)
    {
        var roomLabel = string.IsNullOrWhiteSpace(conflict.RoomName) ? "해당 호실" : conflict.RoomName;
        var occupantLabel = string.IsNullOrWhiteSpace(conflict.OccupyingDeceasedName)
            ? "다른 고인"
            : $"故 {conflict.OccupyingDeceasedName}";
        var targetLabel = string.IsNullOrWhiteSpace(targetDeceasedName)
            ? "선택한 고인"
            : $"故 {targetDeceasedName.Trim()}";
        var statusLabel = StatusText(targetStatus);

        return $"{roomLabel}에 현재 {occupantLabel} 님이 입실 중입니다.\n"
             + $"{occupantLabel} 님을 발인 처리하고 {targetLabel} 님의 상태를 「{statusLabel}」(으)로 변경하시겠습니까?";
    }

    private string CurrentSavedStatus =>
        string.IsNullOrWhiteSpace(_originalStatus) ? (_form?.Status ?? "FUNERAL_IN_PROGRESS") : _originalStatus;

    private bool IsStatusDirty =>
        _form is not null && !string.Equals(_form.Status, CurrentSavedStatus, StringComparison.Ordinal);

    private void OnStatusChanged(string? status)
    {
        if (_form is null || string.IsNullOrWhiteSpace(status))
        {
            return;
        }

        _form.Status = status;
    }

    /// <summary>열린 탭. 다른 고인을 열면 첫 탭으로 돌아간다 — 앞 사람을 보던 탭에 머물면 인적 사항을 못 본 채 저장하게 된다.</summary>
    private int _tab;

    private static string CountText(string name, int count) => count > 0 ? $"{name} ({count})" : name;

    // ── 시설 고르기: 고인 호실이 속한 건물에 지정된 시설 ──
    private IReadOnlyList<BuildingFacility> _facilityChoices = [];
    private string? _facilityChoicesFor;
    private bool _facilityLoading;

    /// <summary>시설을 고를 건물 — 고른 호실의 건물. 호실을 안 바꿨으면 고인이 든 호실의 건물(서버 값)이고,
    /// 호실이 없으면 건물 고르개의 값. 호실 고르개는 보는 사람이 맡은 건물만 담아서 거기서만 찾으면 고인의 건물을 놓친다.</summary>
    private string? FacilityBuildingId =>
        _rooms.FirstOrDefault(r => r.Id == _form?.RoomId)?.BuildingId
        ?? (_form?.RoomId is { Length: > 0 } roomId && roomId == _originalRoomId ? _form.BuildingId : null)
        ?? _pickBuildingId;

    private bool IsNew => string.IsNullOrEmpty(DeceasedId);

    private bool IsReplace => !string.IsNullOrWhiteSpace(ReplaceDeceasedId);

    private string PopupTitle => IsReplace ? "고인 변경" : IsNew ? "고인 등록" : "고인 수정";

    // ── 호실 고르기: 할당된 건물 → 층 → 호실 ──
    private IReadOnlyList<Building> _buildings = [];
    private IReadOnlyList<Floor> _floors = [];

    /// <summary>고를 수 있는 호실 — 빈 호실에 지금 호실을 더한 것. 지금 호실은 차 있어서 빈 호실 목록에 안 온다.</summary>
    private List<Room> _rooms = [];

    private string? _pickBuildingId;
    private string? _pickFloorId;

    /// <summary>열었을 때의 호실. 저장할 때 이것과 같으면 호실을 보내지 않는다.</summary>
    private string? _originalRoomId;

    /// <summary>발인한 고인은 서버가 호실 지정을 거절하고, 고인 변경에서는 기존 고인의 호실로 고정한다.</summary>
    private bool CanPickRoom => !IsReplace && (IsNew || _form?.Status == "FUNERAL_IN_PROGRESS");

    private IReadOnlyList<Floor> FloorChoices =>
        [.. _floors.Where(f => _pickBuildingId is null || f.BuildingId == _pickBuildingId)
                   .Where(f => _rooms.Any(r => r.FloorId == f.Id))];

    private IReadOnlyList<Room> RoomChoices =>
        [.. _rooms.Where(r => (_pickBuildingId is null || r.BuildingId == _pickBuildingId)
                              && (_pickFloorId is null || r.FloorId == _pickFloorId))];

    // ── 호실 연결 장비: 고른 호실에 연결된 장비 목록 ──
    private IReadOnlyList<Device> _roomDevices = [];
    private string? _roomDevicesFor;
    private bool _roomDevicesLoading;

    internal static string DeviceDetailHref(string deviceId) =>
        $"/funeral/building/device/{Uri.EscapeDataString(deviceId)}";

    private static string DeviceTypeName(string? code) =>
        string.IsNullOrWhiteSpace(code)
            ? string.Empty
            : DeviceDetailPanel.TypeOptions.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.Ordinal))?.Name ?? code;

    private static string DeviceMetaText(Device device)
    {
        var parts = new List<string>(2);
        var typeName = DeviceTypeName(device.DeviceType);

        if (!string.IsNullOrWhiteSpace(typeName))
        {
            parts.Add(typeName);
        }

        if (!string.IsNullOrWhiteSpace(device.Code))
        {
            parts.Add(device.Code);
        }

        return string.Join(" · ", parts);
    }

    private Task PickBuildingAsync(string? id)
    {
        _pickBuildingId = id;
        _pickFloorId = null;

        if (_form is not null && RoomChoices.All(r => r.Id != _form.RoomId))
        {
            _form.RoomId = IsNew ? null : _originalRoomId;
        }

        return Task.WhenAll(LoadFacilityChoicesAsync(), LoadRoomDevicesAsync());
    }

    private Task PickFloorAsync(string? id)
    {
        _pickFloorId = id;

        if (id is not null && _floors.FirstOrDefault(f => f.Id == id) is { } floor)
        {
            _pickBuildingId = floor.BuildingId;
        }

        if (_form is not null && RoomChoices.All(r => r.Id != _form.RoomId))
        {
            _form.RoomId = IsNew ? null : _originalRoomId;
        }

        return Task.WhenAll(LoadFacilityChoicesAsync(), LoadRoomDevicesAsync());
    }

    /// <summary>호실을 먼저 골라도 건물·층이 따라 채워진다.</summary>
    private Task PickRoomAsync(string? id)
    {
        if (_form is null) return Task.CompletedTask;

        _form.RoomId = id;

        if (_rooms.FirstOrDefault(r => r.Id == id) is { } room)
        {
            _pickBuildingId = room.BuildingId;
            _pickFloorId = room.FloorId;
        }

        return Task.WhenAll(LoadFacilityChoicesAsync(), LoadRoomDevicesAsync());
    }

    /// <summary>호실이 바뀌었을 때만 그 호실에 연결된 장비를 다시 읽는다. 못 읽어도 폼은 그대로 쓴다.</summary>
    private async Task LoadRoomDevicesAsync()
    {
        var roomId = string.IsNullOrWhiteSpace(_form?.RoomId) ? null : _form.RoomId;
        if (string.Equals(roomId, _roomDevicesFor, StringComparison.Ordinal))
        {
            return;
        }

        _roomDevicesFor = roomId;
        _roomDevices = [];

        if (roomId is null)
        {
            _roomDevicesLoading = false;
            return;
        }

        _roomDevicesLoading = true;
        try
        {
            var list = await Api.GetDevicesAsync(roomId: roomId);

            // 그 사이 호실을 또 바꿨으면 늦게 온 목록은 버린다.
            if (string.Equals(roomId, _roomDevicesFor, StringComparison.Ordinal))
            {
                _roomDevices = [.. list
                    .OrderBy(d => d.SortOrder)
                    .ThenBy(d => d.Name, StringComparer.CurrentCulture)];
            }
        }
        catch (ApiException)
        {
            if (string.Equals(roomId, _roomDevicesFor, StringComparison.Ordinal))
            {
                _roomDevices = [];
            }
        }
        finally
        {
            if (string.Equals(roomId, _roomDevicesFor, StringComparison.Ordinal))
            {
                _roomDevicesLoading = false;
            }
        }
    }

    /// <summary>건물이 바뀌었을 때만 그 건물의 시설을 다시 읽는다. 못 읽어도 폼은 그대로 쓴다.</summary>
    private async Task LoadFacilityChoicesAsync()
    {
        var buildingId = FacilityBuildingId;
        if (string.Equals(buildingId, _facilityChoicesFor, StringComparison.Ordinal))
        {
            return;
        }

        _facilityChoicesFor = buildingId;
        _facilityChoices = [];

        if (buildingId is null)
        {
            return;
        }

        _facilityLoading = true;
        try
        {
            var list = await Api.GetBuildingFacilitiesAsync(buildingId, assignedOnly: true);

            // 그 사이 건물을 또 바꿨으면 늦게 온 목록은 버린다.
            if (string.Equals(buildingId, _facilityChoicesFor, StringComparison.Ordinal))
            {
                _facilityChoices = list;
            }
        }
        catch (ApiException)
        {
            _facilityChoices = [];
        }
        finally
        {
            _facilityLoading = false;
        }
    }

    private async Task LoadRoomChoicesAsync(string? currentRoomId)
    {
        var buildings = Api.GetMyBuildingsAsync();
        var floors = Api.GetMyFloorsAsync();
        var available = Api.GetAvailableRoomsAsync();
        await Task.WhenAll(buildings, floors, available);

        _buildings = buildings.Result;
        var mine = _buildings.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        _floors = [.. floors.Result.OrderBy(f => f.SortOrder)];

        var floorOrder = _floors.Select((f, i) => (f.Id, i)).ToDictionary(x => x.Id, x => x.i);
        _rooms = [.. available.Result.Where(r => r.BuildingId is not null && mine.Contains(r.BuildingId))];

        if (!string.IsNullOrEmpty(currentRoomId) && _rooms.All(r => r.Id != currentRoomId))
        {
            // 지금 호실은 이 고인이 차지하고 있어 빈 호실에 없다. 건물·층을 채우려고 호실 목록에서 찾는다.
            var all = await Api.GetRoomsAsync();
            if (all.FirstOrDefault(r => r.Id == currentRoomId) is { } current)
            {
                _rooms.Add(current);
            }
        }

        _rooms = [.. _rooms
            .OrderBy(r => r.FloorId is not null && floorOrder.TryGetValue(r.FloorId, out var i) ? i : int.MaxValue)
            .ThenBy(r => r.SortOrder)
            .ThenBy(r => r.Name, StringComparer.Ordinal)];
    }

    // 계약자·담당은 없을 수 있다. 폼이 늘 쓸 수 있게 빈 것을 채워 둔다 —
    // null 인 채로 두면 칸마다 null 검사를 적게 되고, 한 곳은 반드시 빠진다.
    private DeceasedContractor Contractor => _form!.Contractor ??= new DeceasedContractor();
    private DeceasedManager Manager => _form!.Manager ??= new DeceasedManager();

    protected override async Task OnParametersSetAsync()
    {
        if (!Visible && !Inline)
        {
            _loadedFor = null;
            return;
        }

        // 같은 대상을 다시 열면 그대로 둔다 — 다시 읽으면 쓰던 값이 날아간다.
        var key = $"{DeceasedId ?? "(new)"}|{ReplaceDeceasedId ?? string.Empty}|{PresetRoomId ?? string.Empty}";
        if (string.Equals(_loadedFor, key, StringComparison.Ordinal))
        {
            return;
        }

        _loadedFor = key;
        _tab = 0;
        await LoadAsync2();
    }

    private Task LoadAsync2() => LoadAsync(async () =>
    {
        _form = IsNew
            ? new DeceasedDetail { Age = 70, RoomId = string.IsNullOrWhiteSpace(PresetRoomId) ? null : PresetRoomId }
            : await Api.GetDeceasedDetailAsync(DeceasedId!) ?? new DeceasedDetail { Id = DeceasedId! };

        // 신규 등록(고인 변경 포함)에서는 미리 지정한 호실도 저장 요청에 그대로 보낸다.
        _originalRoomId = IsNew ? null : _form.RoomId;
        _originalStatus = IsNew ? "FUNERAL_IN_PROGRESS" : _form.Status;
        _pickBuildingId = null;
        _pickFloorId = null;

        // 호실 고르개를 못 채워도 나머지는 고칠 수 있게 둔다.
        try
        {
            await LoadRoomChoicesAsync(_form.RoomId);
        }
        catch (ApiException)
        {
            _buildings = [];
            _floors = [];
            _rooms = [];
        }

        if (_rooms.FirstOrDefault(r => r.Id == _form.RoomId) is { } room)
        {
            _pickBuildingId = room.BuildingId;
            _pickFloorId = room.FloorId;
        }
        else if (_buildings.Count == 1)
        {
            _pickBuildingId = _buildings[0].Id;
        }

        _facilityChoicesFor = null;
        _roomDevicesFor = null;
        await Task.WhenAll(LoadFacilityChoicesAsync(), LoadRoomDevicesAsync());

        await OnLoaded.InvokeAsync(_form);

        return 1;
    }, string.Empty, "고인 자료를 읽지 못했습니다");

    private void AddMourner()
    {
        var mourners = _form!.Mourners;

        ShowMourners([.. mourners, new DeceasedMourner
        {
            SortOrder = mourners.Count,

            // 첫 상주는 대표로 둔다. 대표가 하나도 없으면 현황판의 「상주」 칸이
            // 빈다 — 등록하고 나서야 알게 되는 종류의 빠짐이다.
            IsChief = mourners.Count == 0,
        }]);
    }

    /// <summary>상주 표의 아이콘 권한을 따질 메뉴. 상세 화면은 권한표에 없어 고인 관리를 따른다([ScreenAccess] 와 같은 부모).</summary>
    private const string MournerAccessPath = "/funeral/deceased";

    /// <summary>체크한 상주. 아래 띠의 삭제가 이 줄을 뺀다.</summary>
    private DeceasedMourner? _pickedMourner;

    /// <summary>아래 띠의 삭제. 저장 전 목록에서만 빼므로 묻지 않는다 — 「저장」을 안 누르면 그대로다.</summary>
    private void RemoveMourners(IReadOnlyList<DeceasedMourner> picked)
    {
        var rest = _form!.Mourners.Where(m => !picked.Contains(m)).ToList();

        // 대표를 빼면 남은 첫 상주가 잇는다 — 위 AddMourner 와 같은 까닭이다.
        if (picked.Any(m => m.IsChief) && rest.Count > 0 && !rest.Any(m => m.IsChief))
        {
            rest[0].IsChief = true;
        }

        _pickedMourner = null;
        ShowMourners(rest);
    }

    private void MoveMourner(DeceasedMourner mourner, int step)
    {
        var order = _form!.Mourners.ToList();
        var from = order.IndexOf(mourner);
        var to = from + step;

        if (from < 0 || to < 0 || to >= order.Count)
        {
            return;
        }

        (order[from], order[to]) = (order[to], order[from]);
        ShowMourners(order);
    }

    /// <summary>줄을 끌어다 놓았다. 표는 스스로 옮기지 않으므로 목록에서 옮긴다.</summary>
    private void OnMournerDropped(DevExpress.Blazor.GridItemsDroppedEventArgs e)
    {
        if (e.DroppedItems.FirstOrDefault() is not DeceasedMourner moved
            || e.TargetItem is not DeceasedMourner target
            || ReferenceEquals(moved, target))
        {
            return;
        }

        var order = _form!.Mourners.ToList();
        order.Remove(moved);

        // 뽑아낸 뒤에 자리를 찾는다. 먼저 찾으면 아래로 옮길 때 한 칸 어긋난다.
        var at = order.IndexOf(target);

        if (at < 0)
        {
            return;
        }

        order.Insert(e.DropPosition == DevExpress.Blazor.GridItemDropPosition.Before ? at : at + 1, moved);
        ShowMourners(order);
    }

    /// <summary>목록을 새 것으로 갈아 끼운다. 같은 목록 안에서 넣고 빼면 표가 바뀐 줄 모르고 옛 줄을 그린다.</summary>
    private void ShowMourners(List<DeceasedMourner> mourners) => _form!.Mourners = mourners;

    /// <summary>대표 상주는 한 명이다. 새로 고르면 앞의 것을 푼다 — 둘이 되면 현황판이 어느 쪽을 보일지 서버가 임의로 정한다.</summary>
    private void SetChief(DeceasedMourner mourner, bool value)
    {
        if (value)
        {
            foreach (var other in _form!.Mourners)
            {
                other.IsChief = false;
            }
        }

        mourner.IsChief = value;
    }

    /// <summary>장례 상태만 즉시 변경한다. 발인·종료 고인을 진행 중으로 되돌릴 때 같은 호실에 입실 중인 고인이 있으면 확인 후 처리한다.</summary>
    private async Task ChangeStatusAsync()
    {
        if (_form is null || IsNew || IsReplace || string.IsNullOrWhiteSpace(DeceasedId) || !IsStatusDirty)
        {
            return;
        }

        var targetStatus = _form.Status;
        var targetRoomId = _form.RoomId;
        var deceasedName = string.IsNullOrWhiteSpace(_form.Name) ? "고인" : $"故 {_form.Name.Trim()}";
        var statusLabel = StatusText(targetStatus);

        _statusChanging = true;
        try
        {
            var result = await Api.ChangeDeceasedStatusAsync(DeceasedId, new DeceasedStatusChangeRequest
            {
                Status = targetStatus,
                RoomId = targetRoomId,
                DepartExistingOccupant = false,
            });

            if (result is null)
            {
                Say("고인 상태를 변경하지 못했습니다.", NoticeTone.Error);
                return;
            }

            if (!result.Changed && result.Conflict is { } conflict)
            {
                if (_confirm is null || !await _confirm.AskAsync(
                        BuildRoomConflictConfirmMessage(conflict, _form.Name, targetStatus),
                        title: "입실 중인 고인 확인",
                        confirmText: "발인 처리 후 변경",
                        confirmStyle: ButtonRenderStyle.Danger))
                {
                    return;
                }

                result = await Api.ChangeDeceasedStatusAsync(DeceasedId, new DeceasedStatusChangeRequest
                {
                    Status = targetStatus,
                    RoomId = targetRoomId,
                    DepartExistingOccupant = true,
                });

                if (result is null || !result.Changed)
                {
                    Say("고인 상태를 변경하지 못했습니다.", NoticeTone.Error);
                    return;
                }

                var departedName = string.IsNullOrWhiteSpace(result.DepartedOccupantName)
                    ? conflict.OccupyingDeceasedName
                    : result.DepartedOccupantName;

                Say($"故 {departedName} 님을 발인 처리하고 {deceasedName} 님의 상태를 「{statusLabel}」(으)로 변경했습니다.");
            }
            else
            {
                Say($"{deceasedName} 님의 상태를 「{statusLabel}」(으)로 변경했습니다.");
            }

            await LoadAsync2();
            await OnSaved.InvokeAsync();
        }
        catch (ApiException ex)
        {
            Say($"상태를 변경하지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _statusChanging = false;
        }
    }

    private async Task SaveAsync()
    {
        if (_form is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_form.Name))
        {
            Say("고인명을 넣으십시오.", NoticeTone.Warning);
            return;
        }

        // 서버 DTO 의 DeathDate 는 null 을 못 받는다(DB 도 NOT NULL). 비운 채 보내면 본문 바인딩에서
        // 이유 없는 400 이 난다 — 등록 폼은 이 칸이 비어서 시작하므로 여기서 먼저 막는다.
        if (_form.DeathDate is null)
        {
            Say("임종 일자를 넣으십시오.", NoticeTone.Warning);
            return;
        }

        if (_form.Mourners.Any(m => string.IsNullOrWhiteSpace(m.Name)))
        {
            Say("이름이 비어 있는 상주가 있습니다.", NoticeTone.Warning);
            return;
        }

        // 상주 순서를 화면에 보이는 대로 매긴다. 안 매기면 서버가 넣은 순서를
        // 쓰는데, 그것이 화면 순서와 달라 다시 열었을 때 뒤바뀌어 보인다.
        for (var i = 0; i < _form.Mourners.Count; i++)
        {
            _form.Mourners[i].SortOrder = i;
        }

        var pickedRoomId = _form.RoomId;
        var reenteringRoom = !IsNew && !IsReplace
            && !IsOccupyingStatus(CurrentSavedStatus)
            && IsOccupyingStatus(_form.Status);
        var departExistingOccupant = false;
        string? departedOccupantName = null;

        if (reenteringRoom && !string.IsNullOrWhiteSpace(DeceasedId))
        {
            DeceasedStatusConflict? conflict;
            try
            {
                conflict = await Api.CheckDeceasedRoomConflictAsync(DeceasedId, pickedRoomId);
            }
            catch (ApiException ex)
            {
                Say($"호실 입실 여부를 확인하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                return;
            }

            if (conflict is not null)
            {
                if (_confirm is null || !await _confirm.AskAsync(
                        BuildRoomConflictConfirmMessage(conflict, _form.Name, _form.Status),
                        title: "입실 중인 고인 확인",
                        confirmText: "발인 처리 후 변경",
                        confirmStyle: ButtonRenderStyle.Danger))
                {
                    return;
                }

                departExistingOccupant = true;
                departedOccupantName = conflict.OccupyingDeceasedName;
            }
        }

        // 호실은 바꾼 때(또는 발인·종료 고인이 다시 입실할 때)만 보낸다. 안 바꾼 값을 보내면 열어 둔 사이 목록에서 옮긴 호실을 되돌린다.
        if (!IsNew && !reenteringRoom && string.Equals(pickedRoomId, _originalRoomId, StringComparison.Ordinal))
        {
            _form.RoomId = null;
        }

        _form.DepartExistingOccupant = departExistingOccupant;

        bool saved;
        try
        {
            if (IsReplace)
            {
                var oldName = string.IsNullOrWhiteSpace(ReplaceDeceasedName) ? "기존 고인" : $"故 {ReplaceDeceasedName}";
                saved = await RunAsync(
                    () => Api.ReplaceDeceasedAsync(ReplaceDeceasedId!, _form),
                    $"{oldName} 님을 출상 처리하고 故 {_form.Name.Trim()} 님을 등록했습니다.",
                    "고인을 변경하지 못했습니다");
            }
            else
            {
                var okMessage = departExistingOccupant && !string.IsNullOrWhiteSpace(departedOccupantName)
                    ? $"故 {departedOccupantName} 님을 발인 처리하고 故 {_form.Name.Trim()} 님의 상태를 「{StatusText(_form.Status)}」(으)로 저장했습니다."
                    : IsNew ? "등록했습니다." : "저장했습니다.";

                saved = await RunAsync(
                    () => Api.SaveDeceasedDetailAsync(IsNew ? null : DeceasedId, _form),
                    okMessage,
                    IsNew ? "등록하지 못했습니다" : "저장하지 못했습니다");
            }
        }
        finally
        {
            _form.RoomId = pickedRoomId;
            _form.DepartExistingOccupant = false;
        }

        if (!saved)
        {
            return;
        }

        if (Inline)
        {
            // 화면은 그대로 둔다. 다시 읽어야 바뀐 호실이 「열었을 때의 호실」이 되어 다음 저장이 호실을 또 보내지 않는다.
            await LoadAsync2();
            await OnSaved.InvokeAsync();
            return;
        }

        await OnVisibleChanged(false);
        await OnSaved.InvokeAsync();
    }

    // ── 시설 사용 ──
    // 고인 호실의 건물에 지정된 시설을 체크로 넣고 뺀다. 이 값이 정산으로 간다.

    private bool IsFacilityUsed(BuildingFacility choice) =>
        _form?.Facilities.Any(f => f.FacilityId == choice.FacilityId) == true;

    /// <summary>체크하면 그 자리에서 사용으로 들어간다 — 사용량 1, 건물 단가. 풀면 그 시설의 줄이 빠진다.</summary>
    private void ToggleFacility(BuildingFacility choice, bool on)
    {
        if (_form is null) return;

        if (!on)
        {
            _form.Facilities.RemoveAll(f => f.FacilityId == choice.FacilityId);
            return;
        }

        if (IsFacilityUsed(choice)) return;

        _form.Facilities.Add(new DeceasedFacility
        {
            FacilityId = choice.FacilityId,
            FacilityType = choice.Name,
            UseHours = 1,
            UnitPrice = choice.EffectivePrice,
            TotalPrice = choice.EffectivePrice,
        });
    }

    /// <summary>줄의 과금 단위. 고를 목록에 없으면(다른 건물로 옮겼거나 옛 줄) 시간으로 본다 — 원래 이 칸이 시간이었다.</summary>
    private string ChargeUnitOf(DeceasedFacility facility) =>
        _facilityChoices.FirstOrDefault(c => c.FacilityId == facility.FacilityId)?.ChargeUnit ?? "HOUR";

    private string UnitLabelOf(DeceasedFacility facility) => FacilityChargeUnits.NameOf(ChargeUnitOf(facility));

    /// <summary>시작·종료를 넣으면 과금 단위로 사용량과 금액이 채워진다(1회 과금은 그대로 둔다). 손으로도 고칠 수 있다.</summary>
    private void SetFacilityTime(DeceasedFacility facility, DateTime? start, DateTime? end)
    {
        if (start is not null)
        {
            facility.StartTime = start;
        }

        if (end is not null)
        {
            facility.EndTime = end;
        }

        if (facility.StartTime is { } from && facility.EndTime is { } to && to > from)
        {
            var span = to - from;
            switch (ChargeUnitOf(facility))
            {
                case "HOUR":
                    SetFacilityHours(facility, Math.Round(span.TotalHours, 1));
                    break;
                case "DAY":
                    SetFacilityHours(facility, Math.Max(1, Math.Ceiling(span.TotalDays)));
                    break;
            }
        }
    }

    private static void SetFacilityHours(DeceasedFacility facility, double hours)
    {
        facility.UseHours = hours;
        facility.TotalPrice = Math.Round(facility.UnitPrice * (decimal)hours);
    }

    private static void SetFacilityPrice(DeceasedFacility facility, decimal price)
    {
        facility.UnitPrice = price;
        facility.TotalPrice = Math.Round(price * (decimal)facility.UseHours);
    }

    // ── 영정사진 ──
    // 올리기·대표 고르기는 PortraitEditor 가 하고 고인에도 바로 넣는다. 여기는 폼에 옮겨 담기만 한다 — 안 담으면 묶음 저장이 옛 값으로 되돌린다.

    private void OnPortraitChanged(PortraitChange change)
    {
        if (_form is null) return;

        _form.MemorialPhotoGroupId = change.GroupId;
        _form.MemorialPhotoFileId = change.FileId;
        _form.MemorialPhotoUrl = change.Url;
        _form.MemorialEditedPhotoFileId = null;
        _form.MemorialEditedPhotoUrl = null;
    }

    private Task CloseAsync() => Inline ? OnClose.InvokeAsync() : OnVisibleChanged(false);

    private async Task OnVisibleChanged(bool visible)
    {
        Visible = visible;

        if (!visible)
        {
            _form = null;
            _loadedFor = null;
            _originalStatus = null;
            _statusChanging = false;
            _roomDevices = [];
            _roomDevicesFor = null;
            _roomDevicesLoading = false;
        }

        await VisibleChanged.InvokeAsync(visible);
    }
}
