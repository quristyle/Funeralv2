using System.Text.Json;
using JSini.Web.Abstractions;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceOverlayEditor
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    private sealed record Option(string Code, string Name);

    private static readonly Option[] Aligns =
    [
        new("left", "왼쪽"),
        new("center", "가운데"),
        new("right", "오른쪽"),
    ];

    private static readonly Option[] Weights =
    [
        new("normal", "보통"),
        new("bold", "굵게"),
    ];

    /// <summary>어느 기기의 문구인가. 바뀌면 다시 읽는다.</summary>
    [Parameter, EditorRequired] public string DeviceId { get; set; } = string.Empty;

    /// <summary>편집 탭 등 다른 곳에서 저장했을 때 다시 읽기 위한 세대 번호.</summary>
    [Parameter] public int SyncVersion { get; set; }

    /// <summary>저장이 끝났을 때 부모 화면에 알려 다른 탭을 맞춘다.</summary>
    [Parameter] public EventCallback OnSaved { get; set; }

    /// <summary>즉시 저장 진행 상태를 상위 머리줄에 알린다.</summary>
    [Parameter] public EventCallback<DeviceDetailPanel.SaveState> OnSaveStateChanged { get; set; }

    private string? _loadedFor;
    private int _loadedSyncVersion;
    private List<DeviceTextOverlay> _overlays = [];
    private string? _snapshot;
    private bool _saving;
    private bool _saveQueued;

    private bool CanUpdate => Permissions.Can(DeviceDetailPanel.MenuPath, MenuAction.Update);

    private bool IsDirty =>
        _snapshot is not null
        && !string.Equals(BuildSnapshot(_overlays), _snapshot, StringComparison.Ordinal);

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
            _overlays = [];
            _snapshot = BuildSnapshot(_overlays);
            return -1;
        }

        var loaded = await Api.GetDeviceTextOverlaysAsync(DeviceId);
        _overlays = [.. loaded];
        _snapshot = BuildSnapshot(_overlays);

        return -1;
    }, string.Empty, "문구를 읽지 못했습니다");

    private void Add() => _overlays.Add(new DeviceTextOverlay
    {
        DeviceId = DeviceId,

        // 가운데 아래쯤에 놓는다. 0 크기면 저장해도 안 보여 「저장이 안 됐다」로 읽힌다.
        PositionLeft = 10,
        PositionTop = 80,
        Width = 80,
        Height = 10,
        SortOrder = _overlays.Count,
    });

    private Task RemoveAsync(DeviceTextOverlay overlay)
    {
        if (!CanUpdate)
        {
            return Task.CompletedTask;
        }

        _overlays.Remove(overlay);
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

                // 새로 추가한 빈 일반 문구는 내용을 채워 확정할 때까지 기다린다 — 추가 직후 경고 토스트가 뜨지 않게.
                if (_overlays.Any(o => DeviceScreenView.IsPlainText(o) && string.IsNullOrWhiteSpace(o.TextContent)))
                {
                    break;
                }

                var deviceId = DeviceId;
                var payload = BuildPayload(deviceId);
                var sentSnapshot = BuildSnapshot(_overlays);

                await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saving);

                try
                {
                    await Api.BulkSaveDeviceTextOverlaysAsync(deviceId, payload);
                }
                catch (ApiException ex)
                {
                    if (string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
                    {
                        await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Failed);
                    }

                    Say($"문구를 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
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
        if (_overlays.Any(o => DeviceScreenView.IsPlainText(o) && string.IsNullOrWhiteSpace(o.TextContent)))
        {
            Say("내용이 비어 있는 문구가 있습니다.", NoticeTone.Warning);
            return;
        }

        var payload = BuildPayload(DeviceId);

        if (await RunAsync(
                () => Api.BulkSaveDeviceTextOverlaysAsync(DeviceId, payload),
                "저장했습니다.", "문구를 저장하지 못했습니다"))
        {
            await ReloadAsync();
            await OnSaved.InvokeAsync();
            await OnSaveStateChanged.InvokeAsync(DeviceDetailPanel.SaveState.Saved);
        }
    }

    private List<DeviceTextOverlay> BuildPayload(string deviceId) =>
        _overlays
            .Select(o => new DeviceTextOverlay
            {
                Id = o.Id,
                DeviceId = deviceId,
                TextContent = o.TextContent,
                SourceKind = string.IsNullOrWhiteSpace(o.SourceKind) ? "TEXT" : o.SourceKind,
                FontSize = o.FontSize,
                FontColor = o.FontColor,
                BackgroundColor = o.BackgroundColor,
                TextAlign = o.TextAlign,
                FontWeight = o.FontWeight,
                PositionLeft = o.PositionLeft,
                PositionTop = o.PositionTop,
                Width = o.Width,
                Height = o.Height,
                SortOrder = o.SortOrder,
                FlipHorizontal = o.FlipHorizontal,
                FlipVertical = o.FlipVertical,
                Remark = o.Remark,
            })
            .ToList();

    private static string SourceKindLabel(string? kind) =>
        (kind ?? "TEXT").ToUpperInvariant() switch
        {
            DeviceScreenView.SourceDeceasedName => "고인 성함",
            DeviceScreenView.SourceChiefMourner => "상주 정보",
            _ => "문구",
        };

    private static string BuildSnapshot(IReadOnlyList<DeviceTextOverlay> overlays) => JsonSerializer.Serialize(
        overlays.Select(o => new
        {
            TextContent = o.TextContent ?? string.Empty,
            SourceKind = o.SourceKind ?? string.Empty,
            o.FontSize,
            FontColor = o.FontColor ?? string.Empty,
            BackgroundColor = o.BackgroundColor ?? string.Empty,
            TextAlign = o.TextAlign ?? string.Empty,
            FontWeight = o.FontWeight ?? string.Empty,
            o.PositionLeft,
            o.PositionTop,
            o.Width,
            o.Height,
            o.SortOrder,
            o.FlipHorizontal,
            o.FlipVertical,
            Remark = o.Remark ?? string.Empty,
        }));
}
