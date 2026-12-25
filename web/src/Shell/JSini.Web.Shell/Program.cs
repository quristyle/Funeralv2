using JSini.Web.Abstractions;
using JSini.Web.Http;
using JSini.Web.Components;
using JSini.Web.Components.Menu;
using JSini.Web.Shell.Components;
using JSini.Web.Shell.Routing;
using JSini.Web.Shell.Security;
using Piral.Blazor.Orchestrator;
using Piral.Blazor.Orchestrator.Loader;

var builder = WebApplication.CreateBuilder(args);

// appsettings.Local.json(git 제외)을 더한다. 개발용 로그인 미리 채우기(DevLogin)는 이 파일에만 둔다.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// ── 업무 MFE 모듈 검색 ──
// AddJSiniWebApp 보다 먼저 해야 한다(라우트 인벤토리가 모듈 어셈블리를 받아야 한다). 셸은 모듈 타입을 모르고 출력 폴더의 JSini.Web.*.dll 에서 IPortalModule 을 찾는다. csproj 의 ProjectReference 가 빠지면 0개다.
using var discoveryLoggerFactory = LoggerFactory.Create(logging =>
{
    logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
    logging.AddConsole();
});

var moduleRegistry = PortalModuleRegistry.DiscoverAndRegister(
    builder.Services,
    builder.Configuration,
    logger: discoveryLoggerFactory.CreateLogger<PortalModuleRegistry>());

// ── 셸 구성 ──
// 접두사를 비운다. 한 프로세스·한 라우터라 @page 가 곧 전체 경로다(/funeral/status).
builder.AddJSiniWebApp(
    routePrefix: string.Empty,
    routeAssemblies: [typeof(Program).Assembly, .. moduleRegistry.Assemblies]);

builder.Services.AddScoped<LoginService>();

// 로그인 전에 부르는 계정 경로(가입 신청 · 비밀번호 찾기). 토큰을 붙이지 않는 클라이언트를 쓴다.
builder.Services.AddScoped<AccountClient>();

// 셸이 기대하는 모듈 목록(appsettings 의 PortalApps). 진단 화면과 기동 대조에 쓴다.
var expectedApps = PortalApp.Read(builder.Configuration);
builder.Services.AddSingleton<IReadOnlyList<PortalApp>>(expectedApps);

// ── Piral.Blazor MFE 오케스트레이션 ──
// 모듈 컨테이너와 PageScripts/PageStyles 주입을 쓴다. 기본 MfDiscoveryLoaderService(feed.piral.cloud)는 기동 때마다 바깥으로 나가 아무것도 싣지 못하므로, 로컬 캐시 폴더(Microfrontends:CacheDir)만 보는 스냅샷 로더로 갈아 끼운다.
// 모듈은 빌드 시점에 합성되므로 그 폴더는 지금 비어 있다. 무중단 개별 배포가 필요해지면 모듈을 nupkg 파일럿으로 말아 이 폴더에 둔다.
builder.Services.AddMicrofrontends<MfSnapshotLoaderService>();
builder.Host.UseMicrofrontendContainers();

// 로그인 전용 클라이언트. AuthTokenHandler 를 거치지 않는다. 로그인 때는 토큰이 없고 Set-Cookie(리프레시 토큰)를 직접 읽어야 한다.
builder.Services.AddHttpClient(LoginService.HttpClientName, client =>
{
    var baseUrl = builder.Configuration["Gateway:BaseUrl"] ?? "http://localhost:5265/api/";
    client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    // 쿠키를 직접 다룬다. 자동 수집하면 핸들러 재사용으로 남의 리프레시 쿠키가 섞인다.
    UseCookies = false,
})
// 로그인한 사람의 주소를 게이트웨이로 넘긴다. 빠지면 로그인 속도 제한(IP 당 분당 10회)이 포털 컨테이너 하나로 묶여 열한 번째 사람부터 429 가 된다.
// 익명 클라이언트는 둘(이 로그인용, JSini.Web.Http 의 AnonymousClientName)이라 한쪽만 고치면 그쪽만 조용히 바뀐다. 둘 다 이 핸들러를 붙인다.
.AddHttpMessageHandler<ClientIpHandler>();

var app = builder.Build();

// ── 기동 진단 ─────────────────────────────────────────────────────
// 모듈이 0개여도 셸은 뜨고 업무 메뉴만 404 가 된다. 눈에 띄게 남긴다.
{
    var modules = moduleRegistry.Modules;
    var routes = app.Services.GetRequiredService<RouteInventory>();

    app.Logger.LogInformation(
        "JSini Piral.Blazor 셸 기동 — 모듈 {Modules}개 ({Keys}), 라우트 {Routes}개",
        modules.Count,
        string.Join(", ", modules.Select(m => m.Key)),
        routes.Paths.Count);

    // 기대 목록과 대조. 어긋난 쪽이 곧 "그 업무만 통째로 404" 다.
    var found = modules.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var missing = expectedApps.Where(a => !found.Contains(a.Key)).Select(a => a.Key).ToList();

    if (missing.Count > 0)
    {
        app.Logger.LogCritical(
            "셸이 기대한 업무 모듈이 실려 있지 않다: {Missing}. "
            + "그 업무 화면은 전부 404 가 된다 — 셸 csproj 의 '업무 MFE 모듈' "
            + "ProjectReference 와 모듈의 IPortalModule.Key 를 확인하라.",
            string.Join(", ", missing));
    }

    foreach (var app_ in expectedApps)
    {
        var module = modules.FirstOrDefault(m =>
            string.Equals(m.Key, app_.Key, StringComparison.OrdinalIgnoreCase));

        if (module is not null && module.RoutePrefix != app_.RoutePrefix)
        {
            app.Logger.LogCritical(
                "'{Key}' 접두사가 어긋난다: 셸 설정={Shell}, 모듈 선언={Module}",
                app_.Key, app_.RoutePrefix, module.RoutePrefix);
        }
    }
}

app.UseJSiniWebApp();
app.UseMicrofrontends();

app.MapGet("/.well-known/assetlinks.json", (HttpContext context, IWebHostEnvironment environment) =>
{
    var file = environment.WebRootFileProvider.GetFileInfo("android-assetlinks.json");
    if (!file.Exists)
    {
        return Results.NotFound();
    }

    context.Response.Headers.CacheControl = "no-store";
    return Results.File(file.CreateReadStream(), "application/json");
}).AllowAnonymous();

// 빈소 디스플레이 플레이어의 브라우저판(Flutter web). 파일은 배포가 wwwroot/player/ 에 넣고 MapStaticAssets 가 내준다 —
// 여기서는 폴더 주소(/player/)를 index.html 로 잇기만 한다. 포털과 같은 출처라야 /api/ 와 허브가 CORS 없이 닿는다.
// 장비 화면이라 로그인이 없다(장비 인증은 X-Device-Token 이 따로 한다). index.html 은 새 판을 바로 받게 캐시하지 않는다.
// 라우팅은 끝의 / 를 가리지 않아 /player 와 /player/ 가 한 엔드포인트다. 앱이 자기 주소를 기준으로 version.json 을
// 찾으므로 / 없이 열리면 엉뚱한 곳을 본다 — 그래서 여기서 갈라 / 를 붙여 보낸다(질의 문자열은 그대로).
app.MapGet("/player", async (HttpContext context, IWebHostEnvironment environment, IConfiguration configuration) =>
{
    if (!context.Request.Path.Value!.EndsWith('/'))
    {
        return Results.Redirect("/player/" + context.Request.QueryString);
    }

    var file = environment.WebRootFileProvider.GetFileInfo("player/index.html");
    if (file.Exists)
    {
        context.Response.Headers.CacheControl = "no-cache";
        return Results.File(file.CreateReadStream(), "text/html; charset=utf-8");
    }

    // 개발 장비에는 이 폴더가 없다 — 산출물은 CI 가 넣고 저장소에서는 걷어 둔다.
    // 그래서 여기서 멈추면 포털의 「브라우저판」 단추가 개발 중에는 늘 막다른 길이다.
    // 대신 Flutter 개발 서버로 넘긴다. 핫 리로드가 살아 있는 쪽이라 고치며 보기 좋다.
    // 거기는 디버그 빌드라 게이트웨이(:5265)를 직접 부르고, 그 출처(:5555)는
    // 게이트웨이 CORS 가 이미 허용하고 있다 — 포트를 바꾸면 API 가 전부 막힌다.
    if (environment.IsDevelopment())
    {
        var devServer = configuration["Player:DevServerUrl"] ?? "http://localhost:5555";
        if (await DevPlayerServerIsUpAsync(devServer))
        {
            return Results.Redirect(devServer.TrimEnd('/') + "/" + context.Request.QueryString);
        }

        return Results.Text(
            $"""
            브라우저판 플레이어가 이 개발 장비에 없습니다.

            산출물(wwwroot/player/)은 배포가 넣는 것이라 저장소에는 없습니다.
            개발 중에는 Flutter 개발 서버를 띄우면 이 주소가 그쪽으로 넘겨 줍니다.

                cd funeralv2_player
                flutter run -d web-server --web-port 5555 --web-hostname 127.0.0.1

            포트는 5555 여야 합니다 — 게이트웨이 CORS 가 그 출처만 허용합니다.
            운영과 같은 모양(같은 출처 · 릴리스 빌드)으로 보려면 이렇게 넣습니다.

                cd funeralv2_player
                flutter build web --release --wasm --base-href /player/
                cp -r build/web ../web/src/Shell/JSini.Web.Shell/wwwroot/player

            지금 본 곳: {devServer}
            """,
            "text/plain; charset=utf-8", statusCode: 404);
    }

    return Results.Text("브라우저판 플레이어가 이 배포에 실려 있지 않습니다.", "text/plain; charset=utf-8", statusCode: 404);
}).AllowAnonymous();

// 플레이어 설치 스크립트. 장비 앞에서 손으로 치는 명령(`curl -fsSL portal.jsini.co.kr/p.sh | sh` · `irm portal.jsini.co.kr/p.ps1 | iex`)이
// 받아 가고, 배포판 판별과 /dl/{이름} 내려받기는 스크립트가 한다. 로그인이 없다 — 장비의 터미널이 부른다.
app.MapMethods("/p.sh", ["GET", "HEAD"], (HttpContext context) =>
    JSini.Web.Shell.Install.PlayerInstallScript.Serve(context.Request, JSini.Web.Shell.Install.PlayerInstallScript.ShellResource))
    .AllowAnonymous();
app.MapMethods("/p.ps1", ["GET", "HEAD"], (HttpContext context) =>
    JSini.Web.Shell.Install.PlayerInstallScript.Serve(context.Request, JSini.Web.Shell.Install.PlayerInstallScript.PowerShellResource))
    .AllowAnonymous();
// Windows 는 irm | iex 에 옵션을 넘길 길이 없어 삭제를 주소로 가른다. 리눅스·Android 는 /p.sh 의 uninstall 옵션이다.
app.MapMethods("/u.ps1", ["GET", "HEAD"], (HttpContext context) =>
    JSini.Web.Shell.Install.PlayerInstallScript.Serve(context.Request, JSini.Web.Shell.Install.PlayerInstallScript.PowerShellUninstallResource))
    .AllowAnonymous();

// 플레이어 설치 파일의 짧은 주소. 「플레이어 다운로드」 화면의 설치 명령이 GitHub 주소(110자 남짓) 대신 이것을 싣는다.
// 이름에 판 번호가 없어 **늘 최신 판**으로 넘긴다 — 같은 명령을 다음 판에도 그대로 쓴다. 바이트는 중계하지 않는다(302).
// 장비의 터미널(curl)이 부르므로 로그인이 없다. 이름은 AuthServer 가 짓는다(ShortNameOf).
app.MapMethods("/dl/{shortName}", ["GET", "HEAD"], async (string shortName, IHttpClientFactory factory, CancellationToken cancellationToken) =>
{
    try
    {
        var client = factory.CreateClient(JSini.Web.Http.ServiceCollectionExtensions.AnonymousClientName);
        using var response = await client.GetAsync(
            "auth/player-download/" + Uri.EscapeDataString(shortName), cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return Results.Text($"그런 설치 파일이 없습니다: {shortName}\n", "text/plain; charset=utf-8", statusCode: 404);
        }

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<PlayerDownloadLink>(cancellationToken);

        return body?.Url is { } url && url.StartsWith("https://", StringComparison.Ordinal)
            ? Results.Redirect(url)
            : Results.Text("설치 파일 주소를 풀지 못했습니다.\n", "text/plain; charset=utf-8", statusCode: 502);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
    {
        // curl -f 는 본문을 안 보여 주지만 브라우저로 열었을 때 까닭이 남는다.
        return Results.Text("릴리스 정보를 읽지 못했습니다. 잠시 뒤 다시 시도하십시오.\n", "text/plain; charset=utf-8", statusCode: 502);
    }
}).AllowAnonymous();

// Flutter 개발 서버가 떠 있는지 짧게 두드려 본다. 떠 있지 않은데 넘기면
// 브라우저가 연결 실패 화면을 띄워 까닭이 안 보인다 — 그때는 할 일을 적어 준다.
static async Task<bool> DevPlayerServerIsUpAsync(string baseUrl)
{
    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
    {
        return false;
    }

    try
    {
        using var probe = new System.Net.Sockets.TcpClient();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        await probe.ConnectAsync(uri.Host, uri.Port, deadline.Token);
        return true;
    }
    catch
    {
        return false;
    }
}

// AddAdditionalAssemblies 가 없으면 업무 화면이 전부 404 다. Routes.razor 의 Router 만으로는 부족하다(그건 회로 안 라우팅).
// 첫 요청의 404 여부는 엔드포인트 라우팅이 정하므로 둘 다 적는다. 여기만 빠지면 주소 직접 입력이, Router 만 빠지면 메뉴 이동이 깨진다.
app.MapMicrofrontends<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies([.. moduleRegistry.Assemblies]);

// ── 패스키 도전값 중계 ──
// 로그인 화면의 지문·얼굴 단추가 부른다. 익명이다. 나가는 값에 비밀은 없고, 자격 증명 목록은 아이디를 적었을 때만 채워진다(없는 아이디에도 빈 목록을 줘 계정 존재를 숨긴다).
// 브라우저가 게이트웨이를 직접 부르지 않는다(BFF). 시도 제한은 게이트웨이의 auth-attempts 가 건다.
app.MapPost("/passkey/options", async (
    LoginService auth, PasskeyOptionsRequest? request,
    CancellationToken cancellationToken) =>
{
    var options = await auth.GetPasskeyLoginOptionsAsync(request?.Username, cancellationToken);

    return options is { } value
        ? Results.Json(value)
        // 까닭을 나누지 않는다. 브라우저가 할 수 있는 일은 「지금은 안 된다」를 말하는 것뿐이다.
        : Results.Json(new { error = "지금은 기기 인증을 쓸 수 없습니다." }, statusCode: 503);
}).AllowAnonymous();

// ── 소셜 로그인 (구글 · 네이버 · 카카오) ──
// 브라우저가 지나가는 두 자리(공급자로 보내기 · 되돌아오기)를 셸에 건다. 공급자가 사람을 화면으로 돌려보내야 해서 게이트웨이가 아니다.
app.MapSocialLoginFlow();

// 로그아웃은 POST 다(GET 이면 이미지 태그 하나로 로그아웃시킬 수 있다). ?noauto=1 을 붙여 자동 로그인을 한 번만 멈춘다. 맨 /login 이면 바로 다시 들어가고, 패스키 자동 열기도 같은 표시로 멈춘다.
app.MapPost("/logout", async (HttpContext context, LoginService login) =>
{
    await login.SignOutEverywhereAsync(context, context.RequestAborted);
    return Results.Redirect("/login?noauto=1");
}).RequireAuthorization();

app.Run();

/// <summary>패스키 도전값 요청. 아이디는 있어도 되고 없어도 된다(없으면 기기가 열쇠를 고른다).</summary>
/// <param name="Username">로그인 아이디. 비워도 된다.</param>
internal sealed record PasskeyOptionsRequest(string? Username);

/// <summary>AuthServer 가 짧은 이름을 풀어 준 GitHub 내려받기 주소.</summary>
internal sealed record PlayerDownloadLink(string? Url);
