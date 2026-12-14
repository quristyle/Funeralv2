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
    }

    private int? Parse(ChangeEventArgs e) =>
        int.TryParse(e.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? Clamp(v) : null;

    private int Clamp(int v) => Math.Clamp(v, Min, Math.Max(Min, Max));
}
