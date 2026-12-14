using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class VolumeTrackBar
{
    [Parameter] public int Value { get; set; }

    /// <summary>손을 뗐을 때만 운다.</summary>
    [Parameter] public EventCallback<int> ValueChanged { get; set; }

    [Parameter] public bool Enabled { get; set; } = true;

    [Parameter] public int Step { get; set; } = 1;

    [Parameter] public string AriaLabel { get; set; } = "음량";

    private int _shown;

    protected override void OnParametersSet() => _shown = Clamp(Value);

    private void OnInput(ChangeEventArgs e)
    {
        if (Parse(e) is { } v)
        {
            _shown = v;
        }
    }

    private async Task OnChangeAsync(ChangeEventArgs e)
    {
        if (Parse(e) is not { } v)
        {
            return;
        }

        _shown = v;
        if (v != Value)
        {
            await ValueChanged.InvokeAsync(v);
        }
    }

    private static int? Parse(ChangeEventArgs e) =>
        int.TryParse(e.Value?.ToString(), out var v) ? Clamp(v) : null;

    private static int Clamp(int v) => Math.Clamp(v, 0, 100);
}
