using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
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
        @"(?:^|\s)rotation:(\d+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] KoreanWeekdays = ["일", "월", "화", "수", "목", "금", "토"];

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

    /// <summary>편집 탭에서 저장이 끝나면 상위 화면에 알려 다른 탭을 맞춘다.</summary>
    [Parameter] public EventCallback OnSaved { get; set; }

    /// <summary>저장하지 않은 변경 여부가 바뀔 때 상위 화면에 알린다.</summary>
    [Parameter] public EventCallback<bool> OnDirtyChanged { get; set; }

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

    private string? _savedSnapshot;
    private bool _lastDirtyNotified;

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

    private bool CanEdit => Can(MenuAction.Update) && !_previewOnly;

    private bool IsPortrait =>
        string.Equals(Attribute?.DisplayOrientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);

    private int DesignWidth => IsPortrait ? 1080 : 1920;
    private int DesignHeight => IsPortrait ? 1920 : 1080;

    /// <summary>저장하지 않은 변경이 있는가.</summary>
    public bool IsDirty =>
        _savedSnapshot is not null
        && !string.Equals(BuildSnapshot(), _savedSnapshot, StringComparison.Ordinal);

    private DeviceRibbon? SelectedRibbon =>
        _selectedType == "ribbon"
            ? _ribbons.FirstOrDefault(r => string.Equals(r.Id, _selectedId, StringComparison.Ordinal))
            : null;

    private DeviceTextOverlay? SelectedOverlay =>
        _selectedType == "overlay"
            ? _overlays.FirstOrDefault(o => string.Equals(o.Id, _selectedId, StringComparison.Ordinal))
            : null;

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

    /// <summary>장식·문구와 실제 화면 표출 데이터를 서버에서 다시 읽는다.</summary>
    public Task RevertAsync() => ReloadAllAsync(loadLiveScreen: true);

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
        if (!Can(MenuAction.Update))
        {
            Say("수정 권한이 없습니다.", NoticeTone.Warning);
            return;
        }

        if (_ribbons.Any(r => string.IsNullOrWhiteSpace(r.MediaSourceId)))
        {
            Say("이미지가 비어 있는 장식이 있습니다.", NoticeTone.Warning);
            return;
        }

        if (_overlays.Any(o => string.IsNullOrWhiteSpace(o.TextContent)))
        {
            Say("내용이 비어 있는 문구가 있습니다.", NoticeTone.Warning);
            return;
        }

        var deviceId = Device.Id;
        var ribbonPayload = _ribbons
            .Select((r, idx) => new DeviceRibbonUpsert
            {
                DeviceId = deviceId,
                MediaSourceId = r.MediaSourceId,
                PositionLeft = Round3(Math.Clamp(r.PositionLeft, 0, 100)),
                PositionTop = Round3(Math.Clamp(r.PositionTop, 0, 100)),
                Width = Round3(Math.Clamp(r.Width, 1, 100)),
                Height = Round3(Math.Clamp(r.Height, 1, 100)),
                SortOrder = idx,
                Remark = r.Remark,
            })
            .ToList();

        var overlayPayload = _overlays
            .Select((o, idx) => new DeviceTextOverlay
            {
                Id = o.Id,
                DeviceId = deviceId,
                TextContent = o.TextContent,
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
                Remark = o.Remark,
            })
            .ToList();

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
            var g = ClampGeometry(left, top, width, height, minW: 5, minH: 3);
            overlay.PositionLeft = g.Left;
            overlay.PositionTop = g.Top;
            overlay.Width = g.Width;
            overlay.Height = g.Height;
        }

        await NotifyDirtyAsync();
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
            await NotifyDirtyAsync();
            StateHasChanged();
        }
        else if (_selectedType == "overlay" && SelectedOverlay is { } overlay)
        {
            overlay.PositionLeft = Round3(Math.Clamp(overlay.PositionLeft + dx, 0, 100 - overlay.Width));
            overlay.PositionTop = Round3(Math.Clamp(overlay.PositionTop + dy, 0, 100 - overlay.Height));
            await NotifyDirtyAsync();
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
        await NotifyDirtyAsync();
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
        await NotifyDirtyAsync();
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

        await NotifyDirtyAsync();
    }

    private async Task RemoveOverlayAsync(DeviceTextOverlay overlay)
    {
        if (!CanEdit)
        {
            return;
        }

        _overlays.Remove(overlay);
        ReindexOrders();

        if (_selectedType == "overlay" && string.Equals(_selectedId, overlay.Id, StringComparison.Ordinal))
        {
            ClearSelection();
        }

        await NotifyDirtyAsync();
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
                Remark = r.Remark,
            };
            _ribbons.Add(copy);
            ReindexOrders();
            SelectItem("ribbon", copy.Id);
            await NotifyDirtyAsync();
        }
        else if (SelectedOverlay is { } o)
        {
            var g = ClampGeometry(o.PositionLeft + 3, o.PositionTop + 3, o.Width, o.Height, minW: 5, minH: 3);
            var copy = new DeviceTextOverlay
            {
                Id = $"tmp-o-{Guid.NewGuid():N}",
                DeviceId = Device.Id,
                TextContent = o.TextContent,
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
                Remark = o.Remark,
            };
            _overlays.Add(copy);
            ReindexOrders();
            SelectItem("overlay", copy.Id);
            await NotifyDirtyAsync();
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
        await NotifyDirtyAsync();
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
        await NotifyDirtyAsync();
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

        await NotifyDirtyAsync();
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
            await NotifyDirtyAsync();
        }
        else if (SelectedOverlay is { } o)
        {
            var (left, top) = AlignBox(preset, o.Width, o.Height);
            o.PositionLeft = left;
            o.PositionTop = top;
            await NotifyDirtyAsync();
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

        await NotifyDirtyAsync();
    }

    private async Task SetRibbonRotationAsync(DeviceRibbon ribbon, int degrees)
    {
        ribbon.Remark = SetRotationInRemark(ribbon.Remark, degrees);
        await NotifyDirtyAsync();
    }

    private async Task SetOverlayNumberAsync(DeviceTextOverlay overlay, string field, double value)
    {
        var rounded = Round3(value);
        switch (field)
        {
            case "left":
                overlay.PositionLeft = Math.Clamp(rounded, 0, Math.Max(0, 100 - overlay.Width));
                break;
            case "top":
                overlay.PositionTop = Math.Clamp(rounded, 0, Math.Max(0, 100 - overlay.Height));
                break;
            case "width":
                overlay.Width = Math.Clamp(rounded, 1, 100 - overlay.PositionLeft);
                break;
            case "height":
                overlay.Height = Math.Clamp(rounded, 1, 100 - overlay.PositionTop);
                break;
            case "fontSize":
                overlay.FontSize = Math.Clamp(rounded, 0.5, 50);
                break;
        }

        await NotifyDirtyAsync();
    }

    private async Task SetOverlayRotationAsync(DeviceTextOverlay overlay, int degrees)
    {
        overlay.Remark = SetRotationInRemark(overlay.Remark, degrees);
        await NotifyDirtyAsync();
    }

    private async Task SetOverlayStringAsync(DeviceTextOverlay overlay, string field, string? value)
    {
        switch (field)
        {
            case "text":
                overlay.TextContent = value ?? string.Empty;
                break;
            case "fontColor":
                overlay.FontColor = string.IsNullOrWhiteSpace(value) ? "#FFFFFF" : value;
                break;
            case "bgColor":
                overlay.BackgroundColor = string.IsNullOrWhiteSpace(value) ? "transparent" : value;
                break;
            case "align":
                overlay.TextAlign = string.IsNullOrWhiteSpace(value) ? "center" : value;
                break;
            case "weight":
                overlay.FontWeight = string.IsNullOrWhiteSpace(value) ? "normal" : value;
                break;
        }

        await NotifyDirtyAsync();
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

    private void CaptureSnapshot() => _savedSnapshot = BuildSnapshot();

    private string BuildSnapshot() => JsonSerializer.Serialize(new
    {
        Ribbons = _ribbons.Select(r => new
        {
            r.MediaSourceId,
            r.PositionLeft,
            r.PositionTop,
            r.Width,
            r.Height,
            r.SortOrder,
            Remark = r.Remark ?? string.Empty,
        }),
        Overlays = _overlays.Select(o => new
        {
            o.TextContent,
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
            Remark = o.Remark ?? string.Empty,
        }),
    });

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

    // ── 실제 화면 렌더링용 스타일 계산 (Flutter 플레이어와 동일) ──

    private string? BackgroundImageUrl()
    {
        if (Attribute is not { IsBackgroundImageEnabled: true, BackgroundImageId: { Length: > 0 } bgId })
        {
            return null;
        }

        var bg = Backgrounds.FirstOrDefault(b => string.Equals(b.Id, bgId, StringComparison.Ordinal));
        var url = bg?.Url ?? bg?.ThumbnailUrl;
        return string.IsNullOrWhiteSpace(url) ? null : FileDownload.RelayUrl(url);
    }

    private MediaSource? ActiveVideo()
    {
        if (Attribute is not { IsVideoEnabled: true, VideoId: { Length: > 0 } videoId })
        {
            return null;
        }

        return Videos.FirstOrDefault(v => string.Equals(v.Id, videoId, StringComparison.Ordinal));
    }

    private string? ActiveVideoPosterUrl()
    {
        var video = ActiveVideo();
        if (video is null)
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(video.ThumbnailUrl)
            ? null
            : FileDownload.RelayUrl(video.ThumbnailUrl);
    }

    private string? ActiveVideoStreamUrl()
    {
        var video = ActiveVideo();
        if (video is null)
        {
            return null;
        }

        var raw = video.HasWebm && !string.IsNullOrWhiteSpace(video.WebmUrl)
            ? video.WebmUrl
            : video.Url;

        return string.IsNullOrWhiteSpace(raw) ? null : FileDownload.RelayUrl(raw);
    }

    private string? DeceasedPhotoUrl(DeceasedDetail? deceased)
    {
        if (deceased is null)
        {
            return null;
        }

        var raw = !string.IsNullOrWhiteSpace(deceased.MemorialEditedPhotoUrl)
            ? deceased.MemorialEditedPhotoUrl
            : deceased.MemorialPhotoUrl;

        return string.IsNullOrWhiteSpace(raw) ? null : FileDownload.RelayUrl(raw);
    }

    private string? MultimediaPhotoUrl()
    {
        var deceased = EffectiveDeceased;
        if (deceased?.FamilyPhotos is { Count: > 0 } photos)
        {
            return FileDownload.RelayUrl(photos[0]);
        }

        return DeceasedPhotoUrl(deceased);
    }

    private string? RibbonImageUrl(DeviceRibbon ribbon)
    {
        var raw = !string.IsNullOrWhiteSpace(ribbon.MediaSourceUrl)
            ? ribbon.MediaSourceUrl
            : ribbon.MediaSourceThumbnailUrl;

        if (string.IsNullOrWhiteSpace(raw))
        {
            var src = _decorations.FirstOrDefault(m => string.Equals(m.Id, ribbon.MediaSourceId, StringComparison.Ordinal));
            raw = src?.Url ?? src?.ThumbnailUrl;
        }

        return string.IsNullOrWhiteSpace(raw) ? null : FileDownload.RelayUrl(raw);
    }

    private string DecorationThumbUrl(MediaSource media)
    {
        var raw = !string.IsNullOrWhiteSpace(media.ThumbnailUrl) ? media.ThumbnailUrl : media.Url;
        return FileDownload.RelayUrl(raw) ?? string.Empty;
    }

    private string DisplayPaddingStyle()
    {
        if (Attribute is null)
        {
            return "padding: 0;";
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "padding: {0}% {1}% {2}% {3}%;",
            Attribute.DisplayPaddingTop,
            Attribute.DisplayPaddingRight,
            Attribute.DisplayPaddingBottom,
            Attribute.DisplayPaddingLeft);
    }

    private string MemorialPaddingStyle()
    {
        if (Attribute is null)
        {
            return "padding: 0;";
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "padding: {0}% {1}% {2}% {3}%;",
            Attribute.MemorialPaddingTop,
            Attribute.MemorialPaddingRight,
            Attribute.MemorialPaddingBottom,
            Attribute.MemorialPaddingLeft);
    }

    private string MemorialImageStyle()
    {
        var fit = Attribute?.IsMemorialPhotoKeepAspectRatio == true ? "contain" : "fill";
        var hPos = (Attribute?.PhotoHorizontalAlignment ?? "CENTER").ToUpperInvariant() switch
        {
            "LEFT" => "left",
            "RIGHT" => "right",
            _ => "center",
        };
        var vPos = (Attribute?.PhotoVerticalAlignment ?? "TOP").ToUpperInvariant() switch
        {
            "CENTER" => "center",
            "BOTTOM" => "bottom",
            _ => "top",
        };
        var deg = OrientationDegrees(Attribute?.PortraitOrientation);
        var transform = deg == 0 ? string.Empty : $" transform: rotate({deg}deg);";

        return $"object-fit: {fit}; object-position: {hPos} {vPos};{transform}";
    }

    private string BackgroundImageStyle()
    {
        var deg = OrientationDegrees(Attribute?.BackgroundOrientation);
        return deg == 0 ? string.Empty : $"transform: rotate({deg}deg);";
    }

    private string VideoLayerStyle()
    {
        var deg = VideoRotationDegrees(Attribute?.DisplayOrientation, Attribute?.VideoOrientation);
        return deg == 0 ? string.Empty : $"transform: rotate({deg}deg);";
    }

    private string RibbonItemStyle(DeviceRibbon r)
    {
        var itemDeg = ParseRotation(r.Remark);
        var deviceDeg = OrientationDegrees(Attribute?.PortraitOrientation);
        var finalDeg = (itemDeg + deviceDeg) % 360;

        return string.Format(
            CultureInfo.InvariantCulture,
            "left: {0}%; top: {1}%; width: {2}%; height: {3}%; z-index: {4}; --fn-item-rot: {5}deg;",
            r.PositionLeft,
            r.PositionTop,
            r.Width,
            r.Height,
            20 + r.SortOrder,
            finalDeg);
    }

    private string OverlayItemStyle(DeviceTextOverlay o)
    {
        var itemDeg = ParseRotation(o.Remark);
        var deviceDeg = OrientationDegrees(Attribute?.PortraitOrientation);
        var finalDeg = (itemDeg + deviceDeg) % 360;
        var fontPx = Math.Max(8, DesignWidth * (o.FontSize / 100.0));
        var justify = (o.TextAlign ?? "center").ToLowerInvariant() switch
        {
            "left" => "flex-start",
            "right" => "flex-end",
            _ => "center",
        };
        var bg = string.Equals(o.BackgroundColor, "transparent", StringComparison.OrdinalIgnoreCase)
            ? "transparent"
            : o.BackgroundColor;
        var shadow = TextShadowForColor(o.FontColor);

        return string.Format(
            CultureInfo.InvariantCulture,
            "left: {0}%; top: {1}%; width: {2}%; height: {3}%; z-index: {4}; --fn-item-rot: {5}deg; font-size: {6:0.##}px; color: {7}; background-color: {8}; justify-content: {9}; text-align: {10}; font-weight: {11}; text-shadow: {12};",
            o.PositionLeft,
            o.PositionTop,
            o.Width,
            o.Height,
            40 + o.SortOrder,
            finalDeg,
            fontPx,
            o.FontColor,
            bg,
            justify,
            o.TextAlign,
            o.FontWeight,
            shadow);
    }

    private static string TextShadowForColor(string? color)
    {
        var light = IsLightHexColor(color);
        return light
            ? "2px 2px 4px rgba(0, 0, 0, 0.8)"
            : "2px 2px 4px rgba(255, 255, 255, 0.8)";
    }

    private static bool IsLightHexColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return true;
        }

        var hex = color.Trim().TrimStart('#');
        if (hex.Length != 6
            || !int.TryParse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r)
            || !int.TryParse(hex[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g)
            || !int.TryParse(hex[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return true;
        }

        var luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
        return luminance > 0.5;
    }

    private static string FormatKoreanDate(DateTime? utc)
    {
        if (utc is null)
        {
            return "-";
        }

        var kst = AppTime.ToKorea(utc.Value);
        return $"{kst.Year}년 {kst.Month:D2}월 {kst.Day:D2}일";
    }

    private static string CurrentClockDate()
    {
        var kst = AppTime.ToKorea(AppTime.UtcNow);
        var day = KoreanWeekdays[(int)kst.DayOfWeek];
        return $"{kst.Year}년 {kst.Month:D2}월 {kst.Day:D2}일 ({day})";
    }

    private static string CurrentClockTime() => AppTime.ToKorea(AppTime.UtcNow).ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    private static string FormatMourners(DeceasedDetail? dec)
    {
        if (dec is null)
        {
            return "-";
        }

        if (dec.Mourners is { Count: > 0 })
        {
            var grouped = dec.Mourners
                .Where(m => !string.IsNullOrWhiteSpace(m.Name))
                .GroupBy(m => string.IsNullOrWhiteSpace(m.RelationName) ? m.Relation : m.RelationName!)
                .Select(g => $"{g.Key}: {string.Join(", ", g.Select(m => m.IsChief ? $"[상주] {m.Name}" : m.Name))}")
                .ToList();

            if (grouped.Count > 0)
            {
                return string.Join("\n", grouped);
            }
        }

        return string.IsNullOrWhiteSpace(dec.ChiefMourner) ? "-" : dec.ChiefMourner;
    }

    private static string GenderLabel(string? gender) =>
        string.Equals(gender, "MALE", StringComparison.OrdinalIgnoreCase)
        || string.Equals(gender, "M", StringComparison.OrdinalIgnoreCase)
            ? "남"
            : "여";

    private string EntranceLocationTitle()
    {
        if (!string.IsNullOrWhiteSpace(Device.FloorShortName))
        {
            return Device.FloorShortName;
        }

        if (!string.IsNullOrWhiteSpace(Device.BuildingShortName))
        {
            return Device.BuildingShortName;
        }

        return Device.Name;
    }

    // ── 순수 계산 도우미 (단위 테스트 대상) ──────────────────

    /// <summary>remark 문자열에서 <c>rotation:90</c> 형식의 회전 각도를 꺼낸다. 플레이어 파서와 같은 규칙이다.</summary>
    internal static int ParseRotation(string? remark)
    {
        if (string.IsNullOrWhiteSpace(remark))
        {
            return 0;
        }

        var m = RotationPattern.Match(remark);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var deg))
        {
            return 0;
        }

        return ((deg % 360) + 360) % 360;
    }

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

    internal static int OrientationDegrees(string? orientation) =>
        (orientation ?? string.Empty).ToUpperInvariant() switch
        {
            "VERTICAL_LEFT" => 270,
            "VERTICAL_RIGHT" => 90,
            "INVERTED" => 180,
            _ => 0,
        };

    internal static int VideoRotationDegrees(string? displayOrientation, string? videoOrientation)
    {
        var isPortrait = string.Equals(displayOrientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);
        var v = (videoOrientation ?? string.Empty).ToUpperInvariant();

        if (isPortrait)
        {
            return v switch
            {
                "HORIZONTAL" => 270,
                "VERTICAL_RIGHT" => 180,
                "INVERTED" => 90,
                _ => 0,
            };
        }

        return v switch
        {
            "VERTICAL" or "VERTICAL_LEFT" => 90,
            "VERTICAL_RIGHT" => 270,
            "INVERTED" => 180,
            _ => 0,
        };
    }

    private static double Round3(double value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);

    public async ValueTask DisposeAsync()
    {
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
