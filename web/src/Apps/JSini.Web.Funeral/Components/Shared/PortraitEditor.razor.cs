using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Http;

namespace JSini.Web.Funeral.Components.Shared;

/// <summary>영정사진 보관함이 바뀌었다. 부모는 폼에 옮겨 담기만 한다 — 묶음 저장이 옛 값으로 되돌리지 않게.</summary>
public sealed record PortraitChange(string? GroupId, string? FileId, string? Url);

public partial class PortraitEditor : IAsyncDisposable
{
    private const string JsModulePath = "./_content/JSini.Web.Funeral/js/portrait-editor.js";

    /// <summary>FileServer 의 업무 구분. 저장 폴더 이름이 된다 — 바꾸면 옛 사진과 새 사진이 갈라진다.</summary>
    private const string BizType = "DECEASED";

    /// <summary>회로로 받을 수 있는 파일의 상한. 원본 사진도 이 길로 받는다.</summary>
    private const long MaxBytes = 25L * 1024 * 1024;

    /// <summary>원본과 자른 사진을 이름 앞머리로 가른다. FileServer 에 따로 적을 칸이 없다.</summary>
    private const string OriginalPrefix = "original_";
    private const string CropPrefix = "crop_";
    private const string LegacyCropPrefix = "portrait_";

    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private FileGroupClient Files { get; set; } = default!;
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private Toasts Toasts { get; set; } = default!;

    /// <summary>고인. 있으면 바뀌는 즉시 서버에 넣고, 없으면(등록 중) 부모의 저장에 맡긴다.</summary>
    [Parameter] public string? DeceasedId { get; set; }

    [Parameter] public string? GroupId { get; set; }

    /// <summary>지금 대표(영정) 사진.</summary>
    [Parameter] public string? FileId { get; set; }

    /// <summary>아이디 없이 주소만 남은 옛 자료를 위해 받는다.</summary>
    [Parameter] public string? Url { get; set; }

    [Parameter] public EventCallback<PortraitChange> OnChanged { get; set; }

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

    /// <summary>나열할 사진 한 장. InGroup 이 거짓이면 보관함이 생기기 전에 걸어 둔 사진이다(지우지 않고 빼기만 한다).</summary>
    private sealed record PortraitItem(string Id, string Name, string Kind, bool InGroup);

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<PortraitEditor>? _self;
    private ConfirmDialog _confirm = default!;

    private List<PortraitItem> _items = [];
    private string? _groupId;
    private string? _fileId;
    private string? _loadedFor;

    private bool _editing;
    private bool _busy;
    private string _ratio = "3:4";
    private int _maxSide = 2000;

    /// <summary>편집 판에 불러온 사진. 대표를 자르면 자른 것이 대표를 잇는다.</summary>
    private string? _editingSourceId;

    protected override async Task OnParametersSetAsync()
    {
        // 값은 처음 받을 때와 고인이 바뀔 때만 들인다. 그 뒤로는 이 부품이 정본이다 —
        // 탭 안에서는 부모가 다시 그려도 새 값이 늦게 오거나 안 와서, 그것을 따르면 방금 고른 대표가 옛 값으로 되돌아간다.
        var key = DeceasedId ?? "(new)";
        if (_loadedFor == key)
        {
            return;
        }

        _loadedFor = key;
        _groupId = GroupId;
        _fileId = string.IsNullOrWhiteSpace(FileId) ? FileDownload.FileIdOf(Url) : FileId;
        await ReloadAsync();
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
            await _module.InvokeVoidAsync("attach", _root, _self, _ratio);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private async Task ReloadAsync()
    {
        IReadOnlyList<GroupFile> files = [];
        try
        {
            files = await Files.ListAsync(_groupId);
        }
        catch (ApiException ex)
        {
            Toasts.Show($"영정사진 목록을 읽지 못했습니다 — {ex.Message}", NoticeTone.Warning);
        }

        var items = files
            .OrderBy(f => f.CreatedAt ?? DateTime.MinValue)
            .Select(f => new PortraitItem(f.Id, f.OriginalName, KindOf(f.OriginalName), true))
            .ToList();

        if (_fileId is { Length: > 0 } rep && items.All(i => i.Id != rep))
        {
            items.Insert(0, new PortraitItem(rep, "지금 영정사진", "기존", false));
        }

        _items = items;
    }

    private static string KindOf(string name)
    {
        if (name.StartsWith(OriginalPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return "원본";
        }

        var crop = name.StartsWith(CropPrefix, StringComparison.OrdinalIgnoreCase) ? name[CropPrefix.Length..]
            : name.StartsWith(LegacyCropPrefix, StringComparison.OrdinalIgnoreCase) ? name[LegacyCropPrefix.Length..]
            : null;

        if (crop is null)
        {
            return "원본";
        }

        // crop_3x4_20261218….jpg → 3:4
        var ratio = crop.Split('_')[0];
        return ratio.Contains('x') ? $"자름 {ratio.Replace('x', ':')}" : "자름";
    }

    // ── 올리기 ──

    /// <summary>파일을 골랐다. 편집 판은 JS 가 이미 열고 있고, 여기서는 원본을 보관함에 올린다.</summary>
    [JSInvokable]
    public async Task OnFilePicked(string? name, string? type)
    {
        if (_module is null)
        {
            return;
        }

        _busy = true;
        await InvokeAsync(StateHasChanged);

        try
        {
            await AdoptLegacyAsync();

            var stream = await _module.InvokeAsync<IJSStreamReference?>("pickedFile", _root);
            if (stream is null)
            {
                return;
            }

            await using (stream)
            {
                var uploaded = await UploadAsync(stream, OriginalPrefix + SafeName(name, "photo.jpg"),
                    type is { Length: > 0 } t && t.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? t : ContentTypeOf(name));
                if (uploaded is null)
                {
                    return;
                }

                _editingSourceId = uploaded.Id;
                var first = string.IsNullOrWhiteSpace(_fileId);
                if (first)
                {
                    _fileId = uploaded.Id;
                }

                await PersistAsync();
                Toasts.Show(first ? "원본을 보관하고 대표사진으로 정했습니다." : "원본을 보관했습니다.");
            }
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex)
        {
            Toasts.Show($"원본을 올리지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _busy = false;
            await InvokeAsync(StateHasChanged);
        }
    }

    /// <summary>스트림을 보관함에 올린다. 첫 장이면 보관함이 새로 생긴다.</summary>
    private async Task<GroupFile?> UploadAsync(IJSStreamReference stream, string fileName, string? contentType)
    {
        using var buffer = new MemoryStream();
        await using (var source = await stream.OpenReadStreamAsync(MaxBytes))
        {
            await source.CopyToAsync(buffer);
        }

        buffer.Position = 0;
        var type = contentType ?? SniffType(buffer);
        if (!Path.HasExtension(fileName))
        {
            fileName += "." + type["image/".Length..];
        }

        var result = await Files.UploadAsync(_groupId, [(buffer, fileName, type)], BizType);
        _groupId = result.GroupId;

        await ReloadAsync();
        return result.Files.FirstOrDefault();
    }

    /// <summary>
    /// 보관함이 생기기 전에 걸어 둔 사진을 보관함으로 옮겨 담는다(같은 바이트로 한 장 더 올린다).
    /// 안 옮기면 대표를 다른 사진으로 바꾸는 순간 그 사진이 목록에서 사라져 되돌릴 길이 없다.
    /// </summary>
    private async Task AdoptLegacyAsync()
    {
        if (_module is null || _items.FirstOrDefault(i => !i.InGroup) is not { } legacy)
        {
            return;
        }

        var stream = await _module.InvokeAsync<IJSStreamReference?>("fetchFile", FileDownload.UrlFor(legacy.Id));
        if (stream is null)
        {
            return;
        }

        GroupFile? copy;
        await using (stream)
        {
            copy = await UploadAsync(stream, OriginalPrefix + "portrait", null);
        }

        if (copy is null)
        {
            return;
        }

        if (_fileId == legacy.Id) _fileId = copy.Id;
        if (_editingSourceId == legacy.Id) _editingSourceId = copy.Id;
        await PersistAsync();
        await ReloadAsync();
    }

    /// <summary>FileServer 는 형식으로 그림인지 가른다. 주소로 받아 온 바이트는 형식이 없어 머리글로 본다.</summary>
    private static string SniffType(MemoryStream buffer)
    {
        var b = buffer.GetBuffer();
        var n = buffer.Length;
        if (n >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
        if (n >= 4 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G') return "image/png";
        if (n >= 3 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return "image/gif";
        return "image/jpeg";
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
            await AdoptLegacyAsync();

            var stream = await _module.InvokeAsync<IJSStreamReference?>("exportImage", _root, _maxSide);
            if (stream is null)
            {
                Toasts.Show("자를 사진이 없습니다.", NoticeTone.Warning);
                return;
            }

            GroupFile? uploaded;
            await using (stream)
            {
                var name = $"{CropPrefix}{_ratio.Replace(':', 'x')}_{AppTime.UtcNow:yyyyMMddHHmmss}.jpg";
                uploaded = await UploadAsync(stream, name, "image/jpeg");
            }

            if (uploaded is null)
            {
                Toasts.Show("자른 사진을 올리지 못했습니다.", NoticeTone.Error);
                return;
            }

            // 대표를 다듬은 것이면 다듬은 것이 대표를 잇는다. 다른 사진을 자른 것은 목록에만 더한다.
            var becomesRep = string.IsNullOrWhiteSpace(_fileId) || _fileId == _editingSourceId;
            if (becomesRep)
            {
                _fileId = uploaded.Id;
            }

            await PersistAsync();

            _editing = false;
            _editingSourceId = null;
            await _module.InvokeVoidAsync("close", _root);
            Toasts.Show(becomesRep ? "자른 사진을 보관하고 대표사진으로 정했습니다." : "자른 사진을 보관했습니다.");
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex)
        {
            Toasts.Show($"자른 사진을 올리지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _busy = false;
        }
    }

    // ── 목록의 단추 ──

    private async Task SetRepresentativeAsync(PortraitItem item)
    {
        _busy = true;
        try
        {
            await AdoptLegacyAsync();
            _fileId = item.Id;
            await PersistAsync();
            Toasts.Show("대표사진을 바꿨습니다.");
        }
        catch (Exception ex) when (ex is ApiException or JSException)
        {
            Toasts.Show($"대표사진을 바꾸지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task EditAsync(PortraitItem item)
    {
        if (_module is null)
        {
            return;
        }

        _editingSourceId = item.Id;
        await _module.InvokeVoidAsync("loadUrl", _root, FileDownload.UrlFor(item.Id));
    }

    private async Task DeleteAsync(PortraitItem item)
    {
        var rep = item.Id == _fileId;
        var message = item.InGroup
            ? (rep ? "대표사진을 지웁니다. 빈소 화면의 영정사진도 빠집니다." : "이 사진을 지웁니다.")
            : "이 사진을 영정사진에서 뺍니다. 빈소 화면의 영정사진도 빠집니다.";

        if (!await _confirm.AskAsync(message, item.InGroup ? "사진 삭제" : "영정사진 빼기", item.InGroup ? "삭제" : "빼기"))
        {
            return;
        }

        _busy = true;
        try
        {
            // 대표를 먼저 떼고 지운다 — 거꾸로면 그 사이 빈소 화면이 없는 파일을 가리킨다.
            if (rep)
            {
                _fileId = null;
                await PersistAsync();
            }

            if (item.InGroup)
            {
                await Files.DeleteAsync(item.Id);
            }

            await ReloadAsync();
            Toasts.Show(item.InGroup ? "사진을 지웠습니다." : "영정사진에서 뺐습니다.");
        }
        catch (ApiException ex)
        {
            Toasts.Show($"사진을 지우지 못했습니다 — {ex.Message}", NoticeTone.Error);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>보관함과 대표를 고인에 넣고 부모 폼에도 옮긴다.</summary>
    private async Task PersistAsync()
    {
        var url = _fileId is null ? null : $"/api/file/download/{_fileId}";

        if (!string.IsNullOrWhiteSpace(DeceasedId))
        {
            try
            {
                await Api.SetDeceasedPortraitAsync(DeceasedId, _groupId, _fileId);
            }
            catch (ApiException ex)
            {
                Toasts.Show($"영정사진을 고인에 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
            }
        }

        await OnChanged.InvokeAsync(new PortraitChange(_groupId, _fileId, url));
    }

    // ── 편집 판 ──

    /// <summary>브라우저가 고른 파일(또는 불러온 사진)을 열었다. 편집 판을 펼친다.</summary>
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

        return SetRatioAsync($"{parts[1]}:{parts[0]}");
    }

    private async Task CancelAsync()
    {
        _editing = false;
        _editingSourceId = null;

        if (_module is not null)
        {
            await _module.InvokeVoidAsync("close", _root);
        }
    }

    private static string SafeName(string? name, string fallback)
    {
        var file = string.IsNullOrWhiteSpace(name) ? fallback : Path.GetFileName(name);
        return string.IsNullOrWhiteSpace(file) ? fallback : file;
    }

    private static string ContentTypeOf(string? name) =>
        Path.GetExtension(name ?? string.Empty).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => "image/jpeg",
        };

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
