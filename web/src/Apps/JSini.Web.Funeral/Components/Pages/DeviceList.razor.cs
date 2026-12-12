using System.Text.Json;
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

    /// <summary>속성 묶음 하나. <c>Relevant</c> 는 이 장비 유형이 쓰는 묶음인가.</summary>
    private sealed record AttributeSection(string Key, string Label, bool Relevant);

    private sealed record Option(string Code, string Name);

    /// <summary>호실 칸 마우스 오버 툴팁에 담을 정보(건물·층·호실·연결된 장비 목록).</summary>
    internal sealed record RoomTooltipInfo(
        string RoomName,
        string BuildingName,
        string FloorName,
        string? CurrentDeviceId,
        IReadOnlyList<Device> Devices);

    /// <summary>묶음별로 어느 장비 유형이 쓰는가. 비우면 모든 유형이 쓴다. 배경 이미지는 영정사진 장비도 쓰므로 media 묶음에 유형이 둘이다.</summary>
    private static readonly (string Key, string Label, string[] Types)[] SectionDefs =
    [
        ("layout", "화면 배치", []),
        ("memorial", "영정사진 · 추모", ["FUNERAL_PORTRAIT"]),
        ("media", "사진 · 영상 · 음악", ["MULTIMEDIA", "FUNERAL_PORTRAIT", "DID"]),
        ("floorGuide", "층별 안내판", ["ROOM_GUIDE"]),
        ("kiosk", "입구 정보 · 키오스크", ["KIOSK", "ENTRANCE_GUIDE"]),
        ("remark", "비고", []),
    ];

    private static readonly Option[] Orientations =
    [
        new("LANDSCAPE", "가로"),
        new("PORTRAIT", "세로"),
    ];

    private static readonly Option[] Alignments =
    [
        new("HORIZONTAL", "가로"),
        new("VERTICAL", "세로"),
    ];

    private static readonly Option[] PhotoEffects =
    [
        new("FADE", "페이드"),
        new("SLIDE", "슬라이드"),
        new("NONE", "없음"),
    ];

    private static readonly Option[] VerticalAligns =
    [
        new("TOP", "위"),
        new("CENTER", "가운데"),
        new("BOTTOM", "아래"),
    ];

    private static readonly Option[] HorizontalAligns =
    [
        new("LEFT", "왼쪽"),
        new("CENTER", "가운데"),
        new("RIGHT", "오른쪽"),
    ];

    private static readonly Dictionary<string, string> TypeNames = new(StringComparer.Ordinal)
    {
        ["FUNERAL_PORTRAIT"] = "영정사진",
        ["MULTIMEDIA"] = "멀티미디어",
        ["ROOM_GUIDE"] = "층별 안내",
        ["ENTRANCE_GUIDE"] = "입구 안내",
        ["KIOSK"] = "키오스크",
        ["DID"] = "DID",
    };

    private string? _buildingId;
    private string? _floorId;
    private string? _roomId;
    private IReadOnlyList<Device> _devices = [];

    // 탭 차례. 머리줄의 저장·되돌리기가 이 값으로 갈린다.
    private const int TabInfo = 0;
    private const int TabDisplay = 1;
    private const int TabEdit = 3;
    private const int TabDeceased = 4;

    private CommGrd<Device>? _grid;
    private ConfirmDialog? _confirm;
    private DeviceScreenEditor? _screenEditor;
    private DeviceDeceasedPanel? _deceasedPanel;

    private bool _creating;
    private int _tab = TabInfo;
    private bool _isEditDirty;
    private int _editorSyncVersion;
    private int _legacySyncVersion;
    private int _deceasedSyncVersion;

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

    /// <summary>표에서 고른 줄. 고치는 값은 여기 두지 않는다 — 치는 대로 목록 글자가 바뀌고 되돌릴 기준도 사라진다.</summary>
    private Device? _selected;

    /// <summary>「기기 정보」 탭이 고치는 복사본과, 열 때 서버에 있던 값.</summary>
    private Device? _form;
    private Device? _formOriginal;

    private DeviceAttribute? _attribute;
    private bool _isNewAttribute;

    /// <summary>화면 표시 설정을 읽었을 때의 모습. 칸이 마흔 개가 넘어 하나씩 견주지 않고 직렬화한 글자로 견준다.</summary>
    private string? _attributeSnapshot;

    private IReadOnlyList<MediaPick> _videos = [];
    private IReadOnlyList<MediaSource> _videoSources = [];
    private IReadOnlyList<MediaPick> _audios = [];
    private IReadOnlyList<MediaSource> _backgrounds = [];

    /// <summary>
    /// 영상·음악 고르개의 한 줄. 닫힌 칸은 약칭을, 펼친 목록은 약칭과 이름을 함께 보인다.
    /// 약칭이 빈 자료가 빈 칸으로 닫히지 않게 <see cref="Label"/> 이 이름으로 대신한다
    /// (DevExpress 의 EditFormat 은 칸 값을 그대로 넣을 뿐 대신할 값을 고르지 못한다).
    /// </summary>
    internal sealed record MediaPick(string Id, string Label, string Name)
    {
        public static MediaPick From(MediaSource m) =>
            new(m.Id, string.IsNullOrWhiteSpace(m.ShortName) ? m.Name : m.ShortName.Trim(), m.Name);
    }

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

    private bool IsInfoDirty =>
        _form is not null && _formOriginal is not null && !DeviceInfoForm.Same(_form, _formOriginal);

    private bool IsAttributeDirty =>
        _attribute is not null && _attributeSnapshot is not null
        && !string.Equals(JsonSerializer.Serialize(_attribute), _attributeSnapshot, StringComparison.Ordinal);

    private bool IsDirty => IsInfoDirty || IsAttributeDirty || _isEditDirty;

    private Task ReloadAsync() => LoadListAsync(keepPanel: false);

    /// <summary>목록을 다시 읽고 보던 기기를 새 줄로 다시 잡는다. 고치던 값은 그대로 둔다 — 다른 줄을 지우거나 새로 등록했다고 고치던 것이 사라지면 안 된다.
    /// 보던 기기가 조건 밖으로 빠졌으면 판을 닫되(표의 자동 선택이 첫 줄을 연다), 고치던 것이 있거나 <paramref name="keepPanel"/> 이면 남긴다.</summary>
    private Task LoadListAsync(bool keepPanel) => LoadAsync(async () =>
    {
        CloseRoomTooltip();

        // 이름을 붙여 넘긴다. 첫 인자가 companyId 라 자리로 넘기면 건물이 회사 자리에 들어가 조건이 어긋난다.
        _devices = await Api.GetDevicesAsync(
            buildingId: _buildingId, floorId: _floorId, roomId: _roomId);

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

        await OpenAsync(device);
    }

    /// <summary>줄의 「수정」·두 번 누르기. 그 줄을 고르고 「기기 정보」 탭을 연다.</summary>
    private async Task EditAsync(Device device)
    {
        if (!string.Equals(device.Id, _selected?.Id, StringComparison.Ordinal))
        {
            await SelectAsync(device);
        }

        // 묻는 창에서 머물기를 골랐으면 고른 기기가 그대로다 — 탭도 옮기지 않는다.
        if (string.Equals(device.Id, _selected?.Id, StringComparison.Ordinal))
        {
            _tab = TabInfo;
        }
    }

    /// <summary>고른 기기의 정보와 화면 표시 설정. 탭은 옮기지 않는다 — 여러 기기의 같은 설정을 차례로 볼 때 매번 탭을 다시 누르지 않게.
    /// 자료 목록은 처음 한 번만 읽는다 — 기기를 바꿀 때마다 읽으면 같은 세 요청이 계속 나간다.</summary>
    private Task OpenAsync(Device? device)
    {
        ClosePanel();
        _selected = device;

        if (device is null)
        {
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            if (_videos.Count == 0 && _audios.Count == 0 && _backgrounds.Count == 0)
            {
                var videos = Api.GetMediaSourcesAsync("VIDEO");
                var audios = Api.GetMediaSourcesAsync("AUDIO");
                var backgrounds = Api.GetMediaSourcesAsync("BACKGROUND");

                await Task.WhenAll(videos, audios, backgrounds);

                _videoSources = videos.Result;
                _videos = [.. videos.Result.Select(MediaPick.From)];
                _audios = [.. audios.Result.Select(MediaPick.From)];
                _backgrounds = backgrounds.Result;
            }

            // 목록 줄에는 없는 칸이 있을 수 있어 한 건을 따로 읽는다(등록·수정 창이 하던 그대로).
            var detail = Api.GetDeviceAsync(device.Id);
            var saved = Api.GetDeviceAttributeAsync(device.Id);

            await Task.WhenAll(detail, saved);

            // 읽는 사이 다른 줄을 골랐으면 늦게 온 값을 버린다.
            if (!ReferenceEquals(_selected, device))
            {
                return 1;
            }

            SetInfo(detail.Result ?? device);
            SetAttribute(saved.Result, device.Id);

            return 1;
        }, "설정을 읽지 못했습니다.", "설정을 읽지 못했습니다");
    }

    private void SetInfo(Device source)
    {
        _form = DeviceInfoForm.Copy(source);
        _formOriginal = DeviceInfoForm.Copy(source);
    }

    /// <summary>한 번도 설정하지 않은 기기는 속성 행이 없다. 기본값을 채운 새 속성을 보여 준다.</summary>
    private void SetAttribute(DeviceAttribute? saved, string deviceId)
    {
        _isNewAttribute = saved is null;
        _attribute = saved ?? Defaults(deviceId);
        _attributeSnapshot = JsonSerializer.Serialize(_attribute);
    }

    private void ClosePanel()
    {
        _selected = null;
        _form = null;
        _formOriginal = null;
        _attribute = null;
        _attributeSnapshot = null;
        _isEditDirty = false;
    }

    /// <summary>고치던 것이 있으면 버릴지 묻는다. 탭을 옮길 때는 묻지 않는다 — 값은 이 화면이 들고 있어 탭을 오가도 남는다.</summary>
    private async Task<bool> ConfirmLeaveAsync()
    {
        if (!IsDirty || _confirm is null)
        {
            return true;
        }

        var parts = new List<string>(3);
        if (IsInfoDirty) parts.Add("기기 정보");
        if (IsAttributeDirty) parts.Add("화면 표시");
        if (_isEditDirty) parts.Add("편집");
        var where = string.Join("·", parts);

        var ok = await _confirm.AskAsync(
            $"「{_selected?.Name}」 의 {where} 에 저장하지 않은 변경이 있습니다.\n옮기면 고친 것이 사라집니다.",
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

    // ── 기기 정보 ─────────────────────────────────────────

    /// <summary>등록·수정 창이 하던 수정 저장 그대로다(같은 검증 · 같은 API). 저장 뒤 목록을 다시 읽어 왼쪽 줄(이름 · 호실 · IP)을 맞춘다.</summary>
    private async Task SaveInfoAsync()
    {
        if (_form is null || _selected is null)
        {
            return;
        }

        if (DeviceInfoForm.Validate(_form, isNew: false) is { } problem)
        {
            Say(problem, NoticeTone.Warning);
            return;
        }

        var id = _selected.Id;
        var form = _form;

        var saved = await RunAsync(
            () => Api.UpdateDeviceAsync(id, form),
            "저장했습니다.",
            "저장하지 못했습니다");

        if (!saved)
        {
            return;
        }

        // 고친 자리가 지금 조건 밖이어도 판은 남긴다 — 저장하자마자 다른 기기로 넘어가면 무엇이 됐는지 확인할 수 없다.
        await LoadListAsync(keepPanel: true);

        await LoadAsync(async () =>
        {
            var detail = await Api.GetDeviceAsync(id);

            if (_selected is not { } current || !string.Equals(current.Id, id, StringComparison.Ordinal))
            {
                return 1;
            }

            SetInfo(detail ?? form);

            // 목록에서 빠졌으면 머리줄 이름이라도 새 값으로 둔다.
            if (detail is not null && !_devices.Contains(current))
            {
                _selected = detail;
            }

            // 호실 배정이 바뀌었을 수 있으므로 「고인」 탭도 새 호실 기준으로 맞춘다.
            _deceasedSyncVersion++;

            return 1;
        }, string.Empty, "기기 자료를 읽지 못했습니다");
    }

    private void RevertInfo()
    {
        if (_formOriginal is not null)
        {
            _form = DeviceInfoForm.Copy(_formOriginal);
        }
    }

    // ── 화면 표시 설정 ──────────────────────────────────────

    /// <summary>서버 값으로 다시 읽는다. 「기기 정보」 탭에서 고치던 것은 건드리지 않는다.</summary>
    private Task RevertAttributeAsync()
    {
        if (_selected is not { } device)
        {
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            var saved = await Api.GetDeviceAttributeAsync(device.Id);

            if (string.Equals(_selected?.Id, device.Id, StringComparison.Ordinal))
            {
                SetAttribute(saved, device.Id);
            }

            return 1;
        }, "설정을 읽지 못했습니다.", "설정을 읽지 못했습니다");
    }

    private static DeviceAttribute Defaults(string deviceId) => new()
    {
        DeviceId = deviceId,
        DisplayOrientation = "LANDSCAPE",
        PortraitOrientation = "HORIZONTAL",
        VideoOrientation = "HORIZONTAL",
        BackgroundOrientation = "HORIZONTAL",
        ContentIntervalSec = 10,
        ScreensaverTimeoutSec = 300,
        MemorialPhotoEffect = "FADE",
        PhotoVerticalAlignment = "TOP",
        PhotoHorizontalAlignment = "CENTER",
        IsDeceasedNameVisible = true,
        IsMediaLoop = true,
        FloorGuideRefreshSec = 60,
        MusicVolume = 50,
    };

    private async Task SaveAttributeAsync()
    {
        if (_attribute is null)
        {
            return;
        }

        var saved = await RunAsync(
            () => Api.UpsertDeviceAttributeAsync(_attribute),
            "저장했습니다. 플레이어가 다음 갱신 때 반영합니다.",
            "설정을 저장하지 못했습니다");

        if (saved)
        {
            await RevertAttributeAsync();
        }
    }

    // ── 화면 편집(장식·문구 배치) ──────────────────────────

    private void OnEditDirtyChanged(bool dirty) => _isEditDirty = dirty;

    private Task SaveEditAsync() => _screenEditor?.SaveAsync() ?? Task.CompletedTask;

    private Task RevertEditAsync() => _screenEditor?.RevertAsync() ?? Task.CompletedTask;

    private void OnEditSaved() => _legacySyncVersion++;

    private void OnLegacyDecorationSaved() => _editorSyncVersion++;

    private Task RefreshDeceasedAsync() => _deceasedPanel?.RefreshAsync() ?? Task.CompletedTask;

    // ── 자료를 고르면 켜고, 지우면 끈다 ─────────────────────
    // 「켬」 스위치와 「무엇을」이 따로 놀면 켜 둔 채 빈 화면이 나온다.

    private void PickVideo(string? id)
    {
        _attribute!.VideoId = id;
        _attribute.IsVideoEnabled = !string.IsNullOrEmpty(id);
    }

    private void PickMusic(string? id)
    {
        _attribute!.MusicId = id;
        _attribute.IsMusicEnabled = !string.IsNullOrEmpty(id);
    }

    private void PickBackground(string? id)
    {
        _attribute!.BackgroundImageId = id;
        _attribute.IsBackgroundImageEnabled = !string.IsNullOrEmpty(id);
    }

    /// <summary>유형에 해당하는 묶음이 앞, 무관한 묶음이 뒤.</summary>
    private static List<AttributeSection> Sections(string? deviceType)
    {
        var relevant = new List<AttributeSection>();
        var others = new List<AttributeSection>();

        foreach (var (key, label, types) in SectionDefs)
        {
            var hit = types.Length == 0 || types.Contains(deviceType ?? string.Empty, StringComparer.Ordinal);
            (hit ? relevant : others).Add(new AttributeSection(key, label, hit));
        }

        return [.. relevant, .. others];
    }

    private static string TypeName(string? code) =>
        code is not null && TypeNames.TryGetValue(code, out var name) ? name : code ?? string.Empty;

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
