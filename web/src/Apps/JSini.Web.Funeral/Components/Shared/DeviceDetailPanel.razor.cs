using System.Text.Json;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceDetailPanel : IDisposable
{
    /// <summary>권한을 따지는 화면 경로. 상세 화면 주소(/funeral/building/device/{id})는 권한표에 없어, 비워 두면 「지금 화면」으로 따져 저장 단추가 통째로 사라진다.</summary>
    internal const string MenuPath = "/funeral/building/device";

    [Inject] private FuneralApi Api { get; set; } = default!;

    [Inject] private DeviceStatusRelay StatusRelay { get; set; } = default!;

    /// <summary>보여 줄 장비. 이 값이 바뀌면 다시 읽는다.</summary>
    [Parameter, EditorRequired] public string DeviceId { get; set; } = string.Empty;

    /// <summary>부르는 쪽이 이미 들고 있는 줄. 읽는 동안 머리줄을 세우고, 상세 조회가 빈손일 때의 바탕이 된다.</summary>
    [Parameter] public Device? Device { get; set; }

    /// <summary>머리줄 단추 왼쪽에 덧붙일 것. 목록 화면이 「새 탭으로 보기」를 여기에 둔다.</summary>
    [Parameter] public RenderFragment? HeaderActions { get; set; }

    /// <summary>기기 정보를 저장했다. 목록이 이 신호로 줄(이름 · 호실 · IP)을 맞춘다.</summary>
    [Parameter] public EventCallback OnDeviceSaved { get; set; }

    /// <summary>장비를 읽었다(못 찾았으면 <c>null</c>). 상세 화면이 이 이름으로 탭과 제목을 짓는다.</summary>
    [Parameter] public EventCallback<Device?> OnLoaded { get; set; }

    /// <summary>속성 묶음 하나. <c>Relevant</c> 는 이 장비 유형이 쓰는 묶음인가. <c>TabLabel</c> 은 바깥 탭 줄에 서는 짧은 이름이다.</summary>
    private sealed record AttributeSection(string Key, string Label, string TabLabel, bool Relevant);

    private sealed record Option(string Code, string Name);

    /// <summary>묶음 하나와 그것을 쓰는 장비 유형들. <c>Types</c> 가 비면 모든 유형이 쓰는 공통 묶음이다.</summary>
    private sealed record SectionDef(string Key, string Label, string TabLabel, string[] Types);

    /// <summary>묶음별로 어느 장비 유형이 쓰는가. 배경 이미지는 영정사진 장비도 쓰므로 media 묶음에 유형이 둘이다.</summary>
    private static readonly SectionDef[] SectionDefs =
    [
        new("layout", "화면 배치", "화면 배치", []),
        new("memorial", "영정사진 · 추모", "영정사진", ["FUNERAL_PORTRAIT"]),
        new("media", "사진 · 영상 · 음악", "미디어", ["MULTIMEDIA", "FUNERAL_PORTRAIT"]),
        new("floorGuide", "층별 안내판", "층별 안내", ["ROOM_GUIDE"]),
        new("kiosk", "입구 정보 · 키오스크", "입구 안내", ["KIOSK", "ENTRANCE_GUIDE"]),
        new("remark", "비고", "비고", []),
    ];

    // 여백은 화면에 대한 % 라 위아래(좌우)를 합쳐 100 을 넘으면 그릴 자리가 없다. 한쪽 50 이 바닥까지다.
    private const int PaddingMax = 50;

    // 막대 폭에 3600 초를 담으면 한 칸이 수십 초라 못 맞춘다. 넘는 값은 손대기 전까지 DB 에 그대로 남는다.
    private const int ContentIntervalMax = 120;

    // 화면 방향 스위치: 켜짐이 세로(PORTRAIT)다. 값이 비었거나 낯설면 가로로 본다.
    private static bool IsPortrait(string? orientation) => string.Equals(orientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);

    private static string ToDisplayOrientation(bool portrait) => portrait ? "PORTRAIT" : "LANDSCAPE";

    private static string DisplayOrientationText(string? orientation) => IsPortrait(orientation) ? "세로" : "가로";

    // 세로 배치·영상·배경 방향 스위치: 켜짐이 세로(VERTICAL)다. 값이 비었거나 낯설면 가로로 본다.
    private static bool IsVertical(string? alignment) => string.Equals(alignment, "VERTICAL", StringComparison.OrdinalIgnoreCase);

    private static string ToAlignment(bool vertical) => vertical ? "VERTICAL" : "HORIZONTAL";

    private static string OrientationText(string? alignment) => IsVertical(alignment) ? "세로" : "가로";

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

    /// <summary>장비 유형 한 줄. 머리줄 고르개와 등록 창이 같은 목록을 쓴다.</summary>
    internal sealed record TypeOption(string Code, string Name);

    /// <summary>장비 유형 전부. 고르개의 차례도 이름표도 이 한 벌에서 나온다.</summary>
    internal static readonly TypeOption[] TypeOptions =
    [
        new("FUNERAL_PORTRAIT", "영정사진"),
        new("MULTIMEDIA", "멀티미디어"),
        new("ROOM_GUIDE", "층별 안내"),
        new("ENTRANCE_GUIDE", "입구 안내"),
        new("KIOSK", "키오스크"),
    ];

    private static readonly Dictionary<string, string> TypeNames =
        TypeOptions.ToDictionary(t => t.Code, t => t.Name, StringComparer.Ordinal);

    /// <summary>즉시 저장이 지금 어디까지 왔는가. 머리줄에 한마디로 선다. 탭 안의 부품도 같은 상태로 보고한다.</summary>
    public enum SaveState { None, Saving, Saved, Failed }

    // 탭은 차례가 아니라 열쇠로 가린다 — 화면 표시 묶음 탭의 수가 기기 종류마다 달라 뒤 탭들의 차례가 움직인다.
    // 머리줄의 저장 단추가 이 열쇠로 갈린다. 묶음 탭의 열쇠는 묶음 열쇠(layout · memorial …) 그대로다.
    private const string TabInfo = "info";
    private const string TabBehavior = "behavior";
    private const string TabDecor = "decor";
    private const string TabEdit = "edit";
    private const string TabDeceased = "deceased";
    private const string TabOther = "other";

    /// <summary>탭이 없어 혼자 서지 않고 앞 묶음 탭의 끝에 붙는 묶음과 그 자리. 비고 한 칸으로 탭을 세우지 않는다.</summary>
    private static readonly Dictionary<string, string> TailOf = new(StringComparer.Ordinal) { ["remark"] = "layout" };

    private DeviceScreenEditor? _screenEditor;
    private DeviceDeceasedPanel? _deceasedPanel;

    private string _tabKey = TabInfo;
    private bool _isEditDirty;
    private int _editorSyncVersion;
    private int _legacySyncVersion;
    private int _deceasedSyncVersion;

    /// <summary>지금 이 기기의 호실에 모셔진 고인의 성함. 「고인」 탭이 읽어 올려 준다.</summary>
    private string? _deceasedName;

    /// <summary>읽어 온 장비. 고치는 값은 여기 두지 않는다 — 치는 대로 머리줄 글자가 바뀌고 되돌릴 기준도 사라진다.</summary>
    private Device? _device;

    /// <summary>장비 상태 방송 구독. 판이 사라질 때 놓는다 — 안 놓으면 죽은 회로가 구독 목록에 남는다.</summary>
    private IDisposable? _statusWatch;

    /// <summary>어느 장비를 읽어 두었나. 같은 값이면 다시 읽지 않는다 — 목록이 줄 객체를 갈아 끼울 때마다 세 요청이 또 나간다.</summary>
    private string? _loadedFor;

    private bool _notFound;

    /// <summary>장비가 속한 건물에 배정되지 않아 서버가 거절했다.</summary>
    private bool _forbidden;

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

    /// <summary>머리줄에서 이름 옆에 옅게 붙는 한마디. 어느 탭에서든 즉시 저장 상태를 여기서 말한다.</summary>
    private SaveState _saveState;
    private bool _infoSaving;
    private bool _infoSaveQueued;
    private bool _attributeSaving;
    private bool _attributeSaveQueued;

    /// <summary>수정 권한. 상세 화면 주소는 권한표에 없어 목록 화면 경로로 따진다.</summary>
    private bool CanUpdate => Permissions.Can(MenuPath, MenuAction.Update);

    /// <summary>머리줄에 보일 즉시 저장 상태. 성공은 조용히 여기서만 말하고, 실패는 토스트로도 알린다 — 칸마다 토스트를 띄우면 건물·층·호실을 고르는 동안 세 번 뜬다.</summary>
    private string? SaveNote => _saveState switch
    {
        SaveState.Saving => "저장 중 …",
        SaveState.Saved => "저장됨",
        SaveState.Failed => "저장 안 됨",
        _ => null,
    };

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
        _tabKey = TabInfo;
        StateHasChanged();
    }

    private bool IsInfoDirty =>
        _form is not null && _formOriginal is not null && !DeviceInfoForm.Same(_form, _formOriginal);

    private bool IsAttributeDirty =>
        _attribute is not null && _attributeSnapshot is not null
        && !string.Equals(AttributeSnapshot(_attribute), _attributeSnapshot, StringComparison.Ordinal);

    protected override void OnInitialized() => _statusWatch = StatusRelay.Subscribe(OnStatusChanged);

    public void Dispose() => _statusWatch?.Dispose();

    /// <summary>장비가 붙거나 떨어졌다. 다시 읽지 않는다 — 바뀐 것은 상태 한 칸이라 들고 있는 줄의 그 칸만 고친다.
    /// 허브 스레드에서 불린다 — <c>InvokeAsync</c> 로 회로에 넘겨야 한다.</summary>
    private void OnStatusChanged(string deviceCode, string status)
    {
        if (_device is not { } device
            || !string.Equals(device.Code, deviceCode, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        device.Status = status;

        if (string.Equals(status, "ONLINE", StringComparison.OrdinalIgnoreCase))
        {
            // 서버의 최근 연결 시각은 UTC 다. 여기서도 UTC 로 적는다(docs/utc-time.md).
            device.LastSeenAt = AppTime.UtcNow;
        }

        _ = InvokeAsync(StateHasChanged);
    }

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
            return OnLoaded.InvokeAsync(null);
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

            try
            {
                await Task.WhenAll(detail, saved);
            }
            catch (ApiException) when (detail.Exception?.InnerException is ApiException { IsForbidden: true })
            {
                // 배정되지 않은 건물의 장비다. 실패 토스트가 아니라 판으로 말한다 — 목록이 미리 깔아 준 줄도 걷는다.
                if (string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
                {
                    _device = null;
                    _forbidden = true;
                    await OnLoaded.InvokeAsync(null);
                }

                return 1;
            }

            // 읽는 사이 다른 장비로 옮겼으면 늦게 온 값을 버린다.
            if (!string.Equals(_loadedFor, deviceId, StringComparison.Ordinal))
            {
                return 1;
            }

            if (detail.Result is null && _device is null)
            {
                _notFound = true;
                await OnLoaded.InvokeAsync(null);
                return 1;
            }

            _device = detail.Result ?? _device!;
            SetInfo(_device);
            SetAttribute(saved.Result, deviceId);

            await OnLoaded.InvokeAsync(_device);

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
        _attributeSnapshot = AttributeSnapshot(_attribute);
    }

    /// <summary>화면 표시 설정 비교용 스냅샷. 서버가 채우는 Id 와 null/빈 글자 차이를 없애 포커스 이동만으로 불필요한 저장이 나가지 않게 한다.</summary>
    private static string AttributeSnapshot(DeviceAttribute attr)
    {
        var copy = CloneAttribute(attr);
        copy.Id = string.Empty;
        copy.EntranceGreeting ??= string.Empty;
        copy.Remark ??= string.Empty;
        return JsonSerializer.Serialize(copy);
    }

    private static DeviceAttribute CloneAttribute(DeviceAttribute attr) =>
        JsonSerializer.Deserialize<DeviceAttribute>(JsonSerializer.Serialize(attr))!;

    private void Clear()
    {
        _device = null;
        _saveState = SaveState.None;
        _infoSaveQueued = false;
        _attributeSaveQueued = false;
        _notFound = false;
        _forbidden = false;
        _form = null;
        _formOriginal = null;
        _attribute = null;
        _attributeSnapshot = null;
        _isEditDirty = false;
        _deceasedName = null;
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

        _saveState = SaveState.Saved;

        await LoadAsync(
            () => RefreshInfoAsync(id, form, keepForm: false, syncDeceased: true),
            string.Empty,
            "기기 자료를 읽지 못했습니다");

        await OnDeviceSaved.InvokeAsync();
    }

    /// <summary>칸 하나가 확정됐다(글칸은 포커스가 빠질 때). 그 자리에서 보낸다 — 저장 단추를 거치지 않는다.
    /// 막힌 값이거나 보내기에 실패해도 고친 값은 그대로 둔다. 되돌리면 방금 친 것이 말없이 사라지고, 탭 이름의 <c>*</c> 가 아직 안 들어갔음을 말해 준다.</summary>
    private async Task CommitInfoAsync()
    {
        if (!CanUpdate || _form is null || _device is null || !IsInfoDirty)
        {
            return;
        }

        if (_infoSaving)
        {
            _infoSaveQueued = true;
            return;
        }

        _infoSaving = true;
        try
        {
            do
            {
                _infoSaveQueued = false;

                if (_form is null || _device is null || !IsInfoDirty)
                {
                    break;
                }

                if (DeviceInfoForm.Validate(_form, isNew: false) is { } problem)
                {
                    _saveState = SaveState.Failed;
                    Say(problem, NoticeTone.Warning);
                    break;
                }

                var id = _device.Id;
                var form = DeviceInfoForm.Copy(_form);
                var movedRoom = !string.Equals(_device.RoomId, form.RoomId, StringComparison.Ordinal);

                _saveState = SaveState.Saving;
                StateHasChanged();

                try
                {
                    await Api.UpdateDeviceAsync(id, form);
                }
                catch (ApiException ex)
                {
                    if (string.Equals(_loadedFor, id, StringComparison.Ordinal))
                    {
                        _saveState = SaveState.Failed;
                    }

                    Say($"저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                    break;
                }

                if (string.Equals(_loadedFor, id, StringComparison.Ordinal))
                {
                    _saveState = SaveState.Saved;
                }

                await RefreshInfoAsync(id, form, keepForm: true, syncDeceased: movedRoom);

                await OnDeviceSaved.InvokeAsync();
            }
            while (_infoSaveQueued);
        }
        finally
        {
            _infoSaving = false;
        }
    }

    /// <summary>저장한 뒤 서버 값으로 다시 맞춘다. 되돌릴 기준(_formOriginal)이 여기서 갱신되므로 이것을 건너뛰면 저장한 뒤에도 탭 이름에 <c>*</c> 가 남는다.
    /// <paramref name="keepForm"/> 은 고치고 있는 복사본을 그대로 두라는 뜻이다 — 즉시 저장이 그것을 갈아 끼우면,
    /// 한 칸에서 포커스가 빠진 뒤 다음 칸에 치고 있던 글자가 서버 값으로 덮여 말없이 사라진다.</summary>
    private async Task<int> RefreshInfoAsync(string id, Device form, bool keepForm, bool syncDeceased)
    {
        var detail = await Api.GetDeviceAsync(id);

        if (!string.Equals(_loadedFor, id, StringComparison.Ordinal))
        {
            return 1;
        }

        _device = detail ?? form;

        if (keepForm)
        {
            _formOriginal = DeviceInfoForm.Copy(_device);
        }
        else
        {
            SetInfo(_device);
        }

        if (syncDeceased)
        {
            // 호실 배정이 바뀌었으므로 「고인」 탭도 새 호실 기준으로 맞춘다.
            _deceasedSyncVersion++;
        }

        // 이름을 고쳤을 수 있다 — 상세 화면의 탭 이름이 따라오게 알린다.
        await OnLoaded.InvokeAsync(_device);

        return 1;
    }

    /// <summary>머리줄의 종류 고르개. 탭 밖이라 어느 탭에서든 바꿀 수 있고, 화면 표시 묶음 탭의 갈림이 이 값으로 정해진다.</summary>
    private Task PickTypeAsync(string? code)
    {
        if (_form is null)
        {
            return Task.CompletedTask;
        }

        _form.DeviceType = code ?? string.Empty;

        return CommitInfoAsync();
    }

    // ── 화면 표시 설정 ──────────────────────────────────────

    /// <summary>화면 표시 설정을 서버 값으로 다시 읽는다. 저장 직후 쓴다 — 「기기 정보」 탭에서 고치던 것은 건드리지 않는다.</summary>
    private Task ReloadAttributeAsync()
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
        PhotoVerticalAlignment = "CENTER",
        PhotoHorizontalAlignment = "CENTER",
        IsDeceasedNameVisible = true,
        IsMemorialPhotoKeepAspectRatio = true,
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
            _saveState = SaveState.Saved;
            await ReloadAttributeAsync();
        }
    }

    /// <summary>화면 표시 칸 하나를 고치고 그 자리에서 저장한다. 체크박스·고르개는 누른 즉시, 글칸은 포커스가 빠질 때다.</summary>
    private Task SetAttributeAsync(Action<DeviceAttribute> assign)
    {
        if (!CanUpdate || _attribute is null)
        {
            return Task.CompletedTask;
        }

        assign(_attribute);
        return CommitAttributeAsync();
    }

    /// <summary>화면 표시 설정을 저장 단추 없이 즉시 보낸다. 연속 변경은 직렬로 묶어 앞선 요청이 뒤의 값을 덮지 않게 하고,
    /// 저장 뒤에도 현재 편집 객체는 갈아 끼우지 않는다.</summary>
    private async Task CommitAttributeAsync()
    {
        if (!CanUpdate || _attribute is null || _device is null || !IsAttributeDirty)
        {
            return;
        }

        if (_attributeSaving)
        {
            _attributeSaveQueued = true;
            return;
        }

        _attributeSaving = true;
        try
        {
            do
            {
                _attributeSaveQueued = false;

                if (_attribute is null || _device is null || !IsAttributeDirty)
                {
                    break;
                }

                var id = _device.Id;
                var payload = CloneAttribute(_attribute);
                payload.DeviceId = id;
                var sentSnapshot = AttributeSnapshot(payload);

                _saveState = SaveState.Saving;
                StateHasChanged();

                DeviceAttribute? saved;
                try
                {
                    saved = await Api.UpsertDeviceAttributeAsync(payload);
                }
                catch (ApiException ex)
                {
                    if (string.Equals(_loadedFor, id, StringComparison.Ordinal))
                    {
                        _saveState = SaveState.Failed;
                    }

                    Say($"설정을 저장하지 못했습니다 — {ex.Message}", NoticeTone.Error);
                    break;
                }

                if (!string.Equals(_loadedFor, id, StringComparison.Ordinal))
                {
                    continue;
                }

                if (_attribute is not null && saved is not null && string.IsNullOrEmpty(_attribute.Id))
                {
                    _attribute.Id = saved.Id;
                }

                _isNewAttribute = false;
                _attributeSnapshot = sentSnapshot;

                if (!_attributeSaveQueued)
                {
                    _saveState = SaveState.Saved;
                }
            }
            while (_attributeSaveQueued);
        }
        finally
        {
            _attributeSaving = false;
        }
    }

    // ── 화면 편집(장식·문구 배치) ──────────────────────────

    private void OnChildSaveStateChanged(SaveState state) => _saveState = state;

    private void OnEditDirtyChanged(bool dirty) => _isEditDirty = dirty;

    private Task SaveEditAsync() => _screenEditor?.SaveAsync() ?? Task.CompletedTask;

    private void OnEditSaved() => _legacySyncVersion++;

    private void OnLegacyDecorationSaved() => _editorSyncVersion++;

    private Task RefreshDeceasedAsync() => _deceasedPanel?.RefreshAsync() ?? Task.CompletedTask;

    /// <summary>「고인」 탭이 읽은 성함을 받는다. 기기를 바꾸거나 호실 배정이 바뀌면 그 탭이 다시 읽고 이 길로 알려 온다.</summary>
    /// <remarks>EventCallback 이라 받는 쪽은 저절로 다시 그려진다 — StateHasChanged 를 따로 부르지 않는다.</remarks>
    private void OnDeceasedChanged(string? name) => _deceasedName = name;

    /// <summary>「고인」 탭 이름. 호실 하나에 모셔지는 고인은 한 분이라(FuneralStatus.DeceasedId 가 한 칸이다) 성함도 하나다.
    /// 긴 이름은 줄인다 — 탭 다섯이 이미 한 줄을 거의 채워, 그대로 붙이면 좁은 화면에서 뒤쪽 탭이 밀려 감춰진다.</summary>
    private string DeceasedTabText =>
        string.IsNullOrWhiteSpace(_deceasedName) ? "고인" : $"고인 - {Shorten(_deceasedName, 6)}";

    /// <summary>글자 수로 자르고 말줄임표를 붙인다. 한국 성함은 두세 자라 그대로 남고 긴 이름만 잘린다.</summary>
    private static string Shorten(string value, int max)
    {
        var text = value.Trim();
        return text.Length <= max ? text : string.Concat(text.AsSpan(0, max), "…");
    }

    // ── 자료를 고르면 켜고, 지우면 끈다 ─────────────────────
    // 「켬」 스위치와 「무엇을」이 따로 놀면 켜 둔 채 빈 화면이 나온다.

    private Task PickVideoAsync(string? id) => SetAttributeAsync(a =>
    {
        a.VideoId = id;
        a.IsVideoEnabled = !string.IsNullOrEmpty(id);
    });

    private Task PickMusicAsync(string? id) => SetAttributeAsync(a =>
    {
        a.MusicId = id;
        a.IsMusicEnabled = !string.IsNullOrEmpty(id);
    });

    private Task PickBackgroundAsync(string? id) => SetAttributeAsync(a =>
    {
        a.BackgroundImageId = id;
        a.IsBackgroundImageEnabled = !string.IsNullOrEmpty(id);
    });

    /// <summary>이 유형이 쓰는 묶음.</summary>
    private List<AttributeSection> RelevantSections => Sections(_device?.DeviceType, relevant: true);

    /// <summary>바깥 탭 하나씩을 차지하는 묶음 — 쓰는 묶음 중 앞 탭 끝에 붙는 것(비고)을 뺀 것.</summary>
    private List<AttributeSection> DisplayTabs => [.. RelevantSections.Where(s => !TailOf.ContainsKey(s.Key))];

    /// <summary>그 묶음 탭의 끝에 붙여 그릴 묶음들.</summary>
    private IEnumerable<AttributeSection> TailSections(string key) =>
        RelevantSections.Where(s => TailOf.TryGetValue(s.Key, out var host) && host == key);

    private string? FirstDisplayKey => DisplayTabs.FirstOrDefault()?.Key;

    /// <summary>묶음 탭은 모두 한 설정을 나눠 보여 주므로 고치던 것이 있으면 모두에 「*」가 붙는다 — 저장도 한 번에 간다.</summary>
    private string DisplayTabText(AttributeSection devSec) =>
        IsAttributeDirty ? $"{devSec.TabLabel} *" : devSec.TabLabel;

    /// <summary>바깥 탭의 열쇠를 그려지는 차례대로. 마크업의 탭 차례와 한 줄씩 맞아야 한다.</summary>
    private List<string> TabKeys =>
    [
        TabInfo,
        .. DisplayTabs.Select(s => s.Key),
        TabBehavior,
        TabDecor,
        TabEdit,
        TabDeceased,
        .. OtherSections.Count > 0 ? [TabOther] : Array.Empty<string>(),
    ];

    /// <summary>지금 탭의 차례. 종류가 바뀌어 고르던 묶음 탭이 사라졌으면 첫 묶음 탭으로 간다.</summary>
    private int ActiveTab
    {
        get
        {
            var keys = TabKeys;
            var at = keys.IndexOf(_tabKey);
            if (at >= 0)
            {
                return at;
            }

            return FirstDisplayKey is { } first ? keys.IndexOf(first) : 0;
        }
    }

    private void OnTabChanged(int index)
    {
        var keys = TabKeys;
        if (index >= 0 && index < keys.Count)
        {
            _tabKey = keys[index];
        }
    }

    /// <summary>지금 탭이 화면 표시 설정(묶음 탭 · 쓰지 않는 항목)인가 — 머리줄 저장 단추가 그 설정을 보낸다.</summary>
    private bool IsDisplayTab => TabKeys[ActiveTab] is var key
        && (key == TabOther || SectionDefs.Any(d => d.Key == key));

    /// <summary>이 유형이 쓰지 않는 묶음. 맨 끝 탭 하나에 모인다 — 유형을 잘못 넣은 장비를 고칠 길이다.</summary>
    private List<AttributeSection> OtherSections => Sections(_device?.DeviceType, relevant: false);

    private static List<AttributeSection> Sections(string? deviceType, bool relevant) =>
    [
        .. SectionDefs
            .Select(d => new AttributeSection(d.Key, d.Label, d.TabLabel, Uses(d.Types, deviceType)))
            .Where(s => s.Relevant == relevant),
    ];

    /// <summary>이 유형이 그 묶음을 쓰는가. 유형 칸은 제약 없는 varchar 라 목록에 없는 값도 들어온다 —
    /// 그때도 공통 묶음(유형을 안 적은 것)은 늘 쓰는 것으로 본다. 그러지 않으면 화면 표시 탭이 통째로 빈다.</summary>
    private static bool Uses(string[] types, string? deviceType) =>
        types.Length == 0 || types.Contains(deviceType ?? string.Empty, StringComparer.Ordinal);

    /// <summary>장비 유형 코드를 사람이 읽는 말로. 목록 화면도 이것을 쓴다.</summary>
    internal static string TypeName(string? code) =>
        code is not null && TypeNames.TryGetValue(code, out var name) ? name : code ?? string.Empty;
}
