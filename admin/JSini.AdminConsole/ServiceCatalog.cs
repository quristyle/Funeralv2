namespace JSini.AdminConsole;

/// <summary>compose 서비스 이름에 사람이 읽을 이름과 차례를 붙인다.</summary>
/// <remarks>
/// **이름이 없어도 목록에서 빠지지 않는다.** 새 서비스가 붙었는데 이 표에 없으면 compose 이름
/// 그대로 맨 뒤에 선다 — 표에 적는 것을 빠뜨렸다고 제어판에서 안 보이면, 하필 아무도 모르는
/// 그 서비스를 켤 길이 없어진다.
///
/// 차례는 「죽었을 때 무엇부터 보는가」다. 게이트웨이와 프론트 둘이 맨 위인 것은 그 셋 중
/// 하나만 죽어도 사람에게는 「포털이 안 열린다」 하나로 보이기 때문이다.
/// </remarks>
public static class ServiceCatalog
{
    private static readonly (string Key, string Name, string Role)[] Known =
    [
        ("gateway",  "API Gateway",       "모든 요청이 지나는 길. 이것이 죽으면 아래가 전부 빨갛다"),
        ("portal",   "업무 포털 셸",       "portal.jsini.co.kr — Blazor 셸(업무 모듈 여덟)"),
        ("web",      "회사 소개 사이트",   "jsini.co.kr — 정적 SSR"),
        ("auth",     "AuthServer",        "인증 · JWT 발급 · 공통코드 · 메뉴"),
        ("funeral",  "funeralv2Api",      "장례식장 업무 API · 장비 실시간 허브"),
        ("file",     "FileServer",        "파일 올리기 · 변환 · 내려받기"),
        ("helpdesk", "HelpDeskServer",    "헬프데스크 · 요청/WBS · 일정"),
        ("projmng",  "ProjMngServer",     "프로젝트관리 · WBS · AI 작업"),
        ("site",     "SiteServer",        "회사 소개 사이트 백엔드 · 문의 접수"),
        ("notify",   "NotificationServer", "푸시 · 이메일 발송"),
        ("life",     "LifeEnvServer",     "생활과환경 · 기상 · 생일"),
        ("cargo",    "CargoTrustServer",  "운송관리 · 거래처 신뢰정보"),
        ("ai",       "AIAgentServer",     "AI 에이전트 · 번역 · RAG"),
        ("mcp",      "McpServer",         "MCP 도구 · 웹 검색 · 본문 가져오기"),
        ("console",  "운영 제어판",        "이 화면. 스스로는 끄지 못한다"),
    ];

    private static readonly Dictionary<string, (string Name, string Role, int Order)> Map =
        Known.Select((x, i) => (x.Key, x.Name, x.Role, Order: i))
             .ToDictionary(x => x.Key, x => (x.Name, x.Role, x.Order), StringComparer.OrdinalIgnoreCase);

    public static string NameOf(string service)
        => Map.TryGetValue(service, out var v) ? v.Name : service;

    public static string RoleOf(string service)
        => Map.TryGetValue(service, out var v) ? v.Role : string.Empty;

    /// <summary>모르는 서비스는 맨 뒤로. 머리말 참고 — 빼지는 않는다.</summary>
    public static int OrderOf(string service)
        => Map.TryGetValue(service, out var v) ? v.Order : int.MaxValue;
}
