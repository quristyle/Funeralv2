using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceRibbonEditor
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>어느 기기의 장식인가. 바뀌면 다시 읽는다.</summary>
    [Parameter, EditorRequired] public string DeviceId { get; set; } = string.Empty;

    /// <summary>편집 탭 등 다른 곳에서 저장했을 때 다시 읽기 위한 세대 번호.</summary>
    [Parameter] public int SyncVersion { get; set; }

    /// <summary>저장이 끝났을 때 부모 화면에 알려 다른 탭을 맞춘다.</summary>
    [Parameter] public EventCallback OnSaved { get; set; }

    private string? _loadedFor;
    private int _loadedSyncVersion;

    private List<DeviceRibbon> _ribbons = [];
    private IReadOnlyList<MediaSource> _images = [];

    protected override async Task OnParametersSetAsync()
    {
        if (string.Equals(_loadedFor, DeviceId, StringComparison.Ordinal)
            && _loadedSyncVersion == SyncVersion)
        {
            return;
        }

        _loadedFor = DeviceId;
        _loadedSyncVersion = SyncVersion;
        await ReloadAsync();
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (string.IsNullOrEmpty(DeviceId))
        {
            _ribbons = [];
            return -1;
        }

        // 이미지 목록은 기기와 무관해 한 번만 읽는다. 장식과는 나란히 받는다.
        var images = _images.Count == 0 ? Api.GetMediaSourcesAsync("IMAGE") : null;
        var ribbons = Api.GetDeviceRibbonsAsync(DeviceId);

        await Task.WhenAll(new Task?[] { images, ribbons }.OfType<Task>());

        if (images is not null) _images = images.Result;
        _ribbons = [.. ribbons.Result];

        return -1;
    }, string.Empty, "장식을 읽지 못했습니다");

    private void Add() => _ribbons.Add(new DeviceRibbon
    {
        DeviceId = DeviceId,
        MediaSourceId = _images.Count > 0 ? _images[0].Id : string.Empty,

        // 가운데 아래쯤에 놓는다. 0 크기로 두면 저장해도 안 보여 「저장이 안 됐다」로 읽힌다.
        PositionLeft = 10,
        PositionTop = 70,
        Width = 80,
        Height = 20,
        SortOrder = _ribbons.Count,
    });

    private void Remove(DeviceRibbon ribbon) => _ribbons.Remove(ribbon);

    private async Task SaveAsync()
    {
        if (_ribbons.Any(r => string.IsNullOrWhiteSpace(r.MediaSourceId)))
        {
            Say("이미지를 고르지 않은 줄이 있습니다.", NoticeTone.Warning);
            return;
        }

        var payload = _ribbons
            .Select(r => new DeviceRibbonUpsert
            {
                DeviceId = DeviceId,
                MediaSourceId = r.MediaSourceId,
                PositionLeft = r.PositionLeft,
                PositionTop = r.PositionTop,
                Width = r.Width,
                Height = r.Height,
                SortOrder = r.SortOrder,
                Remark = r.Remark,
            })
            .ToList();

        if (await RunAsync(
                () => Api.BulkSaveDeviceRibbonsAsync(DeviceId, payload),
                "저장했습니다.", "장식을 저장하지 못했습니다"))
        {
            await ReloadAsync();
            await OnSaved.InvokeAsync();
        }
    }
}
