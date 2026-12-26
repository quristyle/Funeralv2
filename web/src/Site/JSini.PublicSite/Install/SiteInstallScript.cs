using System.Text.RegularExpressions;

namespace JSini.PublicSite.Install;

/// <summary>
/// 자료실의 화면 캡처(quriCapture) · 화면 녹화(QuriRecord) 설치·삭제 스크립트. 명령을 <c>curl -fsSL jsini.co.kr/capture.sh | sh</c> ·
/// <c>irm jsini.co.kr/capture.ps1 | iex</c> 로 짧게 두고, 판과 파일 주소는 스크립트가 자료실 조각(<c>/downloads/*.manifest.json</c>)에서 읽는다.
/// 포털의 플레이어 스크립트(<c>JSini.Web.Shell.Install.PlayerInstallScript</c>)와 같은 꼴이지만 이 사이트는 공유 프로젝트를 참조하지 않아 따로 둔다.
/// </summary>
public static partial class SiteInstallScript
{
    /// <summary>주소 → (묶어 둔 스크립트, Windows 에서 할 일). irm | iex 에는 옵션을 넘길 길이 없어 Windows 삭제는 주소로 가른다.</summary>
    public static readonly IReadOnlyDictionary<string, (string Resource, string? Action)> Routes =
        new Dictionary<string, (string, string?)>(StringComparer.Ordinal)
        {
            ["/capture.sh"] = ("capture-install.sh", null),
            ["/capture.ps1"] = ("capture-install.ps1", "install"),
            ["/capture-uninstall.ps1"] = ("capture-install.ps1", "uninstall"),
            ["/record.sh"] = ("record-install.sh", null),
            ["/record.ps1"] = ("record-install.ps1", "install"),
            ["/record-uninstall.ps1"] = ("record-install.ps1", "uninstall"),
        };

    private const string SitePlaceholder = "__SITE__";
    private const string ActionPlaceholder = "__ACTION__";

    /// <summary>호스트 헤더는 손님이 정한다. 스크립트 안 따옴표 속에 들어가므로 주소에 쓰이는 글자만 받는다.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9.\-]+(:\d{1,5})?$")]
    private static partial Regex SafeHost();

    /// <summary>스크립트가 조각을 읽을 주소 — 요청이 들어온 사이트 자신이다. nginx 가 TLS 를 끝내므로 X-Forwarded-Proto 를 먼저 본다.</summary>
    public static string? SiteBase(HttpRequest request)
    {
        var host = request.Host.Value ?? string.Empty;
        if (!SafeHost().IsMatch(host)) return null;

        var proto = request.Headers["X-Forwarded-Proto"].ToString().Split(',')[0].Trim().ToLowerInvariant();
        var scheme = proto is "http" or "https" ? proto : request.Scheme;
        return $"{scheme}://{host}";
    }

    /// <summary>줄 끝은 LF 로 고정한다 — CRLF 가 섞이면 sh 가 <c>$'\r'</c> 로 죽는다. ps1 만 CRLF 로 내린다.</summary>
    public static string Render(string resource, string siteBase, string? action)
    {
        using var stream = typeof(SiteInstallScript).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"설치 스크립트가 어셈블리에 없습니다: {resource}");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().Replace("\r\n", "\n").Replace(SitePlaceholder, siteBase);
        if (action is not null) text = text.Replace(ActionPlaceholder, action);
        return resource.EndsWith(".ps1", StringComparison.Ordinal) ? text.Replace("\n", "\r\n") : text;
    }

    public static IResult Serve(HttpContext context, string resource, string? action)
    {
        var site = SiteBase(context.Request);
        context.Response.Headers.CacheControl = "no-store";
        return site is null
            ? Results.Text("잘못된 호스트입니다.\n", "text/plain; charset=utf-8", statusCode: 400)
            : Results.Text(Render(resource, site, action), "text/plain; charset=utf-8");
    }
}
