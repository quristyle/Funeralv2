using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceInfoForm
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    private sealed record Option(string Code, string Name);

    private static readonly Option[] Types =
    [
        new("FUNERAL_PORTRAIT", "영정사진"),
        new("MULTIMEDIA", "멀티미디어"),
        new("ROOM_GUIDE", "층별 안내"),
        new("ENTRANCE_GUIDE", "입구 안내"),
        new("KIOSK", "키오스크"),
        new("DID", "DID"),
    ];

    /// <summary>고치는 복사본. 칸이 이 객체를 바로 고친다. 객체가 바뀌면(다른 기기 · 되돌리기) 층·호실 목록을 그 기기에 맞춰 다시 읽는다.</summary>
    [Parameter] public Device? Form { get; set; }

    /// <summary>새로 등록하는가. 코드는 이때만 받는다.</summary>
    [Parameter] public bool IsNew { get; set; }

    private Device? _boundTo;

    private IReadOnlyList<Building> _buildings = [];
    private IReadOnlyList<Floor> _floors = [];
    private IReadOnlyList<Room> _rooms = [];

    /// <summary>저장 전에 막을 것. 막을 것이 없으면 <c>null</c>.</summary>
    public static string? Validate(Device form, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(form.Name))
        {
            return "기기명을 넣으십시오.";
        }

        if (isNew && string.IsNullOrWhiteSpace(form.Code))
        {
            return "코드를 넣으십시오. 원격 명령이 이 값을 씁니다.";
        }

        return null;
    }

    /// <summary>통째로 옮긴 복사본(저장이 이 객체를 그대로 보낸다). 표의 줄을 그대로 물리면 치는 대로 목록 글자가 바뀌고, 되돌릴 기준도 사라진다.</summary>
    public static Device Copy(Device source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        ShortName = source.ShortName,
        Code = source.Code,
        DeviceType = source.DeviceType,
        BuildingId = source.BuildingId,
        FloorId = source.FloorId,
        RoomId = source.RoomId,
        IpAddress = source.IpAddress,
        MacAddress = source.MacAddress,
        SortOrder = source.SortOrder,
        CompanyId = source.CompanyId,
        Status = source.Status,
        LastSeenAt = source.LastSeenAt,
        PublicIpAddress = source.PublicIpAddress,
        BuildingName = source.BuildingName,
        FloorName = source.FloorName,
        RoomName = source.RoomName,
        BuildingShortName = source.BuildingShortName,
        FloorShortName = source.FloorShortName,
        RoomShortName = source.RoomShortName,
        VideoId = source.VideoId,
        MusicId = source.MusicId,
        IsVideoEnabled = source.IsVideoEnabled,
        IsMusicEnabled = source.IsMusicEnabled,
        VideoName = source.VideoName,
        MusicName = source.MusicName,
    };

    /// <summary>칸이 고치는 값이 같은가. 빈 글자와 null 은 같게 본다 — 글칸이 null 을 빈 글자로 돌려줘 고치지 않았는데 고친 것으로 보이면 안 된다.</summary>
    public static bool Same(Device a, Device b) =>
        Eq(a.Name, b.Name)
        && Eq(a.ShortName, b.ShortName)
        && Eq(a.Code, b.Code)
        && Eq(a.DeviceType, b.DeviceType)
        && Eq(a.BuildingId, b.BuildingId)
        && Eq(a.FloorId, b.FloorId)
        && Eq(a.RoomId, b.RoomId)
        && Eq(a.IpAddress, b.IpAddress)
        && Eq(a.MacAddress, b.MacAddress)
        && a.SortOrder == b.SortOrder;

    private static bool Eq(string? a, string? b) =>
        string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.Ordinal);

    protected override async Task OnParametersSetAsync()
    {
        if (ReferenceEquals(Form, _boundTo))
        {
            return;
        }

        _boundTo = Form;

        if (Form is not { } form)
        {
            return;
        }

        await LoadAsync(async () =>
        {
            if (_buildings.Count == 0)
            {
                _buildings = await Api.GetBuildingsAsync();
            }

            // 고른 기기가 이미 붙어 있는 자리에 맞춰 아래 목록을 채운다.
            await LoadFloorsAsync(form.BuildingId);
            await LoadRoomsAsync(form.BuildingId, form.FloorId);

            return 1;
        }, string.Empty, "기기 자료를 읽지 못했습니다");
    }

    private async Task LoadFloorsAsync(string? buildingId)
    {
        _floors = string.IsNullOrEmpty(buildingId)
            ? []
            : await Api.GetFloorsAsync(buildingId);
    }

    private async Task LoadRoomsAsync(string? buildingId, string? floorId)
    {
        _rooms = string.IsNullOrEmpty(buildingId)
            ? []
            : await Api.GetRoomsAsync(buildingId: buildingId, floorId: floorId);
    }

    private async Task PickBuildingAsync(string? buildingId)
    {
        Form!.BuildingId = buildingId;

        // 위를 바꾸면 아래를 푼다. 남겨 두면 다른 건물의 층·호실에 기기가 붙는다.
        Form.FloorId = null;
        Form.RoomId = null;

        await LoadFloorsAsync(buildingId);
        await LoadRoomsAsync(buildingId, null);
    }

    private async Task PickFloorAsync(string? floorId)
    {
        Form!.FloorId = floorId;
        Form.RoomId = null;

        await LoadRoomsAsync(Form.BuildingId, floorId);
    }
}
