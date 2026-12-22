using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceInfoForm
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>고치는 복사본. 칸이 이 객체를 바로 고친다. 객체가 바뀌면(다른 기기 · 되돌리기) 층·호실 목록을 그 기기에 맞춰 다시 읽는다.</summary>
    [Parameter] public Device? Form { get; set; }

    /// <summary>새로 등록하는가. 코드와 종류는 이때만 여기서 받는다.</summary>
    [Parameter] public bool IsNew { get; set; }

    /// <summary>칸 하나가 확정됐다. 즉시 저장을 쓰는 쪽이 이것을 받아 그 자리에서 보낸다.
    /// 등록 창처럼 받지 않는 쪽에서는 칸이 복사본만 고치고 저장은 단추가 한다.</summary>
    [Parameter] public EventCallback OnCommit { get; set; }

    private Device? _boundTo;

    private IReadOnlyList<Building> _buildings = [];
    private bool _buildingsLoaded;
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

        if (isNew && string.IsNullOrWhiteSpace(form.BuildingId))
        {
            return "건물을 고르십시오.";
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
        CpuTemperature = source.CpuTemperature,
        CpuTemperatureReportedAt = source.CpuTemperatureReportedAt,
        PlayerPlatform = source.PlayerPlatform,
        PlayerVersion = source.PlayerVersion,
        PlayerRuntime = source.PlayerRuntime,
        PlayerReportedAt = source.PlayerReportedAt,
        PlayerAgent = source.PlayerAgent,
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
            if (!_buildingsLoaded)
            {
                _buildings = await Api.GetMyBuildingsAsync();
                _buildingsLoaded = true;
            }

            // 고른 기기가 이미 붙어 있는 자리에 맞춰 아래 목록을 채운다.
            // 할당된 건물에 속한 경우에만 층·호실 선택 목록을 채운다.
            var assignedBuildingId = IsAssignedBuilding(form.BuildingId) ? form.BuildingId : null;
            await LoadFloorsAsync(assignedBuildingId);
            await LoadRoomsAsync(assignedBuildingId, assignedBuildingId is not null ? form.FloorId : null);

            return 1;
        }, string.Empty, "기기 자료를 읽지 못했습니다");
    }

    private bool IsAssignedBuilding(string? buildingId) =>
        !string.IsNullOrWhiteSpace(buildingId)
        && _buildings.Any(b => string.Equals(b.Id, buildingId, StringComparison.Ordinal));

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

    /// <summary>칸 값을 고치고 확정을 알린다. 글칸은 포커스가 빠질 때 한 번 들어온다(BindValueMode.OnLostFocus).</summary>
    private Task SetAsync(Action<string?> assign, string? value)
    {
        assign(value);

        return OnCommit.InvokeAsync();
    }

    private Task SetSortOrderAsync(int value)
    {
        Form!.SortOrder = value;

        return OnCommit.InvokeAsync();
    }

    private async Task PickBuildingAsync(string? buildingId)
    {
        if (!string.IsNullOrWhiteSpace(buildingId) && !IsAssignedBuilding(buildingId))
        {
            return;
        }

        Form!.BuildingId = buildingId;

        // 위를 바꾸면 아래를 푼다. 남겨 두면 다른 건물의 층·호실에 기기가 붙는다.
        Form.FloorId = null;
        Form.RoomId = null;

        await LoadFloorsAsync(buildingId);
        await LoadRoomsAsync(buildingId, null);

        await OnCommit.InvokeAsync();
    }

    private async Task PickFloorAsync(string? floorId)
    {
        Form!.FloorId = floorId;
        Form.RoomId = null;

        await LoadRoomsAsync(Form.BuildingId, floorId);

        await OnCommit.InvokeAsync();
    }

    private Task PickRoomAsync(string? roomId)
    {
        Form!.RoomId = roomId;

        return OnCommit.InvokeAsync();
    }
}
