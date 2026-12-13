using Microsoft.AspNetCore.Components;

namespace JSini.Web.Admin.Components.Shared;

/// <summary>이메일 · 연락처처럼 여러 줄을 담고 그중 하나가 대표인 값을 고치는 칸.</summary>
/// <remarks>
/// 바인딩이 둘이다 — 목록(<see cref="Values"/>)과 대표(<see cref="Primary"/>). 대표는 목록의 차례가 아니라
/// 값 자체로 가리킨다. 차례로 가리키면 줄 하나를 지우거나 끌어 옮긴 것이 대표를 조용히 옮긴다.
/// </remarks>
public partial class ContactEditor
{
    /// <summary>담긴 값들. 빈 줄은 여기로 올라오지 않는다.</summary>
    [Parameter] public List<string>? Values { get; set; }

    [Parameter] public EventCallback<List<string>> ValuesChanged { get; set; }

    /// <summary>대표 한 줄. 목록에 없는 값이면 맨 앞 줄이 대표가 된다.</summary>
    [Parameter] public string? Primary { get; set; }

    [Parameter] public EventCallback<string?> PrimaryChanged { get; set; }

    /// <summary>줄을 더하는 단추 글자.</summary>
    [Parameter] public string AddText { get; set; } = "추가";

    private readonly List<Row> _rows = [];

    protected override void OnParametersSet()
    {
        // 값이 그대로면 줄을 다시 세우지 않는다 — 다시 세우면 빈 줄과 아직 안 비운 글칸이 사라진다.
        if (SameAsRows())
        {
            MarkPrimary();
            return;
        }

        _rows.Clear();

        foreach (var value in Values ?? [])
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _rows.Add(new Row { Value = value.Trim() });
            }
        }

        EnsureRow();
        MarkPrimary();
    }

    /// <summary>빈 줄을 하나 더한다. 올려 보낼 값이 없으므로 콜백은 부르지 않는다.</summary>
    private void Add() => _rows.Add(new Row());

    private async Task RemoveAsync(Row row)
    {
        _rows.Remove(row);
        EnsureRow();
        await CommitAsync();
    }

    /// <summary>줄의 값이 바뀌었을 때 목록과 대표를 함께 올려 보낸다.</summary>
    private async Task CommitAsync()
    {
        MarkPrimary();

        var values = _rows
            .Select(r => r.Value.Trim())
            .Where(v => v.Length > 0)
            .ToList();

        var primary = _rows.FirstOrDefault(r => r.IsPrimary)?.Value.Trim();

        if (!string.Equals(primary, Primary, StringComparison.Ordinal))
        {
            await PrimaryChanged.InvokeAsync(primary);
        }

        await ValuesChanged.InvokeAsync(values);
    }

    /// <summary>대표 표시를 지금 줄들에 맞춘다. 대표가 사라졌으면 맨 앞의 값 있는 줄이 받는다.</summary>
    private void MarkPrimary()
    {
        var hit = _rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Value)
                                            && string.Equals(r.Value.Trim(), Primary?.Trim(), StringComparison.OrdinalIgnoreCase))
                  ?? _rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Value));

        foreach (var row in _rows)
        {
            row.IsPrimary = ReferenceEquals(row, hit);
        }
    }

    /// <summary>적을 자리가 하나도 없으면 빈 줄을 둔다 — 「추가」를 먼저 눌러야 쓸 수 있는 칸을 만들지 않는다.</summary>
    private void EnsureRow()
    {
        if (_rows.Count == 0)
        {
            _rows.Add(new Row());
        }
    }

    private bool SameAsRows()
    {
        var mine = _rows
            .Select(r => r.Value.Trim())
            .Where(v => v.Length > 0)
            .ToList();

        var given = (Values ?? [])
            .Select(v => v?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0)
            .ToList();

        return mine.SequenceEqual(given, StringComparer.Ordinal);
    }

    private sealed class Row
    {
        public string Value { get; set; } = string.Empty;

        public bool IsPrimary { get; set; }
    }
}
