namespace AuthServer.DTOs;

public class ChangePasswordDto
{
    public string OldPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;

    /// <summary>캡차 문제의 토큰. <c>GET /user/password/captcha</c> 가 준 값 그대로.</summary>
    public string? CaptchaToken { get; set; }

    /// <summary>사람이 그림을 보고 친 글자.</summary>
    public string? CaptchaAnswer { get; set; }
}

/// <summary>비밀번호 변경 화면이 그릴 캡차 한 문제. 그림은 data URI 라 마크업에 그대로 박는다.</summary>
public class PasswordCaptchaDto
{
    public string Token { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
}

/// <summary>「다음에 변경」을 몇 번·며칠 더 쓸 수 있나.</summary>
public class PasswordDeferDto
{
    /// <summary>이번 주기에 미룰 수 있는 횟수. 0 이면 미루기가 꺼져 있다.</summary>
    public int MaxCount { get; set; }

    /// <summary>이미 미룬 횟수.</summary>
    public int UsedCount { get; set; }

    /// <summary>남은 횟수.</summary>
    public int RemainingCount { get; set; }

    /// <summary>한 번 미룰 때 늘어나는 날.</summary>
    public int Days { get; set; }

    /// <summary>한 번 더 미룰 수 있나.</summary>
    public bool CanDefer { get; set; }

    /// <summary>지금 미뤄 둔 기한 (UTC). 미룬 적이 없으면 null.</summary>
    public DateTime? DeferredUntil { get; set; }
}
