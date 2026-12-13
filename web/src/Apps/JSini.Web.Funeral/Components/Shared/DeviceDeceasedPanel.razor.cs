using System.Net;
using JSini.Web.Components.Data;
using JSini.Web.Funeral.Api;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

/// <summary>
/// 기기 관리 오른쪽 「고인」 탭 본문.
/// 선택한 장비에 할당된 호실의 현재 배정 고인 정보를 조회해 표시하며,
/// 호실 배정 변경 방송(<see cref="DeviceStatusRelay.SubscribeAssignments"/>)을 받아 자동 갱신한다.
/// 읽은 성함은 <see cref="OnDeceasedChanged"/> 로 올린다 — 탭 이름이 그 값을 쓴다.
/// </summary>
public partial class DeviceDeceasedPanel
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private DeviceStatusRelay Status { get; set; } = default!;
    [Inject] private ImagePreview ImgPreview { get; set; } = default!;

    /// <summary>선택된 장비. 장비나 할당 호실이 바뀌면 고인 정보를 다시 읽는다.</summary>
    [Parameter, EditorRequired] public Device Device { get; set; } = default!;

    /// <summary>기기 정보 저장 등 상위 화면 갱신 신호.</summary>
    [Parameter] public int SyncVersion { get; set; }

    /// <summary>연결된 고인이 달라졌다(없으면 <c>null</c>). 탭 이름이 이 값을 따라간다 —
    /// 이름은 호실 현황과 고인 상세를 함께 봐야 정해져서, 그 판정을 상위 화면에 한 벌 더 두면 둘이 어긋난다.</summary>
    [Parameter] public EventCallback<string?> OnDeceasedChanged { get; set; }

    private IDisposable? _assignmentWatch;
    private string? _loadedKey;
    private int _loadSeq;
    private bool _loading;
    private bool _hasLoaded;
    private bool _roomNotFound;

    private FuneralStatus? _roomStatus;
    private DeceasedDetail? _detail;

    /// <summary>위로 올려 둔 성함. 읽을 때마다 올리면 같은 값에 탭이 다시 그려진다.</summary>
    private string? _reportedName;

    private bool HasDeceased => _detail is not null || _roomStatus?.Occupied is true;

    private string RoomDisplayName =>
        !string.IsNullOrWhiteSpace(_roomStatus?.RoomName)
            ? _roomStatus.RoomName
            : !string.IsNullOrWhiteSpace(Device.RoomName)
                ? Device.RoomName
                : "지정된 호실";

    private string RoomLocation => FormatRoomLocation(_roomStatus, Device);

    private string DeceasedName =>
        !string.IsNullOrWhiteSpace(_detail?.Name)
            ? _detail.Name
            : _roomStatus?.DeceasedName ?? string.Empty;

    private string? DeceasedGender => _detail?.Gender ?? _roomStatus?.DeceasedGender;

    private int? DeceasedAge => _detail is not null && _detail.Age > 0
        ? _detail.Age
        : _roomStatus?.DeceasedAge;

    private string? DeceasedReligion =>
        !string.IsNullOrWhiteSpace(_detail?.Religion)
            ? _detail.Religion
            : _roomStatus?.Religion;

    private string? DeceasedStatusCode => _detail?.Status ?? _roomStatus?.DeceasedStatus;

    private string StatusBadgeClass =>
        string.Equals(DeceasedStatusCode, "FUNERAL_IN_PROGRESS", StringComparison.OrdinalIgnoreCase)
            ? "jsini-badge--on"
            : "jsini-badge--off";

    private DateTime? CheckInTime =>
        _roomStatus?.StartTime
        ?? _detail?.Rooms.FirstOrDefault(r => string.Equals(r.RoomId, Device.RoomId, StringComparison.Ordinal))?.StartTime
        ?? _detail?.Rooms.FirstOrDefault()?.StartTime;

    private DateTime? DeathDate => _detail?.DeathDate ?? _roomStatus?.DeathDate;

    private DateTime? CoffinTime => _detail?.FuneralDate ?? _roomStatus?.CoffinTime;

    private DateTime? DischargeTime => _detail?.BurialDate ?? _roomStatus?.DischargeTime;

    private string? BurialPlot =>
        !string.IsNullOrWhiteSpace(_detail?.BurialPlot)
            ? _detail.BurialPlot
            : _roomStatus?.BurialPlace;

    private string? PortraitUrl => ResolvePortraitUrl(_detail, _roomStatus);

    private IReadOnlyList<DeceasedMourner> OrderedMourners =>
        _detail?.Mourners is { Count: > 0 } mourners
            ? [.. mourners.OrderByDescending(m => m.IsChief).ThenBy(m => m.SortOrder)]
            : [];

    private string? ChiefMournerText =>
        !string.IsNullOrWhiteSpace(_detail?.ChiefMourner)
            ? _detail.ChiefMourner
            : _roomStatus?.ChiefMourner;

    private bool HasContractor =>
        _detail?.Contractor is { } c
        && (!string.IsNullOrWhiteSpace(c.Name)
            || !string.IsNullOrWhiteSpace(c.Contact)
            || !string.IsNullOrWhiteSpace(c.Relation)
            || !string.IsNullOrWhiteSpace(c.Address));

    private bool HasManager =>
        _detail?.Manager is { } m
        && (!string.IsNullOrWhiteSpace(m.DirectorName)
            || !string.IsNullOrWhiteSpace(m.DirectorContact)
            || !string.IsNullOrWhiteSpace(m.MutualAidCompany)
            || !string.IsNullOrWhiteSpace(m.StaffName)
            || !string.IsNullOrWhiteSpace(m.StaffContact));

    private IReadOnlyList<string> FamilyPhotoUrls =>
        _detail?.FamilyPhotos is { Count: > 0 } photos
            ? [.. photos
                .Select(FileDownload.RelayUrl)
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u!)]
            : [];

    protected override void OnInitialized()
    {
        _assignmentWatch = Status.SubscribeAssignments(OnRoomAssignmentChanged);
    }

    protected override async Task OnParametersSetAsync()
    {
        var key = $"{Device.Id}|{Device.RoomId}|{SyncVersion}";
        if (string.Equals(_loadedKey, key, StringComparison.Ordinal))
        {
            return;
        }

        _loadedKey = key;
        await ReloadAsync();
    }

    /// <summary>상위 화면의 「새로 고침」 단추가 부른다.</summary>
    public Task RefreshAsync() => ReloadAsync();

    private void OnRoomAssignmentChanged(string roomId)
    {
        if (string.IsNullOrWhiteSpace(Device.RoomId)
            || !string.Equals(Device.RoomId, roomId, StringComparison.Ordinal))
        {
            return;
        }

        _ = InvokeAsync(ReloadAsync);
    }

    private async Task ReloadAsync()
    {
        var seq = ++_loadSeq;
        var roomId = Device.RoomId;

        if (string.IsNullOrWhiteSpace(roomId))
        {
            _roomStatus = null;
            _detail = null;
            _roomNotFound = false;
            _loading = false;
            _hasLoaded = true;
            await NotifyDeceasedAsync();
            return;
        }

        _loading = true;
        _hasLoaded = false;
        _roomNotFound = false;
        _roomStatus = null;
        _detail = null;

        await LoadAsync(async () =>
        {
            try
            {
                FuneralStatus? status;
                try
                {
                    status = await Api.GetFuneralStatusDetailAsync(roomId);
                }
                catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
                {
                    if (seq != _loadSeq)
                    {
                        return -1;
                    }

                    _roomNotFound = true;
                    return -1;
                }

                if (seq != _loadSeq)
                {
                    return -1;
                }

                _roomStatus = status;

                if (status is { Occupied: true, DeceasedId: { Length: > 0 } deceasedId })
                {
                    try
                    {
                        var detail = await Api.GetDeceasedDetailAsync(deceasedId);
                        if (seq != _loadSeq)
                        {
                            return -1;
                        }

                        _detail = detail;
                    }
                    catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
                    {
                        // 상세를 찾지 못해도 호실 현황에 담긴 고인 요약 정보는 그대로 표시한다.
                    }
                }

                return -1;
            }
            finally
            {
                if (seq == _loadSeq)
                {
                    _loading = false;
                    _hasLoaded = true;
                }
            }
        }, string.Empty, "고인 정보를 읽지 못했습니다");

        await NotifyDeceasedAsync();
    }

    /// <summary>연결된 고인의 성함을 상위 화면에 올린다. 성함을 못 읽은 호실(상세가 404 고 현황에도 이름이 없을 때)은 <c>null</c> 이다 —
    /// 그때 탭 이름에 빈 자리를 붙이면 「고인 - 」 이 된다.</summary>
    private Task NotifyDeceasedAsync()
    {
        var name = HasDeceased && !string.IsNullOrWhiteSpace(DeceasedName) ? DeceasedName : null;

        if (string.Equals(_reportedName, name, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        _reportedName = name;
        return OnDeceasedChanged.InvokeAsync(name);
    }

    private void OpenPortraitPreview()
    {
        if (PortraitUrl is { Length: > 0 } url)
        {
            ImgPreview.Open(url, $"故 {DeceasedName} 영정사진");
        }
    }

    private void OpenAlbumPreview(int index)
    {
        var urls = FamilyPhotoUrls;
        if (urls.Count == 0)
        {
            return;
        }

        var items = urls
            .Select((u, i) => new ImagePreviewItem(u, $"故 {DeceasedName} 추모 앨범 ({i + 1}/{urls.Count})"))
            .ToList();

        ImgPreview.OpenAll(items, Math.Clamp(index, 0, items.Count - 1));
    }

    /// <summary>보정본 영정사진을 우선으로 하고, 없으면 원본·호실 현황 사진을 쓴다.</summary>
    internal static string? ResolvePortraitUrl(DeceasedDetail? detail, FuneralStatus? status)
    {
        if (detail?.MemorialEditedPhotoFileId is { Length: > 0 } editedId)
        {
            return FileDownload.UrlFor(editedId);
        }

        if (detail?.MemorialEditedPhotoUrl is { Length: > 0 } editedUrl)
        {
            return FileDownload.RelayUrl(editedUrl);
        }

        if (detail?.MemorialPhotoFileId is { Length: > 0 } photoId)
        {
            return FileDownload.UrlFor(photoId);
        }

        if (detail?.MemorialPhotoUrl is { Length: > 0 } photoUrl)
        {
            return FileDownload.RelayUrl(photoUrl);
        }

        if (status?.PhotoFileId is { Length: > 0 } statusPhotoId)
        {
            return FileDownload.UrlFor(statusPhotoId);
        }

        if (status?.PhotoUrl is { Length: > 0 } statusPhotoUrl)
        {
            return FileDownload.RelayUrl(statusPhotoUrl);
        }

        return null;
    }

    internal static string FormatGender(string? gender) => gender switch
    {
        "FEMALE" => "여",
        "MALE" => "남",
        _ => "-",
    };

    internal static string FormatStatus(string? status) => status switch
    {
        "FUNERAL_IN_PROGRESS" => "진행 중",
        "FUNERAL_DEPARTURE_COMPLETED" => "출상 완료",
        "COMPLETED" => "종료",
        null or "" => "-",
        _ => status,
    };

    internal static string FormatRoomLocation(FuneralStatus? status, Device device)
    {
        var building = !string.IsNullOrWhiteSpace(status?.BuildingName)
            ? status.BuildingName
            : device.BuildingShortName;
        var floor = !string.IsNullOrWhiteSpace(status?.FloorName)
            ? status.FloorName
            : device.FloorShortName;
        var room = !string.IsNullOrWhiteSpace(status?.RoomName)
            ? status.RoomName
            : device.RoomName;

        var parts = new[] { building, floor, room }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToArray();

        return parts.Length > 0 ? string.Join(" · ", parts) : "지정된 호실";
    }

    public void Dispose() => _assignmentWatch?.Dispose();
}
