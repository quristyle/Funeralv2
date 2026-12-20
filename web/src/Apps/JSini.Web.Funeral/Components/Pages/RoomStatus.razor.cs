using DevExpress.Blazor;
using Microsoft.AspNetCore.Components;
using JSini.Web.Http;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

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
        _showDates ? SchSummary.Period(_coffinFrom, _coffinTo) : null,
        _showDates ? SchSummary.Period(_burialFrom, _burialTo) : null);

    private string? _buildingId;
    private string? _floorId;
    private bool _onlyInUse;
    private bool _onlyAlert;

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
        int OfflineRoomCount);

    internal sealed record BuildingCardLink(string Title, string Href, bool IsExternal);

    /// <summary>해당 건물의 링크 제목과 URL 이 모두 있고 안전한 주소일 때만 카드 링크 정보를 만든다.</summary>
    internal static BuildingCardLink? ResolveBuildingLink(FuneralStatus room)
        => ResolveBuildingLink(room.BuildingLinkTitle, room.BuildingLinkUrl);

    internal static BuildingCardLink? ResolveBuildingLink(string? title, string? rawUrl)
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

        return new BuildingCardLink(title.Trim(), href, isExternal);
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

    // ── 고인 변경 (기존 고인 출상 + 새 고인 등록) ──
    private bool _replaceOpen;
    private string? _replaceRoomId;
    private string? _replaceRoomName;
    private string? _replaceDeceasedId;
    private string? _replaceDeceasedName;

    // ── 호실 변경 (같은 건물 내 빈 호실로 이동) ──
    internal sealed record MoveRoomOption(string Id, string Label);

    private bool _movePopupOpen;
    private FuneralStatus? _moveRoom;
    private bool _moveRoomsLoading;
    private IReadOnlyList<MoveRoomOption> _moveRoomChoices = [];
    private string? _moveTargetRoomId;

    /// <summary>서버가 준 원본. 조건을 바꿔도 다시 부르지 않게 들고 있는다.</summary>
    private IReadOnlyList<FuneralStatus> _rooms = [];

    /// <summary>장비가 다 안 붙은 호실 수. 요약 줄에 적는다.</summary>
    private int OfflineRooms => _rooms.Count(r => r.DeviceCount > 0 && r.OnlineDeviceCount < r.DeviceCount);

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
                rows = rows.Where(r => r.DeviceCount > 0 && r.OnlineDeviceCount < r.DeviceCount);
            }

            return [.. rows];
        }
    }

    /// <summary>화면에 보일 호실을 건물별 섹션으로 묶는다. 건물 미지정 호실은 맨 뒤로 보낸다.</summary>
    internal static IReadOnlyList<BuildingRoomSection> BuildBuildingSections(IEnumerable<FuneralStatus> rooms)
    {
        return [.. rooms
            .GroupBy(BuildingKeyOf, StringComparer.Ordinal)
            .OrderBy(g => string.Equals(g.Key, UnassignedBuildingKey, StringComparison.Ordinal) ? 1 : 0)
            .Select(g =>
            {
                var list = g.ToList();
                var name = list
                    .Select(r => r.BuildingName?.Trim())
                    .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                    ?? "건물 미지정";
                var usingCount = list.Count(r => r.Occupied);
                var offlineRoomCount = list.Count(r => r.DeviceCount > 0 && r.OnlineDeviceCount < r.DeviceCount);

                return new BuildingRoomSection(
                    Key: g.Key,
                    Name: name,
                    Rooms: list,
                    TotalCount: list.Count,
                    UsingCount: usingCount,
                    EmptyCount: list.Count - usingCount,
                    OfflineRoomCount: offlineRoomCount);
            })];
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

    /// <summary>방송이 몰리면 다시 읽기를 묶는다. 한 건물이 동시에 켜지면 방송이 수십 개 온다.</summary>
    private CancellationTokenSource? _debounce;

    protected override async Task OnInitializedAsync()
    {
        _statusWatch = Status.Subscribe((_, _) => ScheduleReload());
        _assignmentWatch = Status.SubscribeAssignments(_ => ScheduleReload());

        _poll = new Timer(_ => ScheduleReload(), null, PollInterval, PollInterval);

        await ReloadAsync();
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

    private Task ReloadAsync() => LoadAsync(async () =>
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
        _lastRefreshAt = AppTime.UtcNow;
        _backgroundRefreshError = false;

        return _rooms.Count;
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

        if (_confirm is not null && !await _confirm.AskAsync(
                $"{room.RoomName}의 故 {room.DeceasedName} 님을 출상 처리하시겠습니까?",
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

    /// <summary>고인 변경 팝업을 연다. 고인 등록 화면을 재사용해 기존 고인 출상과 새 고인 등록을 한 번에 처리한다.</summary>
    private void OpenReplaceDeceased(FuneralStatus room)
    {
        if (string.IsNullOrWhiteSpace(room.DeceasedId))
        {
            return;
        }

        _replaceRoomId = room.RoomId;
        _replaceRoomName = room.RoomName;
        _replaceDeceasedId = room.DeceasedId;
        _replaceDeceasedName = room.DeceasedName;
        _replaceOpen = true;
    }

    private void OnReplaceVisibleChanged(bool visible)
    {
        _replaceOpen = visible;

        if (!visible)
        {
            _replaceRoomId = null;
            _replaceRoomName = null;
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

        if (await RunAsync(() => Api.MoveDeceasedRoomAsync(deceasedId, targetRoomId, sameBuildingOnly: true),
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

    /// <summary>출상 취소. 되돌아갈 호실에 다른 고인이 있으면 서버가 거절한다. 화면이 미리 판단하면 두 판단이 어긋나므로 서버에만 둔다.</summary>
    private async Task CancelDepartureAsync(FuneralStatus room)
    {
        if (room.LastDepartedDeceasedId is not { Length: > 0 } id)
        {
            return;
        }

        if (await RunAsync(() => Api.CancelDeceasedDepartureAsync(id),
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
