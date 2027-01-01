using AuthServer.Data;
using AuthServer.Endpoints;
using AuthServer.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using AuthServer.Services;
using System.Text;
using Spectre.Console;
using System.Reflection;
using JSini.Shared.Infrastructure.Middleware;
using Serilog;
using JSini.Shared.Infrastructure.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);



// 로컬 개별 설정을 위한 appsettings.Local.json 추가 (Git 제외)
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// ============================================================
// Serilog (로깅)
// ============================================================
// 다른 서비스(funeralv2Api·FileServer·HelpDeskServer)와 로그 형식을 맞춘다.
// 장애를 쫓을 때 서비스마다 로그 모양이 다르면 시간이 배로 든다.
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Host.UseSerilog();



// 1. 데이터베이스 구성 (PostgreSQL & EF Core)
var connectionString = builder.Configuration.GetConnectionString("jsinicore") 
                    ?? builder.Configuration["jsinicore"] 
                    ?? Environment.GetEnvironmentVariable("jsinicore");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, x => x.MigrationsHistoryTable("__EFMigrationsHistory", "scom")));

// 2. JWT 인증 구성 (AuthServer 자체 엔드포인트 보호용)
// 키는 appsettings.Local.json(git 제외)에만 있다. 없으면 기동에 실패한다 — 설정이 비어도 조용히 기본 키로 돌지 않게 한다.
var jwtKey = JSini.Shared.Infrastructure.JwtKeyGuard.Require(
    builder.Configuration, "JwtSettings:SecretKey", "AuthServer");
var key = Encoding.ASCII.GetBytes(jwtKey);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidIssuer = "funeralv2-auth",
            ValidAudience = "funeralv2-services",
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();


// ============================================================
// 3. 애플리케이션 비즈니스 서비스 등록 (의존성 주입)
// ============================================================
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITimezoneService, TimezoneService>();
// 사이드바 메뉴 트리는 사용자마다 다르지 않아 한 벌만 들고 돌려 쓴다 — 포털이 모듈을 넘나들 때마다 다시 읽지 않게.
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IEmailVerificationService, EmailVerificationService>();
builder.Services.AddSingleton<MenuTreeCache>();

builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IMenuFavoriteService, MenuFavoriteService>();

// 메뉴 사용기록. 쌓는 쪽은 포털 셸이 화면을 열 때마다 부르고, 보는 쪽은
// 포털관리의 「메뉴 사용기록」 화면이다.
builder.Services.AddScoped<IMenuUsageService, MenuUsageService>();

// 차단 접근기록. 쌓는 쪽은 포털 셸이 권한 밖의 주소를 막을 때마다 부르고,
// 보는 쪽은 포털관리의 「차단 접근기록」 화면이다.
builder.Services.AddScoped<IBlockedAccessService, BlockedAccessService>();

// 「이 화면을 볼 수 있는 사람인가」를 사이드바와 같은 표에 묻는다.
// singleton 인 것은 1분 캐시를 요청마다 새로 만들지 않기 위해서다.
builder.Services.AddSingleton<MenuViewAccess>();

// 보고서 메일 배치. 고를 수 있는 보고서 목록은 메뉴에서 읽고, 보내는 일은
// 알림 서버로 넘긴다 — 자세한 것은 `ReportMailService` 머리말.
builder.Services.AddScoped<IReportMailService, AuthServer.Services.ReportMailService>();
builder.Services.AddScoped<AuthServer.Services.ReportMailSender>();

// 때가 된 배치를 찾아 보내는 발송기. **배치 줄이 없으면 아무 일도 안 한다** —
// `ReportMail:Enabled` 를 false 로 두면 아예 돌지 않는다.
builder.Services.AddHostedService<AuthServer.Services.ReportMailDispatcher>();

// 내부 장비(그리드 중계 192.168.219.229 · jin sm 192.168.219.224) Ping 감시 — 두절·두절 지속·복구를 SERVER_PING 이벤트로 알린다.
// 주기와 문턱은 `ServerPing` 설정이고, 받는 사람은 알림관리 정책이 정한다.
builder.Services.AddHttpClient(AuthServer.Services.ServerPingWatcher.NotifyClient, (sp, c) =>
{
    var baseUrl = sp.GetRequiredService<IConfiguration>()["Notify:BaseUrl"] ?? "http://127.0.0.1:5460";
    c.BaseAddress = new Uri(baseUrl.TrimEnd('/'));
    c.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHostedService<AuthServer.Services.ServerPingWatcher>();
builder.Services.AddScoped<IRoleAssignmentService, RoleAssignmentService>();
// 로그인과 갱신이 **같은 코드로** 토큰을 만들게 한다 (AccessTokenFactory 머리말 참고).
builder.Services.AddScoped<AccessTokenFactory>();
// 아이디 단위 로그인 잠금 — 로그인 · 대리 로그인 · 잠금화면 · 비밀번호 변경이 함께 쓴다.
builder.Services.AddScoped<LoginThrottle>();
// 「다음에 변경」. 토큰을 만들 때도 읽으므로 AccessTokenFactory 와 같은 수명이어야 한다.
builder.Services.AddScoped<PasswordDeferService>();
// 비밀번호 변경 화면의 자체 캡차. 쓴 토큰을 IMemoryCache 에 적어 두므로 싱글턴이다(위 AddMemoryCache).
builder.Services.AddSingleton<JSini.Shared.Infrastructure.Captcha.ICaptchaService,
    JSini.Shared.Infrastructure.Captcha.CaptchaService>();
// 「이 사람이 맞다」 뒤의 뒤처리 한 벌. 비밀번호 로그인과 패스키 로그인이 함께 쓴다.
builder.Services.AddScoped<LoginCompletion>();
// 패스키(지문·얼굴). 도전값 보관에 IMemoryCache 를 쓴다(위 AddMemoryCache).
builder.Services.AddScoped<WebAuthnService>();

// 소셜 로그인(구글·네이버·카카오). 공급자 주소와 응답 칸 이름까지 설정에서 읽는다 —
// 그래야 공급자를 하나 더 붙일 때 appsettings 한 덩이로 끝난다(SocialProviderOptions).
// 비밀 열쇠는 secrets.env / appsettings.Local.json 으로만 들어온다.
builder.Services.Configure<AuthServer.DTOs.SocialLoginOptions>(
    builder.Configuration.GetSection("Auth:Social"));
builder.Services.AddScoped<SocialLoginService>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<ISystemMenuService, SystemMenuService>();
builder.Services.AddScoped<II18nResourceService, I18nResourceService>();
builder.Services.AddScoped<ICompanyService, CompanyService>();
builder.Services.AddScoped<CompanyUsageManagerService>();
builder.Services.AddScoped<ICommonCodeService, CommonCodeService>();
builder.Services.AddScoped<IBizSelectConfigService, BizSelectConfigService>();
builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();
builder.Services.AddScoped<INoticeService, NoticeService>();
// 공지를 공개로 두면 첨부도 공개로 본다 (결정 D-S10). NoticeService 가 저장할 때마다 부른다.
builder.Services.AddScoped<IPublicFileSyncService, PublicFileSyncService>();

// 도움말 — F.A.Q(관리자가 쓰고 모두가 읽는다) · Q&A(누구나 묻고 관리자가 답한다)
builder.Services.AddScoped<IFaqService, FaqService>();
builder.Services.AddScoped<IQnaService, QnaService>();
// 자료실 — 관리자가 올리고 모두가 설명을 읽고 내려받는다(F.A.Q 와 같은 권한 방식).
builder.Services.AddScoped<IHelpArchiveService, HelpArchiveService>();
// 메뉴 기준 권한 현황(/auth/menu-role). 읽기만 한다 — 저장은 role-permission · role-scope 를 쓴다.
builder.Services.AddScoped<IMenuRoleService, MenuRoleService>();

// 접속 기록 — 계정 정보 화면의 '활동' 이 이 값을 읽는다
builder.Services.AddScoped<ILoginLogService, LoginLogService>();

// 마지막 사용시각 — 「들어온 때」(last_login_at)와 따로 「마지막으로 무언가를
// 한 때」를 계정에 찍는다. 계정 관리 목록이 안 쓰는 계정을 가려내는 값이다.
builder.Services.AddScoped<IAccountActivityService, AccountActivityService>();

// 화면 환경설정 — 계정에 붙여 두어 어느 PC 에서 로그인해도 따라오게 한다.
// 헤더 톱니의 드로어와 /setting/environment 가 같은 값을 읽고 쓴다.
builder.Services.AddScoped<IAccountPreferenceService, AccountPreferenceService>();

// 플레이어 릴리스 — GitHub 에 버전 태그를 만들어 릴리스 워크플로를 깨운다.
// 토큰은 appsettings.Local.json(git 제외)에만 둔다. 값이 없으면 화면이 안내만 띄우고
// 서버는 정상 기동한다 — 이 기능을 안 쓰는 환경에서도 떠야 하기 때문이다.
// 생일 축하 푸시 (D-G1a) — NotificationServer 의 기존 /notifications/push 를 부른다.
builder.Services.AddHttpClient<AuthServer.Services.BirthdayNotifyClient>();

// 계정 안내 메일 (비밀번호 재설정 · 가입 신청·승인). 같은 NotificationServer 의
// /emails/send 를 부른다. 실패를 삼키지 않는 이유는 그 클래스 주석에 있다.
builder.Services.AddHttpClient<AuthServer.Services.AccountMailClient>();

// 가입 신청 앱푸시 — 메일과 짝으로 관리자에게 곧바로 알린다. 같은 /notifications/push.
builder.Services.AddHttpClient<AuthServer.Services.SignupNotifyClient>();

// 소셜 프로필 사진 → FileServer → 계정 대표 사진. 바깥 사진을 받는 통과
// FileServer 를 부르는 통을 나눈다 — 받는 쪽은 짧게 끊고 쿠키·자동 이동을 끈다.
builder.Services.AddHttpClient(AuthServer.Services.SocialAvatarImporter.PictureClient, c =>
    {
        c.Timeout = TimeSpan.FromSeconds(8);
        c.DefaultRequestHeaders.UserAgent.ParseAdd("JSini-Portal/1.0");
    })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
    });
builder.Services.AddHttpClient(AuthServer.Services.SocialAvatarImporter.FileClient, (sp, c) =>
{
    var baseUrl = sp.GetRequiredService<IConfiguration>()["FileServer:BaseUrl"] ?? "http://127.0.0.1:5350";
    c.BaseAddress = new Uri(baseUrl.TrimEnd('/'));
    c.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<AuthServer.Services.SocialAvatarImporter>();
builder.Services.AddSingleton<AuthServer.Services.MailPhotoToken>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<ISignupService, SignupService>();

builder.Services.Configure<AuthServer.DTOs.GitHubOptions>(
    builder.Configuration.GetSection("GitHub"));
builder.Services.AddHttpClient();
builder.Services.AddScoped<IPlayerReleaseService, PlayerReleaseService>();



// [헬스체크]
// 게이트웨이의 능동 헬스체크와 오케스트레이터(K8s/로드밸런서)의 liveness 프로빙 대상.
// 인증 없이 접근 가능해야 하므로 별도 정책을 걸지 않는다.
builder.Services.AddHealthChecks();


// ── 딸린 것: DB ────────────────────────────────────────────
//
// 프로세스가 살아 있는 것과 서비스가 **제 일을 하는 것**은 다르다.
// DB 가 끊기면 이 서비스는 사실상 아무것도 못 하므로 Unhealthy(503) 로 본다
// (LLM 처럼 일부 기능만 막히는 경우는 Degraded 를 쓴다).
//
// 상태 화면이 '연결 대상' 줄로 보여 준다. 30초 캐시 · 3초 타임아웃은 도우미가 맡는다.
builder.Services.AddHealthChecks()
    .AddDependencyCheck("database", async (sp, ct) =>
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var canConnect = await db.Database.CanConnectAsync(ct);
        return canConnect
            ? HealthCheckResult.Healthy("DB 에 연결됩니다.")
            : HealthCheckResult.Unhealthy("DB 에 연결할 수 없습니다.");
    });

var app = builder.Build();

// ── 계정 안내 메일이 나갈 수 있는 설정인지 기동 때 한 번 본다 ──
// 메일이 못 나가도 화면은 「보냈습니다」를 띄우므로 로그에서만 드러난다. 개발 기본값이면 컨테이너 안에서 닿지 않는 주소를 적으므로 Notify__BaseUrl · Portal__BaseUrl 을 compose 로 넣는다.
// 기동을 막지는 않는다.
if (!app.Environment.IsDevelopment())
{
    var startupLog = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("AccountMail");

    var notifyUrl = app.Configuration["Notify:BaseUrl"] ?? "http://127.0.0.1:5460";
    var portalUrl = app.Configuration["Portal:BaseUrl"] ?? "http://localhost:5557";

    if (notifyUrl.Contains("127.0.0.1", StringComparison.Ordinal)
        || notifyUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase))
    {
        startupLog.LogWarning(
            "Notify:BaseUrl 이 아직 개발 기본값입니다 ({Url}). 컨테이너 안에서는 자기 자신을 가리켜 "
            + "계정 안내 메일(비밀번호 찾기·가입 신청)과 생일 푸시가 나가지 못합니다. "
            + "compose 에 Notify__BaseUrl=http://notify:8080 을 넣으세요.", notifyUrl);
    }

    if (portalUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase))
    {
        startupLog.LogWarning(
            "Portal:BaseUrl 이 아직 개발 기본값입니다 ({Url}). 비밀번호 재설정 메일에 이 주소가 실려 나가면 "
            + "받는 사람이 링크를 열 수 없습니다. compose 에 Portal__BaseUrl 로 바깥 도메인을 넣으세요.",
            portalUrl);
    }
}

// 요청 한 줄 로그. 다른 서비스와 같은 형식으로 남긴다.
app.UseSerilogRequestLogging();

// 헬스체크 엔드포인트. 프로세스가 요청을 처리할 수 있는 상태인지만 보고한다.
app.MapJsiniHealthChecks();


if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseGlobalExceptionHandler();

app.UseAuthentication();
app.UseAuthorization();

// /system · /server-ping 같은 관리 경로는 처리기가 신원을 안 보므로 경로 단위로 막는다.
app.UseMiddleware<AuthServer.Services.AdminPathGuardMiddleware>();

// 엔드포인트 등록
app.MapAuthEndpoints();

// 로그인하지 않은 사람이 부르는 둘. 게이트웨이가 시도 제한을 걸어 둔다.
app.MapPasswordResetEndpoints();
app.MapSignupEndpoints();

// 패스키(지문·얼굴). 로그인 경로 둘만 익명이고 나머지는 로그인한 사람만 부른다.
app.MapWebAuthnEndpoints();

// 소셜 로그인(구글·네이버·카카오). 공급자 목록·인가 주소·로그인 셋이 익명이고,
// 연결·끊기는 로그인한 사람만 부른다.
app.MapSocialLoginEndpoints();


app.MapUserEndpoints();
app.MapMenuEndpoints();
app.MapMenuFavoriteEndpoints();

// 위 셋을 한 번에 내려보내는 자리. 포털 레이아웃이 뜰 때 이것만 부른다.
app.MapPortalBootstrapEndpoints();
app.MapRoleScopeEndpoints();
app.MapTimezoneEndpoints();
app.MapSystemEndpoints();
app.MapCompanyEndpoints();
app.MapCompanyUsageManagerEndpoints();
app.MapCommonCodeEndpoints();
app.MapRolePermissionEndpoints();
app.MapNoticeEndpoints();
app.MapFaqEndpoints();
app.MapQnaEndpoints();
app.MapHelpArchiveEndpoints();
app.MapMenuRoleEndpoints();
app.MapPlayerReleaseEndpoints();
app.MapDeployStatusEndpoints();
app.MapServerPingEndpoints();

// 포털 프론트가 잡은 미처리 예외. 넣는 길은 익명(공유 비밀)이고 꺼내는 길은
// 관리자만이다 — 오류 화면의 추적 번호로 까닭을 찾는 자리.
app.MapPortalErrorEndpoints();
// 메뉴 사용기록. 넣는 길은 로그인한 사람 누구나(자기가 연 화면이다)이고
// 꺼내는 길은 그 메뉴를 볼 수 있는 역할만이다.
app.MapMenuUsageEndpoints();
// 차단 접근기록. 넣는 길은 로그인한 사람 누구나다 — **적히는 일이 곧 권한이
// 없다는 사실**이라 여기서 또 권한을 따지면 가장 보고 싶은 줄이 먼저 빠진다.
app.MapBlockedAccessEndpoints();
// 보고서 메일 배치. 게이트웨이가 /api/auth/** 를 익명으로 열어 두므로
// 이 길은 서버가 메뉴 권한으로 스스로 막는다(엔드포인트 머리말).
app.MapReportMailEndpoints();
// 생일 — 정본은 계정(scom.accounts)이고 여기서는 조회 · 축하 메시지만 낸다 (A안).
app.MapBirthdayEndpoints();
// 만다라트 — 계정별 9x9 목표 계획표.
app.MapMandalartEndpoints();


string GetServerName()
{
    return Environment.GetEnvironmentVariable("SERVER_NAME")
        ?? Assembly.GetEntryAssembly()?.GetName().Name
        ?? typeof(Program).Namespace
        ?? "API";
}

app.Lifetime.ApplicationStarted.Register(() =>
{var serverName = GetServerName();
    var env = app.Environment.EnvironmentName;
    var pid = Environment.ProcessId;

    // 🔥 서버명 기반 색상 자동 매핑
    var color = serverName.ToUpper() switch
    {
        "GATEWAY" => Color.Cyan,
        "FUNERALV2" => Color.Green,
        "PAYMENT" => Color.Yellow,
        "AUTH" => Color.Magenta,
        _ => Color.White
    };

    // 🔥 환경 색상
    var envColor = env switch
    {
        "Development" => Color.Green,
        "Staging" => Color.Yellow,
        "Production" => Color.Red,
        _ => Color.Grey
    };

    // 🚀 Figlet 배너
    AnsiConsole.Write(
        new FigletText(serverName + "")
            .Color(color)
            .Centered());

    // 🌐 URL + PORT
    var urlLines = app.Urls.Select(url =>
    {
        try
        {
            var uri = new Uri(url);
            return $"[blue]🌐 {url}[/]  [grey](PORT: {uri.Port})[/]";
        }
        catch
        {
            return $"[blue]🌐 {url}[/]";
        }
    });

    // 📦 패널 내용
    var panelContent =
        $"[bold {color}]{serverName} SERVICE STARTED[/]\n" +
        $"[yellow]PID:[/] {pid}\n" +
        $"[bold {envColor}]ENV:[/] {env}\n\n" +
        string.Join("\n", urlLines);

    var panel = new Panel(panelContent)
        .Border(BoxBorder.Double)
        .BorderColor(color)
        .Padding(1, 1);

    AnsiConsole.Write(panel);

    // 하단 구분선
    AnsiConsole.Write(
        new Rule($"[bold {color}]READY[/]")
            .RuleStyle(color.ToString())
            .Centered());
});


app.Run();
