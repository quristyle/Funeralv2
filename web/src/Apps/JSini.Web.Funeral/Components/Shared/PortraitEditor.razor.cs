using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class PortraitEditor : IAsyncDisposable
{
    private const string JsModulePath = "./_content/JSini.Web.Funeral/js/portrait-editor.js";

    /// <summary>회로로 받을 수 있는 결과 파일의 상한. 긴 변 3000px JPEG 는 대개 3MB 아래다.</summary>
    private const long MaxResultBytes = 20L * 1024 * 1024;

    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private FileUploadClient Upload { get; set; } = default!;
    [Inject] private Toasts Toasts { get; set; } = default!;

    /// <summary>지금 걸려 있는 영정사진 주소(포털 중계 경로). 「지금 사진 편집」이 이것을 불러온다.</summary>
    [Parameter] public string? Url { get; set; }

    /// <summary>「빼기」를 보일지.</summary>
    [Parameter] public bool CanClear { get; set; }

    /// <summary>자른 결과를 올렸다. 고인에 붙이는 것은 부모가 하고, 저장을 눌러야 DB 에 들어간다.</summary>
    [Parameter] public EventCallback<UploadedFile> OnUploaded { get; set; }

    [Parameter] public EventCallback OnCleared { get; set; }

    private sealed record RatioOption(string Key, string Text, string Title);

    /// <summary>열쇠는 JS 와 맞잡는 글자다 — 「w:h」 는 숫자로 풀고 original · free 는 따로 다룬다.</summary>
    private static readonly RatioOption[] Ratios =
    [
        new("original", "원본", "사진 원래 비율"),
        new("free", "자유", "비율 없이 마음대로"),
        new("3:4", "3:4", "영정 틀(빈소 화면)과 같은 세로 비율"),
        new("1:1", "1:1", "정사각형"),
        new("4:3", "4:3", "4:3"),
        new("3:2", "3:2", "3:2"),
        new("16:9", "16:9", "와이드 모니터(가로)"),
        new("16:10", "16:10", "16:10 모니터(가로)"),
        new("9:16", "9:16", "세로로 세운 모니터"),
        new("10:16", "10:16", "세로로 세운 16:10 모니터"),
    ];

    private static readonly string[] Handles = ["n", "e", "s", "w", "nw", "ne", "se", "sw"];

    private static readonly int[] MaxSides = [1200, 1600, 2000, 2400, 3000];

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<PortraitEditor>? _self;

    private bool _editing;
    private bool _busy;
    private string _ratio = "3:4";
    private int _maxSide = 2000;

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
            await _module.InvokeVoidAsync("attach", _root, _self, _ratio);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    /// <summary>브라우저가 고른 파일(또는 불러온 지금 사진)을 열었다. 편집 판을 펼친다.</summary>
    [JSInvokable]
    public Task OnImageReady()
    {
        _editing = true;
        return InvokeAsync(StateHasChanged);
    }

    /// <summary>그림을 못 열었다(그림이 아닌 파일 · 깨진 파일 · 주소가 안 열림).</summary>
    [JSInvokable]
    public Task OnImageFailed(string? reason)
    {
        Toasts.Show($"사진을 열지 못했습니다{(string.IsNullOrWhiteSpace(reason) ? "" : $" — {reason}")}", NoticeTone.Error);
        return Task.CompletedTask;
    }

    private async Task EditCurrentAsync()
    {
        if (_module is null || Url is not { Length: > 0 } url)
        {
            return;
        }

        await _module.InvokeVoidAsync("loadUrl", _root, url);
    }

    private async Task SetRatioAsync(string key)
    {
        _ratio = key;

        if (_module is not null)
        {
            await _module.InvokeVoidAsync("setRatio", _root, key);
        }
    }

    /// <summary>16:9 ↔ 9:16 처럼 맞바꾼다. 원본·자유·1:1 은 그대로다.</summary>
    private Task SwapRatioAsync()
    {
        var parts = _ratio.Split(':');
        if (parts.Length != 2 || parts[0] == parts[1])
        {
            return Task.CompletedTask;
        }

        var swapped = $"{parts[1]}:{parts[0]}";
        return SetRatioAsync(swapped);
    }

    private async Task ApplyAsync()
    {
        if (_module is null || _busy)
        {
            return;
        }

        _busy = true;
        try
        {
            var stream = await _module.InvokeAsync<IJSStreamReference?>("exportImage", _root, _maxSide);
            if (stream is null)
            {
                Toasts.Show("자를 사진이 없습니다.", NoticeTone.Warning);
                return;
            }

            await using (stream)
            {
                using var buffer = new MemoryStream();
                await using (var source = await stream.OpenReadStreamAsync(MaxResultBytes))
                {
                    await source.CopyToAsync(buffer);
                }

                buffer.Position = 0;

                // 업무 구분은 FileServer 가 저장 폴더 이름으로 쓴다. 바꾸면 옛 사진과 새 사진이 갈라진다.
                var name = $"portrait_{_ratio.Replace(':', 'x')}_{AppTime.UtcNow:yyyyMMddHHmmss}.jpg";
                var uploaded = await Upload.UploadAsync(buffer, name, "image/jpeg", bizType: "DECEASED");

                if (uploaded is null)
                {
                    Toasts.Show("사진을 올리지 못했습니다.", NoticeTone.Error);
                    return;
                }

                await OnUploaded.InvokeAsync(uploaded);
            }

            _editing = false;
            await _module.InvokeVoidAsync("close", _root);
            Toasts.Show("자른 사진을 올렸습니다. 저장을 눌러야 고인에 붙습니다.");
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex)
        {
            Toasts.Show($"사진을 올리지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task CancelAsync()
    {
        _editing = false;

        if (_module is not null)
        {
            await _module.InvokeVoidAsync("close", _root);
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_module is not null)
            {
                await _module.InvokeVoidAsync("detach", _root);
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
        }

        _self?.Dispose();
    }
}
