using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Components.Layout;

public partial class RightDrawerTabs : IDisposable
{
    [Inject] private RightDrawerGroup Group { get; set; } = default!;
    [Inject] private PortalBoot Boot { get; set; } = default!;

    /// <summary>휴대폰인가. 참이면 탭을 안 그리고, 되살릴 때 판도 펴지 않는다(판이 화면을 다 덮는다).</summary>
    [Parameter] public bool IsPhone { get; set; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>되살리기가 끝났나. 그 전의 바뀜은 저장하지 않는다 — 판들이 그려지며 울리는 Attach 가 저장해 둔 모습을 빈 것으로 덮는다.</summary>
    private bool _ready;

    private string? _saved;

    protected override void OnInitialized() => Group.Changed += OnGroupChanged;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;

        if (!Group.Restored)
        {
            var state = await Boot.ReadAsync();
            _saved = state.RightDrawersJson;
            Group.Restore(Parse(_saved), openActive: !IsPhone);
        }

        _ready = true;
        await SaveAsync();
    }

    private static RightDrawerGroup.Snapshot? Parse(string? json)
    {
        if (json is not { Length: > 0 }) return null;

        try
        {
            return JsonSerializer.Deserialize<RightDrawerGroup.Snapshot>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void OnGroupChanged()
    {
        _ = InvokeAsync(async () =>
        {
            StateHasChanged();
            await SaveAsync();
        });
    }

    private async Task SaveAsync()
    {
        if (!_ready) return;

        var snap = Group.Capture();
        var json = snap.Tabs.Count == 0 && snap.Pinned.Count == 0
            ? null
            : JsonSerializer.Serialize(snap, Json);
        if (json == _saved) return;

        _saved = json;
        try
        {
            await Boot.SetRightDrawersAsync(json);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void Toggle(RightDrawerGroup.Tab tab)
    {
        if (tab.IsActive) Group.Hide(tab.Key);
        else Group.Activate(tab.Key);
    }

    public void Dispose() => Group.Changed -= OnGroupChanged;
}
