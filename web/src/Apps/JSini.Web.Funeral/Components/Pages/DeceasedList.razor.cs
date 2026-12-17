using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class DeceasedList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private ImagePreview ImgPreview { get; set; } = default!;
    [Inject] private DeviceStatusRelay Status { get; set; } = default!;

    /// <summary>건물·층·호실 뒤에 이 화면만의 조건을 더 적는다(<c>BuildingFilter.SummaryExtra</c>).</summary>
    private string ConditionSummary => SchSummary.Of(
        _keyword,
        SchSummary.NameOf(Statuses, s => s.Code, s => s.Name, _status, string.Empty),
        _showDates ? SchSummary.Period(_enterFrom, _enterTo) : null,
        _showDates ? SchSummary.Period(_funeralFrom, _funeralTo) : null);

    /// <summary>주소로 받은 검색어(?keyword=). 빈소현황 카드에서 고인 자료로 건너올 때 쓰며, 안 받으면 목록 맨 앞에 떨어져 링크의 뜻이 없다.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "keyword")]
    public string? Keyword { get; set; }

    private sealed record StatusOption(string Code, string Name);

    /// <summary>호실 칸 마우스 오버 툴팁에 담을 정보(건물·층·호실·연결된 장비 목록).</summary>
    internal sealed record RoomTooltipInfo(
        string RoomName,
        string BuildingName,
        string FloorName,
        IReadOnlyList<Device> Devices);

    private static readonly Dictionary<string, string> TypeNames = new(StringComparer.Ordinal)
    {
        ["FUNERAL_PORTRAIT"] = "영정사진",
        ["MULTIMEDIA"] = "멀티미디어",
        ["ROOM_GUIDE"] = "층별 안내",
        ["ENTRANCE_GUIDE"] = "입구 안내",
        ["KIOSK"] = "키오스크",
        ["DID"] = "DID",
    };

    /// <summary>서버가 받는 상태값. 배지와 같은 것을 쓴다. 두 벌이면 하나를 고칠 때 다른 것을 빠뜨린다.</summary>
    private static readonly StatusOption[] Statuses =
    [
        new("FUNERAL_IN_PROGRESS", "진행 중"),
        new("FUNERAL_DEPARTURE_COMPLETED", "발인 완료"),
        new("COMPLETED", "종료"),
    ];

    private string? _buildingId;
    private string? _floorId;
    private string? _roomId;
    private string? _status;

    private bool _showDates;
    private DateTime? _enterFrom;
    private DateTime? _enterTo;
    private DateTime? _funeralFrom;
    private DateTime? _funeralTo;

    private string? _keyword;

    private bool _editing;
    private string? _editingId;
    private IReadOnlyList<Deceased> _rows = [];
    private IReadOnlyList<Room> _available = [];
    private IReadOnlyList<Device> _devices = [];

    private readonly string _roomTipUid = "fn-drt-" + Guid.NewGuid().ToString("N")[..8];
    private bool _roomTipOpen;
    private string? _roomTipTarget;
    private RoomTooltipInfo? _roomTip;
    /// <summary>호실을 눌러 고정한 툴팁. 고정 중에는 마우스 오가는 것으로 닫히거나 옮겨 가지 않는다.</summary>
    private bool _roomTipPinned;
    private CancellationTokenSource? _roomTipCts;
    private IDisposable? _statusWatch;

    /// <summary>줄마다 고른 이동 대상. 하나로 두면 한 줄에서 고른 값이 다른 줄에도 뜬다.</summary>
    private readonly Dictionary<string, string?> _targets = new(StringComparer.Ordinal);

    protected override void OnInitialized()
    {
        _statusWatch = Status.Subscribe(OnStatusChanged);
    }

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

    /// <summary>주소가 바뀌어도 다시 읽는다. OnInitializedAsync 만 걸면 같은 화면에서 검색어만 바뀔 때 목록이 그대로다.</summary>
    protected override Task OnParametersSetAsync()
    {
        if (!string.Equals(_appliedKeyword, Keyword, StringComparison.Ordinal))
        {
            _appliedKeyword = Keyword;
            _keyword = Keyword;
        }

        return ReloadAsync();
    }

    /// <summary>마지막으로 반영한 주소 검색어. 사용자가 칸을 고친 것을 덮지 않으려고 둔다.</summary>
    private string? _appliedKeyword;

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        CloseRoomTooltip();

        // 서버가 받는 이름 그대로 적는다. 모르는 이름은 조용히 무시되므로 여기서 틀리면 화면만 봐서는 알 수 없다.
        var query = new Dictionary<string, string?>();

        if (!string.IsNullOrWhiteSpace(_keyword)) query["name"] = _keyword.Trim();
        if (!string.IsNullOrWhiteSpace(_buildingId)) query["buildingId"] = _buildingId;
        if (!string.IsNullOrWhiteSpace(_floorId)) query["floorId"] = _floorId;
        if (!string.IsNullOrWhiteSpace(_roomId)) query["roomId"] = _roomId;
        if (!string.IsNullOrWhiteSpace(_status)) query["status"] = _status;

        Put(query, "roomEnterStartDate", _enterFrom);
        Put(query, "roomEnterEndDate", _enterTo);
        Put(query, "funeralStartDate", _funeralFrom);
        Put(query, "funeralEndDate", _funeralTo);

        // 목록·빈 호실·장비·할당 건물 목록을 나란히 읽는다. 호실 툴팁이 호버 즉시 연결 장비를 띄우고, 호실 이동 고르개는 할당된 건물의 호실만 보여 준다.
        var myBuildings = Api.GetMyBuildingsAsync();
        var rows = Api.GetDeceasedListAsync(query);
        var rooms = Api.GetAvailableRoomsAsync();
        var devices = Api.GetDevicesAsync();

        await Task.WhenAll(myBuildings, rows, rooms, devices);

        var assignedBuildingIds = myBuildings.Result
            .Select(b => b.Id)
            .ToHashSet(StringComparer.Ordinal);

        _rows = rows.Result;
        _available = [.. rooms.Result.Where(r => r.BuildingId is not null && assignedBuildingIds.Contains(r.BuildingId))];
        _devices = devices.Result;
        _targets.Clear();

        return _rows.Count;
    }, "조건에 맞는 고인 자료가 없습니다.", "고인 목록을 읽지 못했습니다");

    /// <summary>날짜 조건 하나. 불변 형식으로 적는다. 지역 형식으로 보내면 한국어 환경에서 서버가 못 읽는다.</summary>
    private static void Put(Dictionary<string, string?> query, string key, DateTime? value)
    {
        if (value is { } at)
        {
            query[key] = at.ToString("yyyy-MM-ddTHH:mm:ss");
        }
    }

    private Task ClearDatesAsync()
    {
        _enterFrom = null;
        _enterTo = null;
        _funeralFrom = null;
        _funeralTo = null;

        return ReloadAsync();
    }

    private void OpenNew()
    {
        CloseRoomTooltip();
        _editingId = null;
        _editing = true;
    }

    /// <summary>수정은 팝업이 아니라 고인 화면(「고인-성명」 탭)으로 연다. 등록만 팝업이다.</summary>
    private void OpenEdit(Deceased d)
    {
        CloseRoomTooltip();
        Navigation.NavigateTo($"/funeral/deceased/{Uri.EscapeDataString(d.Id)}");
    }

    private string? GetTarget(string id) => _targets.GetValueOrDefault(id);

    private void SetTarget(string id, string? value) => _targets[id] = value;

    private async Task MoveAsync(Deceased d)
    {
        var target = GetTarget(d.Id);

        if (string.IsNullOrWhiteSpace(target))
        {
            Say("옮길 호실을 고르십시오.", NoticeTone.Warning);
            return;
        }

        if (await RunAsync(() => Api.MoveDeceasedRoomAsync(d.Id, target),
                $"{d.Name} 님을 옮겼습니다.", "호실을 옮기지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    /// <summary>발인 처리. 호실이 비고 현황판에서 내려간다. 되돌릴 수 있어 확인 창은 따로 띄우지 않는다.</summary>
    private async Task DepartAsync(Deceased d)
    {
        if (await RunAsync(() => Api.DepartDeceasedAsync(d.Id),
                           $"{d.Name} 님을 발인 처리했습니다.", "발인 처리를 하지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    /// <summary>발인 취소. 호실이 다시 차고 현황판에 올라온다.</summary>
    private async Task CancelDepartureAsync(Deceased d)
    {
        if (await RunAsync(() => Api.CancelDeceasedDepartureAsync(d.Id),
                           $"{d.Name} 님의 발인을 되돌렸습니다.", "되돌리지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    /// <summary>삭제. 발인과 달리 기록이 사라진다. 과금·호실 이력이 이 고인을 가리키면 서버가 막는다.</summary>
    private async Task DeleteAsync(Deceased d)
    {
        if (await RunAsync(() => Api.DeleteDeceasedAsync(d.Id),
                           $"{d.Name} 님의 기록을 지웠습니다.", "지우지 못했습니다"))
        {
            await ReloadAsync();
        }
    }

    /// <summary>그리드 썸네일 주소. 보정본을 우선으로 쓰고, 파일 아이디가 있으면 150x150 썸네일 중계 경로를 쓴다.</summary>
    internal static string? ThumbnailUrlOf(Deceased d)
    {
        if (!string.IsNullOrWhiteSpace(d.MemorialEditedPhotoFileId))
        {
            return FileDownload.ThumbnailUrlFor(d.MemorialEditedPhotoFileId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(d.MemorialEditedPhotoUrl))
        {
            var editedUrl = d.MemorialEditedPhotoUrl.Trim();
            return FileDownload.FileIdOf(editedUrl) is { Length: > 0 } id
                ? FileDownload.ThumbnailUrlFor(id)
                : FileDownload.RelayUrl(editedUrl);
        }

        if (!string.IsNullOrWhiteSpace(d.MemorialPhotoFileId))
        {
            return FileDownload.ThumbnailUrlFor(d.MemorialPhotoFileId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(d.MemorialPhotoUrl))
        {
            var photoUrl = d.MemorialPhotoUrl.Trim();
            return FileDownload.FileIdOf(photoUrl) is { Length: > 0 } id
                ? FileDownload.ThumbnailUrlFor(id)
                : FileDownload.RelayUrl(photoUrl);
        }

        return null;
    }

    /// <summary>원본 영정사진 주소. 썸네일을 눌러 크게 볼 때 쓴다(보정본 우선).</summary>
    internal static string? PortraitUrlOf(Deceased d)
    {
        if (!string.IsNullOrWhiteSpace(d.MemorialEditedPhotoFileId))
        {
            return FileDownload.UrlFor(d.MemorialEditedPhotoFileId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(d.MemorialEditedPhotoUrl))
        {
            return FileDownload.RelayUrl(d.MemorialEditedPhotoUrl.Trim());
        }

        if (!string.IsNullOrWhiteSpace(d.MemorialPhotoFileId))
        {
            return FileDownload.UrlFor(d.MemorialPhotoFileId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(d.MemorialPhotoUrl))
        {
            return FileDownload.RelayUrl(d.MemorialPhotoUrl.Trim());
        }

        return null;
    }

    /// <summary>고인 영정사진을 공통 미리보기 창으로 연다. 목록의 다른 고인 사진도 이어서 넘겨 볼 수 있다.</summary>
    private void OpenPortraitPreview(Deceased d)
    {
        var entries = new List<(string Id, ImagePreviewItem Item)>(_rows.Count);

        foreach (var row in _rows)
        {
            var url = PortraitUrlOf(row);
            if (!string.IsNullOrWhiteSpace(url))
            {
                entries.Add((row.Id, new ImagePreviewItem(url, $"故 {row.Name} 영정사진")));
            }
        }

        var index = entries.FindIndex(e => string.Equals(e.Id, d.Id, StringComparison.Ordinal));
        if (index >= 0)
        {
            ImgPreview.OpenAll(entries.Select(e => e.Item), index);
            return;
        }

        var fallbackUrl = PortraitUrlOf(d);
        if (!string.IsNullOrWhiteSpace(fallbackUrl))
        {
            ImgPreview.Open(fallbackUrl, $"故 {d.Name} 영정사진");
        }
    }

    /// <summary>발인이 끝난 상태인가.</summary>
    private static bool IsDeparted(string? status) =>
        status is "FUNERAL_DEPARTURE_COMPLETED" or "COMPLETED";

    private static string StatusText(string? status) => status switch
    {
        "FUNERAL_IN_PROGRESS" => "장례 중",
        "FUNERAL_DEPARTURE_COMPLETED" => "발인 완료",
        "COMPLETED" => "종료",
        _ => status ?? "-",
    };

    private static string StatusClass(string? status) => status switch
    {
        "FUNERAL_IN_PROGRESS" => "jsini-badge--warn",
        "FUNERAL_DEPARTURE_COMPLETED" or "COMPLETED" => "jsini-badge--on",
        _ => "",
    };

    // ── 호실 툴팁 ───────────────────────────────────────────

    private string RoomTipAnchorId(int visibleIndex) => $"{_roomTipUid}-{visibleIndex}";

    /// <summary>호실 칸에 마우스를 올렸을 때 툴팁을 연다. 행을 빠르게 훑을 때 깜빡이지 않도록 짧게 기다린 뒤 연다.</summary>
    private async Task OnRoomMouseEnterAsync(Deceased deceased, string anchorId)
    {
        if (_roomTipPinned)
        {
            return;
        }

        await OpenRoomTooltipAsync(deceased, anchorId);
    }

    private bool IsRoomTipPinnedOn(string anchorId) =>
        _roomTipPinned && string.Equals(_roomTipTarget, "#" + anchorId, StringComparison.Ordinal);

    internal static string DeviceDetailHref(string deviceId) => $"/funeral/building/device/{Uri.EscapeDataString(deviceId)}";

    /// <summary>호실을 누르면 툴팁을 고정한다. 고정된 그 호실을 다시 누르면 푼다.</summary>
    private async Task ToggleRoomTipPinAsync(Deceased deceased, string anchorId)
    {
        if (IsRoomTipPinnedOn(anchorId))
        {
            CloseRoomTooltip();
            return;
        }

        _roomTipPinned = true;
        await OpenRoomTooltipAsync(deceased, anchorId);
    }

    private async Task OpenRoomTooltipAsync(Deceased deceased, string anchorId)
    {
        var target = "#" + anchorId;
        var preview = BuildRoomTooltip(deceased, _devices);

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

        _roomTip = BuildRoomTooltip(deceased, _devices);
        if (_roomTip is null)
        {
            return;
        }

        _roomTipTarget = target;
        _roomTipOpen = true;
        StateHasChanged();
    }

    private void OnRoomMouseLeave()
    {
        if (!_roomTipPinned)
        {
            CloseRoomTooltip();
        }
    }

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
        _roomTipPinned = false;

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
    internal static RoomTooltipInfo? BuildRoomTooltip(Deceased deceased, IReadOnlyList<Device> allDevices)
    {
        if (string.IsNullOrWhiteSpace(deceased.RoomName))
        {
            return null;
        }

        IReadOnlyList<Device> connected = !string.IsNullOrWhiteSpace(deceased.RoomId)
            ? allDevices
                .Where(x => string.Equals(x.RoomId, deceased.RoomId, StringComparison.Ordinal))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name, StringComparer.CurrentCulture)
                .ToList()
            : [];

        var building = FirstNonBlank(deceased.BuildingName, deceased.BuildingShortName)
            ?? connected.Select(x => FirstNonBlank(x.BuildingName, x.BuildingShortName)).FirstOrDefault(x => x is not null)
            ?? "-";
        var floor = FirstNonBlank(deceased.FloorName)
            ?? connected.Select(x => FirstNonBlank(x.FloorName, x.FloorShortName)).FirstOrDefault(x => x is not null)
            ?? "-";

        return new RoomTooltipInfo(
            deceased.RoomName.Trim(),
            building,
            floor,
            connected);
    }

    private static string TypeName(string? code) =>
        code is not null && TypeNames.TryGetValue(code, out var name) ? name : code ?? string.Empty;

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
