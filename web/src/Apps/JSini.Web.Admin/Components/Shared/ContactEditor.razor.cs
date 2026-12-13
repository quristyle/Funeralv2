using Microsoft.AspNetCore.Components;

namespace JSini.Web.Admin.Components.Shared;

/// <summary>이메일 · 연락처처럼 여러 줄을 담고 그중 하나가 대표인 값을 고치는 칸.</summary>
/// <remarks>
/// 바인딩이 둘이다 — 목록(<see cref="Values"/>)과 대표(<see cref="Primary"/>). 대표는 목록의 차례가 아니라
/// 값 자체로 가리킨다. 차례로 가리키면 줄 하나를 지운 것이 대표를 조용히 옮긴다.
/// </remarks>
public partial class ContactEditor
{
    /// <summary>담긴 값들. 빈 줄은 여기로 올라오지 않는다.</summary>
    [Parameter] public List<string>? Values { get; set; }

    [Parameter] public EventCallback<List<string>> ValuesChanged { get; set; }

    /// <summary>대표 한 줄. 목록에 없는 값이면 맨 앞의 값 있는 줄이 대표가 된다.</summary>
    [Parameter] public string? Primary { get; set; }

    [Parameter] public EventCallback<string?> PrimaryChanged { get; set; }

    /// <summary>줄을 더하는 단추 글자.</summary>
    [Parameter] public string AddText { get; set; } = "추가";

    /// <summary>라디오를 한 묶음으로 묶는 이름. 한 화면에 이 칸이 둘(이메일 · 연락처)이라 서로 달라야 한다.</summary>
    private readonly string _group = $"ced-{Guid.NewGuid():N}";

    private readonly List<Row> _rows = [];

    protected override void OnParametersSet()
    {
        // 값이 그대로면 줄을 다시 세우지 않는다 — 다시 세우면 빈 줄과 아직 안 비운 글칸이 사라진다.
        if (!SameAsRows())
        {
            _rows.Clear();

            foreach (var value in Values ?? [])
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    _rows.Add(new Row { Value = value.Trim() });
                }
            }

            EnsureRow();
        }

        MarkPrimary();
    }

    /// <summary>빈 줄을 하나 더한다. 올려 보낼 값이 없으므로 콜백은 부르지 않는다.</summary>
    private void Add() => _rows.Add(new Row());

    /// <summary>대표를 이 줄로 옮긴다.</summary>
    private async Task PickAsync(Row row)
    {
        if (string.IsNullOrWhiteSpace(row.Value))
        {
            return;
        }

        foreach (var r in _rows)
        {
            r.IsPrimary = ReferenceEquals(r, row);
        }

        await EmitAsync();
    }

    private async Task ChangedAsync()
    {
        EnsurePrimary();
        await EmitAsync();
    }

    private async Task RemoveAsync(Row row)
    {
        _rows.Remove(row);
        EnsureRow();
        EnsurePrimary();
        await EmitAsync();
    }

    /// <summary>목록을 먼저, 대표를 나중에 올려 보낸다.</summary>
    /// <remarks>
    /// 차례가 뜻을 가진다 — 대표를 먼저 보내면 그 사이의 다시 그리기에서 목록이 아직 옛 값이라
    /// <see cref="SameAsRows"/> 가 어긋나고, 방금 친 글자가 줄째 되돌아간다.
    /// </remarks>
    private async Task EmitAsync()
    {
        var values = _rows
            .Select(r => r.Value.Trim())
            .Where(v => v.Length > 0)
            .ToList();

        var primary = _rows.FirstOrDefault(r => r.IsPrimary)?.Value.Trim();

        await ValuesChanged.InvokeAsync(values);

        if (!string.Equals(primary, Primary, StringComparison.Ordinal))
        {
            await PrimaryChanged.InvokeAsync(primary);
        }
    }

    /// <summary>대표 표시를 <see cref="Primary"/> 에 맞춘다. 그 값이 목록에 없으면 지금 고른 줄을, 그것도 없으면 맨 앞의 값 있는 줄을 세운다.</summary>
    private void MarkPrimary()
    {
        var hit = _rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Value)
                                            && string.Equals(r.Value.Trim(), Primary?.Trim(), StringComparison.OrdinalIgnoreCase))
                  ?? _rows.FirstOrDefault(r => r.IsPrimary && !string.IsNullOrWhiteSpace(r.Value))
                  ?? _rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Value));

        foreach (var row in _rows)
        {
            row.IsPrimary = ReferenceEquals(row, hit);
        }
    }

    /// <summary>대표가 빈 줄이 되었거나 지워졌으면 맨 앞의 값 있는 줄이 받는다.</summary>
    private void EnsurePrimary()
    {
        if (_rows.Any(r => r.IsPrimary && !string.IsNullOrWhiteSpace(r.Value)))
        {
            return;
        }

        var hit = _rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Value));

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
