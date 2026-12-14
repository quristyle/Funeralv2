using DevExpress.Blazor;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DeviceList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private DeviceStatusRelay Status { get; set; } = default!;

    /// <summary>호실 칸 마우스 오버 툴팁에 담을 정보(건물·층·호실·연결된 장비 목록).</summary>
    internal sealed record RoomTooltipInfo(
        string RoomName,
        string BuildingName,
        string FloorName,
        string? CurrentDeviceId,
        IReadOnlyList<Device> Devices);

    private string? _buildingId;
    private string? _floorId;
    private string? _roomId;

    /// <summary>코드·기기명 검색어. 목록 API 가 받지 않아 읽어 온 줄을 여기서 거른다 — 한 장례식장의 기기는 수십 대라 충분하다.</summary>
    private string? _keyword;

    /// <summary>장비 종류 코드. 목록 API 가 받지 않아 검색어와 같이 읽어 온 줄을 여기서 거른다.</summary>
    private string? _deviceType;

    /// <summary>휴대폰에서 접힌 조회줄에 더 적을 조건(종류 · 검색어).</summary>
    private string ConditionSummary => SchSummary.Of(
        string.IsNullOrEmpty(_deviceType) ? null : TypeName(_deviceType),
        _keyword);

    private IReadOnlyList<Device> _devices = [];

    private CommGrd<Device>? _grid;
    private ConfirmDialog? _confirm;

    /// <summary>오른쪽 상세 판. 저장하지 않은 것이 있는지 묻고, 「수정」이 「기기 정보」 탭을 여는 데 쓴다.</summary>
    private DeviceDetailPanel? _panel;

    private bool _creating;

    /// <summary>휴대폰 폭(≤767px)인가. <c>DxLayoutBreakpoint</c> 가 채운다 — 모바일에서 코드·기기명·종류 세 칸만 남기고 폭을 맞춘다.</summary>
    private bool _isPhone;

    private readonly string _roomTipUid = "fn-rt-" + Guid.NewGuid().ToString("N")[..8];
    private bool _roomTipOpen;
    private string? _roomTipTarget;
    private RoomTooltipInfo? _roomTip;
    private CancellationTokenSource? _roomTipCts;

    private void OnPhoneChanged(bool active)
    {
        _isPhone = active;
        if (active)
        {
            CloseRoomTooltip();
        }
    }

    /// <summary>표에서 고른 줄. 고치는 값은 여기 두지 않는다 — 상세 판이 제 복사본을 들고 고친다.</summary>
    private Device? _selected;

    /// <summary>장비 상태 방송 구독. 화면이 사라질 때 놓는다.</summary>
    private IDisposable? _statusWatch;

    protected override async Task OnInitializedAsync()
    {
        // 목록을 읽기 전에 듣기 시작한다. 읽는 사이 온 방송도 받는다(목록보다 먼저 온 방송은 다음 방송까지 옛 상태로 남는다).
        _statusWatch = Status.Subscribe(OnStatusChanged);

        await ReloadAsync();
    }

    /// <summary>장비가 붙거나 떨어졌다. 목록을 다시 읽지 않는다. 바뀐 것은 상태 한 칸이라 들고 있는 자료에서 그 칸만 고친다.
    /// 허브 스레드에서 불린다 — <c>InvokeAsync</c> 로 회로에 넘겨야 한다.</summary>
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
            // 서버의 최근 연결 시각은 UTC 다. 여기서도 UTC 로 적는다(docs/utc-time.md).
            device.LastSeenAt = AppTime.UtcNow;
        }

        _ = InvokeAsync(StateHasChanged);
    }

    /// <summary>상세 판에 저장하지 않은 것이 있는가.</summary>
    private bool IsDirty => _selected is not null && _panel is { IsDirty: true };

    private Task ReloadAsync() => LoadListAsync(keepPanel: false);

    /// <summary>기기 정보를 저장했다. 왼쪽 줄(이름 · 호실 · IP)을 맞춘다.
    /// 고친 자리가 지금 조건 밖이어도 판은 남긴다 — 저장하자마자 다른 기기로 넘어가면 무엇이 됐는지 확인할 수 없다.</summary>
    private Task OnDeviceSavedAsync() => LoadListAsync(keepPanel: true);

    /// <summary>목록을 다시 읽고 보던 기기를 새 줄로 다시 잡는다. 고치던 값은 그대로 둔다 — 다른 줄을 지우거나 새로 등록했다고 고치던 것이 사라지면 안 된다.
    /// 보던 기기가 조건 밖으로 빠졌으면 판을 닫되(표의 자동 선택이 첫 줄을 연다), 고치던 것이 있거나 <paramref name="keepPanel"/> 이면 남긴다.</summary>
    private Task LoadListAsync(bool keepPanel) => LoadAsync(async () =>
    {
        CloseRoomTooltip();

        // 이름을 붙여 넘긴다. 첫 인자가 companyId 라 자리로 넘기면 건물이 회사 자리에 들어가 조건이 어긋난다.
        var devices = await Api.GetDevicesAsync(
            buildingId: _buildingId, floorId: _floorId, roomId: _roomId);
        _devices = MatchKeyword(MatchType(devices, _deviceType), _keyword);

        if (_selected is { } current)
        {
            var fresh = _devices.FirstOrDefault(d => string.Equals(d.Id, current.Id, StringComparison.Ordinal));

            if (fresh is not null)
            {
                _selected = fresh;
            }
            else if (!keepPanel && !IsDirty)
            {
                ClosePanel();
            }
        }

        return _devices.Count;
    }, "조건에 맞는 기기가 없습니다.", "기기 목록을 읽지 못했습니다");

    /// <summary>코드나 기기명에 검색어가 들어 있는 줄만 남긴다. 대소문자는 가리지 않는다.</summary>
    internal static IReadOnlyList<Device> MatchKeyword(IReadOnlyList<Device> devices, string? keyword)
    {
        var k = keyword?.Trim();
        if (string.IsNullOrEmpty(k))
        {
            return devices;
        }

        return [.. devices.Where(d =>
            (d.Code?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false)
            || (d.Name?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false))];
    }

    /// <summary>고른 장비 종류의 줄만 남긴다. 고르지 않았으면 그대로 돌려준다.</summary>
    internal static IReadOnlyList<Device> MatchType(IReadOnlyList<Device> devices, string? deviceType)
    {
        if (string.IsNullOrEmpty(deviceType))
        {
            return devices;
        }

        return [.. devices.Where(d => string.Equals(d.DeviceType, deviceType, StringComparison.Ordinal))];
    }

    /// <summary>표가 고른 줄을 알려 왔다. 같은 기기면 줄 객체만 갈아 끼우고, 다른 기기면 고치던 것이 있을 때 먼저 묻는다.</summary>
    private async Task SelectAsync(Device? device)
    {
        if (device is not null && string.Equals(device.Id, _selected?.Id, StringComparison.Ordinal))
        {
            _selected = device;
            return;
        }

        if (!await ConfirmLeaveAsync())
        {
            return;
        }

        _selected = device;
    }

    /// <summary>줄의 「수정」·두 번 누르기. 그 줄을 고르고 「기기 정보」 탭을 연다.</summary>
    private async Task EditAsync(Device device)
    {
        if (!string.Equals(device.Id, _selected?.Id, StringComparison.Ordinal))
        {
            await SelectAsync(device);
        }

        // 묻는 창에서 머물기를 골랐으면 고른 기기가 그대로다 — 탭도 옮기지 않는다.
        // 판이 아직 없으면(처음 고르는 줄) 그 판이 「기기 정보」로 열리므로 할 일이 없다.
        if (string.Equals(device.Id, _selected?.Id, StringComparison.Ordinal))
        {
            _panel?.ShowInfoTab();
        }
    }

    private void ClosePanel() => _selected = null;

    /// <summary>고치던 것이 있으면 버릴지 묻는다. 탭을 옮길 때는 묻지 않는다 — 값은 상세 판이 들고 있어 탭을 오가도 남는다.</summary>
    private async Task<bool> ConfirmLeaveAsync()
    {
        if (!IsDirty || _confirm is null || _panel is null)
        {
            return true;
        }

        var ok = await _confirm.AskAsync(
            $"「{_selected?.Name}」 의 {_panel.DirtyWhere} 에 저장하지 않은 변경이 있습니다.\n옮기면 고친 것이 사라집니다.",
            "저장하지 않은 변경",
            "버리고 옮기기",
            ButtonRenderStyle.Warning);

        if (!ok)
        {
            await RestoreHighlightAsync();
        }

        return ok;
    }

    /// <summary>표가 칠해 둔 새 줄을 고르던 줄로 되돌린다 — 같은 값을 다시 넘기지 않으면 DxGrid 가 바뀐 것으로 보지 않아 강조가 누른 줄에 남는다.</summary>
    private async Task RestoreHighlightAsync()
    {
        if (_grid?.Grid is not { } grid)
        {
            return;
        }

        if (_selected is null)
        {
            grid.ClearSelection();
            return;
        }

        grid.SelectDataItem(_selected);
        await grid.SetFocusedDataItemAsync(_selected);
    }

    /// <summary>장비 유형 코드를 사람이 읽는 말로. 정본은 상세 판에 있다.</summary>
    private static string TypeName(string? code) => DeviceDetailPanel.TypeName(code);

    private void OpenNew() => _creating = true;

    /// <summary>기기를 지운다. 화면 표시 설정·장식·문구가 딸려 있어 서버가 함께 정리하거나 남은 것이 있으면 막는다.</summary>
    private async Task DeleteAsync(Device device)
    {
        if (await RunAsync(() => Api.DeleteDeviceAsync(device.Id),
                $"{device.Name} 을 지웠습니다.", "지우지 못했습니다"))
        {
            if (string.Equals(_selected?.Id, device.Id, StringComparison.Ordinal))
            {
                ClosePanel();
            }

            await ReloadAsync();
        }
    }

    private Task PowerAsync(string code, string state) => RunAsync(
        () => Api.SetDeviceScreenPowerAsync(code, state),
        $"{code} 화면을 {(state == "ON" ? "켜" : "꺼")}도록 보냈습니다.",
        "명령을 보내지 못했습니다");

    private Task RestartAsync(string code) => RunAsync(
        () => Api.RestartDeviceAppAsync(code),
        $"{code} 플레이어를 다시 시작하도록 보냈습니다.",
        "명령을 보내지 못했습니다");

    /// <summary>플레이어에게 새 판을 확인하라고 시킨다. 서버는 파일을 나르지 않고 플레이어가 릴리스 조회와 판정을 스스로 한다.
    /// 새 판이 없으면 아무 일도 없어 확인 창은 두지 않는다.</summary>
    private Task UpdateNowAsync(string code) => RunAsync(
        () => Api.UpdateDeviceNowAsync(code),
        $"{code} 에 새 판 확인을 보냈습니다. 새 판이 없으면 그대로 둡니다.",
        "명령을 보내지 못했습니다");

    // ── 호실 툴팁 ───────────────────────────────────────────

    private string RoomTipAnchorId(int visibleIndex) => $"{_roomTipUid}-{visibleIndex}";

    /// <summary>호실 칸에 마우스를 올렸을 때 툴팁을 연다. 행을 빠르게 훑을 때 깜빡이지 않도록 짧게 기다린 뒤 연다.</summary>
    private async Task OnRoomMouseEnterAsync(Device device, string anchorId)
    {
        var target = "#" + anchorId;
        var preview = BuildRoomTooltip(device, _devices);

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

        _roomTip = BuildRoomTooltip(device, _devices);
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
    internal static RoomTooltipInfo? BuildRoomTooltip(Device device, IReadOnlyList<Device> allDevices)
    {
        if (string.IsNullOrWhiteSpace(device.RoomName))
        {
            return null;
        }

        IReadOnlyList<Device> connected = !string.IsNullOrWhiteSpace(device.RoomId)
            ? allDevices
                .Where(x => string.Equals(x.RoomId, device.RoomId, StringComparison.Ordinal))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name, StringComparer.CurrentCulture)
                .ToList()
            : [device];

        if (connected.Count == 0)
        {
            connected = [device];
        }

        var building = FirstNonBlank(device.BuildingName, device.BuildingShortName)
            ?? connected.Select(x => FirstNonBlank(x.BuildingName, x.BuildingShortName)).FirstOrDefault(x => x is not null)
            ?? "-";
        var floor = FirstNonBlank(device.FloorName, device.FloorShortName)
            ?? connected.Select(x => FirstNonBlank(x.FloorName, x.FloorShortName)).FirstOrDefault(x => x is not null)
            ?? "-";

        return new RoomTooltipInfo(
            device.RoomName.Trim(),
            building,
            floor,
            device.Id,
            connected);
    }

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

    /// <summary>그만 듣는다. 빠뜨리면 죽은 회로가 구독 목록에 쌓인다 — 연결은 프로세스에 하나뿐이다.</summary>
    public void Dispose()
    {
        CancelRoomTipTimer();
        _statusWatch?.Dispose();
    }
}
