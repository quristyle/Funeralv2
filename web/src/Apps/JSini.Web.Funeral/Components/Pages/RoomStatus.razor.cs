using DevExpress.Blazor;
using Microsoft.AspNetCore.Components;
using JSini.Web.Abstractions;
using JSini.Web.Http;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;

namespace JSini.Web.Funeral.Components.Pages;

public partial class RoomStatus
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private DeviceStatusRelay Status { get; set; } = default!;

    /// <summary>건물·층·호실 뒤에 이 화면만의 조건을 더 적는다(<c>BuildingFilter.SummaryExtra</c>).</summary>
    private string ConditionSummary => SchSummary.Of(
        _name,
        SchSummary.On(_onlyInUse, "사용 중만"),
        SchSummary.On(_onlyAlert, "장비 이상만"),
        SchSummary.On(_onlyConnected, "연결된 장비만"),
        _showDates ? SchSummary.Period(_coffinFrom, _coffinTo) : null,
        _showDates ? SchSummary.Period(_burialFrom, _burialTo) : null);

    private string? _buildingId;
    private string? _floorId;
    private bool _onlyInUse;
    private bool _onlyAlert;
    private bool _onlyConnected;

    private string? _name;
    private bool _showDates;

    private DateTime? _coffinFrom;
    private DateTime? _coffinTo;
    private DateTime? _burialFrom;
    private DateTime? _burialTo;

    private RoomBoard? _board;
    private ConfirmDialog? _confirm;

    // ── 건물별 섹션 아코디언 ──
    internal const string UnassignedBuildingKey = "__unassigned__";

    internal sealed record BuildingRoomSection(
        string Key,
        string Name,
        IReadOnlyList<FuneralStatus> Rooms,
        int TotalCount,
        int UsingCount,
        int EmptyCount,
        int OfflineRoomCount,
        BuildingLink? Link = null,
        IReadOnlyList<Device>? OtherDevices = null)
    {
        public IReadOnlyList<Device> OtherDeviceList => OtherDevices ?? [];
        public int OtherDeviceCount => OtherDeviceList.Count;
        public int OnlineOtherDeviceCount => OtherDeviceList.Count(IsDeviceOnline);
        public int OfflineOtherDeviceCount => OtherDeviceList.Count(d => !IsDeviceOnline(d));
    }

    internal sealed record BuildingLink(string Title, string Href, bool IsExternal);

    /// <summary>해당 건물의 링크 제목과 URL 이 모두 있고 안전한 주소일 때만 건물 링크 정보를 만든다.</summary>
    internal static BuildingLink? ResolveBuildingLink(FuneralStatus room)
        => ResolveBuildingLink(room.BuildingLinkTitle, room.BuildingLinkUrl);

    internal static BuildingLink? ResolveBuildingLink(string? title, string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        var href = NormalizeSafeUrl(rawUrl);
        if (href is null)
        {
            return null;
        }

        var isExternal = href.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        return new BuildingLink(title.Trim(), href, isExternal);
    }

    internal static string? NormalizeSafeUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        var trimmed = rawUrl.Trim();
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return trimmed;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return trimmed;
        }

        return null;
    }

    /// <summary>접어 둔 건물 열쇠. 기본은 모두 펼침이며, 자동 갱신이 와도 사용자가 접은 상태를 유지한다.</summary>
    private readonly HashSet<string> _collapsedBuildings = new(StringComparer.Ordinal);

    // ── 고인 추가 · 고인 변경 (DeceasedEditor 팝업 재사용) ──
    private bool _deceasedEditorOpen;
    private string? _editorRoomId;
    private string? _editorRoomName;
    private string? _replaceDeceasedId;
    private string? _replaceDeceasedName;

    // ── 호실 변경 (같은 건물 내 빈 호실로 이동) ──
    internal sealed record MoveRoomOption(string Id, string Label);

    private bool _movePopupOpen;
    private FuneralStatus? _moveRoom;
    private bool _moveRoomsLoading;
    private IReadOnlyList<MoveRoomOption> _moveRoomChoices = [];
    private string? _moveTargetRoomId;

    // ── 기존 고인 연결 (빈 호실에 같은 건물의 진행 중 고인을 함께 모시거나 옮겨 온다) ──
    internal const string LinkModeShare = "share";
    internal const string LinkModeMove = "move";

    /// <summary>「옮겨 올 호실」 고르개에서 모신 호실 전부를 뜻하는 값. 콤보는 null 을 「안 고름」으로 그려 따로 둔다.</summary>
    internal const string LinkFromAll = "__all__";

    internal sealed record LinkRoomRef(string RoomId, string Label);

    internal sealed record LinkCandidate(
        string DeceasedId,
        string Name,
        string? Detail,
        IReadOnlyList<LinkRoomRef> Rooms);

    private static readonly SchOption[] LinkModeOptions =
    [
        new(LinkModeShare, "함께 서비스"),
        new(LinkModeMove, "이 호실로 이동"),
    ];

    private bool _linkPopupOpen;
    private FuneralStatus? _linkRoom;
    private bool _linkLoading;
    private bool _linkSaving;
    private IReadOnlyList<LinkCandidate> _linkCandidates = [];
    private string? _linkDeceasedId;
    private string? _linkMode = LinkModeShare;
    private string? _linkFromRoomId = LinkFromAll;

    private bool IsLinkMove => string.Equals(_linkMode, LinkModeMove, StringComparison.Ordinal);

    private LinkCandidate? SelectedLinkCandidate => _linkCandidates
        .FirstOrDefault(c => string.Equals(c.DeceasedId, _linkDeceasedId, StringComparison.Ordinal));

    // ── 기기별 영상 · 음원 선택 팝업 ──
    internal enum MediaKind
    {
        Video,
        Audio,
    }

    private static readonly Dictionary<string, string> DeviceTypeLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FUNERAL_PORTRAIT"] = "영정사진",
        ["MULTIMEDIA"] = "멀티미디어",
        ["ROOM_GUIDE"] = "층별 안내",
        ["ENTRANCE_GUIDE"] = "입구 안내",
        ["KIOSK"] = "키오스크",
    };

    private bool _mediaPickerOpen;
    private FuneralStatus? _mediaPickerRoom;
    private Device? _mediaPickerDevice;
    private MediaKind _mediaPickerKind = MediaKind.Video;
    private string? _mediaPickerKeyword;
    private bool _mediaPickerLoading;
    private bool _mediaPickerSaving;

    private IReadOnlyList<MediaSource> _videoSources = [];
    private IReadOnlyList<MediaSource> _audioSources = [];
    private bool _videoSourcesLoaded;
    private bool _audioSourcesLoaded;

    private bool CanUpdate => Can(MenuAction.Update);

    private string MediaPickerTitle => _mediaPickerKind == MediaKind.Video ? "영상 선택" : "음원 선택";
    private string MediaPickerKindLabel => _mediaPickerKind == MediaKind.Video ? "영상" : "음원";
    private string MediaPickerLocationLabel => _mediaPickerRoom is not null ? "호실" : "위치";

    private string MediaPickerLocationValue
    {
        get
        {
            if (_mediaPickerRoom is not null)
            {
                return _mediaPickerRoom.RoomName;
            }

            if (_mediaPickerDevice is null)
            {
                return "-";
            }

            var scope = CommonDeviceScopeLabel(_mediaPickerDevice);
            return string.IsNullOrWhiteSpace(_mediaPickerDevice.BuildingName)
                ? scope
                : $"{_mediaPickerDevice.BuildingName.Trim()} · {scope}";
        }
    }

    private string? MediaPickerCurrentId => _mediaPickerDevice is null
        ? null
        : _mediaPickerKind == MediaKind.Video
            ? (_mediaPickerDevice.IsVideoEnabled == false ? null : _mediaPickerDevice.VideoId)
            : (_mediaPickerDevice.IsMusicEnabled == false ? null : _mediaPickerDevice.MusicId);

    private string? MediaPickerCurrentAbbreviation => _mediaPickerDevice is null
        ? null
        : _mediaPickerKind == MediaKind.Video
            ? ResolveActiveVideoAbbreviation(_mediaPickerDevice)
            : ResolveActiveMusicAbbreviation(_mediaPickerDevice);

    private IReadOnlyList<MediaSource> FilteredMediaSources
    {
        get
        {
            var sources = _mediaPickerKind == MediaKind.Video ? _videoSources : _audioSources;
            if (string.IsNullOrWhiteSpace(_mediaPickerKeyword))
            {
                return sources;
            }

            var keyword = _mediaPickerKeyword.Trim();
            return [.. sources.Where(m =>
                (!string.IsNullOrWhiteSpace(m.ShortName) && m.ShortName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(m.Name) && m.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)))];
        }
    }

    internal static bool IsDeviceOnline(Device device)
        => string.Equals(device.Status, "ONLINE", StringComparison.OrdinalIgnoreCase);

    internal static bool IsDeviceOffline(Device device)
        => string.Equals(device.Status, "OFFLINE", StringComparison.OrdinalIgnoreCase);

    internal static string DeviceStatusLabel(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase) ? "온라인"
        : string.Equals(status, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "오프라인"
        : "상태 모름";

    internal static string DeviceStatusCss(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase) ? "fn-equipment-status--ok"
        : string.Equals(status, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "fn-equipment-status--fault"
        : "fn-equipment-status--unknown";

    internal static string OtherDeviceCardStateCss(string? status) =>
        string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase) ? "fn-other-device-card--online"
        : string.Equals(status, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "fn-other-device-card--offline"
        : "fn-other-device-card--unknown";

    internal static string CommonDeviceScopeLabel(Device device)
        => !string.IsNullOrWhiteSpace(device.FloorName)
            ? $"{device.FloorName.Trim()} 공용"
            : "건물 공용";

    internal static int DeviceCountOf(FuneralStatus room)
        => room.DeviceCount > 0 ? room.DeviceCount : (room.Devices?.Count ?? 0);

    internal static int OnlineDeviceCountOf(FuneralStatus room)
        => room.DeviceCount > 0
            ? room.OnlineDeviceCount
            : (room.Devices?.Count(IsDeviceOnline) ?? 0);

    internal static IReadOnlyList<Device> RoomDevicesOf(FuneralStatus room)
    {
        if (room.Devices is not { Count: > 0 })
        {
            return [];
        }

        return [.. room.Devices
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Name, StringComparer.Ordinal)];
    }

    /// <summary>호실 카드 안에 그릴 장비. 연결된 장비만 조건이면 온라인 장비만 남긴다(머리의 숫자는 전체 기준 그대로).</summary>
    internal IReadOnlyList<Device> ShownRoomDevices(FuneralStatus room)
    {
        var devices = RoomDevicesOf(room);
        return _onlyConnected ? [.. devices.Where(IsDeviceOnline)] : devices;
    }

    /// <summary>온라인 장비가 하나라도 붙은 호실인가. 서버가 센 숫자가 없으면 장비 목록으로 센다.</summary>
    internal static bool HasConnectedDevice(FuneralStatus room)
        => OnlineDeviceCountOf(room) > 0 || (room.Devices?.Any(IsDeviceOnline) ?? false);

    internal static string DeviceDisplayName(Device device)
    {
        if (!string.IsNullOrWhiteSpace(device.Name))
        {
            return device.Name.Trim();
        }

        if (!string.IsNullOrWhiteSpace(device.ShortName))
        {
            return device.ShortName.Trim();
        }

        return string.IsNullOrWhiteSpace(device.Code) ? "기기" : device.Code.Trim();
    }

    internal static string DeceasedLinkHref(FuneralStatus room)
        => !string.IsNullOrWhiteSpace(room.DeceasedId)
            ? $"/funeral/deceased/{Uri.EscapeDataString(room.DeceasedId.Trim())}"
            : $"/funeral/deceased?keyword={Uri.EscapeDataString(room.DeceasedName ?? string.Empty)}";

    internal static string? DeviceDetailHref(Device device)
        => string.IsNullOrWhiteSpace(device.Id)
            ? null
            : $"/funeral/building/device/{Uri.EscapeDataString(device.Id.Trim())}";

    internal static string DeviceDetailTitle(Device device, string deviceName)
        => string.IsNullOrWhiteSpace(device.Code)
            ? $"{deviceName} 장비 상세"
            : $"{deviceName} 장비 상세 ({device.Code.Trim()})";

    internal static string DeviceTypeLabel(string? deviceType)
    {
        if (string.IsNullOrWhiteSpace(deviceType))
        {
            return string.Empty;
        }

        var trimmed = deviceType.Trim();
        return DeviceTypeLabels.TryGetValue(trimmed, out var label) ? label : trimmed;
    }

    internal static string? FormatCpuTemperature(double? celsius) => DeviceTemperature.FormatCelsius(celsius);

    internal static string DeviceCpuTempCss(double? celsius) => DeviceTemperature.LevelCss(celsius);

    internal static string DeviceCpuTempTitle(Device device, string tempText)
        => device.CpuTemperatureReportedAt is not null
            ? $"CPU 온도 {tempText} (측정: {device.CpuTemperatureReportedAt.Kst("yyyy-MM-dd HH:mm:ss")})"
            : $"CPU 온도 {tempText}";

    internal static string? MediaAbbreviationOf(MediaSource? source)
    {
        if (source is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(source.ShortName))
        {
            return source.ShortName.Trim();
        }

        return string.IsNullOrWhiteSpace(source.Name) ? null : source.Name.Trim();
    }

    internal string? ResolveActiveVideoAbbreviation(Device device)
        => ResolveActiveMediaAbbreviation(device.IsVideoEnabled, device.VideoId, device.VideoName, _videoSources);

    internal string? ResolveActiveMusicAbbreviation(Device device)
        => ResolveActiveMediaAbbreviation(device.IsMusicEnabled, device.MusicId, device.MusicName, _audioSources);

    internal static string? ResolveActiveMediaAbbreviation(
        bool? isEnabled,
        string? mediaId,
        string? deviceMediaName,
        IReadOnlyList<MediaSource>? sources = null)
    {
        if (isEnabled == false)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(mediaId) && sources is { Count: > 0 })
        {
            var matched = sources.FirstOrDefault(m => string.Equals(m.Id, mediaId, StringComparison.Ordinal));
            var abbr = MediaAbbreviationOf(matched);
            if (!string.IsNullOrWhiteSpace(abbr))
            {
                return abbr;
            }
        }

        return string.IsNullOrWhiteSpace(deviceMediaName) ? null : deviceMediaName.Trim();
    }

    /// <summary>서버가 준 원본. 조건을 바꿔도 다시 부르지 않게 들고 있는다.</summary>
    private IReadOnlyList<FuneralStatus> _rooms = [];

    /// <summary>호실에 매이지 않은 건물·층 공용 장비 원본. <c>_board</c> 에서 직접 읽어 테스트 주입과 어긋나지 않게 한다.</summary>
    private IReadOnlyList<Device> CommonDevices => _board?.CommonDevices ?? [];

    /// <summary>장비가 다 안 붙은 호실 수. 요약 줄에 적는다.</summary>
    private int OfflineRooms => _rooms.Count(r => DeviceCountOf(r) is var count && count > 0 && OnlineDeviceCountOf(r) < count);

    /// <summary>온라인이 아닌 그외 장비 수.</summary>
    private int OfflineCommonDevices => CommonDevices.Count(d => string.IsNullOrWhiteSpace(d.RoomId) && !IsDeviceOnline(d));

    private bool HasAnyOfflineAlert => OfflineRooms > 0 || OfflineCommonDevices > 0;

    private string OfflineAlertMessage => (OfflineRooms, OfflineCommonDevices) switch
    {
        ( > 0, > 0) => $"장비가 다 안 붙은 호실이 {OfflineRooms}곳, 온라인이 아닌 그외 장비가 {OfflineCommonDevices}대 있습니다.",
        ( > 0, _) => $"장비가 다 안 붙은 호실이 {OfflineRooms}곳 있습니다.",
        _ => $"온라인이 아닌 그외 장비가 {OfflineCommonDevices}대 있습니다.",
    };

    /// <summary>화면에 보일 호실. 거르기는 서버에 넘기지 않는다 — 요약 숫자(전체·빈 호실)는 거르기 전 기준이어야 한다.</summary>
    private IReadOnlyList<FuneralStatus> Shown
    {
        get
        {
            IEnumerable<FuneralStatus> rows = _rooms;

            if (_onlyInUse)
            {
                rows = rows.Where(r => r.Occupied);
            }

            if (_onlyAlert)
            {
                rows = rows.Where(r => DeviceCountOf(r) is var count && count > 0 && OnlineDeviceCountOf(r) < count);
            }

            if (_onlyConnected)
            {
                rows = rows.Where(HasConnectedDevice);
            }

            return [.. rows];
        }
    }

    /// <summary>조회영역의 펼치기·접기 단추가 볼 건물 섹션. 자료가 없으면 빈 목록이다.</summary>
    private IReadOnlyList<BuildingRoomSection> CurrentSections
    {
        get
        {
            if (_board is null)
            {
                return [];
            }

            var shown = Shown;
            return BuildBuildingSections(shown, ShownOtherDevices(shown));
        }
    }

    /// <summary>화면에 보일 그외 장비. 장비 이상만 조건을 적용하고, 사용 중만 조건이면 표시되는 건물 범위로 좁힌다.</summary>
    internal IReadOnlyList<Device> ShownOtherDevices(IReadOnlyList<FuneralStatus> shownRooms)
    {
        IEnumerable<Device> devices = CommonDevices.Where(d => string.IsNullOrWhiteSpace(d.RoomId));

        if (_onlyAlert)
        {
            devices = devices.Where(d => !IsDeviceOnline(d));
        }

        if (_onlyConnected)
        {
            devices = devices.Where(IsDeviceOnline);
        }

        if (_onlyInUse)
        {
            var visibleKeys = shownRooms
                .Select(BuildingKeyOf)
                .ToHashSet(StringComparer.Ordinal);
            var visibleNames = shownRooms
                .Select(r => r.BuildingName?.Trim())
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.Ordinal);

            devices = devices.Where(d =>
            {
                var key = BuildingKeyOf(d);
                if (visibleKeys.Contains(key))
                {
                    return true;
                }

                return string.IsNullOrWhiteSpace(d.BuildingId)
                    && !string.IsNullOrWhiteSpace(d.BuildingName)
                    && visibleNames.Contains(d.BuildingName.Trim());
            });
        }

        return [.. devices
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Name, StringComparer.Ordinal)];
    }

    /// <summary>화면에 보일 호실과 그외 장비를 건물별 섹션으로 묶는다. 건물 미지정 섹션은 맨 뒤로 보낸다.</summary>
    internal static IReadOnlyList<BuildingRoomSection> BuildBuildingSections(
        IEnumerable<FuneralStatus> rooms,
        IEnumerable<Device>? commonDevices = null)
    {
        var roomGroups = new Dictionary<string, List<FuneralStatus>>(StringComparer.Ordinal);
        var roomOrder = new List<string>();
        var roomKeyByName = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var room in rooms)
        {
            var key = BuildingKeyOf(room);
            if (!roomGroups.TryGetValue(key, out var list))
            {
                list = [];
                roomGroups[key] = list;
                roomOrder.Add(key);
            }

            list.Add(room);

            if (!string.IsNullOrWhiteSpace(room.BuildingName))
            {
                roomKeyByName.TryAdd(room.BuildingName.Trim(), key);
            }
        }

        var otherGroups = new Dictionary<string, List<Device>>(StringComparer.Ordinal);
        var otherOnlyKeys = new List<string>();

        if (commonDevices is not null)
        {
            foreach (var device in commonDevices.Where(d => string.IsNullOrWhiteSpace(d.RoomId)))
            {
                var key = BuildingKeyOf(device, roomKeyByName);
                if (!otherGroups.TryGetValue(key, out var list))
                {
                    list = [];
                    otherGroups[key] = list;
                    if (!roomGroups.ContainsKey(key))
                    {
                        otherOnlyKeys.Add(key);
                    }
                }

                list.Add(device);
            }
        }

        var orderedKeys = roomOrder
            .Where(k => !string.Equals(k, UnassignedBuildingKey, StringComparison.Ordinal))
            .Concat(otherOnlyKeys
                .Where(k => !string.Equals(k, UnassignedBuildingKey, StringComparison.Ordinal))
                .OrderBy(k => BuildingNameOf(null, otherGroups[k]), StringComparer.Ordinal))
            .ToList();

        if (roomGroups.ContainsKey(UnassignedBuildingKey) || otherGroups.ContainsKey(UnassignedBuildingKey))
        {
            orderedKeys.Add(UnassignedBuildingKey);
        }

        var sections = new List<BuildingRoomSection>(orderedKeys.Count);
        foreach (var key in orderedKeys)
        {
            var roomList = roomGroups.TryGetValue(key, out var rList) ? rList : [];
            var deviceList = otherGroups.TryGetValue(key, out var dList)
                ? dList.OrderBy(d => d.SortOrder).ThenBy(d => d.Name, StringComparer.Ordinal).ToList()
                : [];

            var name = BuildingNameOf(roomList, deviceList);
            var usingCount = roomList.Count(r => r.Occupied);
            var offlineRoomCount = roomList.Count(r => DeviceCountOf(r) is var count && count > 0 && OnlineDeviceCountOf(r) < count);
            var link = roomList
                .Select(ResolveBuildingLink)
                .FirstOrDefault(l => l is not null);

            sections.Add(new BuildingRoomSection(
                Key: key,
                Name: name,
                Rooms: roomList,
                TotalCount: roomList.Count,
                UsingCount: usingCount,
                EmptyCount: roomList.Count - usingCount,
                OfflineRoomCount: offlineRoomCount,
                Link: link,
                OtherDevices: deviceList));
        }

        return sections;
    }

    private static string BuildingNameOf(IReadOnlyList<FuneralStatus>? rooms, IReadOnlyList<Device>? devices)
    {
        var fromRoom = rooms?
            .Select(r => r.BuildingName?.Trim())
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        if (!string.IsNullOrWhiteSpace(fromRoom))
        {
            return fromRoom;
        }

        var fromDevice = devices?
            .Select(d => d.BuildingName?.Trim())
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        if (!string.IsNullOrWhiteSpace(fromDevice))
        {
            return fromDevice;
        }

        return "건물 미지정";
    }

    private static string BuildingKeyOf(FuneralStatus room)
    {
        if (!string.IsNullOrWhiteSpace(room.BuildingId))
        {
            return room.BuildingId.Trim();
        }

        if (!string.IsNullOrWhiteSpace(room.BuildingName))
        {
            return $"name:{room.BuildingName.Trim()}";
        }

        return UnassignedBuildingKey;
    }

    private static string BuildingKeyOf(Device device, IReadOnlyDictionary<string, string>? roomKeyByName = null)
    {
        if (!string.IsNullOrWhiteSpace(device.BuildingId))
        {
            return device.BuildingId.Trim();
        }

        if (!string.IsNullOrWhiteSpace(device.BuildingName))
        {
            var trimmed = device.BuildingName.Trim();
            if (roomKeyByName is not null && roomKeyByName.TryGetValue(trimmed, out var matchedKey))
            {
                return matchedKey;
            }

            return $"name:{trimmed}";
        }

        return UnassignedBuildingKey;
    }

    internal bool IsBuildingCollapsed(string key) => _collapsedBuildings.Contains(key);

    internal void ToggleBuilding(string key)
    {
        if (!_collapsedBuildings.Remove(key))
        {
            _collapsedBuildings.Add(key);
        }
    }

    internal void ExpandAllBuildings() => _collapsedBuildings.Clear();

    internal void CollapseAllBuildings(IEnumerable<BuildingRoomSection> sections)
    {
        foreach (var section in sections)
        {
            _collapsedBuildings.Add(section.Key);
        }
    }

    private bool AllBuildingsExpanded(IReadOnlyList<BuildingRoomSection> sections)
        => sections.Count == 0 || sections.All(s => !_collapsedBuildings.Contains(s.Key));

    private bool AllBuildingsCollapsed(IReadOnlyList<BuildingRoomSection> sections)
        => sections.Count > 0 && sections.All(s => _collapsedBuildings.Contains(s.Key));

    // ── 스스로 새로 고친다 ──
    // 상황판으로 띄워 두는 화면이라 사람이 새로 고치지 않는다. 60초 폴링은 방송을 놓쳤을 때의 보험이다.

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);

    private Timer? _poll;
    private IDisposable? _statusWatch;
    private IDisposable? _assignmentWatch;
    private DateTime? _lastRefreshAt;
    private bool _backgroundRefreshError;

    /// <summary>다음 폴링 시각(UTC). 조회줄 아래에 남은 초로 보인다.</summary>
    private DateTime? _nextRefreshAt;

    /// <summary>방송이 몰리면 다시 읽기를 묶는다. 한 건물이 동시에 켜지면 방송이 수십 개 온다.</summary>
    private CancellationTokenSource? _debounce;

    protected override async Task OnInitializedAsync()
    {
        _statusWatch = Status.Subscribe((_, _) => ScheduleReload());
        _assignmentWatch = Status.SubscribeAssignments(_ => ScheduleReload());

        _poll = new Timer(_ => ScheduleReload(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        await ReloadAsync();
    }

    /// <summary>읽을 때마다 60초 시계를 처음부터 다시 건다. 방송·수동 조회로 방금 읽었는데 남은 초가 엉뚱하게 흘러가지 않게 한다.</summary>
    private void RestartCountdown()
    {
        _nextRefreshAt = AppTime.UtcNow + PollInterval;

        try
        {
            _poll?.Change(PollInterval, PollInterval);
        }
        catch (ObjectDisposedException)
        {
            // 화면이 막 닫혔다.
        }
    }

    /// <summary>0.8초 뒤에 조용히 다시 읽는다. LoadAsync 를 쓰면 안내 줄이 깜빡여 상황판에서 사람이 무언가 누른 것으로 읽힌다.</summary>
    private void ScheduleReload()
    {
        _debounce?.Cancel();
        _debounce?.Dispose();
        _debounce = new CancellationTokenSource();

        var token = _debounce.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(800), token);
                await InvokeAsync(ReloadSilentlyAsync);
            }
            catch (OperationCanceledException)
            {
                // 다음 것이 이어받는다.
            }
        }, token);
    }

    /// <summary>안내 줄을 건드리지 않고 자료만 갈아 끼운다.</summary>
    private async Task ReloadSilentlyAsync()
    {
        RestartCountdown();

        try
        {
            var board = await Api.GetRoomBoardAsync(
                buildingId: _buildingId,
                floorId: _floorId,
                name: string.IsNullOrWhiteSpace(_name) ? null : _name.Trim(),
                coffinStartDate: _coffinFrom,
                coffinEndDate: _coffinTo,
                burialStartDate: _burialFrom,
                burialEndDate: _burialTo);

            _board = board;
            _rooms = board?.Rooms ?? [];
            await RefreshLinkableBuildingsAsync();
            _lastRefreshAt = AppTime.UtcNow;
            _backgroundRefreshError = false;
            StateHasChanged();
        }
        catch (ApiException)
        {
            // 마지막 자료는 유지하되, 자동 갱신이 멎었다는 사실을 남겨 상황판을 믿고 지나가는 일을 막는다.
            _backgroundRefreshError = true;
            StateHasChanged();
        }
    }

    private Task ReloadAsync()
    {
        RestartCountdown();
        return LoadBoardAsync();
    }

    private Task LoadBoardAsync() => LoadAsync(async () =>
    {
        _board = await Api.GetRoomBoardAsync(
            buildingId: _buildingId,
            floorId: _floorId,
            name: string.IsNullOrWhiteSpace(_name) ? null : _name.Trim(),
            coffinStartDate: _coffinFrom,
            coffinEndDate: _coffinTo,
            burialStartDate: _burialFrom,
            burialEndDate: _burialTo);
        _rooms = _board?.Rooms ?? [];
        await RefreshLinkableBuildingsAsync();
        _lastRefreshAt = AppTime.UtcNow;
        _backgroundRefreshError = false;

        return _rooms.Count + CommonDevices.Count;
    }, "조건에 맞는 호실이 없습니다.", "빈소현황을 읽지 못했습니다");

    private Task ClearDatesAsync()
    {
        _coffinFrom = null;
        _coffinTo = null;
        _burialFrom = null;
        _burialTo = null;

        return ReloadAsync();
    }

    /// <summary>고인 출상 처리. 확인 후 출상하고 현황판을 다시 읽는다.</summary>
    private async Task DepartAsync(FuneralStatus room)
    {
        if (room.DeceasedId is not { Length: > 0 } id)
        {
            return;
        }

        var departMessage = room.SharedRoomNames is { Count: > 0 } shared
            ? $"{room.RoomName}의 故 {room.DeceasedName} 님을 출상 처리하시겠습니까? 함께 모신 {string.Join(", ", shared)}도 함께 비워집니다. 이 호실만 비우려면 「연결해제」를 쓰십시오."
            : $"{room.RoomName}의 故 {room.DeceasedName} 님을 출상 처리하시겠습니까?";

        if (_confirm is not null && !await _confirm.AskAsync(
                departMessage,
                title: "고인 출상 확인",
                confirmText: "고인출상",
                confirmStyle: ButtonRenderStyle.Danger))
        {
            return;
        }

        if (await RunAsync(() => Api.DepartDeceasedAsync(id),
                           $"故 {room.DeceasedName} 님을 출상 처리했습니다.",
                           "출상 처리를 하지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    /// <summary>고인 추가 팝업을 연다. 빈 호실의 ID를 미리 지정해 고인 등록 화면을 재사용한다.</summary>
    internal void OpenAddDeceased(FuneralStatus room)
    {
        if (room.Occupied || string.IsNullOrWhiteSpace(room.RoomId))
        {
            return;
        }

        _editorRoomId = room.RoomId;
        _editorRoomName = null;
        _replaceDeceasedId = null;
        _replaceDeceasedName = null;
        _deceasedEditorOpen = true;
    }

    /// <summary>고인 변경 팝업을 연다. 고인 등록 화면을 재사용해 기존 고인 출상과 새 고인 등록을 한 번에 처리한다.</summary>
    internal void OpenReplaceDeceased(FuneralStatus room)
    {
        if (string.IsNullOrWhiteSpace(room.DeceasedId))
        {
            return;
        }

        _editorRoomId = room.RoomId;
        _editorRoomName = room.RoomName;
        _replaceDeceasedId = room.DeceasedId;
        _replaceDeceasedName = room.DeceasedName;
        _deceasedEditorOpen = true;
    }

    private void OnDeceasedEditorVisibleChanged(bool visible)
    {
        _deceasedEditorOpen = visible;

        if (!visible)
        {
            _editorRoomId = null;
            _editorRoomName = null;
            _replaceDeceasedId = null;
            _replaceDeceasedName = null;
        }
    }

    /// <summary>같은 건물의 빈 호실 목록을 읽어 호실 변경 팝업을 연다.</summary>
    private async Task OpenMoveRoomAsync(FuneralStatus room)
    {
        if (string.IsNullOrWhiteSpace(room.DeceasedId))
        {
            return;
        }

        _moveRoom = room;
        _moveTargetRoomId = null;
        _moveRoomChoices = [];
        _moveRoomsLoading = true;
        _movePopupOpen = true;

        if (string.IsNullOrWhiteSpace(room.BuildingId))
        {
            _moveRoomsLoading = false;
            return;
        }

        try
        {
            var rooms = await Api.GetAvailableRoomsAsync(
                buildingId: room.BuildingId,
                excludeRoomId: room.RoomId);

            _moveRoomChoices = BuildSameBuildingEmptyRoomOptions(rooms, room.BuildingId, room.RoomId);
        }
        catch (ApiException ex)
        {
            Say($"빈 호실 목록을 읽지 못했습니다: {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _moveRoomsLoading = false;
        }
    }

    /// <summary>같은 건물에 속한 빈 호실만 추려 층·호실 표시 목록을 만든다.</summary>
    internal static IReadOnlyList<MoveRoomOption> BuildSameBuildingEmptyRoomOptions(
        IEnumerable<Room> rooms, string? buildingId, string? currentRoomId)
    {
        if (string.IsNullOrWhiteSpace(buildingId))
        {
            return [];
        }

        return [.. rooms
            .Where(r => string.Equals(r.BuildingId, buildingId, StringComparison.Ordinal)
                        && !string.Equals(r.Id, currentRoomId, StringComparison.Ordinal))
            .Select(r => new MoveRoomOption(
                r.Id,
                string.IsNullOrWhiteSpace(r.FloorName) ? r.Name : $"{r.FloorName} · {r.Name}"))];
    }

    private async Task ConfirmMoveRoomAsync()
    {
        if (_moveRoom?.DeceasedId is not { Length: > 0 } deceasedId
            || string.IsNullOrWhiteSpace(_moveTargetRoomId))
        {
            Say("변경할 빈 호실을 고르십시오.", NoticeTone.Warning);
            return;
        }

        var targetName = _moveRoomChoices.FirstOrDefault(r => r.Id == _moveTargetRoomId)?.Label ?? "선택한 호실";
        var deceasedName = _moveRoom.DeceasedName;
        var targetRoomId = _moveTargetRoomId;

        // 함께 모신 고인이면 이 카드의 호실만 옮긴다 — 나머지 호실은 그대로 모신다.
        var fromRoomId = _moveRoom.SharedRoomNames is { Count: > 0 } ? _moveRoom.RoomId : null;

        if (await RunAsync(() => Api.MoveDeceasedRoomAsync(deceasedId, targetRoomId, sameBuildingOnly: true, fromRoomId: fromRoomId),
                           $"故 {deceasedName} 님을 {targetName}(으)로 이동했습니다.",
                           "호실을 변경하지 못했습니다"))
        {
            CloseMoveRoomPopup();
            await ReloadAsync();
        }
    }

    private void OnMovePopupVisibleChanged(bool visible)
    {
        if (!visible)
        {
            CloseMoveRoomPopup();
        }
    }

    private void CloseMoveRoomPopup()
    {
        _movePopupOpen = false;
        _moveRoom = null;
        _moveRoomsLoading = false;
        _moveRoomChoices = [];
        _moveTargetRoomId = null;
    }

    /// <summary>빈 호실의 「기존고인연결」. 같은 건물의 진행 중 고인을 조회 조건과 무관하게 새로 읽는다 — 화면의 고인명·층 조건이 후보를 가리면 안 된다.</summary>
    internal async Task OpenLinkDeceasedAsync(FuneralStatus room)
    {
        if (room.Occupied || string.IsNullOrWhiteSpace(room.RoomId))
        {
            return;
        }

        _linkRoom = room;
        _linkCandidates = [];
        _linkDeceasedId = null;
        _linkMode = LinkModeShare;
        _linkFromRoomId = LinkFromAll;
        _linkSaving = false;
        _linkLoading = true;
        _linkPopupOpen = true;

        if (string.IsNullOrWhiteSpace(room.BuildingId))
        {
            _linkLoading = false;
            return;
        }

        try
        {
            var board = await Api.GetRoomBoardAsync(buildingId: room.BuildingId, detail: "summary");
            _linkCandidates = BuildLinkCandidates(board?.Rooms ?? [], room.BuildingId, room.RoomId);
            if (_linkCandidates.Count == 1)
            {
                _linkDeceasedId = _linkCandidates[0].DeceasedId;
            }
        }
        catch (ApiException ex)
        {
            Say($"사용 중인 고인 목록을 읽지 못했습니다: {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _linkLoading = false;
        }
    }

    /// <summary>진행 중 고인이 있는 건물. 빈 호실의 「기존고인연결」은 이 건물에서만 선다.</summary>
    private IReadOnlySet<string> _linkableBuildings = new HashSet<string>(StringComparer.Ordinal);

    private bool CanLinkDeceased(FuneralStatus room)
        => !room.Occupied
           && !string.IsNullOrWhiteSpace(room.BuildingId)
           && _linkableBuildings.Contains(room.BuildingId);

    /// <summary>층·고인명·날짜 조건은 사용 중 호실을 가리므로, 그때는 건물 조건만으로 한 번 더 읽어 후보 유무를 센다.</summary>
    private async Task RefreshLinkableBuildingsAsync()
    {
        var narrowed = !string.IsNullOrWhiteSpace(_floorId) || !string.IsNullOrWhiteSpace(_name)
                       || _coffinFrom is not null || _coffinTo is not null
                       || _burialFrom is not null || _burialTo is not null;
        if (!narrowed)
        {
            _linkableBuildings = LinkableBuildings(_rooms);
            return;
        }

        try
        {
            var board = await Api.GetRoomBoardAsync(buildingId: _buildingId, detail: "summary");
            _linkableBuildings = LinkableBuildings(board?.Rooms ?? []);
        }
        catch (ApiException)
        {
            // 못 셌으면 단추를 숨기지 않는다 — 창이 열린 뒤 「없음」으로 알린다.
            _linkableBuildings = new HashSet<string>(
                _rooms.Where(r => !string.IsNullOrWhiteSpace(r.BuildingId)).Select(r => r.BuildingId!),
                StringComparer.Ordinal);
        }
    }

    internal static IReadOnlySet<string> LinkableBuildings(IEnumerable<FuneralStatus> rooms)
        => new HashSet<string>(
            rooms.Where(r => r.Occupied
                             && !string.IsNullOrWhiteSpace(r.DeceasedId)
                             && !string.IsNullOrWhiteSpace(r.BuildingId))
                 .Select(r => r.BuildingId!),
            StringComparer.Ordinal);

    /// <summary>같은 건물의 사용 중 호실을 고인 단위로 묶는다. 한 고인이 여러 호실에 모셔져 있으면 한 줄에 호실을 모두 적는다.</summary>
    internal static IReadOnlyList<LinkCandidate> BuildLinkCandidates(
        IEnumerable<FuneralStatus> rooms, string? buildingId, string? targetRoomId)
    {
        if (string.IsNullOrWhiteSpace(buildingId))
        {
            return [];
        }

        return [.. rooms
            .Where(r => r.Occupied
                        && string.Equals(r.BuildingId, buildingId, StringComparison.Ordinal)
                        && !string.Equals(r.RoomId, targetRoomId, StringComparison.Ordinal))
            .GroupBy(r => r.DeceasedId!, StringComparer.Ordinal)
            .Select(g =>
            {
                var first = g.OrderBy(r => r.StartTime ?? DateTime.MaxValue).First();
                var age = first.DeceasedAge is { } a ? $"{a}세" : null;
                var gender = Gender(first.DeceasedGender) is var gd && gd != "-" ? gd : null;
                var detail = string.Join(" · ", new[] { age, gender }.Where(x => x is not null));
                return new LinkCandidate(
                    g.Key,
                    first.DeceasedName ?? "-",
                    detail.Length > 0 ? detail : null,
                    [.. g.OrderBy(r => r.FloorName, StringComparer.Ordinal)
                         .ThenBy(r => r.SortOrder)
                         .ThenBy(r => r.RoomName, StringComparer.Ordinal)
                         .Select(r => new LinkRoomRef(r.RoomId, RoomLabel(r.FloorName, r.RoomName)))]);
            })
            .OrderBy(c => c.Rooms[0].Label, StringComparer.Ordinal)
            .ThenBy(c => c.Name, StringComparer.Ordinal)];
    }

    internal static string RoomLabel(string? floorName, string roomName)
        => string.IsNullOrWhiteSpace(floorName) ? roomName : $"{floorName.Trim()} · {roomName}";

    private void PickLinkCandidate(LinkCandidate candidate)
    {
        _linkDeceasedId = candidate.DeceasedId;
        _linkFromRoomId = LinkFromAll;
    }

    private static IReadOnlyList<SchOption> LinkFromOptions(LinkCandidate candidate)
        => [new(LinkFromAll, "모신 호실 모두"), .. candidate.Rooms.Select(r => new SchOption(r.RoomId, r.Label))];

    /// <summary>누르기 전에 무엇이 일어나는지 한 줄로 적는다 — 「이동」은 다른 호실을 비운다.</summary>
    internal static string LinkSummary(LinkCandidate candidate, FuneralStatus target, string? mode, string? fromRoomId)
    {
        var targetLabel = RoomLabel(target.FloorName, target.RoomName);
        if (!string.Equals(mode, LinkModeMove, StringComparison.Ordinal))
        {
            return $"故 {candidate.Name} 님을 {string.Join(", ", candidate.Rooms.Select(r => r.Label))}에 그대로 모신 채 {targetLabel}에서도 함께 모십니다.";
        }

        var leaving = string.IsNullOrWhiteSpace(fromRoomId) || fromRoomId == LinkFromAll
            ? candidate.Rooms
            : candidate.Rooms.Where(r => r.RoomId == fromRoomId).ToList();

        return $"故 {candidate.Name} 님을 {targetLabel}(으)로 옮깁니다. {string.Join(", ", leaving.Select(r => r.Label))}은(는) 비워집니다.";
    }

    private string LinkSummary(LinkCandidate candidate, FuneralStatus target)
        => LinkSummary(candidate, target, _linkMode, _linkFromRoomId);

    private async Task ConfirmLinkAsync()
    {
        if (_linkRoom is not { } target || SelectedLinkCandidate is not { } candidate || _linkSaving)
        {
            Say("연결할 고인을 고르십시오.", NoticeTone.Warning);
            return;
        }

        var targetRoomId = target.RoomId;
        var targetLabel = RoomLabel(target.FloorName, target.RoomName);
        var move = IsLinkMove;
        // 모신 호실이 하나뿐이면 「모두」와 같다. 여럿 중 하나를 고른 때만 그 호실의 배정만 옮긴다.
        var fromRoomId = move && candidate.Rooms.Count > 1 && _linkFromRoomId is { Length: > 0 } from && from != LinkFromAll
            ? from
            : null;

        _linkSaving = true;
        try
        {
            var ok = move
                ? await RunAsync(() => Api.MoveDeceasedRoomAsync(candidate.DeceasedId, targetRoomId, sameBuildingOnly: true, fromRoomId: fromRoomId),
                                 $"故 {candidate.Name} 님을 {targetLabel}(으)로 옮겼습니다.",
                                 "호실로 옮기지 못했습니다")
                : await RunAsync(() => Api.LinkDeceasedRoomAsync(candidate.DeceasedId, targetRoomId),
                                 $"故 {candidate.Name} 님을 {targetLabel}에서도 함께 모십니다.",
                                 "고인을 연결하지 못했습니다");

            if (ok)
            {
                CloseLinkPopup();
                await ReloadAsync();
            }
        }
        finally
        {
            _linkSaving = false;
        }
    }

    private void OnLinkPopupVisibleChanged(bool visible)
    {
        if (!visible)
        {
            CloseLinkPopup();
        }
    }

    private void CloseLinkPopup()
    {
        _linkPopupOpen = false;
        _linkRoom = null;
        _linkLoading = false;
        _linkSaving = false;
        _linkCandidates = [];
        _linkDeceasedId = null;
        _linkMode = LinkModeShare;
        _linkFromRoomId = LinkFromAll;
    }

    /// <summary>함께 모신 호실 중 이 카드의 호실에서만 고인을 뗀다. 나머지 호실은 그대로다.</summary>
    private async Task UnlinkRoomAsync(FuneralStatus room)
    {
        if (room.DeceasedId is not { Length: > 0 } id || room.SharedRoomNames is not { Count: > 0 } shared)
        {
            return;
        }

        if (_confirm is not null && !await _confirm.AskAsync(
                $"{room.RoomName}에서 故 {room.DeceasedName} 님의 연결을 해제하시겠습니까? {string.Join(", ", shared)}에서는 그대로 모십니다.",
                title: "연결 해제 확인",
                confirmText: "연결해제"))
        {
            return;
        }

        if (await RunAsync(() => Api.UnlinkDeceasedRoomAsync(id, room.RoomId),
                           $"{room.RoomName}에서 故 {room.DeceasedName} 님의 연결을 해제했습니다.",
                           "연결을 해제하지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    /// <summary>기기 카드의 영상 또는 음원 버튼을 눌러 다른 미디어를 선택하는 팝업을 연다.</summary>
    internal async Task OpenMediaPickerAsync(FuneralStatus? room, Device device, MediaKind kind)
    {
        if (!CanUpdate || string.IsNullOrWhiteSpace(device.Id))
        {
            return;
        }

        _mediaPickerRoom = room;
        _mediaPickerDevice = device;
        _mediaPickerKind = kind;
        _mediaPickerKeyword = null;
        _mediaPickerSaving = false;
        _mediaPickerOpen = true;

        var alreadyLoaded = kind == MediaKind.Video ? _videoSourcesLoaded : _audioSourcesLoaded;
        if (alreadyLoaded)
        {
            return;
        }

        _mediaPickerLoading = true;
        try
        {
            var type = kind == MediaKind.Video ? "VIDEO" : "AUDIO";
            var list = await Api.GetMediaSourcesAsync(type);

            if (kind == MediaKind.Video)
            {
                _videoSources = list;
                _videoSourcesLoaded = true;
            }
            else
            {
                _audioSources = list;
                _audioSourcesLoaded = true;
            }
        }
        catch (ApiException ex)
        {
            Say($"{MediaPickerKindLabel} 목록을 읽지 못했습니다: {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _mediaPickerLoading = false;
        }
    }

    /// <summary>선택한 영상 또는 음원(null이면 미사용 해제)을 기기 속성에 저장하고 카드 표시를 즉시 갱신한다.</summary>
    internal async Task SelectMediaAsync(MediaSource? selected)
    {
        if (_mediaPickerDevice is not { } device
            || string.IsNullOrWhiteSpace(device.Id)
            || _mediaPickerSaving)
        {
            return;
        }

        var kind = _mediaPickerKind;
        var kindLabel = kind == MediaKind.Video ? "영상" : "음원";
        var mediaId = selected?.Id;
        var abbr = MediaAbbreviationOf(selected);

        _mediaPickerSaving = true;
        try
        {
            var attr = await Api.GetDeviceAttributeAsync(device.Id) ?? DefaultDeviceAttribute(device.Id);
            attr.DeviceId = device.Id;

            if (kind == MediaKind.Video)
            {
                attr.VideoId = mediaId;
                attr.IsVideoEnabled = !string.IsNullOrWhiteSpace(mediaId);
            }
            else
            {
                attr.MusicId = mediaId;
                attr.IsMusicEnabled = !string.IsNullOrWhiteSpace(mediaId);
            }

            await Api.UpsertDeviceAttributeAsync(attr);

            ApplyLocalDeviceMedia(device, kind, mediaId, abbr);

            var deviceName = DeviceDisplayName(device);
            Say(selected is null
                ? $"{deviceName}의 {kindLabel}을 해제했습니다."
                : $"{deviceName}의 {kindLabel}을 '{abbr}'(으)로 변경했습니다.");

            CloseMediaPicker();
        }
        catch (ApiException ex)
        {
            Say($"{kindLabel}을 변경하지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _mediaPickerSaving = false;
        }
    }

    internal void ApplyLocalDeviceMedia(Device device, MediaKind kind, string? mediaId, string? abbreviation)
    {
        static void Patch(Device target, MediaKind mediaKind, string? id, string? abbr)
        {
            if (mediaKind == MediaKind.Video)
            {
                target.VideoId = id;
                target.IsVideoEnabled = !string.IsNullOrWhiteSpace(id);
                target.VideoName = abbr;
            }
            else
            {
                target.MusicId = id;
                target.IsMusicEnabled = !string.IsNullOrWhiteSpace(id);
                target.MusicName = abbr;
            }
        }

        Patch(device, kind, mediaId, abbreviation);

        foreach (var room in _rooms)
        {
            if (room.Devices is null)
            {
                continue;
            }

            foreach (var candidate in room.Devices)
            {
                if (string.Equals(candidate.Id, device.Id, StringComparison.Ordinal))
                {
                    Patch(candidate, kind, mediaId, abbreviation);
                }
            }
        }

        foreach (var candidate in CommonDevices)
        {
            if (string.Equals(candidate.Id, device.Id, StringComparison.Ordinal))
            {
                Patch(candidate, kind, mediaId, abbreviation);
            }
        }
    }

    private void OnMediaPickerVisibleChanged(bool visible)
    {
        if (!visible)
        {
            CloseMediaPicker();
        }
    }

    private void CloseMediaPicker()
    {
        _mediaPickerOpen = false;
        _mediaPickerRoom = null;
        _mediaPickerDevice = null;
        _mediaPickerKeyword = null;
        _mediaPickerLoading = false;
        _mediaPickerSaving = false;
    }

    private static DeviceAttribute DefaultDeviceAttribute(string deviceId) => new()
    {
        DeviceId = deviceId,
        DisplayOrientation = "LANDSCAPE",
        PortraitOrientation = "HORIZONTAL",
        VideoOrientation = "HORIZONTAL",
        BackgroundOrientation = "HORIZONTAL",
        ContentIntervalSec = 10,
        ScreensaverTimeoutSec = 300,
        MemorialPhotoEffect = "FADE",
        PhotoVerticalAlignment = "CENTER",
        PhotoHorizontalAlignment = "CENTER",
        IsDeceasedNameVisible = true,
        IsMemorialPhotoKeepAspectRatio = true,
        IsMediaLoop = true,
        IsRoomAssignmentVisible = true,
        IsActiveRoomsOnly = true,
        FloorGuideRefreshSec = 30,
        IsBuildingMapVisible = true,
        IsNoticeVisible = true,
        NoticeScrollSpeed = 2,
        MusicVolume = 50,
    };

    /// <summary>출상 취소. 되돌아갈 호실에 다른 고인이 있으면 서버가 거절한다. 화면이 미리 판단하면 두 판단이 어긋나므로 서버에만 둔다.</summary>
    private async Task CancelDepartureAsync(FuneralStatus room)
    {
        if (room.LastDepartedDeceasedId is not { Length: > 0 } id)
        {
            return;
        }

        if (_confirm is not null && !await _confirm.AskAsync(
                RenderCancelDepartureBody(room),
                title: "출상 취소 확인",
                confirmText: "출상취소",
                confirmStyle: ButtonRenderStyle.Primary))
        {
            return;
        }

        // 호실을 함께 보낸다 — 고인 이력에는 예전에 옮겨 나온 호실도 남아 있어 서버가 고르면 엉뚱한 방을 되살린다.
        if (await RunAsync(() => Api.CancelDeceasedDepartureAsync(id, room.RoomId),
                           $"故 {room.LastDepartedDeceasedName} 님의 출상을 되돌렸습니다.",
                           "출상을 되돌리지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    private static string Gender(string? value) => value switch
    {
        "FEMALE" => "여",
        "MALE" => "남",
        _ => "-",
    };

    /// <summary>종교가 없거나 <c>NONE</c> 이면 카드에 글자를 그리지 않는다.</summary>
    internal static string? ReligionLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return string.Equals(trimmed, "NONE", StringComparison.OrdinalIgnoreCase)
            ? null
            : trimmed;
    }

    private static string Fmt(DateTime? value) => value?.ToString("yyyy-MM-dd HH:mm") ?? "-";

    /// <summary>시계와 방송 구독을 놓는다. 빠뜨리면 화면을 닫아도 60초 조회가 계속 나간다.</summary>
    public void Dispose()
    {
        _poll?.Dispose();
        _debounce?.Cancel();
        _debounce?.Dispose();
        _statusWatch?.Dispose();
        _assignmentWatch?.Dispose();
    }
}
