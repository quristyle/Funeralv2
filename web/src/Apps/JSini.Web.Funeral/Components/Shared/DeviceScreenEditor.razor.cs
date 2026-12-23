using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace JSini.Web.Funeral.Components.Shared;

/// <summary>
/// 장비 화면 편집기. 실제 플레이어(1920×1080 가로 · 1080×1920 세로)와 같은 구성 위에
/// 장식(리본)과 문구(텍스트 오버레이)를 끌어다 놓거나 위치·크기·회전·순서를 편집한다.
/// </summary>
public partial class DeviceScreenEditor : IAsyncDisposable
{
    private const string JsModulePath = "./_content/JSini.Web.Funeral/js/device-screen-editor.js";

    private static readonly Regex RotationPattern = new(
        @"(?:^|\s)rotation:(-?\d+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private const string SourceDeceasedName = DeviceScreenView.SourceDeceasedName;
    private const string SourceChiefMourner = DeviceScreenView.SourceChiefMourner;
    internal const string DefaultDeceasedNameId = "default-deceased-name";
    internal const string DefaultChiefMournerId = "default-chief-mourner";

    private sealed record Option(string Code, string Name);
    private sealed record RotationOption(int Degrees, string Name);
    private sealed record AlignPreset(string Key, string Label, string Symbol);

    private static readonly Option[] TextAlignOptions =
    [
        new("left", "왼쪽"),
        new("center", "가운데"),
        new("right", "오른쪽"),
    ];

    private static readonly Option[] FontWeightOptions =
    [
        new("normal", "보통"),
        new("bold", "굵게"),
    ];

    private static readonly RotationOption[] RotationOptions =
    [
        new(0, "0° (기본)"),
        new(90, "90° (우회전)"),
        new(180, "180° (뒤집기)"),
        new(270, "270° (좌회전)"),
    ];

    private static readonly AlignPreset[] AlignPresets =
    [
        new("tl", "좌상", "↖"),
        new("tc", "상단", "↑"),
        new("tr", "우상", "↗"),
        new("ml", "좌측", "←"),
        new("mc", "중앙", "·"),
        new("mr", "우측", "→"),
        new("bl", "좌하", "↙"),
        new("bc", "하단", "↓"),
        new("br", "우하", "↘"),
    ];

    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>편집 대상 장비. 바뀌면 장식·문구와 실제 화면 데이터를 다시 읽는다.</summary>
    [Parameter, EditorRequired] public Device Device { get; set; } = default!;

    /// <summary>화면 표시 설정(저장 전 편집 값 포함). 방향·여백·배경·영정 배치를 그대로 반영한다.</summary>
    [Parameter] public DeviceAttribute? Attribute { get; set; }

    /// <summary>배경 이미지 목록. 상위 화면이 이미 읽은 목록을 재사용한다.</summary>
    [Parameter] public IReadOnlyList<MediaSource> Backgrounds { get; set; } = [];

    /// <summary>영상 목록. 배경 영상 썸네일·미리보기에 쓴다.</summary>
    [Parameter] public IReadOnlyList<MediaSource> Videos { get; set; } = [];

    /// <summary>동작·장식 탭에서 저장했을 때 다시 읽기 위한 세대 번호.</summary>
    [Parameter] public int SyncVersion { get; set; }

    /// <summary>편집 탭에서 고인 이름·상주 연락처 표시 여부를 바꿀 때 상위 기기 상세 판의 속성 저장 경로를 부른다.</summary>
    [Parameter] public EventCallback<Action<DeviceAttribute>> OnAttributeChangeRequested { get; set; }

    /// <summary>편집 탭에서 저장이 끝나면 상위 화면에 알려 다른 탭을 맞춘다.</summary>
    [Parameter] public EventCallback OnSaved { get; set; }

    /// <summary>저장하지 않은 변경 여부가 바뀔 때 상위 화면에 알린다.</summary>
    [Parameter] public EventCallback<bool> OnDirtyChanged { get; set; }

    /// <summary>즉시 저장 진행 상태를 상위 머리줄에 알린다.</summary>
    [Parameter] public EventCallback<DeviceDetailPanel.SaveState> OnSaveStateChanged { get; set; }

    private ElementReference _rootRef;
    private IJSObjectReference? _jsModule;
    private DotNetObjectReference<DeviceScreenEditor>? _dotNetRef;
    private bool _jsAttached;
    private string? _lastScaleSignature;

    private string? _loadedDeviceId;
    private int _loadedSyncVersion;

    private List<DeviceRibbon> _ribbons = [];
    private List<DeviceTextOverlay> _overlays = [];
    private IReadOnlyList<MediaSource> _decorations = [];

    // 영정사진 탭에서 고인 이름·상주 연락처를 켰지만 아직 편집기로 자리를 옮기지 않은 경우,
    // 캔버스에서 바로 클릭·드래그·회전·색상 편집할 수 있도록 기본 위치의 가상 항목을 세워 둔다.
    private DeviceTextOverlay? _virtualDeceasedName;
    private DeviceTextOverlay? _virtualChiefMourner;
    private string? _virtualSignature;

    private string? _savedRibbonsSnapshot;
    private string? _savedOverlaysSnapshot;
    private bool _lastDirtyNotified;
    private bool _autoSaving;
    private bool _autoSaveQueued;
    private CancellationTokenSource? _autoSaveDebounceCts;
    private bool _disposed;

    // 실제 플레이어가 보여 주는 데이터(배정된 고인 · 입구안내/키오스크 호실 목록)
    private DeceasedDetail? _liveDeceased;
    private IReadOnlyList<EntranceGuideRoom> _liveGuideRooms = [];

    // 편집 UI 상태
    private string _paletteTab = "image";
    private string _decorationFilter = string.Empty;
    private string? _selectedDecorationTagId;
    private string _newTextContent = string.Empty;
    private string? _selectedId;
    private string? _selectedType; // "ribbon" | "overlay"
    private bool _showGrid = true;
    private bool _previewOnly;
    private bool _useSampleWhenEmpty = true;

    /// <summary>수정 권한. 상세 화면(/funeral/building/device/{id})은 권한표에 없어 목록 화면 경로로 따진다.</summary>
    private bool CanUpdate => Permissions.Can(DeviceDetailPanel.MenuPath, MenuAction.Update);

    private bool CanEdit => CanUpdate && !_previewOnly;

    private bool IsPortrait =>
        string.Equals(Attribute?.DisplayOrientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);

    private bool IsPortraitDevice =>
        string.Equals(Device.DeviceType, "FUNERAL_PORTRAIT", StringComparison.OrdinalIgnoreCase);

    private bool IsDeceasedNameVisible => Attribute?.IsDeceasedNameVisible ?? true;
    private bool IsFamilyContactVisible => Attribute?.IsFamilyContactVisible ?? false;

    private int DesignWidth => IsPortrait ? 1080 : 1920;
    private int DesignHeight => IsPortrait ? 1920 : 1080;

    /// <summary>저장하지 않은 변경이 있는가.</summary>
    public bool IsDirty =>
        (_savedRibbonsSnapshot is not null
         && !string.Equals(BuildRibbonsSnapshot(), _savedRibbonsSnapshot, StringComparison.Ordinal))
        || (_savedOverlaysSnapshot is not null
            && !string.Equals(BuildOverlaysSnapshot(), _savedOverlaysSnapshot, StringComparison.Ordinal));

    internal static bool IsVirtualOverlay(DeviceTextOverlay o) =>
        string.Equals(o.Id, DefaultDeceasedNameId, StringComparison.Ordinal)
        || string.Equals(o.Id, DefaultChiefMournerId, StringComparison.Ordinal);

    /// <summary>영정사진 화면에서 고인 성함·상주 정보의 기본 자리·크기·스타일을 만든다.</summary>
    internal static DeviceTextOverlay BuildDefaultSourceOverlay(string deviceId, string sourceKind, bool isPortrait)
    {
        var isName = string.Equals(sourceKind, SourceDeceasedName, StringComparison.OrdinalIgnoreCase);
        return new DeviceTextOverlay
        {
            Id = isName ? DefaultDeceasedNameId : DefaultChiefMournerId,
            DeviceId = deviceId,
            SourceKind = isName ? SourceDeceasedName : SourceChiefMourner,
            TextContent = isName ? "고인 성함" : "상주",
            FontSize = isName ? (isPortrait ? 5.5 : 4.2) : (isPortrait ? 2.6 : 1.9),
            FontColor = isName ? "#FFFFFF" : "#E0E0E0",
            BackgroundColor = "transparent",
            TextAlign = isPortrait ? "center" : "left",
            FontWeight = isName ? "bold" : "normal",
            PositionLeft = isPortrait ? (isName ? 8 : 10) : 52,
            PositionTop = isPortrait ? (isName ? 62 : 73) : (isName ? 36 : 52),
            Width = isPortrait ? (isName ? 84 : 80) : 44,
            Height = isPortrait ? (isName ? 8 : 7) : (isName ? 12 : 10),
            SortOrder = isName ? 0 : 1,
            Remark = string.Empty,
        };
    }

    private void EnsureVirtualDefaults()
    {
        var sig = $"{Device.Id}:{IsPortrait}";
        if (string.Equals(_virtualSignature, sig, StringComparison.Ordinal)
            && _virtualDeceasedName is not null
            && _virtualChiefMourner is not null)
        {
            return;
        }

        _virtualSignature = sig;
        _virtualDeceasedName = BuildDefaultSourceOverlay(Device.Id, SourceDeceasedName, IsPortrait);
        _virtualChiefMourner = BuildDefaultSourceOverlay(Device.Id, SourceChiefMourner, IsPortrait);
    }

    /// <summary>캔버스에 실제로 그려지는 문구·고인 성함·상주 목록(영정사진 탭의 표시 여부 반영).</summary>
    private List<DeviceTextOverlay> CanvasOverlays
    {
        get
        {
            var list = new List<DeviceTextOverlay>(_overlays.Count + 2);
            foreach (var o in _overlays)
            {
                if (DeviceScreenView.IsOverlayVisible(o, Attribute, Device.DeviceType))
                {
                    list.Add(o);
                }
            }

            if (IsPortraitDevice)
            {
                EnsureVirtualDefaults();
                if (IsDeceasedNameVisible && !DeviceScreenView.HasOverlayKind(_overlays, SourceDeceasedName))
                {
                    list.Add(_virtualDeceasedName!);
                }

                if (IsFamilyContactVisible && !DeviceScreenView.HasOverlayKind(_overlays, SourceChiefMourner))
                {
                    list.Add(_virtualChiefMourner!);
                }
            }

            return list;
        }
    }

    /// <summary>왼쪽 문구 탭 목록에 보이는 전체 항목(숨겨진 저장 문구 + 기본 위치 가상 항목 포함).</summary>
    private List<DeviceTextOverlay> SidebarOverlays
    {
        get
        {
            var list = new List<DeviceTextOverlay>(_overlays);
            if (IsPortraitDevice)
            {
                EnsureVirtualDefaults();
                if (IsDeceasedNameVisible && !DeviceScreenView.HasOverlayKind(_overlays, SourceDeceasedName))
                {
                    list.Add(_virtualDeceasedName!);
                }

                if (IsFamilyContactVisible && !DeviceScreenView.HasOverlayKind(_overlays, SourceChiefMourner))
                {
                    list.Add(_virtualChiefMourner!);
                }
            }

            return list;
        }
    }

    private DeviceRibbon? SelectedRibbon =>
        _selectedType == "ribbon"
            ? _ribbons.FirstOrDefault(r => string.Equals(r.Id, _selectedId, StringComparison.Ordinal))
            : null;

    private DeviceTextOverlay? SelectedOverlay
    {
        get
        {
            if (_selectedType != "overlay")
            {
                return null;
            }

            var saved = _overlays.FirstOrDefault(o => string.Equals(o.Id, _selectedId, StringComparison.Ordinal));
            if (saved is not null)
            {
                return saved;
            }

            if (!IsPortraitDevice)
            {
                return null;
            }

            EnsureVirtualDefaults();
            if (string.Equals(_selectedId, DefaultDeceasedNameId, StringComparison.Ordinal)
                && IsDeceasedNameVisible
                && !DeviceScreenView.HasOverlayKind(_overlays, SourceDeceasedName))
            {
                return _virtualDeceasedName;
            }

            if (string.Equals(_selectedId, DefaultChiefMournerId, StringComparison.Ordinal)
                && IsFamilyContactVisible
                && !DeviceScreenView.HasOverlayKind(_overlays, SourceChiefMourner))
            {
                return _virtualChiefMourner;
            }

            return null;
        }
    }

    private bool IsSourceSelected(string sourceKind) =>
        SelectedOverlay is { } so && DeviceScreenView.IsOverlayKind(so, sourceKind);

    /// <summary>기본 위치 가상 항목을 처음 움직이거나 속성을 고칠 때 실제 오버레이 목록으로 승격한다.</summary>
    private DeviceTextOverlay EnsureMaterialized(DeviceTextOverlay overlay)
    {
        if (!IsVirtualOverlay(overlay))
        {
            return overlay;
        }

        var real = new DeviceTextOverlay
        {
            Id = $"tmp-o-{Guid.NewGuid():N}",
            DeviceId = Device.Id,
            SourceKind = overlay.SourceKind,
            TextContent = overlay.TextContent,
            FontSize = overlay.FontSize,
            FontColor = overlay.FontColor,
            BackgroundColor = overlay.BackgroundColor,
            TextAlign = overlay.TextAlign,
            FontWeight = overlay.FontWeight,
            PositionLeft = overlay.PositionLeft,
            PositionTop = overlay.PositionTop,
            Width = overlay.Width,
            Height = overlay.Height,
            SortOrder = _overlays.Count,
            FlipHorizontal = overlay.FlipHorizontal,
            FlipVertical = overlay.FlipVertical,
            Remark = overlay.Remark,
        };

        _overlays.Add(real);
        ReindexOrders();
        if (string.Equals(_selectedId, overlay.Id, StringComparison.Ordinal))
        {
            _selectedId = real.Id;
        }

        return real;
    }

    private IReadOnlyList<MediaSourceTag> DecorationPaletteTags =>
        _decorations
            .SelectMany(m => m.Tags)
            .GroupBy(t => t.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void ToggleDecorationTagFilter(string tagId) =>
        _selectedDecorationTagId = string.Equals(_selectedDecorationTagId, tagId, StringComparison.Ordinal)
            ? null
            : tagId;

    private IEnumerable<MediaSource> FilteredDecorations
    {
        get
        {
            IEnumerable<MediaSource> items = _decorations;

            if (!string.IsNullOrWhiteSpace(_selectedDecorationTagId))
            {
                items = items.Where(m => m.Tags.Any(t =>
                    string.Equals(t.Id, _selectedDecorationTagId, StringComparison.Ordinal)));
            }

            if (!string.IsNullOrWhiteSpace(_decorationFilter))
            {
                var k = _decorationFilter.Trim();
                items = items.Where(m =>
                    (m.Name?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (m.ShortName?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false)
                    || m.Tags.Any(t => t.Name.Contains(k, StringComparison.OrdinalIgnoreCase)));
            }

            return items;
        }
    }

    private DeceasedDetail? EffectiveDeceased =>
        _liveDeceased ?? (_useSampleWhenEmpty ? SampleDeceased : null);

    private IReadOnlyList<EntranceGuideRoom> EffectiveGuideRooms =>
        _liveGuideRooms.Count > 0
            ? _liveGuideRooms
            : (_useSampleWhenEmpty ? SampleGuideRooms : []);

    private bool IsShowingSample =>
        Device.DeviceType is "ENTRANCE_GUIDE" or "KIOSK"
            ? _liveGuideRooms.Count == 0 && _useSampleWhenEmpty
            : _liveDeceased is null && _useSampleWhenEmpty;

    private static readonly DeceasedDetail SampleDeceased = new()
    {
        Id = "sample",
        Name = "홍길동",
        Gender = "MALE",
        Age = 82,
        Religion = "기독교",
        ChiefMourner = "홍판서, 홍인형",
        FuneralDate = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc),
        BurialDate = new DateTime(2026, 12, 12, 3, 0, 0, DateTimeKind.Utc),
        Mourners =
        [
            new DeceasedMourner { Name = "홍판서", Relation = "SON", RelationName = "자", IsChief = true },
            new DeceasedMourner { Name = "홍인형", Relation = "DAU", RelationName = "녀", IsChief = false },
        ],
    };

    private static readonly IReadOnlyList<EntranceGuideRoom> SampleGuideRooms =
    [
        new EntranceGuideRoom
        {
            RoomId = "sample-1",
            RoomName = "특실 1호",
            FloorName = "2층",
            SortOrder = 1,
            DeceasedDetail = SampleDeceased,
        },
        new EntranceGuideRoom
        {
            RoomId = "sample-2",
            RoomName = "일반실 2호",
            FloorName = "2층",
            SortOrder = 2,
            DeceasedDetail = null,
        },
        new EntranceGuideRoom
        {
            RoomId = "sample-3",
            RoomName = "일반실 3호",
            FloorName = "3층",
            SortOrder = 3,
            DeceasedDetail = new DeceasedDetail
            {
                Id = "sample-3",
                Name = "김영희",
                Gender = "FEMALE",
                Age = 78,
                ChiefMourner = "김철수",
                Mourners = [new DeceasedMourner { Name = "김철수", RelationName = "자", IsChief = true }],
            },
        },
    ];

    protected override async Task OnParametersSetAsync()
    {
        var deviceChanged = !string.Equals(_loadedDeviceId, Device.Id, StringComparison.Ordinal);
        var syncChanged = _loadedSyncVersion != SyncVersion;

        if (!deviceChanged && !syncChanged)
        {
            return;
        }

        _loadedDeviceId = Device.Id;
        _loadedSyncVersion = SyncVersion;
        CancelAutoSaveDebounce();
        _autoSaveQueued = false;

        if (deviceChanged)
        {
            ClearSelection();
        }

        await ReloadAllAsync(loadLiveScreen: deviceChanged);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_jsAttached)
        {
            try
            {
                _jsModule ??= await Js.InvokeAsync<IJSObjectReference>("import", JsModulePath);
                _dotNetRef ??= DotNetObjectReference.Create(this);
                await _jsModule.InvokeVoidAsync("attach", _rootRef, _dotNetRef);
                _jsAttached = true;
            }
            catch (JSDisconnectedException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
        }

        var signature = $"{DesignWidth}x{DesignHeight}:{_loadedDeviceId}";
        if (_jsAttached && _jsModule is not null && !string.Equals(_lastScaleSignature, signature, StringComparison.Ordinal))
        {
            _lastScaleSignature = signature;
            try
            {
                await _jsModule.InvokeVoidAsync("refreshScale", _rootRef);
            }
            catch (JSDisconnectedException)
            {
                // 회로 종료 중 무시
            }
        }
    }

    private Task ReloadAllAsync(bool loadLiveScreen) => LoadAsync(async () =>
    {
        if (string.IsNullOrEmpty(Device.Id))
        {
            _ribbons = [];
            _overlays = [];
            _liveDeceased = null;
            _liveGuideRooms = [];
            CaptureSnapshot();
            await NotifyDirtyAsync();
            return -1;
        }

        var deviceId = Device.Id;
        var deviceCode = Device.Code;
        var deviceType = Device.DeviceType;

        var decorationsTask = _decorations.Count == 0 ? Api.GetMediaSourcesAsync("IMAGE") : null;
        var ribbonsTask = Api.GetDeviceRibbonsAsync(deviceId);
        var overlaysTask = Api.GetDeviceTextOverlaysAsync(deviceId);

        Task<DeceasedDetail?>? deceasedTask = null;
        Task<IReadOnlyList<EntranceGuideRoom>>? guideTask = null;
        Task<KioskGuideResponse?>? kioskTask = null;

        if (loadLiveScreen && !string.IsNullOrWhiteSpace(deviceCode))
        {
            if (string.Equals(deviceType, "ENTRANCE_GUIDE", StringComparison.OrdinalIgnoreCase))
            {
                guideTask = SafeGetAsync(() => Api.GetEntranceGuideRoomsByDeviceCodeAsync(deviceCode), Array.Empty<EntranceGuideRoom>());
            }
            else if (string.Equals(deviceType, "KIOSK", StringComparison.OrdinalIgnoreCase))
            {
                kioskTask = SafeGetAsync<KioskGuideResponse?>(() => Api.GetKioskRoomsByDeviceCodeAsync(deviceCode), null);
            }
            else
            {
                deceasedTask = SafeGetAsync<DeceasedDetail?>(() => Api.GetDeceasedByDeviceCodeAsync(deviceCode), null);
            }
        }

        await Task.WhenAll(new Task?[] { decorationsTask, ribbonsTask, overlaysTask, deceasedTask, guideTask, kioskTask }.OfType<Task>());

        // 읽는 사이 다른 기기로 넘어갔으면 버린다.
        if (!string.Equals(Device.Id, deviceId, StringComparison.Ordinal))
        {
            return -1;
        }

        if (decorationsTask is not null)
        {
            _decorations = decorationsTask.Result;
        }

        _ribbons = [.. ribbonsTask.Result.OrderBy(r => r.SortOrder)];
        _overlays = [.. overlaysTask.Result.OrderBy(o => o.SortOrder)];

        // 선택된 항목이 되돌리기 후 사라졌으면 선택 해제한다.
        if (_selectedType == "ribbon" && SelectedRibbon is null)
        {
            ClearSelection();
        }
        else if (_selectedType == "overlay" && SelectedOverlay is null)
        {
            ClearSelection();
        }

        if (loadLiveScreen)
        {
            _liveDeceased = deceasedTask?.Result;
            _liveGuideRooms = guideTask?.Result ?? kioskTask?.Result?.Rooms ?? [];
        }

        CaptureSnapshot();
        await NotifyDirtyAsync();

        return -1;
    }, string.Empty, "편집 자료를 읽지 못했습니다");

    /// <summary>실제 표출 데이터(고인·안내판)는 비어 있거나 접근 실패해도 편집기 자체는 열려야 한다.</summary>
    private static async Task<T> SafeGetAsync<T>(Func<Task<T>> call, T fallback)
    {
        try
        {
            return await call();
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>배치한 장식과 문구를 서버에 일괄 저장한다. 저장 후 플레이어에 실시간 반영된다.</summary>
    public async Task SaveAsync()
    {
        if (!CanUpdate)
        {
            Say("수정 권한이 없습니다.", NoticeTone.Warning);
            return;
        }

        if (_ribbons.Any(r => string.IsNullOrWhiteSpace(r.MediaSourceId)))
        {
            Say("이미지가 비어 있는 장식이 있습니다.", NoticeTone.Warning);
            return;
        }

        // 고인 자료에서 글자가 오는 문구는 적는 칸이 없어 빈 내용 검사에서 뺀다.
        if (_overlays.Any(o => IsPlainText(o) && string.IsNullOrWhiteSpace(o.TextContent)))
        {
            Say("내용이 비어 있는 문구가 있습니다.", NoticeTone.Warning);
            return;
        }

        CancelAutoSaveDebounce();

        var deviceId = Device.Id;
        var ribbonPayload = BuildRibbonPayload(deviceId);
        var overlayPayload = BuildOverlayPayload(deviceId);

        var prevType = _selectedType;
        var prevIndex = prevType == "ribbon"
            ? _ribbons.FindIndex(r => string.Equals(r.Id, _selectedId, StringComparison.Ordinal))
            : prevType == "overlay"
                ? _overlays.FindIndex(o => string.Equals(o.Id, _selectedId, StringComparison.Ordinal))
                : -1;

        var saved = await RunAsync(
            async () =>
            {
                await Task.WhenAll(
                    Api.BulkSaveDeviceRibbonsAsync(deviceId, ribbonPayload),
                    Api.BulkSaveDeviceTextOverlaysAsync(deviceId, overlayPayload));
            },
            "저장했습니다. 플레이어가 즉시 반영합니다.",
            "편집 내용을 저장하지 못했습니다");

        if (!saved)
        {
            return;
        }

        await ReloadAllAsync(loadLiveScreen: false);

        // 새로 발급된 서버 아이디로 직전 선택 항목을 이어서 잡는다.
        if (prevType == "ribbon" && prevIndex >= 0 && prevIndex < _ribbons.Count)
        {
            SelectItem("ribbon", _ribbons[prevIndex].Id);
        }
        else if (prevType == "overlay" && prevIndex >= 0 && prevIndex < _overlays.Count)
        {
            SelectItem("overlay", _overlays[prevIndex].Id);
        }

        await OnSaved.InvokeAsync();
        await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saved);
    }

    private List<DeviceRibbonUpsert> BuildRibbonPayload(string deviceId) =>
        _ribbons
            .Select((r, idx) => new DeviceRibbonUpsert
            {
                DeviceId = deviceId,
                MediaSourceId = r.MediaSourceId,
                PositionLeft = Round3(Math.Clamp(r.PositionLeft, 0, 100)),
                PositionTop = Round3(Math.Clamp(r.PositionTop, 0, 100)),
                Width = Round3(Math.Clamp(r.Width, 1, 100)),
                Height = Round3(Math.Clamp(r.Height, 1, 100)),
                SortOrder = idx,
                FlipHorizontal = r.FlipHorizontal,
                FlipVertical = r.FlipVertical,
                Remark = r.Remark,
            })
            .ToList();

    private List<DeviceTextOverlay> BuildOverlayPayload(string deviceId) =>
        _overlays
            .Select((o, idx) => new DeviceTextOverlay
            {
                Id = o.Id,
                DeviceId = deviceId,
                TextContent = o.TextContent,
                SourceKind = string.IsNullOrWhiteSpace(o.SourceKind) ? "TEXT" : o.SourceKind,
                FontSize = Round3(Math.Clamp(o.FontSize, 0.5, 50)),
                FontColor = string.IsNullOrWhiteSpace(o.FontColor) ? "#FFFFFF" : o.FontColor,
                BackgroundColor = string.IsNullOrWhiteSpace(o.BackgroundColor) ? "transparent" : o.BackgroundColor,
                TextAlign = string.IsNullOrWhiteSpace(o.TextAlign) ? "center" : o.TextAlign,
                FontWeight = string.IsNullOrWhiteSpace(o.FontWeight) ? "normal" : o.FontWeight,
                PositionLeft = Round3(Math.Clamp(o.PositionLeft, 0, 100)),
                PositionTop = Round3(Math.Clamp(o.PositionTop, 0, 100)),
                Width = Round3(Math.Clamp(o.Width, 1, 100)),
                Height = Round3(Math.Clamp(o.Height, 1, 100)),
                SortOrder = idx,
                FlipHorizontal = o.FlipHorizontal,
                FlipVertical = o.FlipVertical,
                Remark = o.Remark,
            })
            .ToList();

    /// <summary>편집 변경을 기록하고 즉시(연속 입력·방향키는 짧은 지연 뒤) 서버에 저장한다.</summary>
    private async Task CommitChangeAsync(bool debounce = false)
    {
        await NotifyDirtyAsync();

        if (!CanUpdate || !IsDirty)
        {
            return;
        }

        if (debounce)
        {
            CancelAutoSaveDebounce();
            var cts = new CancellationTokenSource();
            _autoSaveDebounceCts = cts;
            _ = RunDebouncedAutoSaveAsync(cts, Device.Id);
            return;
        }

        CancelAutoSaveDebounce();
        await CommitAutoSaveAsync();
    }

    private async Task RunDebouncedAutoSaveAsync(CancellationTokenSource cts, string deviceId)
    {
        try
        {
            await Task.Delay(350, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_disposed || cts.IsCancellationRequested || !string.Equals(_loadedDeviceId, deviceId, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                if (_disposed || cts.IsCancellationRequested || !string.Equals(_loadedDeviceId, deviceId, StringComparison.Ordinal))
                {
                    return;
                }

                await CommitAutoSaveAsync();
                StateHasChanged();
            });
        }
        catch (ObjectDisposedException)
        {
            // 회로 종료 중 무시
        }
    }

    private void CancelAutoSaveDebounce()
    {
        if (_autoSaveDebounceCts is null)
        {
            return;
        }

        _autoSaveDebounceCts.Cancel();
        _autoSaveDebounceCts.Dispose();
        _autoSaveDebounceCts = null;
    }

    /// <summary>바뀐 묶음(장식·문구)만 즉시 저장한다. 현재 편집 중인 목록과 선택 상태를 갈아 끼우지 않아 입력 포커스가 끊기지 않는다.</summary>
    private async Task CommitAutoSaveAsync()
    {
        if (!CanUpdate || string.IsNullOrEmpty(Device.Id) || !IsDirty)
        {
            return;
        }

        if (_autoSaving)
        {
            _autoSaveQueued = true;
            return;
        }

        _autoSaving = true;
        try
        {
            do
            {
                _autoSaveQueued = false;

                if (string.IsNullOrEmpty(Device.Id))
                {
                    break;
                }

                var deviceId = Device.Id;
                var curRibbonsSnap = BuildRibbonsSnapshot();
                var curOverlaysSnap = BuildOverlaysSnapshot();
                var ribbonsDirty = _savedRibbonsSnapshot is not null
                    && !string.Equals(curRibbonsSnap, _savedRibbonsSnapshot, StringComparison.Ordinal);
                var overlaysDirty = _savedOverlaysSnapshot is not null
                    && !string.Equals(curOverlaysSnap, _savedOverlaysSnapshot, StringComparison.Ordinal);

                if (!ribbonsDirty && !overlaysDirty)
                {
                    break;
                }

                if (ribbonsDirty && _ribbons.Any(r => string.IsNullOrWhiteSpace(r.MediaSourceId)))
                {
                    ribbonsDirty = false;
                }

                if (overlaysDirty && _overlays.Any(o => IsPlainText(o) && string.IsNullOrWhiteSpace(o.TextContent)))
                {
                    overlaysDirty = false;
                }

                if (!ribbonsDirty && !overlaysDirty)
                {
                    break;
                }

                var ribbonPayload = ribbonsDirty ? BuildRibbonPayload(deviceId) : null;
                var overlayPayload = overlaysDirty ? BuildOverlayPayload(deviceId) : null;

                await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saving);

                try
                {
                    if (ribbonPayload is not null && overlayPayload is not null)
                    {
                        await Task.WhenAll(
                            Api.BulkSaveDeviceRibbonsAsync(deviceId, ribbonPayload),
                            Api.BulkSaveDeviceTextOverlaysAsync(deviceId, overlayPayload));
                    }
                    else if (ribbonPayload is not null)
                    {
                        await Api.BulkSaveDeviceRibbonsAsync(deviceId, ribbonPayload);
                    }
                    else if (overlayPayload is not null)
                    {
                        await Api.BulkSaveDeviceTextOverlaysAsync(deviceId, overlayPayload);
                    }
                }
                catch (ApiException ex)
                {
                    if (string.Equals(_loadedDeviceId, deviceId, StringComparison.Ordinal))
                    {
                        await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Failed);
                    }

                    Say($"편집 내용을 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                    break;
                }

                if (!string.Equals(_loadedDeviceId, deviceId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (ribbonPayload is not null)
                {
                    _savedRibbonsSnapshot = curRibbonsSnap;
                }

                if (overlayPayload is not null)
                {
                    _savedOverlaysSnapshot = curOverlaysSnap;
                }

                await NotifyDirtyAsync();
                await OnSaved.InvokeAsync();

                if (!_autoSaveQueued)
                {
                    await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saved);
                }
            }
            while (_autoSaveQueued);
        }
        finally
        {
            _autoSaving = false;
        }
    }

    // ── JS 상호작용 콜백 ──────────────────────────────────────

    [JSInvokable]
    public Task OnItemSelected(string itemType, string itemId)
    {
        SelectItem(itemType, itemId);
        StateHasChanged();
        return Task.CompletedTask;
    }

    [JSInvokable]
    public async Task OnItemGeometryCommitted(string itemType, string itemId, double left, double top, double width, double height)
    {
        if (!CanEdit)
        {
            return;
        }

        SelectItem(itemType, itemId);

        if (itemType == "ribbon" && SelectedRibbon is { } ribbon)
        {
            var g = ClampGeometry(left, top, width, height, minW: 1, minH: 1);
            ribbon.PositionLeft = g.Left;
            ribbon.PositionTop = g.Top;
            ribbon.Width = g.Width;
            ribbon.Height = g.Height;
        }
        else if (itemType == "overlay" && SelectedOverlay is { } overlay)
        {
            var target = EnsureMaterialized(overlay);
            var g = ClampGeometry(left, top, width, height, minW: 5, minH: 3);
            target.PositionLeft = g.Left;
            target.PositionTop = g.Top;
            target.Width = g.Width;
            target.Height = g.Height;
        }

        await CommitChangeAsync();
        StateHasChanged();
    }

    [JSInvokable]
    public async Task OnItemRotationCommitted(string itemType, string itemId, int degrees)
    {
        if (!CanEdit)
        {
            return;
        }

        SelectItem(itemType, itemId);

        if (itemType == "ribbon" && SelectedRibbon is { } ribbon)
        {
            ribbon.Remark = SetRotationInRemark(ribbon.Remark, degrees);
        }
        else if (itemType == "overlay" && SelectedOverlay is { } overlay)
        {
            var target = EnsureMaterialized(overlay);
            target.Remark = SetRotationInRemark(target.Remark, degrees);
        }

        await CommitChangeAsync();
        StateHasChanged();
    }

    [JSInvokable]
    public async Task OnDecorationDropped(string mediaSourceId, double xPct, double yPct)
    {
        if (!CanEdit)
        {
            return;
        }

        var source = _decorations.FirstOrDefault(m => string.Equals(m.Id, mediaSourceId, StringComparison.Ordinal));
        if (source is null)
        {
            return;
        }

        const double defaultW = 16;
        const double defaultH = 16;
        await InsertDecorationAsync(source, xPct - defaultW / 2, yPct - defaultH / 2, defaultW, defaultH);
        StateHasChanged();
    }

    [JSInvokable]
    public async Task OnKeyNudge(double dx, double dy)
    {
        if (!CanEdit || string.IsNullOrEmpty(_selectedId))
        {
            return;
        }

        if (_selectedType == "ribbon" && SelectedRibbon is { } ribbon)
        {
            ribbon.PositionLeft = Round3(Math.Clamp(ribbon.PositionLeft + dx, 0, 100 - ribbon.Width));
            ribbon.PositionTop = Round3(Math.Clamp(ribbon.PositionTop + dy, 0, 100 - ribbon.Height));
            await CommitChangeAsync(debounce: true);
            StateHasChanged();
        }
        else if (_selectedType == "overlay" && SelectedOverlay is { } overlay)
        {
            var target = EnsureMaterialized(overlay);
            target.PositionLeft = Round3(Math.Clamp(target.PositionLeft + dx, 0, 100 - target.Width));
            target.PositionTop = Round3(Math.Clamp(target.PositionTop + dy, 0, 100 - target.Height));
            await CommitChangeAsync(debounce: true);
            StateHasChanged();
        }
    }

    [JSInvokable]
    public async Task OnKeyDelete()
    {
        if (!CanEdit || string.IsNullOrEmpty(_selectedId))
        {
            return;
        }

        if (_selectedType == "ribbon" && SelectedRibbon is { } ribbon)
        {
            await RemoveRibbonAsync(ribbon);
            StateHasChanged();
        }
        else if (_selectedType == "overlay" && SelectedOverlay is { } overlay)
        {
            await RemoveOverlayAsync(overlay);
            StateHasChanged();
        }
    }

    [JSInvokable]
    public Task OnKeyEscape()
    {
        ClearSelection();
        StateHasChanged();
        return Task.CompletedTask;
    }

    // ── 삽입 · 제거 · 복제 · 순서 · 속성 변경 ────────────────

    private async Task InsertDecorationAtCenterAsync(MediaSource source)
    {
        if (!CanEdit)
        {
            return;
        }

        // 여러 개를 연속 추가해도 겹쳐 보이지 않게 살짝 어긋나게 놓는다.
        var offset = (_ribbons.Count % 5) * 3;
        await InsertDecorationAsync(source, 42 + offset, 42 + offset, 16, 16);
    }

    private async Task InsertDecorationAsync(MediaSource source, double left, double top, double width, double height)
    {
        var g = ClampGeometry(left, top, width, height, minW: 1, minH: 1);
        var ribbon = new DeviceRibbon
        {
            Id = $"tmp-r-{Guid.NewGuid():N}",
            DeviceId = Device.Id,
            MediaSourceId = source.Id,
            MediaSourceName = source.Name,
            MediaSourceUrl = source.Url,
            MediaSourceThumbnailUrl = source.ThumbnailUrl,
            PositionLeft = g.Left,
            PositionTop = g.Top,
            Width = g.Width,
            Height = g.Height,
            SortOrder = _ribbons.Count,
            Remark = string.Empty,
        };

        _ribbons.Add(ribbon);
        ReindexOrders();
        SelectItem("ribbon", ribbon.Id);
        await CommitChangeAsync();
    }

    private async Task AddTextOverlayAsync()
    {
        if (!CanEdit)
        {
            return;
        }

        var text = _newTextContent.Trim();
        if (string.IsNullOrEmpty(text))
        {
            Say("추가할 문구를 입력하세요.", NoticeTone.Warning);
            return;
        }

        var offset = (_overlays.Count % 5) * 3;
        var overlay = new DeviceTextOverlay
        {
            Id = $"tmp-o-{Guid.NewGuid():N}",
            DeviceId = Device.Id,
            TextContent = text,
            FontSize = 3,
            FontColor = "#FFFFFF",
            BackgroundColor = "transparent",
            TextAlign = "center",
            FontWeight = "normal",
            PositionLeft = Round3(Math.Clamp(35 + offset, 0, 70)),
            PositionTop = Round3(Math.Clamp(45 + offset, 0, 88)),
            Width = 30,
            Height = 10,
            SortOrder = _overlays.Count,
            Remark = string.Empty,
        };

        _overlays.Add(overlay);
        ReindexOrders();
        _newTextContent = string.Empty;
        SelectItem("overlay", overlay.Id);
        await CommitChangeAsync();
    }

    /// <summary>고인 성함·상주 오버레이를 선택하거나(영정사진 탭이 꺼져 있으면 켜면서) 새로 배치한다.</summary>
    private async Task SelectOrCreateSourceOverlayAsync(string sourceKind)
    {
        var existing = _overlays.FirstOrDefault(o => DeviceScreenView.IsOverlayKind(o, sourceKind));

        if (IsPortraitDevice && CanEdit)
        {
            var isName = string.Equals(sourceKind, SourceDeceasedName, StringComparison.OrdinalIgnoreCase);
            var visible = isName ? IsDeceasedNameVisible : IsFamilyContactVisible;
            if (!visible)
            {
                await ToggleSourceVisibilityAsync(sourceKind, true);
            }
        }

        _paletteTab = "text";

        if (existing is not null)
        {
            SelectItem("overlay", existing.Id);
            return;
        }

        if (IsPortraitDevice)
        {
            EnsureVirtualDefaults();
            var virtualId = string.Equals(sourceKind, SourceDeceasedName, StringComparison.OrdinalIgnoreCase)
                ? DefaultDeceasedNameId
                : DefaultChiefMournerId;
            SelectItem("overlay", virtualId);
            return;
        }

        await AddSourceOverlayAsync(sourceKind);
    }

    private async Task ToggleSourceVisibilityAsync(string sourceKind, bool visible)
    {
        if (!CanEdit || !IsPortraitDevice || !OnAttributeChangeRequested.HasDelegate)
        {
            return;
        }

        var isName = string.Equals(sourceKind, SourceDeceasedName, StringComparison.OrdinalIgnoreCase);
        await OnAttributeChangeRequested.InvokeAsync(a =>
        {
            if (isName)
            {
                a.IsDeceasedNameVisible = visible;
            }
            else
            {
                a.IsFamilyContactVisible = visible;
            }
        });
    }

    /// <summary>고인 자료에서 글자가 오는 문구를 꽂는다. 적는 칸이 없을 뿐 나머지는 보통 문구와 같다.</summary>
    private async Task AddSourceOverlayAsync(string sourceKind)
    {
        if (!CanEdit)
        {
            return;
        }

        var overlay = BuildDefaultSourceOverlay(Device.Id, sourceKind, IsPortrait);
        overlay.Id = $"tmp-o-{Guid.NewGuid():N}";
        overlay.SortOrder = _overlays.Count;

        _overlays.Add(overlay);
        ReindexOrders();
        _paletteTab = "text";
        SelectItem("overlay", overlay.Id);
        await CommitChangeAsync();
    }

    private async Task RemoveRibbonAsync(DeviceRibbon ribbon)
    {
        if (!CanEdit)
        {
            return;
        }

        _ribbons.Remove(ribbon);
        ReindexOrders();

        if (_selectedType == "ribbon" && string.Equals(_selectedId, ribbon.Id, StringComparison.Ordinal))
        {
            ClearSelection();
        }

        await CommitChangeAsync();
    }

    private async Task RemoveOverlayAsync(DeviceTextOverlay overlay)
    {
        if (!CanEdit)
        {
            return;
        }

        if (IsVirtualOverlay(overlay))
        {
            await ToggleSourceVisibilityAsync(overlay.SourceKind, false);
            ClearSelection();
            var label = OverlayKindName(overlay);
            Say($"영정사진 탭의 {label} 표시를 껐습니다.", NoticeTone.Info);
            return;
        }

        var wasSource = !IsPlainText(overlay);
        var sourceVisible = wasSource && DeviceScreenView.IsOverlayVisible(overlay, Attribute, Device.DeviceType);

        _overlays.Remove(overlay);
        ReindexOrders();

        if (_selectedType == "overlay" && string.Equals(_selectedId, overlay.Id, StringComparison.Ordinal))
        {
            ClearSelection();
        }

        await CommitChangeAsync();

        if (IsPortraitDevice && sourceVisible)
        {
            Say($"{OverlayKindName(overlay)} 위치를 기본값으로 되돌렸습니다.", NoticeTone.Info);
        }
    }

    private async Task DuplicateSelectedAsync()
    {
        if (!CanEdit)
        {
            return;
        }

        if (SelectedRibbon is { } r)
        {
            var g = ClampGeometry(r.PositionLeft + 3, r.PositionTop + 3, r.Width, r.Height, minW: 1, minH: 1);
            var copy = new DeviceRibbon
            {
                Id = $"tmp-r-{Guid.NewGuid():N}",
                DeviceId = Device.Id,
                MediaSourceId = r.MediaSourceId,
                MediaSourceName = r.MediaSourceName,
                MediaSourceUrl = r.MediaSourceUrl,
                MediaSourceThumbnailUrl = r.MediaSourceThumbnailUrl,
                PositionLeft = g.Left,
                PositionTop = g.Top,
                Width = g.Width,
                Height = g.Height,
                SortOrder = _ribbons.Count,
                FlipHorizontal = r.FlipHorizontal,
                FlipVertical = r.FlipVertical,
                Remark = r.Remark,
            };
            _ribbons.Add(copy);
            ReindexOrders();
            SelectItem("ribbon", copy.Id);
            await CommitChangeAsync();
        }
        else if (SelectedOverlay is { } o)
        {
            var g = ClampGeometry(o.PositionLeft + 3, o.PositionTop + 3, o.Width, o.Height, minW: 5, minH: 3);
            var copy = new DeviceTextOverlay
            {
                Id = $"tmp-o-{Guid.NewGuid():N}",
                DeviceId = Device.Id,
                TextContent = o.TextContent,
                SourceKind = o.SourceKind,
                FontSize = o.FontSize,
                FontColor = o.FontColor,
                BackgroundColor = o.BackgroundColor,
                TextAlign = o.TextAlign,
                FontWeight = o.FontWeight,
                PositionLeft = g.Left,
                PositionTop = g.Top,
                Width = g.Width,
                Height = g.Height,
                SortOrder = _overlays.Count,
                FlipHorizontal = o.FlipHorizontal,
                FlipVertical = o.FlipVertical,
                Remark = o.Remark,
            };
            _overlays.Add(copy);
            ReindexOrders();
            SelectItem("overlay", copy.Id);
            await CommitChangeAsync();
        }
    }

    private async Task MoveRibbonOrderAsync(DeviceRibbon ribbon, int delta)
    {
        var idx = _ribbons.IndexOf(ribbon);
        var next = idx + delta;
        if (idx < 0 || next < 0 || next >= _ribbons.Count)
        {
            return;
        }

        (_ribbons[idx], _ribbons[next]) = (_ribbons[next], _ribbons[idx]);
        ReindexOrders();
        await CommitChangeAsync();
    }

    private async Task MoveOverlayOrderAsync(DeviceTextOverlay overlay, int delta)
    {
        var idx = _overlays.IndexOf(overlay);
        var next = idx + delta;
        if (idx < 0 || next < 0 || next >= _overlays.Count)
        {
            return;
        }

        (_overlays[idx], _overlays[next]) = (_overlays[next], _overlays[idx]);
        ReindexOrders();
        await CommitChangeAsync();
    }

    private async Task SwapRibbonMediaAsync(DeviceRibbon ribbon, string? mediaSourceId)
    {
        if (string.IsNullOrWhiteSpace(mediaSourceId))
        {
            return;
        }

        var source = _decorations.FirstOrDefault(m => string.Equals(m.Id, mediaSourceId, StringComparison.Ordinal));
        ribbon.MediaSourceId = mediaSourceId;
        if (source is not null)
        {
            ribbon.MediaSourceName = source.Name;
            ribbon.MediaSourceUrl = source.Url;
            ribbon.MediaSourceThumbnailUrl = source.ThumbnailUrl;
        }

        await CommitChangeAsync();
    }

    private async Task ApplyAlignPresetAsync(string preset)
    {
        if (!CanEdit)
        {
            return;
        }

        if (SelectedRibbon is { } r)
        {
            var (left, top) = AlignBox(preset, r.Width, r.Height);
            r.PositionLeft = left;
            r.PositionTop = top;
            await CommitChangeAsync();
        }
        else if (SelectedOverlay is { } o)
        {
            var target = EnsureMaterialized(o);
            var (left, top) = AlignBox(preset, target.Width, target.Height);
            target.PositionLeft = left;
            target.PositionTop = top;
            await CommitChangeAsync();
        }
    }

    private async Task SetRibbonNumberAsync(DeviceRibbon ribbon, string field, double value)
    {
        var rounded = Round3(value);
        switch (field)
        {
            case "left":
                ribbon.PositionLeft = Math.Clamp(rounded, 0, Math.Max(0, 100 - ribbon.Width));
                break;
            case "top":
                ribbon.PositionTop = Math.Clamp(rounded, 0, Math.Max(0, 100 - ribbon.Height));
                break;
            case "width":
                ribbon.Width = Math.Clamp(rounded, 1, 100 - ribbon.PositionLeft);
                break;
            case "height":
                ribbon.Height = Math.Clamp(rounded, 1, 100 - ribbon.PositionTop);
                break;
        }

        await CommitChangeAsync();
    }

    private async Task SetRibbonRotationAsync(DeviceRibbon ribbon, int degrees, bool debounce = false)
    {
        ribbon.Remark = SetRotationInRemark(ribbon.Remark, degrees);
        await CommitChangeAsync(debounce: debounce);
    }

    private Task StepRibbonRotationAsync(DeviceRibbon ribbon, int delta) =>
        SetRibbonRotationAsync(ribbon, ParseRotation(ribbon.Remark) + delta);

    private Task SetRibbonRotationFromInputAsync(DeviceRibbon ribbon, string? raw, bool debounce) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var deg)
            ? SetRibbonRotationAsync(ribbon, deg, debounce: debounce)
            : Task.CompletedTask;

    private async Task SetRibbonFlipAsync(DeviceRibbon ribbon, bool horizontal, bool value)
    {
        if (horizontal)
        {
            ribbon.FlipHorizontal = value;
        }
        else
        {
            ribbon.FlipVertical = value;
        }

        await CommitChangeAsync();
    }

    private async Task SetOverlayFlipAsync(DeviceTextOverlay overlay, bool horizontal, bool value)
    {
        var target = EnsureMaterialized(overlay);
        if (horizontal)
        {
            target.FlipHorizontal = value;
        }
        else
        {
            target.FlipVertical = value;
        }

        await CommitChangeAsync();
    }

    private async Task SetOverlayNumberAsync(DeviceTextOverlay overlay, string field, double value)
    {
        var target = EnsureMaterialized(overlay);
        var rounded = Round3(value);
        switch (field)
        {
            case "left":
                target.PositionLeft = Math.Clamp(rounded, 0, Math.Max(0, 100 - target.Width));
                break;
            case "top":
                target.PositionTop = Math.Clamp(rounded, 0, Math.Max(0, 100 - target.Height));
                break;
            case "width":
                target.Width = Math.Clamp(rounded, 1, 100 - target.PositionLeft);
                break;
            case "height":
                target.Height = Math.Clamp(rounded, 1, 100 - target.PositionTop);
                break;
            case "fontSize":
                target.FontSize = Math.Clamp(rounded, 0.5, 50);
                break;
        }

        await CommitChangeAsync();
    }

    private async Task SetOverlayRotationAsync(DeviceTextOverlay overlay, int degrees, bool debounce = false)
    {
        var target = EnsureMaterialized(overlay);
        target.Remark = SetRotationInRemark(target.Remark, degrees);
        await CommitChangeAsync(debounce: debounce);
    }

    private Task StepOverlayRotationAsync(DeviceTextOverlay overlay, int delta) =>
        SetOverlayRotationAsync(overlay, ParseRotation(overlay.Remark) + delta);

    private Task SetOverlayRotationFromInputAsync(DeviceTextOverlay overlay, string? raw, bool debounce) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var deg)
            ? SetOverlayRotationAsync(overlay, deg, debounce: debounce)
            : Task.CompletedTask;

    private async Task SetOverlayStringAsync(DeviceTextOverlay overlay, string field, string? value)
    {
        var target = EnsureMaterialized(overlay);
        switch (field)
        {
            case "text":
                target.TextContent = value ?? string.Empty;
                break;
            case "fontColor":
                target.FontColor = string.IsNullOrWhiteSpace(value) ? "#FFFFFF" : value;
                break;
            case "bgColor":
                target.BackgroundColor = string.IsNullOrWhiteSpace(value) ? "transparent" : value;
                break;
            case "align":
                target.TextAlign = string.IsNullOrWhiteSpace(value) ? "center" : value;
                break;
            case "weight":
                target.FontWeight = string.IsNullOrWhiteSpace(value) ? "normal" : value;
                break;
        }

        await CommitChangeAsync(debounce: field == "text");
    }

    private void SelectItem(string type, string id)
    {
        _selectedType = type;
        _selectedId = id;
    }

    private void ClearSelection()
    {
        _selectedType = null;
        _selectedId = null;
    }

    private void TogglePreviewOnly()
    {
        _previewOnly = !_previewOnly;
        if (_previewOnly)
        {
            ClearSelection();
        }
    }

    private void ReindexOrders()
    {
        for (var i = 0; i < _ribbons.Count; i++)
        {
            _ribbons[i].SortOrder = i;
        }

        for (var i = 0; i < _overlays.Count; i++)
        {
            _overlays[i].SortOrder = i;
        }
    }

    private void CaptureSnapshot()
    {
        _savedRibbonsSnapshot = BuildRibbonsSnapshot();
        _savedOverlaysSnapshot = BuildOverlaysSnapshot();
    }

    private string BuildRibbonsSnapshot() => JsonSerializer.Serialize(
        _ribbons.Select(r => new
        {
            r.MediaSourceId,
            r.PositionLeft,
            r.PositionTop,
            r.Width,
            r.Height,
            r.SortOrder,
            r.FlipHorizontal,
            r.FlipVertical,
            Remark = r.Remark ?? string.Empty,
        }));

    private string BuildOverlaysSnapshot() => JsonSerializer.Serialize(
        _overlays.Select(o => new
        {
            o.TextContent,
            SourceKind = o.SourceKind ?? string.Empty,
            o.FontSize,
            o.FontColor,
            o.BackgroundColor,
            o.TextAlign,
            o.FontWeight,
            o.PositionLeft,
            o.PositionTop,
            o.Width,
            o.Height,
            o.SortOrder,
            o.FlipHorizontal,
            o.FlipVertical,
            Remark = o.Remark ?? string.Empty,
        }));

    private async Task NotifyDirtyAsync()
    {
        var dirty = IsDirty;
        if (dirty == _lastDirtyNotified)
        {
            return;
        }

        _lastDirtyNotified = dirty;
        await OnDirtyChanged.InvokeAsync(dirty);
    }

    // ── 실제 화면 렌더링용 스타일 계산 ──
    // 셈은 DeviceScreenView 한 곳에 있다. 두 벌로 두면 편집기에서 맞춘 자리가 카드에서 어긋난다.

    private string DisplayPaddingStyle() => DeviceScreenView.DisplayPaddingStyle(Attribute);

    private string CanvasStyle() => DeviceScreenView.CanvasStyle(Attribute);

    private string RibbonItemStyle(DeviceRibbon r) => DeviceScreenView.RibbonItemStyle(r, Attribute);

    private string RibbonInnerStyle(DeviceRibbon r) => DeviceScreenView.RibbonInnerStyle(r, Attribute);

    private string OverlayItemStyle(DeviceTextOverlay o) =>
        DeviceScreenView.OverlayItemStyle(o, Attribute);

    private string OverlayInnerStyle(DeviceTextOverlay o) =>
        DeviceScreenView.OverlayInnerStyle(o, Attribute);

    /// <summary>캔버스에 찍히는 글자. 고인 자료에서 오는 종류는 미리보기 자료로 채운다.</summary>
    private string OverlayText(DeviceTextOverlay o) =>
        DeviceScreenView.OverlayText(o, EffectiveDeceased);

    private static bool IsPlainText(DeviceTextOverlay o) => DeviceScreenView.IsPlainText(o);

    private static string OverlayKindName(DeviceTextOverlay o) =>
        (o.SourceKind ?? "TEXT").ToUpperInvariant() switch
        {
            SourceDeceasedName => "고인 성함",
            SourceChiefMourner => "상주 정보",
            _ => "문구",
        };

    private static string OverlayKindHint(DeviceTextOverlay o) =>
        (o.SourceKind ?? "TEXT").ToUpperInvariant() switch
        {
            SourceDeceasedName => "배정된 고인의 성함이 자동으로 찍힙니다. 글자는 고칠 수 없고 자리·크기·모양만 정합니다.",
            SourceChiefMourner => "배정된 고인의 상주 이름이 자동으로 찍힙니다. 글자는 고칠 수 없고 자리·크기·모양만 정합니다.",
            _ => string.Empty,
        };

    /// <summary>왼쪽 목록에 보일 이름. 고인 자료에서 오는 종류는 종류 이름으로 보인다.</summary>
    private static string OverlayLabel(DeviceTextOverlay o) =>
        IsPlainText(o) ? o.TextContent : OverlayKindName(o);

    private string? RibbonImageUrl(DeviceRibbon ribbon) =>
        DeviceScreenView.RibbonImageUrl(ribbon, _decorations);

    private string DecorationThumbUrl(MediaSource media)
    {
        var raw = !string.IsNullOrWhiteSpace(media.ThumbnailUrl) ? media.ThumbnailUrl : media.Url;
        return FileDownload.RelayUrl(raw) ?? string.Empty;
    }

    // ── 순수 계산 도우미 (단위 테스트 대상) ──────────────────

    /// <inheritdoc cref="DeviceScreenView.ParseRotation"/>
    internal static int ParseRotation(string? remark) => DeviceScreenView.ParseRotation(remark);

    /// <summary>기존 remark 안의 다른 메모는 남기고 <c>rotation:N</c> 표식만 갱신하거나 제거한다.</summary>
    internal static string SetRotationInRemark(string? remark, int degrees)
    {
        var normalized = ((degrees % 360) + 360) % 360;
        var stripped = string.IsNullOrWhiteSpace(remark)
            ? string.Empty
            : RotationPattern.Replace(remark, string.Empty).Trim();

        if (normalized == 0)
        {
            return stripped;
        }

        return string.IsNullOrEmpty(stripped)
            ? $"rotation:{normalized}"
            : $"{stripped} rotation:{normalized}";
    }

    /// <summary>위치·크기를 화면 0~100% 범위와 최소 크기에 맞춰 소수점 3자리로 정리한다.</summary>
    internal static (double Left, double Top, double Width, double Height) ClampGeometry(
        double left, double top, double width, double height, double minW, double minH)
    {
        var w = Round3(Math.Clamp(width, minW, 100));
        var h = Round3(Math.Clamp(height, minH, 100));
        var l = Round3(Math.Clamp(left, 0, Math.Max(0, 100 - w)));
        var t = Round3(Math.Clamp(top, 0, Math.Max(0, 100 - h)));
        return (l, t, w, h);
    }

    /// <summary>9방향 빠른 정렬 프리셋으로 좌표를 계산한다.</summary>
    internal static (double Left, double Top) AlignBox(string preset, double width, double height)
    {
        var maxL = Math.Max(0, 100 - width);
        var maxT = Math.Max(0, 100 - height);
        var midL = Round3(maxL / 2);
        var midT = Round3(maxT / 2);

        return preset switch
        {
            "tl" => (0, 0),
            "tc" => (midL, 0),
            "tr" => (Round3(maxL), 0),
            "ml" => (0, midT),
            "mc" => (midL, midT),
            "mr" => (Round3(maxL), midT),
            "bl" => (0, Round3(maxT)),
            "bc" => (midL, Round3(maxT)),
            "br" => (Round3(maxL), Round3(maxT)),
            _ => (midL, midT),
        };
    }

    private static double Round3(double value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        CancelAutoSaveDebounce();

        if (_jsModule is not null)
        {
            try
            {
                if (_jsAttached)
                {
                    await _jsModule.InvokeVoidAsync("detach", _rootRef);
                }

                await _jsModule.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // 회로가 이미 닫힘
            }
            catch (ObjectDisposedException)
            {
                // 이미 해제됨
            }
        }

        _dotNetRef?.Dispose();
    }
}
