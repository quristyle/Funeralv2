namespace AuthServer.DTOs;

/// <summary>
/// 플레이어 릴리스 설정. <c>appsettings.json</c> 의 <c>GitHub</c> 절을 읽는다.
/// </summary>
/// 토큰은 appsettings.Local.json(git 제외)에만 둔다 — 값이 없으면 화면이 안내만 띄우고 기동은 막지 않는다.
public class GitHubOptions
{
    /// <summary>저장소 소유자 (예: <c>quristyle</c>)</summary>
    public string Owner { get; set; } = string.Empty;

    /// <summary>저장소 이름 (예: <c>Funeralv2</c>)</summary>
    public string Repo { get; set; } = string.Empty;

    /// <summary>
    /// 개인용 액세스 토큰. <c>repo</c> 와 <c>workflow</c> 권한이 필요하다.
    /// 태그를 만들려면 <c>contents:write</c>, 워크플로를 보려면 <c>actions:read</c> 다.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>태그를 붙일 기준 브랜치</summary>
    public string Branch { get; set; } = "main";

    /// <summary>설정이 실제로 채워져 있는가. 자리표시자는 없는 것으로 본다.</summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Owner) &&
        !string.IsNullOrWhiteSpace(Repo) &&
        !string.IsNullOrWhiteSpace(Token) &&
        !Token.StartsWith("__SET_IN_", StringComparison.Ordinal);
}

/// <summary>릴리스 화면이 처음 그릴 때 필요한 것들</summary>
public class PlayerReleaseStatusDto
{
    /// <summary>서버에 GitHub 설정(특히 토큰)이 갖춰져 있는가</summary>
    public bool Configured { get; set; }

    /// <summary>설정이 없을 때 화면에 띄울 안내</summary>
    public string? SetupHint { get; set; }

    /// <summary>이 사용자가 릴리스를 낼 수 있는가 (<c>can_create</c>)</summary>
    public bool CanRelease { get; set; }

    /// <summary>저장소 표시용 (<c>owner/repo</c>)</summary>
    public string Repository { get; set; } = string.Empty;

    /// <summary>태그를 붙일 브랜치</summary>
    public string Branch { get; set; } = string.Empty;

    /// <summary>그 브랜치의 최신 커밋. 화면이 "무엇을 릴리스하는지" 보여 준다.</summary>
    public string? HeadSha { get; set; }

    /// <summary>최신 커밋 메시지 첫 줄</summary>
    public string? HeadMessage { get; set; }

    /// <summary>이미 나가 있는 버전 태그. 중복 입력을 막고 다음 번호를 짐작하게 한다.</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>가장 최근 릴리스 태그. 아직 없으면 null.</summary>
    public string? LatestRelease { get; set; }

    /// <summary>다음 버전 제안. 최신 태그의 끝자리를 하나 올린 값이다.</summary>
    public string? SuggestedVersion { get; set; }

    /// <summary>조회 중 생긴 문제(설정은 됐는데 GitHub 이 응답하지 않는 등)</summary>
    public string? Warning { get; set; }
}

/// <summary>릴리스 요청</summary>
public class PlayerReleaseRequestDto
{
    /// <summary>버전. <c>1.0.0</c> 형식으로 받는다. 앞의 <c>v</c> 는 서버가 붙인다.</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>
    /// 릴리스 노트. 비우면 워크플로의 <c>generate_release_notes</c> 가 만든다.
    /// 지금은 태그만 만들므로 이 값은 기록용이다.
    /// </summary>
    public string? Notes { get; set; }
}

/// <summary>릴리스 요청 결과</summary>
public class PlayerReleaseResultDto
{
    /// <summary>만들어진 태그 (<c>v1.0.0</c>)</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>태그가 가리키는 커밋</summary>
    public string Sha { get; set; } = string.Empty;

    /// <summary>사람에게 보여 줄 말</summary>
    public string Message { get; set; } = string.Empty;
}

/// <summary>워크플로 실행 한 건의 상태. 화면이 이것을 폴링한다.</summary>
public class PlayerReleaseRunDto
{
    /// <summary>보고 있는 태그</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>
    /// 아직 실행을 못 찾았는가.
    /// 태그 직후에는 GitHub 이 워크플로를 큐에 넣는 데 몇 초 걸리므로, 그 사이를 실패로 보이지 않게 구분한다.
    /// </summary>
    public bool Pending { get; set; }

    /// <summary>실행 번호 (<c>#12</c>)</summary>
    public int? RunNumber { get; set; }

    /// <summary><c>queued</c> · <c>in_progress</c> · <c>completed</c></summary>
    public string? Status { get; set; }

    /// <summary><c>success</c> · <c>failure</c> · <c>cancelled</c> …</summary>
    public string? Conclusion { get; set; }

    /// <summary>GitHub 실행 화면 주소</summary>
    public string? HtmlUrl { get; set; }

    /// <summary>갈래별 상태</summary>
    public List<PlayerReleaseJobDto> Jobs { get; set; } = new();

    /// <summary>끝났고 릴리스가 발행됐으면 그 주소</summary>
    public string? ReleaseUrl { get; set; }
}

/// <summary>워크플로 갈래(job) 하나</summary>
public class PlayerReleaseJobDto
{
    public string Name { get; set; } = string.Empty;
    public string? Status { get; set; }
    public string? Conclusion { get; set; }

    /// <summary>지금 돌고 있는 단계 이름. 끝났으면 null.</summary>
    public string? CurrentStep { get; set; }
}

/// <summary>
/// 최신 릴리스와 그 첨부 파일.
///
/// 다운로드 화면이 OS 별 카드에 파일을 짝지을 때 쓴다. 화면이 GitHub 을 직접 부르지 않고 서버 토큰으로 읽는다(익명 호출의 시간당 60회 한도를 피한다).
/// </summary>
public class PlayerReleaseLatestDto
{
    /// <summary>릴리스가 하나라도 있는가. 없으면 나머지는 비어 있다.</summary>
    public bool Published { get; set; }

    /// <summary>버전 태그 (<c>v1.0.1</c>)</summary>
    public string? TagName { get; set; }

    /// <summary>발행 시각</summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>GitHub 릴리스 화면 주소</summary>
    public string? HtmlUrl { get; set; }

    /// <summary>릴리스 목록 화면 주소. 「전체 버전 보기」가 연다.</summary>
    public string ReleasesUrl { get; set; } = string.Empty;

    /// <summary>첨부 파일들</summary>
    public List<PlayerReleaseAssetDto> Assets { get; set; } = new();

    /// <summary>설정이 없거나 GitHub 이 응답하지 않을 때 화면에 띄울 안내</summary>
    public string? Warning { get; set; }
}

/// <summary>릴리스에 첨부된 설치 파일 하나</summary>
public class PlayerReleaseAssetDto
{
    public string Name { get; set; } = string.Empty;

    /// <summary>브라우저가 바로 받는 주소. 공개 저장소라 인증이 필요 없다.</summary>
    public string DownloadUrl { get; set; } = string.Empty;

    /// <summary>판 번호를 뗀 이름(<c>ubuntu24-amd64.deb</c>). 포털의 <c>/dl/{이름}</c> 이 이것을 받아 늘 최신 판으로 넘긴다.</summary>
    public string ShortName { get; set; } = string.Empty;

    public long Size { get; set; }

    /// <summary>GitHub 이 세어 준 내려받은 횟수</summary>
    public int DownloadCount { get; set; }
}
