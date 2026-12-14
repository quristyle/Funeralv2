using System.Text.Json;
using JSini.Web.Abstractions;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceConfigEditor
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>어느 기기의 설정인가. 바뀌면 다시 읽는다.</summary>
    [Parameter, EditorRequired] public string DeviceId { get; set; } = string.Empty;

    /// <summary>즉시 저장 진행 상태를 상위 머리줄에 알린다.</summary>
    [Parameter] public EventCallback<DeviceDetailPanel.SaveState> OnSaveStateChanged { get; set; }

    private string? _loadedFor;
    private DeviceConfig? _form;
    private string? _snapshot;
    private bool _isNew;
    private bool _saving;
    private bool _saveQueued;

    private bool CanUpdate => Permissions.Can(DeviceDetailPanel.MenuPath, MenuAction.Update);

    private bool IsDirty =>
        _form is not null && _snapshot is not null
        && !string.Equals(BuildSnapshot(_form), _snapshot, StringComparison.Ordinal);

    protected override async Task OnParametersSetAsync()
    {
        if (string.Equals(_loadedFor, DeviceId, StringComparison.Ordinal))
        {
            return;
        }

        _loadedFor = DeviceId;
        _saveQueued = false;
        _volumeBeforeMute = null;
        await ReloadAsync();
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (string.IsNullOrEmpty(DeviceId))
        {
            _form = null;
            _snapshot = null;
            return -1;
        }

        var saved = await Api.GetDeviceConfigAsync(DeviceId);

        // 한 번도 설정하지 않은 기기는 행이 없어 기본값을 보여 준다. 저장하면 어차피 만들어진다.
        _isNew = saved is null;

        _form = saved ?? new DeviceConfig
        {
            DeviceId = DeviceId,
            Volume = 50,
            Brightness = 80,
        };
        _snapshot = BuildSnapshot(_form);

        return -1;
    }, string.Empty, "기기 동작 설정을 읽지 못했습니다");

    private Task SetAsync(Action<DeviceConfig> assign)
    {
        if (!CanUpdate || _form is null)
        {
            return Task.CompletedTask;
        }

        assign(_form);
        return CommitAsync();
    }

    // 기기 설정에는 음소거 칸이 따로 없어 음량 0 이 곧 소거다. 풀 때 돌아갈 값은 이 화면에서만 기억한다.
    private int? _volumeBeforeMute;

    private Task SetMutedAsync(bool muted) => SetAsync(f =>
    {
        if (muted)
        {
            if (f.Volume > 0)
            {
                _volumeBeforeMute = f.Volume;
            }

            f.Volume = 0;
        }
        else if (f.Volume == 0)
        {
            f.Volume = _volumeBeforeMute is > 0 ? _volumeBeforeMute.Value : 50;
        }
    });

    private async Task CommitAsync()
    {
        if (!CanUpdate || _form is null || !IsDirty)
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

                if (_form is null || !IsDirty)
                {
                    break;
                }

                var deviceId = DeviceId;
                var payload = Clone(_form, deviceId);
                var sentSnapshot = BuildSnapshot(payload);

                await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saving);

                DeviceConfig? saved;
                try
                {
                    saved = await Api.UpsertDeviceConfigAsync(payload);
                }
                catch (ApiException ex)
                {
                    if (string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
                    {
                        await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Failed);
                    }

                    Say($"기기 동작 설정을 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                    break;
                }

                if (!string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (_form is not null && saved is not null && string.IsNullOrEmpty(_form.Id))
                {
                    _form.Id = saved.Id;
                }

                _isNew = false;
                _snapshot = sentSnapshot;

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
        if (_form is null)
        {
            return;
        }

        _form.DeviceId = DeviceId;

        if (await RunAsync(
                () => Api.UpsertDeviceConfigAsync(_form),
                "저장했습니다.", "기기 동작 설정을 저장하지 못했습니다"))
        {
            await ReloadAsync();
            await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saved);
        }
    }

    private static DeviceConfig Clone(DeviceConfig src, string deviceId) => new()
    {
        Id = src.Id,
        DeviceId = deviceId,
        DeviceName = src.DeviceName,
        Volume = src.Volume,
        Brightness = src.Brightness,
        RebootTime = src.RebootTime,
        IsAutoPower = src.IsAutoPower,
        PowerOnTime = src.PowerOnTime,
        PowerOffTime = src.PowerOffTime,
    };

    private static string BuildSnapshot(DeviceConfig c) => JsonSerializer.Serialize(new
    {
        c.Volume,
        c.Brightness,
        RebootTime = NormalizeTime(c.RebootTime),
        c.IsAutoPower,
        PowerOnTime = NormalizeTime(c.PowerOnTime),
        PowerOffTime = NormalizeTime(c.PowerOffTime),
    });

    private static string NormalizeTime(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}
