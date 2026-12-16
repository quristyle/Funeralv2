using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using JSini.Web.Http;

namespace JSini.Web.Components.Layout;

public partial class AiChatPanel
{
    [Parameter] public bool IsDrawer { get; set; }
    [Inject] private AiChatClient Chat { get; set; } = default!;

    private readonly List<AiChatMessage> _messages = [];

    /// <summary>서버가 답과 갈라 보낸 안내. 대화 문맥에는 넣지 않는다.</summary>
    private readonly List<string> _notices = [];

    /// <summary>내 대화 목록. 최근에 말이 오간 순이다.</summary>
    private IReadOnlyList<AiChatSession> _sessions = [];

    /// <summary>지금 보고 있는 대화. null 이면 아직 못 만든 것이다 — 서버에 못 닿아도 대화는 된다(안 담길 뿐).</summary>
    private string? _sessionId;

    /// <summary>대화를 지우기 전에 묻는 창.</summary>
    private ConfirmDialog? _confirm;

    /// <summary>대화 목록(히스토리) 패널 열림 여부.</summary>
    private bool _historyOpen;

    /// <summary>목록에서 「…」 메뉴를 펼친 대화. 한 번에 하나만 펼친다.</summary>
    private string? _menuSessionId;

    /// <summary>복사 완료 피드백용 인덱스.</summary>
    private int? _copiedIndex;

    /// <summary>이름 바꾸기 칸이 열려 있나.</summary>
    private bool _renaming;

    private string? _renameText;

    private bool _streaming;
    private bool _sending;

    private const string JsiniProviderKey = "jsini";
    private const string ExaoneProviderKey = "exaone";

    /// <summary>배지에 쓸 글. 비면 배지를 접는다(정보를 못 받았을 때).</summary>
    private string? _who;

    /// <summary>마우스를 올렸을 때의 설명. 기본값인지 실제 답한 것인지를 가른다.</summary>
    private string? _whoHint;

    /// <summary><b>실제로 답한</b> 공급자인가. 기본값만 아는 상태와 점 색으로 가른다.</summary>
    private bool _whoLive;

    /// <summary>지금 보고 있는 대화(또는 새 대화 초안)의 AI 공급자(<c>jsini</c> · <c>exaone</c>).</summary>
    private string _selectedProvider = JsiniProviderKey;

    /// <summary>새 대화를 시작할 때 기본으로 제안할 AI 공급자. 기기에 남는다(PortalBoot.AiChatProviderKey).</summary>
    private string _defaultProvider = JsiniProviderKey;

    /// <summary>새 대화 초안에서 사용자가 직접 AI 를 골랐는지. 늦게 끝난 Boot 읽기가 선택을 덮지 않게 한다.</summary>
    private bool _providerPickedInDraft;

    /// <summary>이미 말이 오간 대화는 AI 를 고정한다. 다른 AI 를 쓰려면 새 대화를 시작한다.</summary>
    private bool IsProviderLocked => _messages.Count > 0;

    /// <summary>서버가 내려 준 AI 공급자 상태 목록.</summary>
    private IReadOnlyList<AiChatProviderOption> _providers = [];

    private ElementReference _logRef;

    /// <summary>글상자를 감싼 칸. JS 가 여기에 입력·높이·Enter 처리를 건다(jsiniChat.initInput).</summary>
    private ElementReference _inputRef;

    /// <summary>입력 처리기를 이미 걸었나. 렌더마다 다시 걸지 않으려고 둔다.</summary>
    private bool _inputArmed;

    /// <summary>전송·중단 등으로 단추 DOM 이 다시 그려진 뒤 JS 상태를 맞출지.</summary>
    private bool _syncInputPending;

    private enum ChatScrollAction
    {
        None,

        /// <summary>대화 열기 — 임시 하단 여백을 비우고 최신 위치(맨 아래)로 이동한다.</summary>
        ToBottom,

        /// <summary>새 대화 초기화 — 임시 하단 여백을 비우고 맨 위로 돌린다.</summary>
        ResetTop,

        /// <summary>새 질문 전송 — 방금 보낸 질문을 채팅 영역 최상단에 맞춘다.</summary>
        QuestionToTop,

        /// <summary>스트리밍 중·완료 — 스크롤 위치는 유지하고 하단 임시 여백만 답변 높이에 맞춘다.</summary>
        SyncQuestionSpacer,
    }

    /// <summary>렌더 뒤 수행할 채팅 영역 스크롤 동작.</summary>
    private ChatScrollAction _pendingScroll;

    /// <summary>화면을 떠나면 흐르던 스트림을 끊는다. 안 끊으면 서랍을 닫아도 계속 받는다.</summary>
    private CancellationTokenSource? _cts;

    // 말로 묻기: 받아쓰기(입력칸에 채우고 확인 후 보냄)와 음성 모드(바로 묻고 소리로 읽음)가 같은 녹음 부품(chat-voice.js)을 쓴다. 가르는 값은 _voiceMode 하나다.

    /// <summary>녹음 부품. 쓸 때 한 번만 불러온다.</summary>
    private IJSObjectReference? _voiceJs;

    /// <summary>읽어주기 부품. 프로젝트관리 지시 상세와 **같은 것**이다.</summary>
    private IJSObjectReference? _speechJs;

    /// <summary>JS 가 되부를 자리(자동 종료·읽기 상태).</summary>
    private DotNetObjectReference<AiChatPanel>? _selfRef;

    /// <summary>이 브라우저에서 녹음이 되나. null 은 아직 안 물어본 것 — 물어보는 일이 JS 왕복이라 처음 쓸 때까지 미룬다.</summary>
    private bool? _voiceSupported;

    /// <summary>음성 모드(전체화면)가 열려 있나.</summary>
    private bool _voiceMode;

    /// <summary>지금 마이크가 열려 있나.</summary>
    private bool _listening;

    /// <summary>녹음을 서버에 보내고 글을 기다리는 중인가.</summary>
    private bool _transcribing;

    /// <summary>읽어주는 중인가. JS 가 알려 준다(<see cref="OnSpeechStateChanged"/>).</summary>
    private bool _speaking;

    /// <summary>음성 모드 자막 — 마지막으로 알아들은 말.</summary>
    private string? _heard;

    /// <summary>음성 모드의 안내 한 줄. 권한 거절·못 알아들음 따위.</summary>
    private string? _voiceNotice;

    /// <summary>소리 크기를 적어 넣을 칸. JS 가 직접 쓴다 — 회로로 올리면 말하는 동안 초당 수십 번 서버가 깨어난다.</summary>
    private ElementReference _orbRef;

    /// <summary>답을 소리로 읽어 줄지. 음성 모드에서 끄면 자막만 남는다.</summary>
    private bool _speakReplies = true;

    /// <summary>조용해지면 스스로 끊을지(VAD). 기본은 켠다. 사무실에서는 옆자리 말소리에 끊기므로 끄는 자리를 둔다.</summary>
    private bool _autoEnd = true;

    /// <summary>읽어주기가 끝나면 다시 들을까. 읽는 중에 마이크를 열면 제가 읽는 소리를 제가 받아쓰므로 반드시 읽기가 끝난 뒤에 연다.</summary>
    private bool _listenAfterSpeech;

    /// <summary>아직 안 읽은 글. 답은 글자 단위로 오므로 문장이 될 때까지 모은다 — 한 글자씩 읽으면 토막 나고, 다 올 때까지 기다리면 아무 소리도 안 난다.</summary>
    private readonly System.Text.StringBuilder _speakBuffer = new();

    /// <summary>이번 턴의 답을 읽어 주는 중인가. 스트림이 끝나면 닫는다.</summary>
    private bool _speakStreamOpen;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private PortalBoot Boot { get; set; } = default!;

    /// <summary>사내 자료(RAG)로만 답할지. 기본은 끔이고 기기에 남는다(PortalBoot.AiRagOnlyKey).</summary>
    private bool _ragOnly;

    /// <summary>고르개를 눌렀을 때. 지금 대화에 곧바로 먹는다 — 다음 질문부터 적용되고 받은 답은 그대로 둔다. 저장은 PortalBoot 가 한다.</summary>
    private async Task OnRagOnlyChangedAsync(ChangeEventArgs e)
    {
        _ragOnly = e.Value is bool b ? b : !_ragOnly;
        await Boot.SetAiRagOnlyAsync(_ragOnly);
        if (_ragOnly) await LoadRagScopesAsync();
    }

    /// <summary>「사내 자료 전용」에서 고를 수 있는 카테고리·분류. 켤 때 한 번 받는다. null 이면 아직 안 받았거나 못 받은 것이라 고르개를 접는다.</summary>
    private IReadOnlyList<AiRagScope>? _ragScopes;

    /// <summary>고른 범위. <c>카테고리</c> 또는 <c>카테고리/분류id</c>, 비면 모든 카테고리. 기기에 남는다(PortalBoot.AiRagScopeKey).</summary>
    private string? _ragScope;

    private async Task LoadRagScopesAsync()
    {
        if (_ragScopes is not null) return;
        try
        {
            _ragScopes = await Chat.GetRagScopesAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // 못 받으면 고르개 없이 모든 카테고리에서 찾는다. 대화를 막을 일이 아니다.
        }
    }

    private async Task OnRagScopeChangedAsync(ChangeEventArgs e)
    {
        _ragScope = e.Value as string;
        await Boot.SetAiRagScopeAsync(_ragScope);
    }

    /// <summary>고른 범위를 보낼 값으로 푼다. 목록에 없는 범위(지워진 카테고리·분류)는 모든 카테고리로 본다 — 고르개도 그렇게 보인다.</summary>
    private (string? Category, long? FolderId) EffectiveRagScope()
    {
        if (_ragScopes is null || string.IsNullOrWhiteSpace(_ragScope)) return (null, null);

        var parts = _ragScope.Split('/', 2);
        var category = _ragScopes.FirstOrDefault(c => c.Id == parts[0]);
        if (category is null || category.ChunkCount == 0) return (null, null);
        if (parts.Length == 1) return (category.Id, null);

        return long.TryParse(parts[1], out var fid) && category.Folders.Any(f => f.Id == fid)
            ? (category.Id, fid)
            : (null, null);
    }

    /// <summary>고르개에 보일 값. 목록에 없는 범위는 「모든 카테고리」로 보인다.</summary>
    private string SelectedRagScope
    {
        get
        {
            var (category, folder) = EffectiveRagScope();
            return category is null ? string.Empty : folder is { } f ? $"{category}/{f}" : category;
        }
    }

    /// <summary>지금 대화의 제목. 고르개와 이름 바꾸기 칸이 쓴다.</summary>
    private string CurrentTitle =>
        _sessions.FirstOrDefault(s => s.Id == _sessionId)?.Label ?? "새 대화";

    private void ToggleHistory()
    {
        _historyOpen = !_historyOpen;
        _menuSessionId = null;
    }

    private void CloseHistory()
    {
        _historyOpen = false;
        _menuSessionId = null;
    }

    private void ToggleSessionMenu(string sessionId) =>
        _menuSessionId = _menuSessionId == sessionId ? null : sessionId;

    private void CloseSessionMenu() => _menuSessionId = null;

    private async Task SelectSessionAsync(string sessionId)
    {
        _historyOpen = false;
        await OpenAsync(sessionId);
    }

    private async Task StartNewChatAsync()
    {
        if (_streaming) return;

        _historyOpen = false;
        _menuSessionId = null;

        _cts?.Cancel();
        _streaming = false;

        // 새 대화 초안으로 전환한다 — 첫 질문을 보내기 전까지 AI 를 고를 수 있고, 보낼 때 선택한 AI 로 세션을 만든다.
        _sessionId = null;
        _messages.Clear();
        _notices.Clear();
        _renaming = false;

        _selectedProvider = _defaultProvider;
        _providerPickedInDraft = false;
        _whoLive = false;
        RefreshWhoForSelection();

        await RememberAsync(null);
        _pendingScroll = ChatScrollAction.ResetTop;
        StateHasChanged();
    }

    private async Task AskPromptAsync(string prompt)
    {
        if (_streaming || _sending || string.IsNullOrWhiteSpace(prompt)) return;
        await SendTextAsync(prompt, speakAloud: false, clearInput: false);
    }

    /// <summary>답 만들기를 멈춘다. 읽어 주던 것도 함께 멈춘다 — 글은 멎었는데 소리만 나면 멈추기가 안 들은 것으로 읽힌다.</summary>
    private async Task StopGeneratingAsync()
    {
        _cts?.Cancel();
        _streaming = false;
        _listenAfterSpeech = false;
        _syncInputPending = true;

        await StopSpeakingAsync();
        StateHasChanged();
    }

    private async Task CopyMessageAsync(string content, int index)
    {
        if (string.IsNullOrWhiteSpace(content)) return;
        var ok = await Js.InvokeAsync<bool>("jsiniChat.copyText", content);
        if (ok)
        {
            _copiedIndex = index;
            StateHasChanged();
            _ = Task.Delay(2000).ContinueWith(_ =>
            {
                _copiedIndex = null;
                _ = InvokeAsync(StateHasChanged);
            });
        }
    }

    /// <summary>화면을 열면 보던 대화를 다시 연다. 브라우저가 적어 둔 마지막 대화가 있으면 그것, 없으면 가장 최근에 말이 오간 것. 여는 것만으로는 updated_at 이 바뀌지 않아 서버 값으로는 알 수 없어 따로 적어 둔다.</summary>
    protected override async Task OnInitializedAsync()
    {
        // 프리렌더에서는 아무것도 하지 않는다 — 정적 SSR 에서 JS 를 부르면 화면이 500 으로 죽는다. 조회도 두 벌 나가므로 건너뛴다(DataPage.CanLoad 머리말).
        if (!RendererInfo.IsInteractive)
        {
            return;
        }

        // 물어보기 전에 보여 줄 값. 못 받아도 대화는 그대로 된다 — 기본 라벨만 띄운다.
        _providers = await Chat.GetProvidersAsync();

        await ReloadSessionsAsync();

        var remembered = await RememberedAsync();

        var open = _sessions.FirstOrDefault(s => s.Id == remembered)
                ?? _sessions.FirstOrDefault();

        if (open is not null)
        {
            await OpenAsync(open.Id);
        }
        else
        {
            RefreshWhoForSelection();
        }
    }

    private async Task SelectProviderAsync(string providerKey)
    {
        var normalized = PortalBoot.NormalizeAiChatProvider(providerKey);
        if (_streaming || IsProviderLocked
            || string.Equals(_selectedProvider, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // 아직 메시지가 없는 기존 빈 대화라면 서버에 저장된 공급자도 함께 맞춘다.
        if (_sessionId is not null)
        {
            try
            {
                var updated = await Chat.UpdateSessionProviderAsync(_sessionId, normalized);
                if (!updated)
                {
                    _notices.Add("이미 시작된 대화는 AI를 변경할 수 없습니다. 새 대화를 시작하세요.");
                    return;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _notices.Add("선택한 AI를 대화에 저장하지 못했습니다. 잠시 뒤에 다시 시도해 주세요.");
                return;
            }
        }

        _selectedProvider = normalized;
        _defaultProvider = normalized;
        _providerPickedInDraft = true;
        _whoLive = false;
        RefreshWhoForSelection();

        await Boot.SetAiChatProviderAsync(normalized);

        if (_sessionId is not null)
        {
            await ReloadSessionsAsync();
        }
    }

    private static string ProviderShortLabel(string? providerKey) =>
        PortalBoot.NormalizeAiChatProvider(providerKey) == ExaoneProviderKey
            ? "EXAONE"
            : "JSINI 로컬";

    private string ProviderCardMeta(string key, string fallbackMeta)
    {
        var option = _providers.FirstOrDefault(p =>
            string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

        if (option is null) return fallbackMeta;
        if (!option.Configured) return "설정 미완 (API 키 필요)";

        return string.IsNullOrWhiteSpace(option.Model) ? fallbackMeta : option.Model;
    }

    private void RefreshWhoForSelection()
    {
        var option = _providers.FirstOrDefault(p =>
            string.Equals(p.Key, _selectedProvider, StringComparison.OrdinalIgnoreCase));

        if (option is not null)
        {
            _who = option.Configured
                ? (string.IsNullOrWhiteSpace(option.Model)
                    ? option.DisplayName
                    : $"{option.DisplayName} · {option.Model}")
                : $"{option.DisplayName} (설정 미완)";

            _whoHint = option.Configured
                ? (IsProviderLocked
                    ? "이 대화에 고정된 AI 입니다."
                    : "선택한 AI 입니다. 첫 질문을 보내면 이 대화에 고정됩니다.")
                : "API 키가 설정되지 않아 이 AI 로는 호출할 수 없습니다.";
            return;
        }

        _who = _selectedProvider == ExaoneProviderKey ? "EXAONE (K-EXAONE)" : "JSINI (로컬 LLM)";
        _whoHint = IsProviderLocked
            ? "이 대화에 고정된 AI 입니다."
            : "선택한 AI 입니다. 첫 질문을 보내면 이 대화에 고정됩니다.";
    }

    private string ProviderButtonTitle(string key, string fallbackLabel)
    {
        var option = _providers.FirstOrDefault(p =>
            string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

        var name = option is null
            ? fallbackLabel
            : string.IsNullOrWhiteSpace(option.Model)
                ? option.DisplayName
                : $"{option.DisplayName} ({option.Model})";

        if (IsProviderLocked)
        {
            return string.Equals(key, _selectedProvider, StringComparison.OrdinalIgnoreCase)
                ? $"이 대화는 {name} 으로 고정되어 있습니다."
                : $"대화가 시작되어 AI를 바꿀 수 없습니다. {name} 을 쓰려면 새 대화를 시작하세요.";
        }

        if (option is null) return $"{fallbackLabel} 선택";

        return option.Configured
            ? $"{name} 선택"
            : $"{name} — 설정 미완(API 키 확인 필요)";
    }

    private async Task ReloadSessionsAsync()
    {
        _sessions = await Chat.ListSessionsAsync();
    }

    /// <summary>그 대화를 연다. 고르개가 부르고, 화면을 처음 열 때도 부른다.</summary>
    private async Task OpenAsync(string? sessionId)
    {
        if (string.IsNullOrEmpty(sessionId) || sessionId == _sessionId)
        {
            return;
        }

        // 흐르던 답은 끊는다 — 안 끊으면 지난 대화를 열어 둔 화면에 다른 대화의 답이 붙는다.
        _cts?.Cancel();
        _streaming = false;

        _sessionId = sessionId;
        _renaming = false;
        _notices.Clear();

        _messages.Clear();
        _messages.AddRange(await Chat.GetSessionAsync(sessionId));

        // 대화 기록마다 저장된 AI 공급자를 복원해 유지한다.
        var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
        _selectedProvider = PortalBoot.NormalizeAiChatProvider(session?.Provider);
        _providerPickedInDraft = false;
        _whoLive = false;
        RefreshWhoForSelection();

        await RememberAsync(sessionId);

        _pendingScroll = ChatScrollAction.ToBottom;
        StateHasChanged();
    }

    /// <summary>새 대화를 연다. 제목은 첫 질문이 붙이고, 선택한 AI 공급자를 대화에 함께 기록한다.</summary>
    private async Task NewAsync()
    {
        if (await Chat.CreateSessionAsync(_selectedProvider) is not { } created)
        {
            _notices.Add("새 대화를 만들지 못했습니다. 잠시 뒤에 다시 해 보세요.");
            return;
        }

        _cts?.Cancel();
        _streaming = false;

        _messages.Clear();
        _notices.Clear();
        _renaming = false;

        _sessionId = created.Id;
        _selectedProvider = PortalBoot.NormalizeAiChatProvider(created.Provider ?? _selectedProvider);
        _providerPickedInDraft = false;
        RefreshWhoForSelection();

        await RememberAsync(created.Id);
        await ReloadSessionsAsync();
    }

    private void BeginRename()
    {
        if (_sessionId is null) return;

        _renameText = _sessions.FirstOrDefault(s => s.Id == _sessionId)?.Title;
        _renaming = true;
    }

    private async Task SaveRenameAsync()
    {
        if (_sessionId is null)
        {
            _renaming = false;
            return;
        }

        await Chat.RenameSessionAsync(_sessionId, _renameText);
        _renaming = false;
        await ReloadSessionsAsync();
    }

    /// <summary>목록의 「…」 메뉴에서 고른 대화를 묻고 지운다. 되살릴 수 없다 — 물어본 말과 받은 답이 함께 사라진다.</summary>
    private async Task ConfirmDeleteAsync(AiChatSession session)
    {
        _menuSessionId = null;
        if (_confirm is null) return;
        if (_streaming && session.Id == _sessionId) return;

        // 무엇이 사라지는지 적는다 — 「정말 지웁니까」만으로는 어느 대화를 고른 채인지 확인할 수 없다.
        if (!await _confirm.AskAsync(
                $"「{session.Label}」 대화를 지웁니다. 주고받은 말이 함께 사라집니다.",
                title: "대화 지우기"))
        {
            return;
        }

        await DeleteAsync(session.Id);
    }

    private async Task DeleteAsync(string id)
    {
        await Chat.DeleteSessionAsync(id);

        // 보고 있지 않은 대화를 지웠으면 목록만 고친다.
        if (id != _sessionId)
        {
            await ReloadSessionsAsync();
            return;
        }

        _sessionId = null;
        _messages.Clear();
        _notices.Clear();
        _renaming = false;

        await ReloadSessionsAsync();

        // 지우고 나면 그다음 대화를 연다 — 빈 화면이면 방금 지운 것이 아니라 전부 사라진 것처럼 보인다.
        if (_sessions.FirstOrDefault() is { } next)
        {
            await OpenAsync(next.Id);
        }
        else
        {
            _selectedProvider = _defaultProvider;
            _providerPickedInDraft = false;
            _whoLive = false;
            RefreshWhoForSelection();
            await RememberAsync(null);
            _pendingScroll = ChatScrollAction.ResetTop;
        }
    }

    /// <summary>JS(jsiniChat.initInput)가 조합 중이 아닌 Enter 에서 부른다. 입력칸의 최신 문자열을 그대로 받아 보낸다.</summary>
    [JSInvokable]
    public async Task SubmitFromInputAsync(string? text)
    {
        await SendTextAsync(text, speakAloud: false, clearInput: true);
    }

    /// <summary>전송 단추 클릭. 입력칸이 비제어 textarea 라 클릭 시점에 DOM 에서 현재 값을 읽어 보낸다.</summary>
    private async Task OnSendClickAsync()
    {
        var text = await GetInputValueAsync();
        await SendTextAsync(text, speakAloud: false, clearInput: true);
    }

    private async Task<string> GetInputValueAsync()
    {
        try
        {
            return await Js.InvokeAsync<string>("jsiniChat.getInputValue", _inputRef) ?? string.Empty;
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
            return string.Empty;
        }
    }

    private async Task SetInputValueAsync(string? value)
    {
        try
        {
            await Js.InvokeVoidAsync("jsiniChat.setInputValue", _inputRef, value ?? string.Empty);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
        }
    }

    /// <param name="rawText">전송할 질문 원문. 비어 있으면 보내지 않는다.</param>
    /// <param name="speakAloud">답을 소리로 읽어 줄지. 음성 모드에서만 참이다 — 글로 물었는데 소리가 나면 놀란다.</param>
    /// <param name="clearInput">입력칸을 비울지. 사람이 직접 친 질문만 비운다.</param>
    private async Task SendTextAsync(string? rawText, bool speakAloud = false, bool clearInput = false)
    {
        if (_streaming || _sending || string.IsNullOrWhiteSpace(rawText))
        {
            return;
        }

        _sending = true;
        var text = rawText.Trim();

        try
        {
            if (clearInput)
            {
                await SetInputValueAsync(string.Empty);
            }

            // 담을 자리가 없으면 먼저 만든다. 만들기에 실패해도 보낸다 — 여기서 막으면 서버가 흔들릴 때 AI 가 멎는다.
            if (_sessionId is null)
            {
                await NewAsync();
            }
        }
        catch
        {
            _sending = false;
            throw;
        }

        _messages.Add(new AiChatMessage("user", text));

        // 답이 들어갈 빈 자리를 먼저 만든다. 조각이 올 때마다 이 칸만 갈아 끼운다.
        _messages.Add(new AiChatMessage("assistant", string.Empty));
        var slot = _messages.Count - 1;

        _streaming = true;
        _sending = false;
        _pendingScroll = ChatScrollAction.QuestionToTop;
        StateHasChanged();

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        // 이 턴이 어느 대화의 것인지 붙잡아 둔다 — 답을 받는 동안 다른 대화를 고를 수 있어 _sessionId 를 그대로 읽으면 남의 턴이 섞인다.
        var turnSession = _sessionId;

        // 읽어주기는 답이 오기 전에 열어 둔다 — 첫 문장이 왔을 때 부품을 부르면 그 왕복만큼 소리가 늦는다.
        if (speakAloud)
        {
            await BeginSpeakAsync();
        }

        try
        {
            // 마지막 빈 칸은 보내지 않는다 — 서버 문맥에 빈 답이 섞인다.
            var context = _messages.Take(_messages.Count - 1).ToList();

            var (ragCategory, ragFolderId) = _ragOnly ? EffectiveRagScope() : (null, null);

            await foreach (var part in Chat.StreamAsync(
                context, turnSession, _ragOnly, ragCategory, ragFolderId, _cts.Token,
                provider: _selectedProvider))
            {
                if (part.IsUsedMarker && part.Notice is { Length: > 0 } used)
                {
                    // 안내 목록에 쌓지 않는다. 매 턴 오므로 쌓으면 같은 줄이 도배된다.
                    _who = used;
                    _whoHint = "이번 답을 만든 AI 입니다.";
                    _whoLive = true;
                }
                else if (part.Notice is { Length: > 0 } notice)
                {
                    _notices.Add(notice);
                }
                else if (part.Text is { Length: > 0 } piece)
                {
                    _messages[slot] = _messages[slot] with
                    {
                        Content = _messages[slot].Content + piece,
                    };

                    // 문장이 될 때까지 모았다가 읽어주기에 넘긴다.
                    await FeedSpeakAsync(piece);
                }

                if (_pendingScroll != ChatScrollAction.QuestionToTop)
                {
                    _pendingScroll = ChatScrollAction.SyncQuestionSpacer;
                }
                StateHasChanged();
            }
        }
        catch (OperationCanceledException)
        {
            // 서랍을 닫았거나 화면을 떠났다. 알릴 것이 없다.
        }
        catch (Exception ex)
        {
            // 오류를 답에 이어 붙이지 않는다 — 붙이면 다음 턴 문맥에 실려 AI 가 그 문장을 자기가 한 말로 읽는다.
            _notices.Add($"답을 받지 못했습니다 — {ex.Message}");
        }
        finally
        {
            // 한 글자도 못 받았으면 빈 말풍선이 남는다. 지운다.
            if (_messages.Count > slot && _messages[slot].Content.Length == 0)
            {
                _messages.RemoveAt(slot);
            }

            _streaming = false;
            _sending = false;
            if (_pendingScroll != ChatScrollAction.QuestionToTop)
            {
                _pendingScroll = ChatScrollAction.SyncQuestionSpacer;
            }
            _syncInputPending = true;

            // 음성 모드의 한 턴을 닫는다. 다음 차례를 여기서 바로 열지 않는다 — 읽는 중에 마이크를 열면 제 소리를 받아쓴다. 읽기가 끝났다는 소식은 OnSpeechStateChanged 가 준다.
            if (speakAloud)
            {
                _listenAfterSpeech = _voiceMode;
                await EndSpeakAsync();

                // 읽어주기가 아예 안 돌았을 수 있다(TTS 가 없거나 목소리를 못 잡음). 그러면 끝났다는 소식이 안 와서 음성 모드가 멎으므로 여기서 다음으로 넘긴다.
                if (_voiceMode && _listenAfterSpeech && !_speaking)
                {
                    _listenAfterSpeech = false;
                    await StartListeningAsync(auto: _autoEnd);
                }
            }
            else if (_voiceMode)
            {
                // 읽어주기를 꺼 둔 음성 모드. 기다릴 것이 없으니 바로 듣는다.
                await StartListeningAsync(auto: _autoEnd);
            }

            // 제목은 첫 질문이 들어올 때 서버가 붙인다 — 목록을 다시 읽어야 고르개의 새 대화가 그 제목으로 바뀐다.
            if (turnSession is not null && turnSession == _sessionId)
            {
                await ReloadSessionsAsync();
            }

            StateHasChanged();
        }
    }

    /// <summary>마지막으로 열어 본 대화를 브라우저에 적어 둔다. 사람이 아니라 브라우저의 것이라 서버에 두지 않는다(고정 탭·공지 닫힘과 같은 갈래). 못 하면 목록 맨 앞이 열린다.</summary>
    private async Task RememberAsync(string? sessionId)
    {
        try
        {
            await Js.InvokeVoidAsync("jsiniChat.remember", sessionId);
        }
        catch (JSException)
        {
            // 저장소를 막아 둔 브라우저다. 다음에는 맨 앞엣것이 열린다.
        }
    }

    private async Task<string?> RememberedAsync()
    {
        try
        {
            return await Js.InvokeAsync<string?>("jsiniChat.remembered");
        }
        catch (JSException)
        {
            return null;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // 고른 적이 있으면 그것을 따른다. 회로가 붙은 뒤에만 읽는다 — 프리렌더에는 브라우저가 없다. 왕복은 PortalBoot 의 한 번 읽기에 실어 온다.
        if (firstRender && RendererInfo.IsInteractive)
        {
            try
            {
                var boot = await Boot.ReadAsync();
                var changed = false;
                _ragScope = boot.AiRagScope;
                if (boot.AiRagOnly != _ragOnly)
                {
                    _ragOnly = boot.AiRagOnly;
                    if (_ragOnly) await LoadRagScopesAsync();
                    changed = true;
                }
                _defaultProvider = boot.AiChatProvider;
                // 이미 열린 대화 기록의 AI 는 덮지 않는다. 새 대화 초안에서 아직 선택 전일 때만 기본값을 반영한다.
                if (_sessionId is null && !_providerPickedInDraft && _messages.Count == 0
                    && !string.Equals(_defaultProvider, _selectedProvider, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedProvider = _defaultProvider;
                    _whoLive = false;
                    RefreshWhoForSelection();
                    changed = true;
                }
                if (changed) StateHasChanged();
            }
            catch (Exception ex) when (ex is JSException or InvalidOperationException)
            {
                // 못 읽으면 기본값(끔)으로 둔다. 대화를 막을 일이 아니다.
            }
        }

        // 입력 처리기는 한 번만 건다 — 글상자가 그려진 뒤여야 하므로 여기서 걸고, JS 쪽도 중복 등록을 막는다.
        if (!_inputArmed && RendererInfo.IsInteractive)
        {
            _inputArmed = true;

            try
            {
                await Js.InvokeVoidAsync("jsiniChat.initInput", _inputRef, SelfRef());
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
            {
                // 못 걸어도 전송 단추 클릭은 동작한다.
            }
        }
        else if (_syncInputPending && RendererInfo.IsInteractive)
        {
            _syncInputPending = false;

            try
            {
                await Js.InvokeVoidAsync("jsiniChat.syncInput", _inputRef);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
            {
            }
        }

        var scrollAction = _pendingScroll;
        if (scrollAction == ChatScrollAction.None)
        {
            return;
        }
        _pendingScroll = ChatScrollAction.None;

        try
        {
            switch (scrollAction)
            {
                case ChatScrollAction.QuestionToTop:
                    await Js.InvokeVoidAsync("jsiniChat.scrollQuestionToTop", _logRef);
                    break;
                case ChatScrollAction.SyncQuestionSpacer:
                    await Js.InvokeVoidAsync("jsiniChat.syncQuestionSpacer", _logRef);
                    break;
                case ChatScrollAction.ToBottom:
                    await Js.InvokeVoidAsync("jsiniChat.resetScroll", _logRef, true);
                    break;
                case ChatScrollAction.ResetTop:
                    await Js.InvokeVoidAsync("jsiniChat.resetScroll", _logRef, false);
                    break;
            }
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // 스크롤은 곁일이다. 못 해도 대화는 된다.
        }
    }

    // ── 말로 묻기 ──

    // 음성 모드가 그리는 네 상태는 하나의 차례로 가린다 — 조건을 markup 에 흩어 두면 오브의 그림·글·애니메이션이 서로 다른 상태를 가리킨다.

    /// <summary>오브에 붙는 상태 클래스. CSS 가 이것으로 애니메이션을 가른다.</summary>
    private string VoiceStageClass =>
        _transcribing ? "is-thinking"
        : _streaming ? "is-thinking"
        : _speaking ? "is-speaking"
        : _listening ? "is-listening"
        : "is-idle";

    private string VoiceOrbIcon =>
        _transcribing || _streaming ? "jsini-icon-hourglass"
        : _speaking ? "jsini-icon-volume"
        : "jsini-icon-microphone";

    private string VoiceStateText =>
        _transcribing ? "말씀을 옮기고 있습니다…"
        : _streaming ? "답변을 만들고 있습니다…"
        : _speaking ? "답변을 읽고 있습니다"
        : _listening ? "듣고 있습니다…"
        : "눌러서 말하기";

    /// <summary>오브를 누르면 무슨 일이 날지 적는다. 읽어 주는 중에 누르면 말이 끊긴다.</summary>
    private string VoiceOrbHint =>
        _transcribing ? "옮기는 중입니다"
        // 답이 흐르는 동안은 잠근다 — 안 잠그면 마이크가 열려 곧 시작될 읽어주기와 겹친다. 멈추는 길은 「그만」 단추다.
        : _streaming ? "답변을 만드는 중입니다 — 멈추려면 아래 「그만」"
        : _speaking ? "읽기를 멈추고 이어서 말합니다"
        : _listening ? "말하기를 끝내고 질문합니다"
        : "눌러서 말하기";

    /// <summary>자막에 쓸 마지막 AI 답. 흐르는 중에는 지금까지 온 만큼 보인다.</summary>
    private string? LastReply =>
        _messages.Count > 0 && _messages[^1].Role != "user"
            ? _messages[^1].Content
            : null;

    /// <summary>녹음 부품을 불러온다. 처음 쓸 때까지 미룬다 — 글로만 쓰는 사람에게 쓰지 않을 부품을 내려받게 할 까닭이 없다.</summary>
    private async Task<IJSObjectReference?> VoiceJsAsync()
    {
        if (_voiceJs is not null) return _voiceJs;

        try
        {
            _voiceJs = await Js.InvokeAsync<IJSObjectReference>(
                "import", "./_content/JSini.Web.Components/js/chat-voice.js");

            _voiceSupported = await _voiceJs.InvokeAsync<bool>("isSupported");
            if (_voiceSupported == false) _syncInputPending = true;
            return _voiceJs;
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            _voiceSupported = false;
            _syncInputPending = true;
            return null;
        }
    }

    private async Task<IJSObjectReference?> SpeechJsAsync()
    {
        if (_speechJs is not null) return _speechJs;

        try
        {
            // 프로젝트관리 지시 상세와 **같은 것**이다(`speech.js` 머리말).
            _speechJs = await Js.InvokeAsync<IJSObjectReference>(
                "import", "./_content/JSini.Web.Components/js/speech.js");

            return _speechJs;
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            return null;
        }
    }

    private DotNetObjectReference<AiChatPanel> SelfRef()
        => _selfRef ??= DotNetObjectReference.Create(this);

    // ── 1단계 · 받아쓰기 ────────────────────────────────────

    /// <summary>입력칸 옆 마이크. 누르면 듣고, 다시 누르면 입력칸에 채운다. 바로 보내지 않는다 — 받아쓰기는 틀릴 수 있다.</summary>
    private async Task ToggleDictationAsync()
    {
        if (_transcribing) return;

        if (_listening)
        {
            await FinishListeningAsync(sendStraightAway: false);
            return;
        }

        await StartListeningAsync(auto: false);
    }

    // ── 2단계 · 음성 모드 ───────────────────────────────────

    /// <summary>음성 모드를 연다. 열자마자 듣기 시작한다.</summary>
    private async Task OpenVoiceModeAsync()
    {
        if (_voiceMode) return;

        _voiceMode = true;
        _voiceNotice = null;
        _heard = null;
        StateHasChanged();

        await StartListeningAsync(auto: _autoEnd);
    }

    /// <summary>음성 모드를 닫는다. 대화는 그대로 남는다 — 글 화면으로 돌아갈 뿐이다.</summary>
    private async Task CloseVoiceModeAsync()
    {
        _voiceMode = false;
        _listenAfterSpeech = false;

        await StopListeningAsync(discard: true);
        await StopSpeakingAsync();

        _heard = null;
        _voiceNotice = null;
        StateHasChanged();
    }

    /// <summary>가운데 오브를 누르면 지금 하는 일에 따라 다르다. 읽어 주는 중이면 말을 끊고 듣기로 넘어가고(끼어들기), 듣는 중이면 거기서 끊고 묻는다. 둘 다 아니면 듣기를 시작한다.</summary>
    private async Task TapOrbAsync()
    {
        if (_transcribing) return;

        if (_speaking)
        {
            _listenAfterSpeech = false;
            await StopSpeakingAsync();
            await StartListeningAsync(auto: _autoEnd);
            return;
        }

        if (_listening)
        {
            await FinishListeningAsync(sendStraightAway: true);
            return;
        }

        await StartListeningAsync(auto: _autoEnd);
    }

    // ── 듣기 ────────────────────────────────────────────────

    private async Task StartListeningAsync(bool auto)
    {
        if (_listening || _transcribing) return;

        if (await VoiceJsAsync() is not { } js)
        {
            _voiceNotice = "이 브라우저에서는 녹음을 쓸 수 없습니다.";
            StateHasChanged();
            return;
        }

        _voiceNotice = null;

        bool started;
        try
        {
            // 오브가 없을 때(받아쓰기)는 소리 크기를 적을 자리도 없다.
            started = await js.InvokeAsync<bool>(
                "start", SelfRef(), _voiceMode ? _orbRef : (object?)null, auto);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            started = false;
        }

        if (!started)
        {
            // 거의 권한 거절이다. 그다음은 HTTPS 가 아닌 주소라 브라우저가 마이크를 아예 안 열어 준다.
            _voiceNotice = "마이크를 열지 못했습니다. 브라우저의 마이크 권한을 확인해 주세요.";
            StateHasChanged();
            return;
        }

        _listening = true;
        _heard = null;
        StateHasChanged();
    }

    /// <summary>녹음을 버리고 마이크를 닫는다. 글로 바꾸지 않는다.</summary>
    private async Task StopListeningAsync(bool discard)
    {
        if (!_listening && _voiceJs is null) return;

        _listening = false;

        if (discard && _voiceJs is not null)
        {
            try
            {
                await _voiceJs.InvokeVoidAsync("discard");
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException
                or InvalidOperationException or TaskCanceledException)
            {
                // 회로가 닫혔다. 브라우저가 떠나면서 마이크도 함께 닫힌다.
            }
        }
    }

    /// <summary>녹음을 끝내고 글로 바꾼다. sendStraightAway 가 참이면 바로 묻고(음성 모드), 거짓이면 입력칸에 채운다(받아쓰기).</summary>
    private async Task FinishListeningAsync(bool sendStraightAway)
    {
        if (!_listening || _voiceJs is null) return;

        _listening = false;
        _transcribing = true;
        StateHasChanged();

        try
        {
            var clip = await _voiceJs.InvokeAsync<VoiceClip?>("stop");

            if (clip is null || string.IsNullOrEmpty(clip.Base64))
            {
                _voiceNotice = "녹음된 소리가 없습니다.";
                return;
            }

            var r = await Chat.TranscribeAsync(
                clip.Base64, clip.ContentType, clip.FileName);

            if (!r.Ok)
            {
                // 받아쓰기가 끊긴 것은 흔한 일이다. 글로 묻는 길을 안내한다.
                _voiceNotice = $"{r.Message} 글로 물어보실 수 있습니다.";
                return;
            }

            if (r.HeardNothing)
            {
                _voiceNotice = "말소리를 알아듣지 못했습니다. 다시 말씀해 주세요.";
                return;
            }

            _voiceNotice = null;
            _heard = r.Text;

            if (sendStraightAway)
            {
                _transcribing = false;
                await SendTextAsync(r.Text, speakAloud: _speakReplies, clearInput: false);
                return;
            }

            // 입력칸에 **이어 붙인다.** 덮어쓰면 적어 둔 것을 잡아먹는다.
            var current = await GetInputValueAsync();
            var combined = string.IsNullOrWhiteSpace(current)
                ? r.Text
                : current.TrimEnd() + " " + r.Text;
            await SetInputValueAsync(combined);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            _voiceNotice = "녹음을 가져오지 못했습니다.";
        }
        finally
        {
            _transcribing = false;
            StateHasChanged();
        }
    }

    /// <summary>조용해졌거나 2분이 지나 JS 가 스스로 끊었다.</summary>
    /// <param name="why">silence 이거나 max.</param>
    [JSInvokable]
    public async Task OnVoiceAutoStop(string why)
    {
        // JS 쪽 스레드에서 들어온다. 화면을 만지려면 회로로 돌아가야 한다.
        await InvokeAsync(async () =>
        {
            if (!_listening) return;

            if (why == "max")
            {
                _voiceNotice = "녹음이 2분을 넘어 끊었습니다.";
            }

            // 음성 모드에서는 바로 묻고, 받아쓰기에서는 입력칸에 채운다.
            await FinishListeningAsync(sendStraightAway: _voiceMode);
        });
    }

    // ── 읽어주기 ────────────────────────────────────────────

    /// <summary>이번 턴의 답을 읽어 줄 채비. 글은 오는 대로 밀어 넣는다.</summary>
    private async Task BeginSpeakAsync()
    {
        if (await SpeechJsAsync() is not { } js) return;

        try
        {
            _speakStreamOpen = await js.InvokeAsync<bool>("beginStream", SelfRef());
            _speakBuffer.Clear();
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            _speakStreamOpen = false;
        }
    }

    /// <summary>새로 온 글자를 모았다가 문장이 되면 읽어주기에 넘긴다.</summary>
    private async Task FeedSpeakAsync(string piece)
    {
        if (!_speakStreamOpen || _speechJs is null) return;

        _speakBuffer.Append(piece);

        while (TakeSentence(_speakBuffer) is { Length: > 0 } sentence)
        {
            try
            {
                await _speechJs.InvokeAsync<bool>("pushStream", sentence);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException
                or InvalidOperationException or TaskCanceledException)
            {
                _speakStreamOpen = false;
                return;
            }
        }
    }

    /// <summary>남은 글을 마저 넘기고 읽어주기를 닫는다. 남은 것은 끝까지 읽는다.</summary>
    private async Task EndSpeakAsync()
    {
        if (!_speakStreamOpen || _speechJs is null)
        {
            _speakStreamOpen = false;
            return;
        }

        try
        {
            if (_speakBuffer.Length > 0)
            {
                await _speechJs.InvokeAsync<bool>("pushStream", _speakBuffer.ToString());
            }

            await _speechJs.InvokeVoidAsync("endStream");
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            // 회로가 닫혔다. 읽던 것은 브라우저가 알아서 멎는다.
        }
        finally
        {
            _speakBuffer.Clear();
            _speakStreamOpen = false;
        }
    }

    private async Task StopSpeakingAsync()
    {
        _speakStreamOpen = false;
        _speakBuffer.Clear();

        if (_speechJs is null)
        {
            _speaking = false;
            return;
        }

        try
        {
            await _speechJs.InvokeVoidAsync("stop");
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException
            or InvalidOperationException or TaskCanceledException)
        {
            // 이미 끊겼다.
        }

        _speaking = false;
    }

    /// <summary>읽어주기가 시작·끝났다고 JS 가 알려 준다.</summary>
    [JSInvokable]
    public async Task OnSpeechStateChanged(bool speaking)
    {
        await InvokeAsync(async () =>
        {
            _speaking = speaking;

            // 읽기가 끝난 뒤에야 마이크를 연다 — 읽는 중에 열면 제 소리를 받아쓴다.
            if (!speaking && _listenAfterSpeech && _voiceMode)
            {
                _listenAfterSpeech = false;
                await StartListeningAsync(auto: _autoEnd);
            }

            StateHasChanged();
        });
    }

    /// <summary>버퍼 앞에서 문장 하나를 떼어 낸다. 아직 없으면 null. 마침표 뒤가 숫자면 문장 끝이 아니다(3.14 가 두 동강 나지 않게). 너무 길어지면 문장 끝이 없어도 끊는다.</summary>
    private const int SpeakFlushAt = 140;

    private static string? TakeSentence(System.Text.StringBuilder buffer)
    {
        if (buffer.Length == 0) return null;

        for (var i = 0; i < buffer.Length; i++)
        {
            var c = buffer[i];

            var isEnd = c is '\n' or '!' or '?' or '。' or '！' or '？' or '…'
                || (c == '.' && !(i + 1 < buffer.Length && char.IsDigit(buffer[i + 1])));

            if (!isEnd) continue;

            var take = i + 1;
            var sentence = buffer.ToString(0, take);
            buffer.Remove(0, take);
            return sentence.Trim();
        }

        // 문장 끝이 안 온다. 길어지면 빈칸에서 끊는다.
        if (buffer.Length < SpeakFlushAt) return null;

        var cut = -1;
        for (var i = buffer.Length - 1; i > SpeakFlushAt / 2; i--)
        {
            if (buffer[i] is ' ' or ',' or '、' or ',')
            {
                cut = i + 1;
                break;
            }
        }

        if (cut < 0) cut = buffer.Length;

        var piece = buffer.ToString(0, cut);
        buffer.Remove(0, cut);
        return piece.Trim();
    }

    /// <summary>브라우저가 녹음해 준 한 마디. chat-voice.js 의 stop() 이 준다.</summary>
    private sealed record VoiceClip(string Base64, string ContentType, string FileName, int Ms);

    /// <summary>
    /// 화면을 떠날 때. <b>마이크를 반드시 닫는다</b> — 안 닫으면 탭에 녹음
    /// 표시가 켜진 채로 남고, 사람은 포털이 몰래 듣고 있다고 읽는다.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _cts?.Dispose();

        if (_voiceJs is not null)
        {
            try
            {
                await _voiceJs.InvokeVoidAsync("discard");
                await _voiceJs.DisposeAsync();
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException
                or InvalidOperationException or TaskCanceledException or ObjectDisposedException)
            {
                // 회로가 이미 닫혔다. 브라우저가 떠나면서 마이크도 함께 닫힌다.
            }
        }

        if (_speechJs is not null)
        {
            try
            {
                await _speechJs.InvokeVoidAsync("stop");
                await _speechJs.DisposeAsync();
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException
                or InvalidOperationException or TaskCanceledException or ObjectDisposedException)
            {
            }
        }

        if (_inputArmed)
        {
            try
            {
                await Js.InvokeVoidAsync("jsiniChat.disposeInput", _inputRef);
                await Js.InvokeVoidAsync("jsiniChat.disposeLog", _logRef);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException
                or InvalidOperationException or TaskCanceledException or ObjectDisposedException)
            {
            }
        }

        _selfRef?.Dispose();
    }
}
