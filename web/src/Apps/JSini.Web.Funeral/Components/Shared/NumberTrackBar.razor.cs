using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class NumberTrackBar
{
    [Parameter] public int Value { get; set; }

    /// <summary>손을 뗐을 때만 운다.</summary>
    [Parameter] public EventCallback<int> ValueChanged { get; set; }

    [Parameter] public int Min { get; set; }

    [Parameter] public int Max { get; set; } = 100;

    [Parameter] public int Step { get; set; } = 1;

    [Parameter] public bool Enabled { get; set; } = true;

    /// <summary>막대 앞 아이콘. <see cref="Caption"/> 이 있으면 그것이 이긴다.</summary>
    [Parameter] public string? IconCss { get; set; } = "jsini-icon-volume";

    /// <summary>막대 앞 짧은 글자(여백의 상·하·좌·우).</summary>
    [Parameter] public string? Caption { get; set; }

    /// <summary>숫자 뒤에 붙는 단위.</summary>
    [Parameter] public string? Unit { get; set; }

    [Parameter] public string AriaLabel { get; set; } = "음량";

    /// <summary>음소거 상태. <see cref="MutedChanged"/> 를 걸어야 앞 아이콘이 눌리는 단추가 된다.</summary>
    [Parameter] public bool Muted { get; set; }

    [Parameter] public EventCallback<bool> MutedChanged { get; set; }

    private bool CanMute => MutedChanged.HasDelegate;

    private int _shown;

    // 소수점 쉼표를 쓰는 문화권에서도 CSS 가 읽도록 고정 문화로 적는다.
    private string FillPercent => (Max <= Min ? 0d : (_shown - Min) * 100d / (Max - Min))
        .ToString("0.##", CultureInfo.InvariantCulture);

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

        // 소거된 채 막대를 끌면 소리를 듣겠다는 뜻으로 읽는다.
        if (CanMute && Muted && v > Min)
        {
            await MutedChanged.InvokeAsync(false);
        }
    }

    private Task ToggleMuteAsync() => Enabled ? MutedChanged.InvokeAsync(!Muted) : Task.CompletedTask;

    private int? Parse(ChangeEventArgs e) =>
        int.TryParse(e.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? Clamp(v) : null;

    private int Clamp(int v) => Math.Clamp(v, Min, Math.Max(Min, Max));
}
