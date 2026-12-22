using System.Text.Json;
using JSini.Web.Abstractions;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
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

    /// <summary>즉시 저장 진행 상태를 상위 머리줄에 알린다.</summary>
    [Parameter] public EventCallback<DeviceDetailPanel.SaveState> OnSaveStateChanged { get; set; }

    private string? _loadedFor;
    private int _loadedSyncVersion;

    private List<DeviceRibbon> _ribbons = [];
    private IReadOnlyList<MediaSource> _images = [];
    private string? _snapshot;
    private bool _saving;
    private bool _saveQueued;

    private bool CanUpdate => Permissions.Can(DeviceDetailPanel.MenuPath, MenuAction.Update);

    private bool IsDirty =>
        _snapshot is not null
        && !string.Equals(BuildSnapshot(_ribbons), _snapshot, StringComparison.Ordinal);

    protected override async Task OnParametersSetAsync()
    {
        if (string.Equals(_loadedFor, DeviceId, StringComparison.Ordinal)
            && _loadedSyncVersion == SyncVersion)
        {
            return;
        }

        _loadedFor = DeviceId;
        _loadedSyncVersion = SyncVersion;
        _saveQueued = false;
        await ReloadAsync();
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (string.IsNullOrEmpty(DeviceId))
        {
            _ribbons = [];
            _snapshot = BuildSnapshot(_ribbons);
            return -1;
        }

        // 이미지 목록은 기기와 무관해 한 번만 읽는다. 장식과는 나란히 받는다.
        var images = _images.Count == 0 ? Api.GetMediaSourcesAsync("IMAGE") : null;
        var ribbons = Api.GetDeviceRibbonsAsync(DeviceId);

        await Task.WhenAll(new Task?[] { images, ribbons }.OfType<Task>());

        if (images is not null) _images = images.Result;
        _ribbons = [.. ribbons.Result];
        _snapshot = BuildSnapshot(_ribbons);

        return -1;
    }, string.Empty, "장식을 읽지 못했습니다");

    private Task AddAsync()
    {
        if (!CanUpdate)
        {
            return Task.CompletedTask;
        }

        _ribbons.Add(new DeviceRibbon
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

        return CommitAsync();
    }

    private Task RemoveAsync(DeviceRibbon ribbon)
    {
        if (!CanUpdate)
        {
            return Task.CompletedTask;
        }

        _ribbons.Remove(ribbon);
        return CommitAsync();
    }

    private Task SetAsync(Action assign)
    {
        if (!CanUpdate)
        {
            return Task.CompletedTask;
        }

        assign();
        return CommitAsync();
    }

    private async Task CommitAsync()
    {
        if (!CanUpdate || string.IsNullOrEmpty(DeviceId) || !IsDirty)
        {
            return;
        }

        if (_saving)
        {
            _saveQueued = true;
            return;
        }

        _saving = true;
        try
        {
            do
            {
                _saveQueued = false;

                if (string.IsNullOrEmpty(DeviceId) || !IsDirty)
                {
                    break;
                }

                if (_ribbons.Any(r => string.IsNullOrWhiteSpace(r.MediaSourceId)))
                {
                    await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Failed);
                    Say("이미지를 고르지 않은 줄이 있습니다.", NoticeTone.Warning);
                    break;
                }

                var deviceId = DeviceId;
                var payload = BuildPayload(deviceId);
                var sentSnapshot = BuildSnapshot(_ribbons);

                await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saving);

                try
                {
                    await Api.BulkSaveDeviceRibbonsAsync(deviceId, payload);
                }
                catch (ApiException ex)
                {
                    if (string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
                    {
                        await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Failed);
                    }

                    Say($"장식을 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                    break;
                }

                if (!string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
                {
                    continue;
                }

                _snapshot = sentSnapshot;
                await OnSaved.InvokeAsync();

                if (!_saveQueued)
                {
                    await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saved);
                }
            }
            while (_saveQueued);
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task SaveAsync()
    {
        if (_ribbons.Any(r => string.IsNullOrWhiteSpace(r.MediaSourceId)))
        {
            Say("이미지를 고르지 않은 줄이 있습니다.", NoticeTone.Warning);
            return;
        }

        var payload = BuildPayload(DeviceId);

        if (await RunAsync(
                () => Api.BulkSaveDeviceRibbonsAsync(DeviceId, payload),
                "저장했습니다.", "장식을 저장하지 못했습니다"))
        {
            await ReloadAsync();
            await OnSaved.InvokeAsync();
            await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saved);
        }
    }

    private List<DeviceRibbonUpsert> BuildPayload(string deviceId) =>
        _ribbons
            .Select(r => new DeviceRibbonUpsert
            {
                DeviceId = deviceId,
                MediaSourceId = r.MediaSourceId,
                PositionLeft = r.PositionLeft,
                PositionTop = r.PositionTop,
                Width = r.Width,
                Height = r.Height,
                SortOrder = r.SortOrder,
                FlipHorizontal = r.FlipHorizontal,
                FlipVertical = r.FlipVertical,
                Remark = r.Remark,
            })
            .ToList();

    private static string BuildSnapshot(IReadOnlyList<DeviceRibbon> ribbons) => JsonSerializer.Serialize(
        ribbons.Select(r => new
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
}
