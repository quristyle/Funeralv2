using System.Text.Json;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceDetailPanel
{
    /// <summary>권한을 따지는 화면 경로. 상세 화면 주소(/funeral/building/device/{id})는 권한표에 없어, 비워 두면 「지금 화면」으로 따져 저장 단추가 통째로 사라진다.</summary>
    internal const string MenuPath = "/funeral/building/device";

    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>보여 줄 장비. 이 값이 바뀌면 다시 읽는다.</summary>
    [Parameter, EditorRequired] public string DeviceId { get; set; } = string.Empty;

    /// <summary>부르는 쪽이 이미 들고 있는 줄. 읽는 동안 머리줄을 세우고, 상세 조회가 빈손일 때의 바탕이 된다.</summary>
    [Parameter] public Device? Device { get; set; }

    /// <summary>머리줄 단추 왼쪽에 덧붙일 것. 목록 화면이 「새 탭으로 보기」를 여기에 둔다.</summary>
    [Parameter] public RenderFragment? HeaderActions { get; set; }

    /// <summary>기기 정보를 저장했다. 목록이 이 신호로 줄(이름 · 호실 · IP)을 맞춘다.</summary>
    [Parameter] public EventCallback OnDeviceSaved { get; set; }

    /// <summary>속성 묶음 하나. <c>Relevant</c> 는 이 장비 유형이 쓰는 묶음인가.</summary>
    private sealed record AttributeSection(string Key, string Label, bool Relevant);

    private sealed record Option(string Code, string Name);

    /// <summary>묶음별로 어느 장비 유형이 쓰는가. 비우면 모든 유형이 쓴다. 배경 이미지는 영정사진 장비도 쓰므로 media 묶음에 유형이 둘이다.</summary>
    private static readonly (string Key, string Label, string[] Types)[] SectionDefs =
    [
        ("layout", "화면 배치", []),
        ("memorial", "영정사진 · 추모", ["FUNERAL_PORTRAIT"]),
        ("media", "사진 · 영상 · 음악", ["MULTIMEDIA", "FUNERAL_PORTRAIT", "DID"]),
        ("floorGuide", "층별 안내판", ["ROOM_GUIDE"]),
        ("kiosk", "입구 정보 · 키오스크", ["KIOSK", "ENTRANCE_GUIDE"]),
        ("remark", "비고", []),
    ];

    private static readonly Option[] Orientations =
    [
        new("LANDSCAPE", "가로"),
        new("PORTRAIT", "세로"),
    ];

    private static readonly Option[] Alignments =
    [
        new("HORIZONTAL", "가로"),
        new("VERTICAL", "세로"),
    ];

    private static readonly Option[] PhotoEffects =
    [
        new("FADE", "페이드"),
        new("SLIDE", "슬라이드"),
        new("NONE", "없음"),
    ];

    private static readonly Option[] VerticalAligns =
    [
        new("TOP", "위"),
        new("CENTER", "가운데"),
        new("BOTTOM", "아래"),
    ];

    private static readonly Option[] HorizontalAligns =
    [
        new("LEFT", "왼쪽"),
        new("CENTER", "가운데"),
        new("RIGHT", "오른쪽"),
    ];

    private static readonly Dictionary<string, string> TypeNames = new(StringComparer.Ordinal)
    {
        ["FUNERAL_PORTRAIT"] = "영정사진",
        ["MULTIMEDIA"] = "멀티미디어",
        ["ROOM_GUIDE"] = "층별 안내",
        ["ENTRANCE_GUIDE"] = "입구 안내",
        ["KIOSK"] = "키오스크",
        ["DID"] = "DID",
    };

    // 탭 차례. 머리줄의 저장·되돌리기가 이 값으로 갈린다.
    private const int TabInfo = 0;
    private const int TabDisplay = 1;
    private const int TabEdit = 3;
    private const int TabDeceased = 4;

    private DeviceScreenEditor? _screenEditor;
    private DeviceDeceasedPanel? _deceasedPanel;

    private int _tab = TabInfo;
    private bool _isEditDirty;
    private int _editorSyncVersion;
    private int _legacySyncVersion;
    private int _deceasedSyncVersion;

    /// <summary>읽어 온 장비. 고치는 값은 여기 두지 않는다 — 치는 대로 머리줄 글자가 바뀌고 되돌릴 기준도 사라진다.</summary>
    private Device? _device;

    /// <summary>어느 장비를 읽어 두었나. 같은 값이면 다시 읽지 않는다 — 목록이 줄 객체를 갈아 끼울 때마다 세 요청이 또 나간다.</summary>
    private string? _loadedFor;

    private bool _notFound;

    /// <summary>「기기 정보」 탭이 고치는 복사본과, 열 때 서버에 있던 값.</summary>
    private Device? _form;
    private Device? _formOriginal;

    private DeviceAttribute? _attribute;
    private bool _isNewAttribute;

    /// <summary>화면 표시 설정을 읽었을 때의 모습. 칸이 마흔 개가 넘어 하나씩 견주지 않고 직렬화한 글자로 견준다.</summary>
    private string? _attributeSnapshot;

    private IReadOnlyList<MediaPick> _videos = [];
    private IReadOnlyList<MediaSource> _videoSources = [];
    private IReadOnlyList<MediaPick> _audios = [];
    private IReadOnlyList<MediaSource> _backgrounds = [];

    /// <summary>
    /// 영상·음악 고르개의 한 줄. 닫힌 칸은 약칭을, 펼친 목록은 약칭과 이름을 함께 보인다.
    /// 약칭이 빈 자료가 빈 칸으로 닫히지 않게 <see cref="Label"/> 이 이름으로 대신한다
    /// (DevExpress 의 EditFormat 은 칸 값을 그대로 넣을 뿐 대신할 값을 고르지 못한다).
    /// </summary>
    internal sealed record MediaPick(string Id, string Label, string Name)
    {
        public static MediaPick From(MediaSource m) =>
            new(m.Id, string.IsNullOrWhiteSpace(m.ShortName) ? m.Name : m.ShortName.Trim(), m.Name);
    }

    /// <summary>저장하지 않은 것이 있는가. 부르는 쪽이 다른 장비로 옮기기 전에 묻는 데 쓴다.</summary>
    public bool IsDirty => IsInfoDirty || IsAttributeDirty || _isEditDirty;

    /// <summary>저장하지 않은 탭 이름을 가운뎃점으로 이은 것. 없으면 빈 글자.</summary>
    public string DirtyWhere
    {
        get
        {
            var parts = new List<string>(3);
            if (IsInfoDirty) parts.Add("기기 정보");
            if (IsAttributeDirty) parts.Add("화면 표시");
            if (_isEditDirty) parts.Add("편집");

            return string.Join("·", parts);
        }
    }

    /// <summary>「기기 정보」 탭을 연다. 목록의 「수정」이 부른다.</summary>
    public void ShowInfoTab()
    {
        _tab = TabInfo;
        StateHasChanged();
    }

    private bool IsInfoDirty =>
        _form is not null && _formOriginal is not null && !DeviceInfoForm.Same(_form, _formOriginal);

    private bool IsAttributeDirty =>
        _attribute is not null && _attributeSnapshot is not null
        && !string.Equals(JsonSerializer.Serialize(_attribute), _attributeSnapshot, StringComparison.Ordinal);

    protected override Task OnParametersSetAsync()
    {
        if (string.Equals(_loadedFor, DeviceId, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        return OpenAsync(DeviceId);
    }

    /// <summary>장비의 정보와 화면 표시 설정을 읽는다. 탭은 옮기지 않는다 — 여러 기기의 같은 설정을 차례로 볼 때 매번 탭을 다시 누르지 않게.
    /// 자료 목록은 처음 한 번만 읽는다 — 기기를 바꿀 때마다 읽으면 같은 세 요청이 계속 나간다.</summary>
    private Task OpenAsync(string deviceId)
    {
        Clear();
        _loadedFor = deviceId;

        if (string.IsNullOrWhiteSpace(deviceId))
        {
            _notFound = true;
            return Task.CompletedTask;
        }

        // 읽는 동안에도 머리줄이 서도록 부르는 쪽이 준 줄을 먼저 올린다.
        _device = Device is { } known && string.Equals(known.Id, deviceId, StringComparison.Ordinal)
            ? known
            : null;

        return LoadAsync(async () =>
        {
            if (_videos.Count == 0 && _audios.Count == 0 && _backgrounds.Count == 0)
            {
                var videos = Api.GetMediaSourcesAsync("VIDEO");
                var audios = Api.GetMediaSourcesAsync("AUDIO");
                var backgrounds = Api.GetMediaSourcesAsync("BACKGROUND");

                await Task.WhenAll(videos, audios, backgrounds);

                _videoSources = videos.Result;
                _videos = [.. videos.Result.Select(MediaPick.From)];
                _audios = [.. audios.Result.Select(MediaPick.From)];
                _backgrounds = backgrounds.Result;
            }

            // 목록 줄에는 없는 칸이 있을 수 있어 한 건을 따로 읽는다(등록·수정 창이 하던 그대로).
            var detail = Api.GetDeviceAsync(deviceId);
            var saved = Api.GetDeviceAttributeAsync(deviceId);

            await Task.WhenAll(detail, saved);

            // 읽는 사이 다른 장비로 옮겼으면 늦게 온 값을 버린다.
            if (!string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
            {
                return 1;
            }

            if (detail.Result is null && _device is null)
            {
                _notFound = true;
                return 1;
            }

            _device = detail.Result ?? _device!;
            SetInfo(_device);
            SetAttribute(saved.Result, deviceId);

            return 1;
        }, "설정을 읽지 못했습니다.", "설정을 읽지 못했습니다");
    }

    private void SetInfo(Device source)
    {
        _form = DeviceInfoForm.Copy(source);
        _formOriginal = DeviceInfoForm.Copy(source);
    }

    /// <summary>한 번도 설정하지 않은 기기는 속성 행이 없다. 기본값을 채운 새 속성을 보여 준다.</summary>
    private void SetAttribute(DeviceAttribute? saved, string deviceId)
    {
        _isNewAttribute = saved is null;
        _attribute = saved ?? Defaults(deviceId);
        _attributeSnapshot = JsonSerializer.Serialize(_attribute);
    }

    private void Clear()
    {
        _device = null;
        _notFound = false;
        _form = null;
        _formOriginal = null;
        _attribute = null;
        _attributeSnapshot = null;
        _isEditDirty = false;
    }

    // ── 기기 정보 ─────────────────────────────────────────

    /// <summary>등록·수정 창이 하던 수정 저장 그대로다(같은 검증 · 같은 API). 저장 뒤 부르는 쪽에 알려 목록 줄(이름 · 호실 · IP)을 맞추게 한다.</summary>
    private async Task SaveInfoAsync()
    {
        if (_form is null || _device is null)
        {
            return;
        }

        if (DeviceInfoForm.Validate(_form, isNew: false) is { } problem)
        {
            Say(problem, NoticeTone.Warning);
            return;
        }

        var id = _device.Id;
        var form = _form;

        var saved = await RunAsync(
            () => Api.UpdateDeviceAsync(id, form),
            "저장했습니다.",
            "저장하지 못했습니다");

        if (!saved)
        {
            return;
        }

        await LoadAsync(async () =>
        {
            var detail = await Api.GetDeviceAsync(id);

            if (!string.Equals(_loadedFor, id, StringComparison.Ordinal))
            {
                return 1;
            }

            _device = detail ?? form;
            SetInfo(_device);

            // 호실 배정이 바뀌었을 수 있으므로 「고인」 탭도 새 호실 기준으로 맞춘다.
            _deceasedSyncVersion++;

            return 1;
        }, string.Empty, "기기 자료를 읽지 못했습니다");

        await OnDeviceSaved.InvokeAsync();
    }

    private void RevertInfo()
    {
        if (_formOriginal is not null)
        {
            _form = DeviceInfoForm.Copy(_formOriginal);
        }
    }

    // ── 화면 표시 설정 ──────────────────────────────────────

    /// <summary>서버 값으로 다시 읽는다. 「기기 정보」 탭에서 고치던 것은 건드리지 않는다.</summary>
    private Task RevertAttributeAsync()
    {
        if (_device is not { } device)
        {
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            var saved = await Api.GetDeviceAttributeAsync(device.Id);

            if (string.Equals(_loadedFor, device.Id, StringComparison.Ordinal))
            {
                SetAttribute(saved, device.Id);
            }

            return 1;
        }, "설정을 읽지 못했습니다.", "설정을 읽지 못했습니다");
    }

    private static DeviceAttribute Defaults(string deviceId) => new()
    {
        DeviceId = deviceId,
        DisplayOrientation = "LANDSCAPE",
        PortraitOrientation = "HORIZONTAL",
        VideoOrientation = "HORIZONTAL",
        BackgroundOrientation = "HORIZONTAL",
        ContentIntervalSec = 10,
        ScreensaverTimeoutSec = 300,
        MemorialPhotoEffect = "FADE",
        PhotoVerticalAlignment = "TOP",
        PhotoHorizontalAlignment = "CENTER",
        IsDeceasedNameVisible = true,
        IsMediaLoop = true,
        FloorGuideRefreshSec = 60,
        MusicVolume = 50,
    };

    private async Task SaveAttributeAsync()
    {
        if (_attribute is null)
        {
            return;
        }

        var saved = await RunAsync(
            () => Api.UpsertDeviceAttributeAsync(_attribute),
            "저장했습니다. 플레이어가 다음 갱신 때 반영합니다.",
            "설정을 저장하지 못했습니다");

        if (saved)
        {
            await RevertAttributeAsync();
        }
    }

    // ── 화면 편집(장식·문구 배치) ──────────────────────────

    private void OnEditDirtyChanged(bool dirty) => _isEditDirty = dirty;

    private Task SaveEditAsync() => _screenEditor?.SaveAsync() ?? Task.CompletedTask;

    private Task RevertEditAsync() => _screenEditor?.RevertAsync() ?? Task.CompletedTask;

    private void OnEditSaved() => _legacySyncVersion++;

    private void OnLegacyDecorationSaved() => _editorSyncVersion++;

    private Task RefreshDeceasedAsync() => _deceasedPanel?.RefreshAsync() ?? Task.CompletedTask;

    // ── 자료를 고르면 켜고, 지우면 끈다 ─────────────────────
    // 「켬」 스위치와 「무엇을」이 따로 놀면 켜 둔 채 빈 화면이 나온다.

    private void PickVideo(string? id)
    {
        _attribute!.VideoId = id;
        _attribute.IsVideoEnabled = !string.IsNullOrEmpty(id);
    }

    private void PickMusic(string? id)
    {
        _attribute!.MusicId = id;
        _attribute.IsMusicEnabled = !string.IsNullOrEmpty(id);
    }

    private void PickBackground(string? id)
    {
        _attribute!.BackgroundImageId = id;
        _attribute.IsBackgroundImageEnabled = !string.IsNullOrEmpty(id);
    }

    /// <summary>유형에 해당하는 묶음이 앞, 무관한 묶음이 뒤.</summary>
    private static List<AttributeSection> Sections(string? deviceType)
    {
        var relevant = new List<AttributeSection>();
        var others = new List<AttributeSection>();

        foreach (var (key, label, types) in SectionDefs)
        {
            var hit = types.Length == 0 || types.Contains(deviceType ?? string.Empty, StringComparer.Ordinal);
            (hit ? relevant : others).Add(new AttributeSection(key, label, hit));
        }

        return [.. relevant, .. others];
    }

    /// <summary>장비 유형 코드를 사람이 읽는 말로. 목록 화면도 이것을 쓴다.</summary>
    internal static string TypeName(string? code) =>
        code is not null && TypeNames.TryGetValue(code, out var name) ? name : code ?? string.Empty;
}
