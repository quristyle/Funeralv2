using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using JSini.Web.Http;
using JSini.Web.Components.Layout;
using JSini.Web.Shell.Security;

namespace JSini.Web.Shell.Components.Pages;

public partial class PasswordChange
{
    [Inject] private GatewayClient Gateway { get; set; } = default!;
    [Inject] private ITokenStore Tokens { get; set; } = default!;
    [Inject] private AuthenticationStateProvider AuthState { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<PasswordChange> Log { get; set; } = default!;

    /// <summary>만료로 끌려왔을 때 원래 가려던 곳. 로그인 화면이 실어 보낸다.</summary>
    [SupplyParameterFromQuery(Name = "returnUrl")]
    private string? ReturnUrl { get; set; }

    private string? _old;
    private string? _new;
    private string? _confirm;

    /// <summary>바꾸기에 성공했는가. 참이면 폼 대신 재로그인 단추를 보인다.</summary>
    private bool _changed;

    /// <summary>만료되어 끌려온 사람인가. 참이면 빠져나갈 링크 대신 「다음에 변경」을 보인다.</summary>
    private bool _forced;

    /// <summary>바꾸는 중인가. 두 번 눌러 같은 요청을 두 번 보내지 않게 막는다.</summary>
    private bool _busy;

    /// <summary>바꾸는 중이거나 아직 회로가 안 붙었으면 단추를 잠근다.</summary>
    private bool Blocked => _busy || !RendererInfo.IsInteractive;

    /// <summary>방금 한 일의 결과. 토스트를 안 쓰는 이유는 머리말에 있다.</summary>
    private string? _notice;

    private NoticeTone _tone = NoticeTone.Info;

    private string? _expiryText;
    private NoticeTone _expiryTone = NoticeTone.Info;

    /// <summary>「나중에 하기」가 갈 곳. 만료가 아닌 사람이 제 발로 들어온 경우다.</summary>
    private string _returnUrl = "/";

    // ── 보안 문자 ────────────────────────────────────────
    // 정답은 서버만 안다. 화면이 들고 있는 것은 그림(data URI)과 토큰뿐이고,
    // 토큰은 맞든 틀리든 한 번 쓰면 죽으므로 결과가 어떻든 새 그림을 받아 온다.

    /// <summary>지금 문제의 토큰. 바꾸기 요청에 함께 실어 보낸다.</summary>
    private string? _captchaToken;

    /// <summary>지금 문제의 그림(data URI).</summary>
    private string? _captchaImage;

    /// <summary>사람이 친 글자.</summary>
    private string? _captchaAnswer;

    /// <summary>그림을 받아 오는 중인가.</summary>
    private bool _captchaBusy;

    // ── 다음에 변경 ──────────────────────────────────────

    /// <summary>이번 주기에 미룰 수 있는 횟수. 0 이면 설정으로 꺼져 있다.</summary>
    private int _deferMax;

    /// <summary>앞으로 몇 번 더 미룰 수 있나.</summary>
    private int _deferRemaining;

    /// <summary>한 번 미루면 며칠 뒤에 다시 묻나.</summary>
    private int _deferDays;

    /// <summary>미루는 중인가.</summary>
    private bool _deferBusy;

    /// <summary>토큰을 챙기고 만료 안내·캡차·미루기 한도를 읽는다. 순서가 중요하다. 토큰을 넘기기 전에 게이트웨이를 부르면 401 이 난다.</summary>
    protected override async Task OnInitializedAsync()
    {
        var state = await AuthState.GetAuthenticationStateAsync();
        Tokens.Initialize(state.User);

        _returnUrl = LocalReturnUrl.Sanitize(ReturnUrl);

        await LoadExpiryAsync();
        await LoadDeferAsync();
        await LoadCaptchaAsync();
    }

    /// <summary>며칠 지났고 며칠 남았는지 읽어 안내 줄을 만든다. 실패를 삼키는 것은 안내를 못 띄우는 것과 비밀번호를 못 바꾸는 것의 무게가 달라서다. 안내가 없어도 바꾸는 일은 되어야 한다.</summary>
    private async Task LoadExpiryAsync()
    {
        PasswordStatus? status;

        try
        {
            status = await Gateway.GetOneAsync<PasswordStatus>("auth/user/info");
        }
        catch (ApiException ex)
        {
            Log.LogWarning(ex, "비밀번호 만료 안내를 읽지 못했습니다.");
            return;
        }

        if (status is null)
        {
            return;
        }

        if (status.PasswordExpired)
        {
            _forced = true;
            _expiryTone = NoticeTone.Error;
            _expiryText = status.PasswordExpiryDays is int days
                ? $"비밀번호를 바꾼 지 {days}일이 지났습니다. 지금 바꿔야 다른 화면을 쓸 수 있습니다."
                : "비밀번호 사용 기간이 지났습니다. 지금 바꿔야 다른 화면을 쓸 수 있습니다.";
        }
        else if (status.PasswordDaysRemaining is int left && left <= 7)
        {
            // 이레는 이전 포털과 같은 값이다. 미리 알려 주지 않으면 어느 날 갑자기 막히는 것으로 보인다.
            _expiryTone = NoticeTone.Warning;
            _expiryText = $"비밀번호 사용 기간이 {left}일 남았습니다.";
        }
    }

    /// <summary>미루기 한도를 읽는다. 못 읽으면 단추를 세우지 않는다 — 눌러도 거절당할 단추를 보이는 것보다 낫다.</summary>
    private async Task LoadDeferAsync()
    {
        try
        {
            if (await Gateway.GetOneAsync<DeferStatus>("auth/user/password/defer") is { } defer)
            {
                _deferMax = defer.MaxCount;
                _deferRemaining = defer.RemainingCount;
                _deferDays = defer.Days;
            }
        }
        catch (ApiException ex)
        {
            Log.LogWarning(ex, "비밀번호 변경 미루기 한도를 읽지 못했습니다.");
        }
    }

    /// <summary>새 문제를 받아 온다. 화면이 열릴 때와 「새 그림」·틀린 뒤에 부른다.</summary>
    private async Task LoadCaptchaAsync()
    {
        if (_captchaBusy)
        {
            return;
        }

        _captchaBusy = true;
        try
        {
            var challenge = await Gateway.GetOneAsync<CaptchaChallenge>("auth/user/password/captcha");
            _captchaToken = challenge?.Token;
            _captchaImage = challenge?.Image;
        }
        catch (ApiException ex)
        {
            Log.LogWarning(ex, "보안 문자를 받지 못했습니다.");
            _captchaToken = null;
            _captchaImage = null;
        }
        finally
        {
            // 쓴 문제의 답이 다음 문제 칸에 남아 있으면 사람이 안 지우고 그대로 보낸다.
            _captchaAnswer = null;
            _captchaBusy = false;
        }
    }

    /// <summary>
    /// 비밀번호를 바꾼다. 서버로 가기 전에 네 가지를 먼저 본다.
    /// </summary>
    private async Task SubmitAsync()
    {
        if (string.IsNullOrEmpty(_old) || string.IsNullOrEmpty(_new))
        {
            Warn("지금 비밀번호와 새 비밀번호를 모두 넣으십시오.");
            return;
        }

        if (!string.Equals(_new, _confirm, StringComparison.Ordinal))
        {
            Warn("새 비밀번호와 확인이 다릅니다.");
            return;
        }

        if (string.Equals(_old, _new, StringComparison.Ordinal))
        {
            // 서버도 거부하지만, 90일마다 바꾸라면서 같은 값을 받아 주면 정책이 아무 일도 하지 않는다.
            Warn("지금 쓰는 비밀번호와 다른 값으로 넣으십시오.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_captchaAnswer))
        {
            // 서버도 빈 답을 거절하지만, 거절은 토큰을 한 번 태우므로 여기서 막아 새 그림을 안 받게 한다.
            Warn("보안 문자를 입력하십시오.");
            return;
        }

        _notice = null;
        _tone = NoticeTone.Info;
        _busy = true;

        try
        {
            await Gateway.PostAsync(
                "auth/user/change-password",
                new
                {
                    oldPassword = _old,
                    newPassword = _new,
                    captchaToken = _captchaToken,
                    captchaAnswer = _captchaAnswer,
                });

            _changed = true;
            _old = null;
            _new = null;
            _confirm = null;
            _captchaAnswer = null;

            // 만료 안내를 걷는다. 방금 바꿨으니 사실이 아니고, 남겨 두면 바꿨는지 아닌지 알 수 없다.
            _expiryText = null;
        }
        catch (ApiException ex)
        {
            // 캡차를 틀린 것과 비밀번호를 틀린 것을 갈라 말한다 — 뭉뚱그리면 무엇을 고칠지 알 수 없다.
            _notice = IsCaptchaFailure(ex)
                ? $"보안 문자가 맞지 않습니다 — {ex.Message}"
                : $"비밀번호를 바꾸지 못했습니다 — {ex.Message}";
            _tone = NoticeTone.Error;

            // 토큰은 맞든 틀리든 한 번 쓰면 죽는다. 실패한 자리에서 새 그림을 주지 않으면 다음 시도가 반드시 또 틀린다.
            await LoadCaptchaAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>이번에는 넘어간다. 미룬 기한은 토큰 클레임으로 나가므로 토큰을 한 번 갱신해야 게이트웨이가 통과시킨다.</summary>
    private async Task DeferAsync()
    {
        if (_deferBusy)
        {
            return;
        }

        _deferBusy = true;
        try
        {
            await Gateway.PostAsync("auth/user/password/defer", new { });

            // 갱신이 실패하면 새 클레임이 없는 옛 토큰으로 가게 되어 가려던 화면이 403 이다. 그때는 여기 남겨 둔다.
            if (!await Gateway.RenewTokenAsync())
            {
                Warn("미뤘지만 적용하지 못했습니다. 다시 로그인한 뒤 이용해 주십시오.");
                await LoadDeferAsync();
                return;
            }

            // forceLoad: BareLayout 에서 업무 레이아웃으로 넘어간다. 인증 쿠키는 그대로라 갱신한 토큰도 따라온다.
            Navigation.NavigateTo(_returnUrl, forceLoad: true);
        }
        catch (ApiException ex)
        {
            _notice = $"미루지 못했습니다 — {ex.Message}";
            _tone = NoticeTone.Error;
            await LoadDeferAsync();
        }
        finally
        {
            _deferBusy = false;
        }
    }

    /// <summary>서버가 캡차 때문에 거절했는가. AuthServer 가 코드 <c>CAPTCHA</c> 로 따로 돌려준다.</summary>
    private static bool IsCaptchaFailure(ApiException ex) =>
        string.Equals(ex.Code, "CAPTCHA", StringComparison.OrdinalIgnoreCase);

    /// <summary>서버까지 가지 않고 막은 것. 화면에 남겨 둔다.</summary>
    private void Warn(string text)
    {
        _notice = text;
        _tone = NoticeTone.Warning;
    }

    /// <summary>로그아웃 폼을 제출해 로그인 화면으로 보낸다. 그냥 두면 안 되는 까닭은 머리말에 있다.</summary>
    private Task ReloginAsync() =>
        // 이 줄도 getElementById(…).submit 이라 아무 일도 하지 않았다. UserMenu.LogoutAsync 주석 참고.
        Js.InvokeVoidAsync("jsiniForm.submit", "jsini-password-logout").AsTask();

    /// <summary>auth/user/info 에서 만료 안내에 필요한 칸만 꺼낸다. 포털관리의 UserInfoDto 를 쓰지 않는다. 셸은 업무 모듈의 타입을 모르고, 그 DTO 에는 이 칸들이 없다.</summary>
    private sealed class PasswordStatus
    {
        /// <summary>만료로 보는 기간(일). 설정 <c>Auth:PasswordExpiryDays</c> 값이다.</summary>
        public int? PasswordExpiryDays { get; set; }

        /// <summary>남은 날. 이미 지났으면 음수일 수 있다.</summary>
        public int? PasswordDaysRemaining { get; set; }

        /// <summary>지금 막혀 있는가.</summary>
        public bool PasswordExpired { get; set; }
    }

    /// <summary>서버가 낸 캡차 한 문제. 정답은 들어 있지 않다.</summary>
    private sealed class CaptchaChallenge
    {
        public string? Token { get; set; }

        /// <summary>PNG 의 data URI.</summary>
        public string? Image { get; set; }
    }

    /// <summary>「다음에 변경」을 몇 번·며칠 더 쓸 수 있나.</summary>
    private sealed class DeferStatus
    {
        public int MaxCount { get; set; }

        public int RemainingCount { get; set; }

        public int Days { get; set; }
    }
}
