using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace JSini.Web.Shell.Install;

/// <summary>
/// 포털 <c>/p.sh</c> · <c>/p.ps1</c> 가 내주는 플레이어 설치 스크립트(삭제는 <c>/p.sh</c> 의 <c>uninstall</c> 옵션 · Windows 는 <c>/u.ps1</c>). 장비 앞에서 사람이 손으로 치는 일이 잦아
/// 명령은 <c>curl -fsSL portal.jsini.co.kr/p.sh | sh</c> 로 짧게 두고, 배포판 판별과 긴 주소는 스크립트가 맡는다.
/// 스크립트가 부르는 주소는 요청이 들어온 포털 자신이다 — 개발 장비에서 치면 운영이 아니라 그 장비로 간다.
/// </summary>
public static partial class PlayerInstallScript
{
    public const string ShellResource = "player-install.sh";
    public const string PowerShellResource = "player-install.ps1";
    public const string PowerShellUninstallResource = "player-uninstall.ps1";
    private const string Placeholder = "__PORTAL__";

    /// <summary>호스트 헤더는 손님이 정한다. 스크립트 안 따옴표 속에 들어가므로 주소에 쓰이는 글자만 받는다.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9.\-]+(:\d{1,5})?$")]
    private static partial Regex SafeHost();

    /// <summary>
    /// 스크립트 속 주소. nginx 가 TLS 를 끝내고 http 로 넘기므로 <c>X-Forwarded-Proto</c> 를 먼저 본다
    /// (셸은 ForwardedHeaders 를 쓰지 않는다). 못 믿을 호스트면 <c>null</c>.
    /// </summary>
    public static string? PortalBase(HttpRequest request)
    {
        var host = request.Host.Value ?? string.Empty;
        if (!SafeHost().IsMatch(host)) return null;

        var proto = request.Headers["X-Forwarded-Proto"].ToString().Split(',')[0].Trim().ToLowerInvariant();
        var scheme = proto is "http" or "https" ? proto : request.Scheme;
        return $"{scheme}://{host}";
    }

    /// <summary>묶어 둔 스크립트에 주소를 채운다. 줄 끝은 LF 로 고정한다 — CRLF 가 섞이면 sh 가 <c>$'\r'</c> 로 죽는다.</summary>
    public static string Render(string resource, string portalBase)
    {
        using var stream = typeof(PlayerInstallScript).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"설치 스크립트가 어셈블리에 없습니다: {resource}");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().Replace("\r\n", "\n").Replace(Placeholder, portalBase);
        return resource.EndsWith(".ps1", StringComparison.Ordinal) ? text.Replace("\n", "\r\n") : text;
    }

    public static IResult Serve(HttpRequest request, string resource)
    {
        var portal = PortalBase(request);
        return portal is null
            ? Results.Text("잘못된 호스트입니다.\n", "text/plain; charset=utf-8", statusCode: 400)
            : Results.Text(Render(resource, portal), "text/plain; charset=utf-8");
    }
}
