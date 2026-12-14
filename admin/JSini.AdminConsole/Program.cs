using System.Security.Claims;
using JSini.AdminConsole;
using JSini.AdminConsole.Docker;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

// ── 제어판은 **아무것도 참조하지 않는다** ───────────────────────────
//
// 이 앱이 하는 일이 「다른 것이 다 죽었을 때 그것을 되살리는 것」이다. 그래서 DB 도,
// 게이트웨이도, AuthServer 도 부르지 않는다 — 부르는 순간 그쪽이 죽으면 제어판도 못 뜨고,
// 하필 그때가 제어판이 필요한 때다. 읽고 쓰는 것은 도커 소켓 하나뿐이다.

builder.Services.AddSingleton<DockerEngine>();
builder.Services.AddSingleton<LoginGuard>();

// nginx 뒤에 선다. X-Forwarded-Proto 를 믿어야 https 로 판정하고, 그래야 Secure 쿠키가 선다.
// 신뢰 대역을 비우는 것은 이 컨테이너가 127.0.0.1 로만 공개되기 때문이다(compose 참고).
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// ── 쿠키 ────────────────────────────────────────────────────────────
//
// **포털이 이 화면을 iframe 으로 띄운다**(/embed/msa_console). 그러면 이 쿠키는 제3자 쿠키라,
// SameSite=Lax 로 두면 iframe 안에서 로그인해도 다음 요청에 안 실려 영영 로그인 화면이 돈다.
// None + Secure + Partitioned(CHIPS) 로 둔다 — 세 번째가 없으면 제3자 쿠키를 막아 둔 브라우저가
// 그대로 버린다. 그래도 안 되는 브라우저를 위해 끼운 화면에 「새 창으로 열기」가 있다(Embedded.razor).
//
// 개발 장비는 http 라 Secure 쿠키가 아예 안 실린다. 그래서 환경으로 가른다.
var crossSite = builder.Configuration.GetValue("Console:CrossSiteCookie", !builder.Environment.IsDevelopment());

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "jsini_console";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = crossSite ? SameSiteMode.None : SameSiteMode.Lax;
        o.Cookie.SecurePolicy = crossSite ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        if (crossSite) o.Cookie.Extensions.Add("Partitioned");

        o.ExpireTimeSpan = TimeSpan.FromHours(
            builder.Configuration.GetValue("Console:SessionHours", 8));
        o.SlidingExpiration = true;

        // 이 앱에 로그인 **화면**은 따로 없다 — 한 쪽짜리 정적 화면이 상태를 보고 스스로 갈린다.
        // 그러니 API 가 리다이렉트를 주면 안 된다. 그대로 두면 fetch 가 로그인 화면 HTML 을
        // 200 으로 받아 와 「알 수 없는 오류」로 보인다.
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseForwardedHeaders();

// ── 머리 ────────────────────────────────────────────────────────────
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;

    // 포털이 끼워 넣을 수 있어야 한다. `X-Frame-Options` 는 자리 하나만 받아서 쓸 수 없고,
    // frame-ancestors 가 그것을 이긴다(규격상 둘이 함께 있으면 CSP 가 이긴다).
    h["Content-Security-Policy"] =
        $"frame-ancestors 'self' {app.Configuration["Console:FrameAncestors"] ?? "https://portal.jsini.co.kr"}";
    h["X-Content-Type-Options"] = "nosniff";
    h["Referrer-Policy"] = "same-origin";

    // 제어판 화면과 응답은 캐시하지 않는다. 멈춘 서비스를 캐시된 「정상」으로 보면 안 된다.
    h["Cache-Control"] = "no-store";

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

// ── 나 자신 ─────────────────────────────────────────────────────────
//
// 이 앱도 compose 서비스 하나다. 스스로를 끄면 **되살릴 단추가 그 안에 있어서** 영영 못 켠다
// (사람이 서버에 ssh 로 들어가야 한다). 그래서 끄기·다시 시작에서만 뺀다 — 목록에는 남는다.
var protectedServices = app.Configuration.GetSection("Docker:Protected").Get<string[]>()
    ?? ["console"];

var stopSeconds = app.Configuration.GetValue("Docker:StopTimeoutSeconds", 15);

// ── 상태 확인 ───────────────────────────────────────────────────────
//
// 제어판 자신이 살아 있는지. 인증 없이 연다 — 로그인해야 보이는 상태 확인은 상태 확인이 아니다.
app.MapGet("/healthz", () => Results.Ok(new { status = "UP", at = DateTimeOffset.UtcNow }));

// ── 세션 ────────────────────────────────────────────────────────────

app.MapGet("/api/session", (ClaimsPrincipal me) => Results.Ok(new
{
    signedIn = me.Identity?.IsAuthenticated == true,
    user = me.Identity?.Name,
}));

app.MapPost("/api/session", async (
    LoginRequest body,
    HttpContext ctx,
    IConfiguration cfg,
    LoginGuard guard,
    ILoggerFactory logs) =>
{
    var log = logs.CreateLogger("Login");
    var from = ctx.Connection.RemoteIpAddress?.ToString() ?? "?";

    if (guard.IsLocked(from, out var until))
        return Results.Json(new { error = $"시도가 너무 잦습니다. {until:HH:mm:ss} (UTC) 뒤에 다시 해 주세요." }, statusCode: 429);

    // **임시 계정이다**(기본 quri / 1). 운영에서는 /srv/jsini/.env 의 CONSOLE_PASSWORD 가 덮는다.
    // 제대로 된 인증으로 바꿀 자리는 docs/msa-console.md 에 적어 두었다.
    var user = cfg["Console:Username"] ?? "quri";
    var pass = cfg["Console:Password"] ?? "1";

    if (!string.Equals(body.Username, user, StringComparison.Ordinal) ||
        !string.Equals(body.Password, pass, StringComparison.Ordinal))
    {
        guard.Fail(from);
        log.LogWarning("로그인 실패 {User} from {Ip}", body.Username, from);

        // 아이디가 틀렸는지 비밀번호가 틀렸는지 가르지 않는다.
        return Results.Json(new { error = "아이디 또는 비밀번호가 맞지 않습니다." }, statusCode: 401);
    }

    guard.Clear(from);

    var identity = new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, user)],
        CookieAuthenticationDefaults.AuthenticationScheme);

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity));

    log.LogInformation("로그인 {User} from {Ip}", user, from);
    return Results.Ok(new { signedIn = true, user });
});

app.MapDelete("/api/session", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Ok(new { signedIn = false });
});

// ── 서비스 목록 ─────────────────────────────────────────────────────

app.MapGet("/api/services", async (DockerEngine docker, CancellationToken ct) =>
{
    if (!docker.Available)
    {
        // 「목록이 비었다」와 「읽을 수 없었다」는 다르다. 가르지 않으면 소켓 마운트를 빠뜨린 것을
        // 「서비스가 하나도 없다」로 읽게 된다.
        return Results.Ok(new
        {
            available = false,
            reason = $"도커 소켓이 없습니다 ({docker.SocketPath}). 이 환경에서는 제어할 수 없습니다.",
            project = docker.Project,
            services = Array.Empty<object>(),
            at = DateTimeOffset.UtcNow,
        });
    }

    var rows = await docker.ListAsync(ct);

    var services = rows
        .OrderBy(r => ServiceCatalog.OrderOf(r.Service))
        .ThenBy(r => r.Service, StringComparer.OrdinalIgnoreCase)
        .Select(r => new
        {
            service = r.Service,
            name = ServiceCatalog.NameOf(r.Service),
            role = ServiceCatalog.RoleOf(r.Service),
            container = r.Name,
            state = r.State,
            status = r.Status,
            up = r.IsUp,
            image = r.Image,
            tag = r.Tag,
            createdAt = r.CreatedAt,
            self = protectedServices.Contains(r.Service, StringComparer.OrdinalIgnoreCase),
        })
        .ToArray();

    return Results.Ok(new
    {
        available = true,
        reason = (string?)null,
        project = docker.Project,
        services,
        at = DateTimeOffset.UtcNow,
    });
}).RequireAuthorization();

// ── 제어 ────────────────────────────────────────────────────────────

app.MapPost("/api/services/{service}/{action}", async (
    string service,
    string action,
    DockerEngine docker,
    ClaimsPrincipal me,
    HttpContext ctx,
    ILoggerFactory logs,
    CancellationToken ct) =>
{
    var log = logs.CreateLogger("Control");

    if (action is not ("start" or "stop" or "restart"))
        return Results.BadRequest(new { error = $"'{action}' 은 할 수 없는 동작입니다." });

    if (!docker.Available)
        return Results.BadRequest(new { error = "이 환경에는 도커 소켓이 없습니다." });

    // 끄기·다시 시작만 막는다. 켜기는 막을 까닭이 없고(이미 켜져 있다) 막으면 영영 못 켠다.
    if (action is "stop" or "restart" &&
        protectedServices.Contains(service, StringComparer.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            error = $"'{service}' 는 이 제어판 자신이라 여기서 끄거나 다시 시작할 수 없습니다. 서버에서 직접 하십시오.",
        });
    }

    var target = await docker.FindAsync(service, ct);
    if (target is null)
        return Results.NotFound(new { error = $"'{service}' 컨테이너를 찾지 못했습니다." });

    var who = me.Identity?.Name ?? "?";
    var from = ctx.Connection.RemoteIpAddress?.ToString() ?? "?";

    // **되돌릴 수 없는 일이 지나간 자리라 반드시 남긴다.** 컨테이너 로그(json-file)에 쌓이고,
    // 그것이 「누가 운영 서비스를 껐나」를 되짚는 유일한 흔적이다.
    log.LogInformation("{Action} {Service}({Container}) by {User} from {Ip}",
        action, service, target.Name, who, from);

    var result = action switch
    {
        "start" => await docker.StartAsync(target.Id, ct),
        "stop" => await docker.StopAsync(target.Id, stopSeconds, ct),
        _ => await docker.RestartAsync(target.Id, stopSeconds, ct),
    };

    if (!result.Ok)
    {
        log.LogWarning("{Action} {Service} 실패 — {Error}", action, service, result.Error);
        return Results.Json(new { error = result.Error }, statusCode: 502);
    }

    // 바뀐 뒤의 상태를 그대로 돌려준다 — 화면이 목록을 다시 받지 않아도 그 줄만 갈아 끼운다.
    var after = await docker.FindAsync(service, ct);
    return Results.Ok(new
    {
        service,
        action,
        changed = result.Changed,
        state = after?.State,
        status = after?.Status,
        up = after?.IsUp ?? false,
    });
}).RequireAuthorization();

// ── 로그 ────────────────────────────────────────────────────────────

app.MapGet("/api/services/{service}/logs", async (
    string service,
    DockerEngine docker,
    HttpContext ctx,
    CancellationToken ct) =>
{
    if (!docker.Available)
        return Results.BadRequest(new { error = "이 환경에는 도커 소켓이 없습니다." });

    var target = await docker.FindAsync(service, ct);
    if (target is null)
        return Results.NotFound(new { error = $"'{service}' 컨테이너를 찾지 못했습니다." });

    var tail = int.TryParse(ctx.Request.Query["tail"], out var t) ? Math.Clamp(t, 10, 2000) : 200;

    return Results.Ok(new
    {
        service,
        container = target.Name,
        tail,
        log = await docker.LogsAsync(target.Id, tail, ct),
    });
}).RequireAuthorization();

app.Run();

/// <summary>로그인 요청 본문.</summary>
internal sealed record LoginRequest(string Username, string Password);
