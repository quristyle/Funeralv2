using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Http;

namespace JSini.Web.Funeral.Components.Shared;

public partial class MediaSourceList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private FileUploadClient Files { get; set; } = default!;

    /// <summary>이 화면이 다루는 자료 종류. 서버가 이 값으로 걸러 준다.</summary>
    [Parameter, EditorRequired] public string SourceType { get; set; } = string.Empty;

    /// <summary>FileServer 업로드 업무 구분. 장례식장 표출 파일은 funeralv2 아래에 두어 플레이어가 익명으로 읽는다.</summary>
    [Parameter] public string UploadBizType { get; set; } = "funeralv2";

    /// <summary>편집 창과 엑셀 파일에 쓸 이름.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    /// <summary>미리보기 그림 칸을 보여 줄지. 영상만 참이다.</summary>
    [Parameter] public bool ShowThumbnail { get; set; }

    /// <summary>
    /// 재처리 단추들. <c>(종류, 이름)</c>.
    ///
    /// 종류는 <c>thumbnail</c> · <c>webm</c> · <c>audio</c> 셋이다.
    /// 파생물이 없는 자료(장식·배경)는 비워 둔다.
    /// </summary>
    [Parameter] public IReadOnlyList<(string Kind, string Label)> Retries { get; set; } = [];

    /// <summary>
    /// 파일 고르기 창의 <c>accept</c>. 화면마다 다르다 — 영상 자리에 mp3 를
    /// 고르면 목록에는 뜨는데 플레이어가 못 튼다.
    /// </summary>
    [Parameter] public string? Accept { get; set; }

    /// <summary>
    /// 한 개 최대 크기(바이트). 영상은 크고 장식 그림은 작다.
    /// 기본 300MB 는 영상 기준이다.
    /// </summary>
    [Parameter] public long MaxBytes { get; set; } = 300L * 1024 * 1024;

    private IReadOnlyList<MediaSource> _all = [];
    private string? _keyword;

    /// <summary>재생 창에 걸린 자료. 닫으면 비운다 — 안 비우면 소리가 계속 난다.</summary>
    private MediaSource? _preview;

    private bool _previewing;

    // ── 올리기 ──────────────────────────────────────────

    private FilePicker? _picker;
    private PickedFile? _picked;
    private string? _uploadName;
    private bool _uploading;

    // ── 팝업 편집(신규 등록 · 이미지 교체) ────────────────
    private PickedFile? _editPicked;
    private bool _editIsNew;

    private bool IsDecorationType =>
        string.Equals(SourceType, "IMAGE", StringComparison.OrdinalIgnoreCase);

    private bool IsImageType =>
        IsDecorationType || string.Equals(SourceType, "BACKGROUND", StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<MediaSource> Shown
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_keyword))
            {
                return _all;
            }

            var k = _keyword.Trim();
            return [.. _all.Where(m =>
                m.Name.Contains(k, StringComparison.OrdinalIgnoreCase)
                || (m.ShortName?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false))];
        }
    }

    /// <summary>접힌 조회줄에 적을 지금 조건(<c>CommSch.MobileSummary</c>).</summary>
    private string ConditionSummary => SchSummary.Of(SchSummary.Or(_keyword));

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _all = await Api.GetMediaSourcesAsync(SourceType);
        return _all.Count;
    }, "등록된 자료가 없습니다.", "목록을 읽지 못했습니다");

    private Task ResetAsync()
    {
        _keyword = null;

        return ReloadAsync();
    }

    private void OnEditOpen(MediaSource item, bool isNew)
    {
        _editIsNew = isNew;
        _editPicked = null;
        if (isNew)
        {
            item.SourceType = SourceType;
            item.SortOrder ??= 0;
        }
    }

    private void OnEditPicked(IReadOnlyList<PickedFile> files, MediaSource model)
    {
        _editPicked = files.Count > 0 ? files[0] : null;
        if (_editPicked is not null && string.IsNullOrWhiteSpace(model.Name))
        {
            model.Name = Path.GetFileNameWithoutExtension(_editPicked.Name);
        }
    }

    /// <summary>자료 정보를 저장한다. 팝업에서 새 파일을 골랐으면 먼저 FileServer 에 올린 뒤 메타데이터를 등록·수정한다.</summary>
    private async Task SaveAsync((MediaSource Item, bool IsNew) e)
    {
        var item = e.Item;
        item.SourceType = SourceType;

        if (string.IsNullOrWhiteSpace(item.Name))
        {
            throw new ApiException("이름을 입력해 주십시오.");
        }

        if (_editPicked is not null)
        {
            var uploaded = await UploadFileOrThrowAsync(_editPicked);
            ApplyUploadedFile(item, uploaded, _editPicked.Size);
        }

        if (e.IsNew)
        {
            if (string.IsNullOrWhiteSpace(item.Url))
            {
                throw new ApiException("파일을 선택해 주십시오.");
            }

            await Api.CreateMediaSourceAsync(item);
        }
        else
        {
            await Api.UpdateMediaSourceAsync(item.Id, item);
        }

        _editPicked = null;
    }

    private Task DeleteAsync(MediaSource m) => Api.DeleteMediaSourceAsync(m.Id);

    // ── 올리기 ──────────────────────────────────────────

    /// <summary>파일을 고르면 이름 칸을 파일 이름(확장자 뺀)으로 미리 채운다. 비워 두고 시작하지 않는다 — 이름 없이 올라가면 목록이 「(이름 없음)」으로 찬다.</summary>
    private void OnPickedAsync(IReadOnlyList<PickedFile> files)
    {
        _picked = files.Count > 0 ? files[0] : null;

        if (_picked is not null && string.IsNullOrWhiteSpace(_uploadName))
        {
            _uploadName = Path.GetFileNameWithoutExtension(_picked.Name);
        }
    }

    /// <summary>파일을 올리고 자료로 매단다. 두 단계라 중간에서 끊길 수 있다(머리말 참고).</summary>
    private async Task UploadAsync()
    {
        if (_picked is null || _uploading)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_uploadName))
        {
            Say("목록에 보일 이름을 적어 주십시오.", NoticeTone.Warning);
            return;
        }

        _uploading = true;
        try
        {
            UploadedFile? uploaded = null;

            // ① 파일을 FileServer 로. 실패하면 여기서 끝난다 — 자료를 만들지 않는다.
            var sent = await RunAsync(async () =>
            {
                uploaded = await UploadFileOrThrowAsync(_picked);
            }, string.Empty, "파일을 올리지 못했습니다");

            if (!sent || uploaded is null)
            {
                return;
            }

            // ② 자료로 매단다. 여기서 실패하면 파일은 이미 올라가 있으니 그 사실을 알린다.
            // 「등록 실패」만 보이면 같은 파일을 다시 올려 주인 없는 파일이 쌓인다.
            var created = new MediaSource
            {
                Name = _uploadName!.Trim(),
                SourceType = SourceType,
            };
            ApplyUploadedFile(created, uploaded, _picked.Size);

            var linked = await RunAsync(
                () => Api.CreateMediaSourceAsync(created),
                string.Empty,
                "파일은 올라갔지만 목록에 매달지 못했습니다");

            if (!linked)
            {
                return;
            }

            _picked = null;
            _uploadName = null;
            if (_picker is not null)
            {
                await _picker.ClearAsync();
            }

            // **다시 읽는 것이 먼저다.** ReloadAsync 가 시작할 때 안내 줄을
            // 비우므로, 성공 문구를 먼저 적으면 그 자리에서 지워진다.
            await ReloadAsync();
            Say(Retries.Count > 0
                ? $"{Title} 을(를) 올렸습니다. 변환은 잠시 뒤 끝납니다."
                : $"{Title} 을(를) 올렸습니다.");
        }
        finally
        {
            _uploading = false;
        }
    }

    private async Task<UploadedFile> UploadFileOrThrowAsync(PickedFile picked)
    {
        try
        {
            await using var stream = picked.OpenRead();
            var uploaded = await Files.UploadAsync(stream, picked.Name, picked.ContentType, UploadBizType);
            if (uploaded is null || string.IsNullOrWhiteSpace(uploaded.BestUrl))
            {
                throw new ApiException("파일 업로드 응답에 파일 주소가 없습니다.");
            }

            return uploaded;
        }
        catch (ApiException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            throw new ApiException(ex.Message, innerException: ex);
        }
    }

    private void ApplyUploadedFile(MediaSource target, UploadedFile uploaded, long fallbackSize)
    {
        var fileId = uploaded.FileId ?? uploaded.Id;
        target.Url = uploaded.BestUrl ?? string.Empty;
        target.OriginalFileId = fileId;
        target.FileSize = uploaded.FileSize ?? fallbackSize;

        if (!string.IsNullOrWhiteSpace(uploaded.ThumbnailUrl))
        {
            target.ThumbnailUrl = uploaded.ThumbnailUrl;
            target.ThumbnailFileId = uploaded.ThumbnailFileId;
        }
        else if (IsImageType)
        {
            // 이미지 업로드는 별도 트랜스코딩 썸네일을 만들지 않으므로 FileServer 썸네일 경로를 직접 연결한다.
            target.ThumbnailUrl = !string.IsNullOrWhiteSpace(fileId)
                ? $"/api/file/thumbnail/{fileId}"
                : uploaded.BestUrl;
            target.ThumbnailFileId = fileId;
        }
    }

    private string? ThumbUrl(MediaSource m)
    {
        if (!string.IsNullOrWhiteSpace(m.ThumbnailUrl))
        {
            return FileDownload.RelayUrl(m.ThumbnailUrl);
        }

        // 이미지(장식·배경)는 별도 썸네일이 없어도 원본 자체가 그림이다.
        if (IsImageType && !string.IsNullOrWhiteSpace(m.Url))
        {
            return FileDownload.RelayUrl(m.Url);
        }

        return null;
    }

    // ── 재생 · 변환 상태 ────────────────────────────────────

    private void Preview(MediaSource m)
    {
        _preview = m;
        _previewing = true;
    }

    /// <summary>무엇을 틀 것인가. 변환본이 있으면 그것을 먼저 준다 — 원본이 브라우저가 못 여는 형식이라 변환본이 있는 것이다.</summary>
    private static string PlayUrl(MediaSource m) =>
        m.HasWebm && !string.IsNullOrWhiteSpace(m.WebmUrl) ? m.WebmUrl
        : !string.IsNullOrWhiteSpace(m.AacUrl) ? m.AacUrl
        : m.Url;

    private static string StatusLabel(string? status) => status switch
    {
        "COMPLETED" => "완료",
        "PROCESSING" => "변환 중",
        "READY" => "준비",
        "FAILED" => "실패",
        null or "" => "-",
        _ => status,
    };

    private static string StatusClass(string? status) => status switch
    {
        "COMPLETED" => "jsini-badge--on",
        "FAILED" => "jsini-badge--off",
        _ => string.Empty,
    };

    /// <summary>마우스를 올렸을 때 나오는 사정. 실패한 것에는 실행 명령까지 담는다 — ffmpeg 이 무엇을 하다 죽었는지는 그 줄을 봐야 안다.</summary>
    private static string? StatusDetail(MediaSource m)
    {
        if (!string.Equals(m.Status, "FAILED", StringComparison.Ordinal))
        {
            return m.ConversionCompletedAt is { } done ? $"{done:yyyy-MM-dd HH:mm} 완료" : null;
        }

        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(m.ErrorMessage))
        {
            lines.Add(m.ErrorMessage);
        }

        if (!string.IsNullOrWhiteSpace(m.ConversionCommand))
        {
            lines.Add($"명령: {m.ConversionCommand}");
        }

        if (m.ConversionStartedAt is { } started)
        {
            lines.Add($"시작: {started:yyyy-MM-dd HH:mm}");
        }

        return lines.Count == 0 ? "변환에 실패했습니다." : string.Join('\n', lines);
    }

    /// <summary>바이트를 사람이 읽는 단위로. 1MB 미만은 KB 로 둔다.</summary>
    private static string FormatSize(long? bytes)
    {
        if (bytes is null or 0)
        {
            return "-";
        }

        var mb = bytes.Value / 1024d / 1024d;
        return mb >= 1 ? $"{mb:0.0} MB" : $"{Math.Round(bytes.Value / 1024d)} KB";
    }

    /// <summary>변환 재처리. 성공하면 목록을 다시 읽는다 — 변환은 비동기라 바로 안 바뀌어도 반응이 있어야 두 번 누르지 않는다.</summary>
    private async Task RetryAsync(string id, string kind)
    {
        var run = kind switch
        {
            "thumbnail" => Api.RetryThumbnailAsync(id),
            "webm" => Api.RetryWebmAsync(id),
            _ => Api.RetryAudioAsync(id),
        };

        if (await RunAsync(() => run, "재처리를 걸었습니다. 잠시 뒤 반영됩니다.", "재처리를 걸지 못했습니다"))
        {
            await ReloadAsync();
        }
    }
}
