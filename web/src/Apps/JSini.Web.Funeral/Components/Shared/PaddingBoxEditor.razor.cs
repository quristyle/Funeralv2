using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace JSini.Web.Funeral.Components.Shared;

/// <summary>상·하·좌·우 여백(%) 네 값 한 묶음. 연동·프리셋·드래그로 여러 면이 함께 바뀔 때 한 번에 저장한다.</summary>
public readonly record struct PaddingValues(int Top, int Bottom, int Left, int Right);

/// <summary>여백 연동 방식. 개별(각 면 따로) · 대칭(상하/좌우 짝) · 전체(네 면 동일).</summary>
public enum PaddingLinkMode
{
    Individual,
    Symmetric,
    All,
}

public partial class PaddingBoxEditor : IAsyncDisposable
{
    private const string JsModulePath = "./_content/JSini.Web.Funeral/js/padding-box-editor.js";

    private sealed record LinkModeOption(PaddingLinkMode Mode, string Label, string Title);

    private static readonly LinkModeOption[] LinkModes =
    [
        new(PaddingLinkMode.Individual, "개별", "상·하·좌·우를 각각 따로 조절합니다"),
        new(PaddingLinkMode.Symmetric, "대칭", "상·하와 좌·우를 마주 보는 쌍으로 함께 조절합니다"),
        new(PaddingLinkMode.All, "전체", "네 방향 여백을 모두 같은 값으로 맞춥니다"),
    ];

    private static readonly int[] Presets = [0, 2, 5, 10];

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Parameter] public int Top { get; set; }
    [Parameter] public int Bottom { get; set; }
    [Parameter] public int Left { get; set; }
    [Parameter] public int Right { get; set; }

    [Parameter] public int Max { get; set; } = 50;

    /// <summary>화면 방향(<c>LANDSCAPE</c> · <c>PORTRAIT</c>). 미리보기 틀의 가로·세로 비율을 정한다.</summary>
    [Parameter] public string? Orientation { get; set; } = "LANDSCAPE";

    /// <summary>미리보기 안쪽 상자에 표시할 이름(표시 영역 · 영정 사진).</summary>
    [Parameter] public string ContentLabel { get; set; } = "표시 영역";

    [Parameter] public bool Enabled { get; set; } = true;

    [Parameter] public string AriaLabel { get; set; } = "여백";

    [Parameter] public EventCallback<PaddingValues> OnChanged { get; set; }

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<PaddingBoxEditor>? _self;

    private int _top;
    private int _bottom;
    private int _left;
    private int _right;
    private PaddingLinkMode _linkMode = PaddingLinkMode.Individual;

    private bool IsPortrait =>
        string.Equals(Orientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);

    private string LinkModeKey => _linkMode switch
    {
        PaddingLinkMode.Symmetric => "symmetric",
        PaddingLinkMode.All => "all",
        _ => "individual",
    };

    private int VisibleWidth => Math.Max(0, 100 - _left - _right);

    private int VisibleHeight => Math.Max(0, 100 - _top - _bottom);

    private string InnerInsetStyle => string.Format(
        CultureInfo.InvariantCulture,
        "inset: {0}% {1}% {2}% {3}%;",
        _top, _right, _bottom, _left);

    protected override void OnParametersSet()
    {
        _top = Clamp(Top);
        _bottom = Clamp(Bottom);
        _left = Clamp(Left);
        _right = Clamp(Right);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module = await Js.InvokeAsync<IJSObjectReference>("import", JsModulePath);
            _self = DotNetObjectReference.Create(this);
            await _module.InvokeVoidAsync("attach", _root, _self);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.InvokeVoidAsync("detach", _root);
            }
            catch (JSDisconnectedException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }

            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();
    }

    private void SetLinkMode(PaddingLinkMode mode) => _linkMode = mode;

    private bool IsUniform(int value) =>
        _top == value && _bottom == value && _left == value && _right == value;

    private Task ApplyPresetAsync(int value)
    {
        var clamped = Clamp(value);
        return CommitAsync(new PaddingValues(clamped, clamped, clamped, clamped));
    }

    private Task StepAsync(string side, int delta)
    {
        var current = CurrentValueOf(side);
        var next = Apply(Current, side, current + delta, _linkMode, Max);
        return CommitAsync(next);
    }

    private Task OnInputChangeAsync(string side, ChangeEventArgs e)
    {
        if (!int.TryParse(e.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return Task.CompletedTask;
        }

        var next = Apply(Current, side, parsed, _linkMode, Max);
        return CommitAsync(next);
    }

    /// <summary>브라우저에서 테두리 끌기가 끝났을 때 한 번 호출된다.</summary>
    [JSInvokable]
    public Task CommitDrag(int top, int bottom, int left, int right)
    {
        var next = new PaddingValues(Clamp(top), Clamp(bottom), Clamp(left), Clamp(right));
        return CommitAsync(next);
    }

    private async Task CommitAsync(PaddingValues next)
    {
        if (!Enabled || next == Current)
        {
            return;
        }

        _top = next.Top;
        _bottom = next.Bottom;
        _left = next.Left;
        _right = next.Right;

        await OnChanged.InvokeAsync(next);
    }

    private PaddingValues Current => new(_top, _bottom, _left, _right);

    private int CurrentValueOf(string side) => side switch
    {
        "top" => _top,
        "bottom" => _bottom,
        "left" => _left,
        "right" => _right,
        _ => 0,
    };

    private int Clamp(int value) => Math.Clamp(value, 0, Math.Max(0, Max));

    /// <summary>연동 방식과 상한을 반영해 새 네 면 여백을 계산한다.</summary>
    internal static PaddingValues Apply(PaddingValues current, string side, int rawValue, PaddingLinkMode mode, int max)
    {
        var v = Math.Clamp(rawValue, 0, Math.Max(0, max));

        if (mode == PaddingLinkMode.All)
        {
            return new PaddingValues(v, v, v, v);
        }

        if (mode == PaddingLinkMode.Symmetric)
        {
            return side switch
            {
                "top" or "bottom" => current with { Top = v, Bottom = v },
                "left" or "right" => current with { Left = v, Right = v },
                _ => current,
            };
        }

        return side switch
        {
            "top" => current with { Top = v },
            "bottom" => current with { Bottom = v },
            "left" => current with { Left = v },
            "right" => current with { Right = v },
            _ => current,
        };
    }
}
