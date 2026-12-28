using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using JSini.PublicSite.Api;
using JSini.PublicSite.Site;

namespace JSini.PublicSite.Components.Pages;

public partial class Downloads
{
    [Inject] private SiteApi Api { get; set; } = default!;
    [Inject] private IWebHostEnvironment Environment { get; set; } = default!;
    [Inject] private ILogger<Downloads> Log { get; set; } = default!;
    [Inject] private IHttpContextAccessor Http { get; set; } = default!;

    [Parameter] public string? Locale { get; set; }

    /// <summary>고른 분류. 주소에 없으면 맨 앞 탭이다(<see cref="Picked"/>) — 전체를 한 번에 깔지 않는다.</summary>
    [SupplyParameterFromQuery(Name = "category")]
    public string? Category { get; set; }

    private Messages T => SiteMessages.For(Locale);
    private string L => SiteMessages.Normalize(Locale);

    private List<DownloadItem> _items = [];

    /// <summary>이미지에 함께 구워 온 설치 파일들. CMS 목록과 따로 다룬다.</summary>
    private List<BundledItem> _bundled = [];

    /// <summary>탭에 설 분류. 차례는 <see cref="Rank"/> 가 정한다.</summary>
    private List<string> _categories = [];

    private List<string> Categories => _categories;

    /// <summary>지금 펼쳐 보이는 분류. 주소에 없으면 맨 앞 탭이다.</summary>
    private string? Picked => string.IsNullOrEmpty(Category) ? _categories.FirstOrDefault() : Category;

    /// <summary>
    /// 탭 차례 — 안드로이드 앱 · 화면 캡처 · 화면 녹화 · 빈소 디스플레이가 앞에 서고
    /// 나머지(CMS 분류)는 뒤에 붙는다.
    /// 분류 <b>이름</b>을 글자로 박지 않는다. 영문 화면에서는 같은 분류가 다른 글자라(「Android app」)
    /// 박아 두면 그쪽 차례가 조용히 어긋난다 — 조각이 들고 온 key 로 가른다.
    /// </summary>
    private int Rank(string category)
    {
        var key = KeyOf(category);

        if (key.StartsWith("android", StringComparison.Ordinal))
        {
            return 0;
        }

        if (key.StartsWith("quricapture", StringComparison.Ordinal))
        {
            return 1;
        }

        // quricapture 와 앞 글자가 겹치지 않는다(quriCapture / QuriRecord / QuriLandChat) — 섞이지 않는다.
        if (key.StartsWith("qurirecord", StringComparison.Ordinal))
        {
            return 2;
        }

        if (key.StartsWith("qurilandchat", StringComparison.Ordinal))
        {
            return 3;
        }

        return string.Equals(category, T.Player.Category, StringComparison.Ordinal) ? 4 : 5;
    }

    /// <summary>그 분류를 들고 온 조각의 key. 조각이 없는 분류(CMS)면 빈 글자다.</summary>
    private string KeyOf(string? category) =>
        _bundled.FirstOrDefault(b => string.Equals(b.Category(L), category, StringComparison.Ordinal))?.Spec.Key
        ?? string.Empty;

    private List<string> BuildCategories()
    {
        var cms = _items.Select(x => x.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c!);

        var all = _bundled.Select(b => b.Category(L))
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Concat(cms)
            .Append(T.Player.Category)
            .Distinct(StringComparer.Ordinal);

        // OrderBy 는 안정 정렬이라 Rank 가 같은 것들(CMS 분류)은 들어온 차례를 지킨다.
        return [.. all.OrderBy(Rank)];
    }

    private List<BundledItem> ShownBundled =>
        [.. _bundled.Where(x => string.Equals(x.Category(L), Picked, StringComparison.Ordinal))];

    /// <summary>플레이어 항목을 그릴지. 릴리스가 없어도 「준비 중」으로 그리므로 분류만 본다.</summary>
    private bool ShowPlayer => string.Equals(Picked, T.Player.Category, StringComparison.Ordinal);

    /// <summary>최신 플레이어 릴리스. 조각이 없거나 깨졌으면 null — 화면이 「준비 중」을 띄운다.</summary>
    private PlayerRelease? _player;

    private List<DownloadItem> Shown =>
        [.. _items.Where(x => string.Equals(x.Category, Picked, StringComparison.Ordinal))];

    // -----------------------------------------------------------------------
    // 아이콘
    // -----------------------------------------------------------------------
    //
    // DB(site.downloads)에도 조각에도 그림 칸이 없다. 그래서 **자료마다**가 아니라
    // **프로그램마다** 한 장을 두고, 조각의 key(없으면 분류)로 고른다.
    //
    // 파일은 셋 다 그 프로그램의 실제 아이콘이고, 네 귀퉁이를 브랜드 바탕(#0a0a0a)으로
    // 메워 네모로 굳혔다 — 둥근 타일 하나가 섞이면 40px 짜리 줄에서 그 줄만 작아 보인다.
    // 메우는 색이 그림 자신의 바탕색이라 마크는 한 점도 건드리지 않는다.
    //
    //   jsini-portal.png   android-app 적응형 아이콘의 앞면
    //   quricapture.png    quriCaptures/docs/favicon_quri_capture.ico (저쪽 저장소의 정본)
    //   qurirecord.png     QuriRecord/icons/icons/png/256x256.png (저쪽 저장소의 정본)
    //   player.png         플레이어의 창 아이콘

    private const string IconDir = "assets/downloads";
    private const string FallbackIcon = "file.svg";

    /// <summary>wwwroot 에 실제로 있는 아이콘 파일 이름. 없는 그림을 마크업에 넣으면 404 가 돌아온 뒤에야 지워진다(사례 그림과 같은 규칙).</summary>
    private static string[]? _icons;

    private string[] Icons => _icons ??= LoadIcons();

    private string[] LoadIcons()
    {
        var dir = Path.Combine(Environment.WebRootPath, IconDir);

        return Directory.Exists(dir)
            ? [.. Directory.EnumerateFiles(dir).Select(Path.GetFileName).OfType<string>()]
            : [];
    }

    /// <summary>그 파일이 있으면 주소를, 없으면 기본 그림을, 그것마저 없으면 null 을 돌려준다. null 이면 화면이 빈 자리만 남긴다.</summary>
    private string? IconUrl(string file)
    {
        if (Icons.Contains(file, StringComparer.Ordinal))
        {
            return $"{IconDir}/{file}";
        }

        return Icons.Contains(FallbackIcon, StringComparer.Ordinal) ? $"{IconDir}/{FallbackIcon}" : null;
    }

    private static string IconFileFor(string key) =>
        key.StartsWith("android", StringComparison.Ordinal) ? "jsini-portal.png"
        : key.StartsWith("quricapture", StringComparison.Ordinal) ? "quricapture.png"
        : key.StartsWith("qurirecord", StringComparison.Ordinal) ? "qurirecord.png"
        : key.StartsWith("qurilandchat", StringComparison.Ordinal) ? "qurilandchat.png"
        : FallbackIcon;

    private string? PlayerIcon => IconUrl("player.png");

    private string? IconFor(BundledItem b) => IconUrl(IconFileFor(b.Spec.Key));

    /// <summary>CMS 자료의 아이콘. 그 분류에 프로그램이 있으면 그 그림을 함께 쓴다.</summary>
    private string? IconFor(DownloadItem d) =>
        string.Equals(d.Category, T.Player.Category, StringComparison.Ordinal)
            ? PlayerIcon
            : IconUrl(IconFileFor(KeyOf(d.Category)));

    /// <summary>1MB 를 넘으면 MB, 아니면 KB. 원본과 같은 규칙이다.</summary>
    private static string FormatSize(long bytes)
    {
        var mb = bytes / 1024d / 1024d;
        return mb >= 1 ? $"{mb:0.0} MB" : $"{Math.Round(bytes / 1024d)} KB";
    }

    protected override async Task OnInitializedAsync()
    {
        // 분류로 걸러 달라고 서버에 넘기지 않는다. 분류 단추를 그리려면 전체 목록이 필요하고, 분류마다 부르면 왕복만 늘어난다.
        _items = await Api.DownloadsAsync(L);
        _bundled = LoadBundled();
        _player = LoadPlayer();
        _categories = BuildCategories();
        _cards = BuildCards();
        _mineOs = ResolveMine(GuessClientOs(Http.HttpContext?.Request.Headers.UserAgent.ToString()));
        Api.RecordVisit($"/{L}/downloads", L);
    }

    // -----------------------------------------------------------------------
    // 이미지에 구워 온 설치 파일
    // -----------------------------------------------------------------------
    //
    // CMS 가 관리하는 자료실 목록(_items)과 성격이 다르다. 이쪽은 **빌드할 때
    // wwwroot/downloads 에 들어온 파일**이고, 배포할 때마다 최신 것으로 바뀐다.
    //
    // 어떤 파일이 들어왔는지는 그것을 만든 쪽이 조각 파일로 적어 둔다.
    //
    //   wwwroot/downloads/android-app.manifest.json   ← deploy.yml 의 build-android
    //   wwwroot/downloads/capture.manifest.json       ← deploy.yml 의 fetch-capture
    //   wwwroot/downloads/qurirecord.manifest.json    ← deploy.yml 의 fetch-record
    //   wwwroot/downloads/qurilandchat.manifest.json  ← deploy.yml 의 fetch-landchat
    //
    // 항목은 두 가지다.
    //
    //   file  우리 wwwroot 에 함께 구워 온 것. 있는지 확인한 뒤 그린다.
    //   url   바깥(GitHub Release)에 있는 것. 크기는 조각에 적힌 값을 쓴다.
    //
    // 화면 캡처와 화면 녹화는 뒤쪽이다. 캡처는 설치 파일 셋이 6MB 가 넘고
    // 녹화는 하나가 100MB 를 넘어, 이미지에 넣으면 사이트를 배포할 때마다 그
    // 레이어가 다시 올라간다 — 그 프로그램과 상관없는 배포에도 든다. 대신
    // 받는 사람이 github.com 에 닿을 수 있어야 한다.
    //
    // 조각을 나눈 이유는 **만든 쪽이 자기 파일을 적게** 하기 위해서다. 한 파일에
    // 모으면 두 잡이 같은 JSON 을 각자 고쳐야 하고, 파일 이름 규칙을 여기 C# 에
    // 또 적으면 저쪽 저장소가 이름을 바꿀 때 조용히 안 뜬다.
    //
    // 전에는 안드로이드 하나만 특수 처리했고(`_androidAppVersion` 같은 필드 셋),
    // 거기에 캡처 셋이 더해지면서 필드가 열 개를 넘게 생겼다. 그래서 일반화했다.

    private sealed record BundledSpec(
        string Key,
        string Version,
        // wwwroot/downloads 안의 파일 이름. 바깥 링크면 비어 있다.
        string File,
        // 바깥에서 받을 절대 주소. 우리 파일이면 null.
        string? Url,
        // 화면에 보일 파일 이름. 바깥 링크는 주소에서 못 읽으므로 적어 둔다.
        string? FileName,
        // 바깥 링크의 크기(바이트). 우리 파일은 0 — 디스크에서 읽는다.
        long Size,
        // 만든 시각. 조각에 없으면 우리 파일은 디스크의 수정 시각으로 메운다.
        DateTimeOffset? Date,
        string? CategoryKo,
        string? CategoryEn,
        string? Title,
        string? TitleEn,
        string? Desc,
        string? DescEn);

    private sealed record BundledItem(BundledSpec Spec, long Size, DateTimeOffset? Date)
    {
        /// <summary>바깥(GitHub)으로 나가는 링크인지.</summary>
        public bool External => Spec.Url is not null;

        public string Href => Spec.Url ?? $"/downloads/{Spec.File}";

        public string Name => Spec.FileName ?? Spec.File;

        public string Category(string locale) =>
            (locale == "en" ? Spec.CategoryEn ?? Spec.CategoryKo : Spec.CategoryKo) ?? "";

        public string Title(string locale) =>
            (locale == "en" ? Spec.TitleEn ?? Spec.Title : Spec.Title) ?? Spec.File;

        public string? Desc(string locale) =>
            locale == "en" ? Spec.DescEn ?? Spec.Desc : Spec.Desc;
    }

    private List<BundledItem> LoadBundled()
    {
        var found = new List<BundledItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // 조각을 하나 더 만들었으면 **여기에도 적어야** 화면에 뜬다. 적는 것을 잊으면
        // deploy.yml 이 조각을 wwwroot 까지 실어 놓고도 목록이 비는데, 어디서도 틀렸다고
        // 하지 않는다 — 메신저(qurilandchat)가 실제로 그렇게 조용히 빠져 있었다.
        // DownloadManifestTests 가 deploy.yml 이 쓰는 이름과 이 배열을 맞대어 본다.
        foreach (var name in new[]
                 {
                     "android-app.manifest.json",
                     "capture.manifest.json",
                     "qurirecord.manifest.json",
                     "qurilandchat.manifest.json",
                 })
        {
            foreach (var spec in ReadManifest(name))
            {
                // 같은 것이 두 조각에 들어오면 한 번만 싣는다.
                if (!seen.Add(spec.Url ?? spec.File))
                {
                    continue;
                }

                if (spec.Url is not null)
                {
                    // 바깥 링크는 여기서 확인하지 않는다. 화면을 그릴 때마다
                    // GitHub 에 물어보면 페이지가 그쪽 응답 시간에 묶이고,
                    // 토큰 없는 호출은 시간당 횟수 제한에도 걸린다. 주소와
                    // 크기가 맞는지는 **조각을 만들 때** 확인한다
                    // (.github/scripts/capture_manifest.py).
                    found.Add(new BundledItem(spec, spec.Size, spec.Date));
                    continue;
                }

                // **파일이 실제로 있는지 본다.** 조각만 올라가고 바이너리가 빠지는
                // 사고가 실제로 가능하다(아티팩트 하나가 비면 그렇게 된다).
                // 그때 목록에 띄우면 사용자는 404 를 받는다 — 아예 숨긴다.
                var file = Environment.WebRootFileProvider.GetFileInfo($"downloads/{spec.File}");
                if (!file.Exists || file.Length <= 0)
                {
                    Log.LogWarning("다운로드 조각에 적힌 파일이 없습니다: {File}", spec.File);
                    continue;
                }

                found.Add(new BundledItem(spec, file.Length, spec.Date ?? file.LastModified));
            }
        }

        // 조각이 없으면 예전 방식(버전 파일)으로 한 번 더 본다.
        //
        // 조각을 쓰지 않던 이미지로 롤백하거나, 조각을 내보내기 전에 만든
        // 이미지가 떠 있을 때 APK 가 통째로 사라지지 않게 하려는 것이다.
        // 안드로이드 조각이 자리를 잡으면 이 갈래는 지운다.
        if (!found.Any(b => b.Spec.Key == "android-app"))
        {
            var legacy = ReadLegacyAndroid();
            if (legacy is not null)
            {
                found.Add(legacy);
            }
        }

        return found;
    }

    private List<BundledSpec> ReadManifest(string name)
    {
        var file = Environment.WebRootFileProvider.GetFileInfo($"downloads/{name}");
        if (!file.Exists)
        {
            return [];
        }

        try
        {
            using var stream = file.CreateReadStream();
            using var doc = JsonDocument.Parse(stream);
            var list = new List<BundledSpec>();
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var url = Str(e, "url");
                // 주소는 https 만 받는다. 조각은 우리 CI 가 쓰지만, 값 하나로
                // javascript: 같은 것이 단추에 실리는 길은 막아 둔다.
                if (url is not null &&
                    !(Uri.TryCreate(url, UriKind.Absolute, out var parsed) &&
                      parsed.Scheme == Uri.UriSchemeHttps))
                {
                    Log.LogWarning("다운로드 조각에 쓸 수 없는 주소가 있습니다: {Url}", url);
                    continue;
                }

                var spec = new BundledSpec(
                    Key: Str(e, "key") ?? "",
                    Version: Str(e, "version") ?? "",
                    File: Str(e, "file") ?? "",
                    Url: url,
                    FileName: Str(e, "fileName"),
                    Size: e.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var n) ? n : 0,
                    Date: DateTimeOffset.TryParse(Str(e, "date"), CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal, out var date) ? date : null,
                    CategoryKo: Str(e, "category"),
                    CategoryEn: Str(e, "categoryEn"),
                    Title: Str(e, "title"),
                    TitleEn: Str(e, "titleEn"),
                    Desc: Str(e, "desc"),
                    DescEn: Str(e, "descEn"));

                // 우리 파일이면 이름에 경로가 섞이면 안 된다 — wwwroot 밖을
                // 가리킬 수 있다. 바깥 링크는 File 이 비어 있으므로 건너뛴다.
                if (spec.Url is null &&
                    (spec.File.Length == 0 ||
                     spec.File.Contains('/') || spec.File.Contains('\\') || spec.File.Contains("..")))
                {
                    Log.LogWarning("다운로드 조각에 쓸 수 없는 파일 이름이 있습니다: {File}", spec.File);
                    continue;
                }

                list.Add(spec);
            }

            return list;
        }
        catch (Exception ex)
        {
            // 조각 하나가 깨졌다고 자료실 화면이 통째로 죽으면 안 된다.
            Log.LogWarning(ex, "다운로드 조각을 읽지 못했습니다: {Name}", name);
            return [];
        }

        static string? Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }

    // -----------------------------------------------------------------------
    // 빈소 디스플레이 플레이어
    // -----------------------------------------------------------------------
    //
    // 위 설치 파일들과 같은 조각 방식이지만 따로 읽는다. 한 판 아래에 OS 별
    // 설치 파일(이름·설명·크기)을 펼쳐 보이고, 릴리스가 없어도 숨기지 않고
    // 「준비 중」을 둔다. 조각은 deploy.yml 의 fetch-player 가 이 저장소의
    // releases/latest 에서 만든다 — 포털 플레이어 다운로드 화면과 같은 정본이다.

    private sealed record PlayerAsset(string Key, string FileName, string Url, long Size);

    private sealed record PlayerRelease(
        string Version, DateTimeOffset? Date, string? ReleaseUrl, List<PlayerAsset> Assets);

    private string PlayerLabel(PlayerAsset a) => a.Key switch
    {
        "windows" => T.Player.Windows,
        "raspberrypi" => T.Player.RaspberryPi,
        "ubuntu-x64" => T.Player.UbuntuX64,
        "ubuntu-arm64" => T.Player.UbuntuArm64,
        "lowend-arm64-video" => T.Player.LowEndArm64Video,
        "lowend-arm64" => T.Player.LowEndArm64,
        "android" => T.Player.Android,
        // 조각에 새 갈래가 늘었는데 여기 이름이 아직 없으면 파일 이름으로라도 보인다.
        _ => a.FileName,
    };

    private string? PlayerDesc(PlayerAsset a) => a.Key switch
    {
        "windows" => T.Player.WindowsDesc,
        "raspberrypi" => T.Player.RaspberryPiDesc,
        "ubuntu-x64" => T.Player.UbuntuX64Desc,
        "ubuntu-arm64" => T.Player.UbuntuArm64Desc,
        "lowend-arm64-video" => T.Player.LowEndArm64VideoDesc,
        "lowend-arm64" => T.Player.LowEndArm64Desc,
        "android" => T.Player.AndroidDesc,
        _ => null,
    };

    private PlayerRelease? LoadPlayer()
    {
        var file = Environment.WebRootFileProvider.GetFileInfo("downloads/player.manifest.json");
        if (!file.Exists)
        {
            return null;
        }

        try
        {
            using var stream = file.CreateReadStream();
            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;

            var assets = new List<PlayerAsset>();
            if (root.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in list.EnumerateArray())
                {
                    var url = Str(e, "url");
                    var name = Str(e, "fileName");
                    if (!IsHttps(url) || string.IsNullOrWhiteSpace(name))
                    {
                        Log.LogWarning("플레이어 조각에 쓸 수 없는 자산이 있습니다: {Url}", url);
                        continue;
                    }

                    assets.Add(new PlayerAsset(
                        Str(e, "key") ?? "",
                        name,
                        url!,
                        e.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var n) ? n : 0));
                }
            }

            var version = Str(root, "version");
            if (string.IsNullOrWhiteSpace(version) || assets.Count == 0)
            {
                return null;
            }

            var releaseUrl = Str(root, "releaseUrl");
            return new PlayerRelease(
                version,
                DateTimeOffset.TryParse(Str(root, "date"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var date) ? date : null,
                IsHttps(releaseUrl) ? releaseUrl : null,
                assets);
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "플레이어 조각을 읽지 못했습니다.");
            return null;
        }

        static string? Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        // 위 ReadManifest 와 같은 까닭으로 https 만 단추에 싣는다.
        static bool IsHttps(string? url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;
    }

    /// <summary>조각이 생기기 전 방식 — 버전 한 줄 + 그 버전의 APK.</summary>
    private BundledItem? ReadLegacyAndroid()
    {
        var versionFile = Environment.WebRootFileProvider.GetFileInfo("downloads/android-app-version.txt");
        if (!versionFile.Exists)
        {
            return null;
        }

        using var stream = versionFile.CreateReadStream();
        using var reader = new StreamReader(stream);
        var version = reader.ReadToEnd().Trim();
        if (!Version.TryParse(version, out _))
        {
            return null;
        }

        var name = $"jsini-portal-{version}.apk";
        var apk = Environment.WebRootFileProvider.GetFileInfo($"downloads/{name}");
        if (!apk.Exists || apk.Length <= 0)
        {
            return null;
        }

        return new BundledItem(
            new BundledSpec(
                Key: "android-app",
                Version: version,
                File: name,
                Url: null,
                FileName: null,
                Size: 0,
                Date: null,
                CategoryKo: "안드로이드 앱",
                CategoryEn: "Android app",
                Title: "JSini 포털 안드로이드 앱",
                TitleEn: "JSini Portal for Android",
                Desc: "JSini 업무 포털을 앱으로 엽니다. main 배포 때 최신 설치 파일로 갱신됩니다.",
                DescEn: "Install the latest Android app for the JSini portal."),
            apk.Length,
            apk.LastModified);
    }

    // -----------------------------------------------------------------------
    // OS 카드
    // -----------------------------------------------------------------------
    //
    // 탭 하나(제품 하나) 안을 OS 별 카드로 가른다. 플레이어 · 구워 온 설치 파일 ·
    // CMS 자료가 출처는 셋이지만 카드에 서면 모양이 같아야 하므로 한 꼴(DlEntry)로 모은다.

    /// <summary>링크를 어떻게 걸지. 바깥 주소에 download 를 붙이면 브라우저가 무시하고 그냥 연다.</summary>
    private enum DlLink { External, Local, Counted }

    private sealed record DlEntry(
        string Os,
        string Title,
        string? Desc,
        string? FileName,
        long Size,
        DateTimeOffset? Date,
        int? Count,
        string? Href,
        DlLink Link,
        string? Command,
        string? Uninstall = null);

    /// <summary>같은 명령을 쓰는 파일 묶음. 이름표는 한 카드에 명령이 둘 이상일 때만 붙는다.</summary>
    private sealed record DlCommand(string Text, string Shell, string? Label);

    private sealed record OsCard(string Os, string Name, string Icon, List<DlEntry> Entries, List<DlCommand> Commands, List<DlCommand> Removes);

    private static readonly string[] OsOrder = ["windows", "macos", "ubuntu", "linux", "raspberrypi", "debian", "android", "other"];

    private string OsName(string os) => os switch
    {
        "windows" => T.Dl.Windows,
        "macos" => T.Dl.MacOs,
        "ubuntu" => T.Dl.Ubuntu,
        "linux" => T.Dl.Linux,
        "raspberrypi" => T.Dl.RaspberryPi,
        "debian" => T.Dl.Debian,
        "android" => T.Dl.Android,
        _ => T.Dl.Other,
    };

    private static string OsIcon(string os) => os == "other" ? $"{IconDir}/{FallbackIcon}" : $"assets/os/{os}.svg";

    /// <summary>플레이어 조각의 key → OS. 저사양 보드 둘은 Armbian · Debian 12 라 데비안 카드에 선다.</summary>
    private static string PlayerOs(string key) => key switch
    {
        "windows" => "windows",
        "raspberrypi" => "raspberrypi",
        "ubuntu-x64" or "ubuntu-arm64" => "ubuntu",
        "lowend-arm64-video" or "lowend-arm64" => "debian",
        "android" => "android",
        _ => "other",
    };

    /// <summary>
    /// 이름에서 OS 를 가린다. 조각에도 DB 에도 OS 칸이 없어서 key · 파일 이름 · 제목을 함께 본다.
    /// 「Ubuntu」 가 적힌 것은 우분투 카드로, 나머지 리눅스 꾸러미는 리눅스 카드로 간다.
    /// </summary>
    internal static string GuessOs(params string?[] names)
    {
        var s = string.Join(' ', names.Where(n => !string.IsNullOrWhiteSpace(n))).ToLowerInvariant();

        if (s.Contains("android") || s.EndsWith(".apk") || s.Contains(".apk "))
        {
            return "android";
        }

        if (s.Contains("win") || s.Contains(".exe") || s.Contains(".msi"))
        {
            return "windows";
        }

        if (s.Contains("macos") || s.Contains("mac ") || s.Contains(".dmg") || s.Contains(".pkg") || s.Contains("darwin"))
        {
            return "macos";
        }

        if (s.Contains("ubuntu"))
        {
            return "ubuntu";
        }

        if (s.Contains("raspberry"))
        {
            return "raspberrypi";
        }

        if (s.Contains("linux") || s.Contains(".deb") || s.Contains("appimage") || s.Contains(".tar.gz") || s.Contains(".tgz"))
        {
            return "linux";
        }

        return "other";
    }

    /// <summary>포털이 내주는 설치 스크립트의 주소. 소개 사이트와 포털은 따로 뜨므로 주소를 박아 둔다(머리 띠의 포털 링크와 같다).</summary>
    private const string PortalHost = "portal.jsini.co.kr";

    /// <summary>
    /// 장비 앞에서 손으로 치는 짧은 명령. 포털 「플레이어 다운로드」 화면(QuickInstallCommand)과 같은 줄이어야 한다 —
    /// 옵션 이름의 정본은 포털 셸의 Install/player-install.sh 다. 배포판 · 아키텍처는 스크립트가 가린다.
    /// </summary>
    internal static string? PlayerQuickCommand(string key)
    {
        var sh = $"curl -fsSL {PortalHost}/p.sh | sh";

        return key switch
        {
            "windows" => $"irm {PortalHost}/p.ps1 | iex",
            "raspberrypi" or "ubuntu-x64" or "ubuntu-arm64" or "lowend-arm64-video" => sh,
            "lowend-arm64" => sh + " -s novideo",
            "android" => sh + " -s apk",
            _ => null,
        };
    }

    /// <summary>
    /// 짧은 삭제 명령. 포털 「플레이어 다운로드」 화면(QuickUninstallCommand)과 같은 줄이어야 한다 —
    /// 리눅스는 .deb · 수동 배치를 스크립트가 스스로 가리므로 영상 있음/없음 판이 같은 명령을 쓴다.
    /// </summary>
    internal static string? PlayerQuickUninstallCommand(string key)
    {
        var sh = $"curl -fsSL {PortalHost}/p.sh | sh -s";

        return key switch
        {
            "windows" => $"irm {PortalHost}/u.ps1 | iex",
            "raspberrypi" or "ubuntu-x64" or "ubuntu-arm64" or "lowend-arm64-video" or "lowend-arm64" => sh + " uninstall",
            "android" => sh + " apk uninstall",
            _ => null,
        };
    }

    /// <summary>화면 캡처 · 화면 녹화 스크립트를 내주는 이 사이트의 주소. 정본은 Install/ 의 스크립트와 SiteInstallScript.Routes 다.</summary>
    private const string SiteHost = "jsini.co.kr";

    /// <summary>
    /// 구워 온 설치 파일(조각의 key)마다의 짧은 설치 명령. 같은 명령을 쓰는 파일끼리 카드에서 한 줄로 묶인다.
    /// 무설치 zip 처럼 명령이 맞지 않는 것은 비워 둔다(그 카드는 다른 파일의 명령만 선다).
    /// </summary>
    internal static string? BundledQuickCommand(string key) => key switch
    {
        "quricapture-win" => $"irm {SiteHost}/capture.ps1 | iex",
        "quricapture-deb" => $"curl -fsSL {SiteHost}/capture.sh | sh",
        "quricapture-tgz" => $"curl -fsSL {SiteHost}/capture.sh | sh -s tar",
        "qurirecord-win" => $"irm {SiteHost}/record.ps1 | iex",
        "qurirecord-linux" => $"curl -fsSL {SiteHost}/record.sh | sh",
        _ => null,
    };

    /// <summary>짧은 삭제 명령. 리눅스 캡처는 .deb · 홈 설치를 스크립트가 가리므로 두 파일이 한 줄을 나눠 쓴다.</summary>
    internal static string? BundledQuickUninstallCommand(string key) => key switch
    {
        "quricapture-win" => $"irm {SiteHost}/capture-uninstall.ps1 | iex",
        "quricapture-deb" or "quricapture-tgz" => $"curl -fsSL {SiteHost}/capture.sh | sh -s uninstall",
        "qurirecord-win" => $"irm {SiteHost}/record-uninstall.ps1 | iex",
        "qurirecord-linux" => $"curl -fsSL {SiteHost}/record.sh | sh -s uninstall",
        _ => null,
    };

    private string ShellOf(string command) =>
        command.StartsWith("irm ", StringComparison.Ordinal) ? "PowerShell" : T.Dl.Terminal;

    private List<DlEntry> Entries()
    {
        var list = new List<DlEntry>();

        if (ShowPlayer && _player is { } p)
        {
            list.AddRange(p.Assets.Select(a => new DlEntry(
                PlayerOs(a.Key), PlayerLabel(a), PlayerDesc(a), a.FileName, a.Size, null, null,
                a.Url, DlLink.External, PlayerQuickCommand(a.Key), PlayerQuickUninstallCommand(a.Key))));
        }

        list.AddRange(ShownBundled.Select(b => new DlEntry(
            GuessOs(b.Spec.Key, b.Name, b.Spec.Title), b.Title(L), b.Desc(L), b.Name, b.Size, b.Date, null,
            b.Href, b.External ? DlLink.External : DlLink.Local,
            BundledQuickCommand(b.Spec.Key), BundledQuickUninstallCommand(b.Spec.Key))));

        list.AddRange(Shown.Select(d => new DlEntry(
            GuessOs(d.FileName, d.Title), d.Title, d.Description, d.FileName, d.FileSize ?? 0, d.CreatedAt, d.DownloadCount,
            Api.PublicUrl(d.DownloadUrl), DlLink.Counted, null)));

        return list;
    }

    private List<OsCard> BuildCards()
    {
        return [.. Entries()
            .GroupBy(e => e.Os)
            .OrderBy(g => Array.IndexOf(OsOrder, g.Key) is var i and >= 0 ? i : OsOrder.Length)
            .Select(g =>
            {
                var entries = g.ToList();
                var groups = entries.Where(e => e.Command is not null).GroupBy(e => e.Command!).ToList();
                var commands = groups.Select(c => new DlCommand(
                    c.Key,
                    ShellOf(c.Key),
                    groups.Count > 1 ? string.Join(" · ", c.Select(e => e.Title)) : null)).ToList();
                var removeGroups = entries.Where(e => e.Uninstall is not null).GroupBy(e => e.Uninstall!).ToList();
                var removes = removeGroups.Select(c => new DlCommand(
                    c.Key,
                    ShellOf(c.Key),
                    removeGroups.Count > 1 ? string.Join(" · ", c.Select(e => e.Title)) : null)).ToList();
                return new OsCard(g.Key, OsName(g.Key), OsIcon(g.Key), entries, commands, removes);
            })];
    }

    private List<OsCard> _cards = [];

    /// <summary>카드의 대표 단추 아래 한 줄 — 「무엇을 받는가」다. VS Code 의 「x64 · User Installer」 자리.</summary>
    private string Variant(DlEntry e) =>
        e.Size > 0 ? $"{e.Title} · {FormatSize(e.Size)}" : e.Title;

    /// <summary>
    /// 자료 한 건의 링크 속성. 바깥(GitHub Release) 주소에 download 를 붙이지 않는다 — 다른 오리진이면
    /// 브라우저가 무시하고 그냥 연다. 새 탭으로 띄우고 rel 로 opener 를 끊는다. CMS 자료는 서버를 한 번
    /// 거친다(그쪽이 횟수를 세고 FileServer 로 302 로 넘긴다).
    /// 같은 자료가 카드 · 다른 파일 · 전체 목록 세 자리에 서므로 규칙을 한 곳에 둔다.
    /// </summary>
    private static Dictionary<string, object> LinkAttrs(DlEntry e)
    {
        var attrs = new Dictionary<string, object>(StringComparer.Ordinal);

        if (e.Href is { } href)
        {
            attrs["href"] = href;
        }

        switch (e.Link)
        {
            case DlLink.External:
                attrs["target"] = "_blank";
                attrs["rel"] = "noopener noreferrer";
                break;
            case DlLink.Local:
                attrs["download"] = string.Empty;
                break;
        }

        return attrs;
    }

    // -----------------------------------------------------------------------
    // 쓰는 장비 가리기
    // -----------------------------------------------------------------------
    //
    // 고르는 수고를 한 번 덜어 준다 — 맞는 카드에 이름표를 붙이고 그 카드의 첫 파일을
    // 면으로 채운다. 읽는 것은 **User-Agent 한 줄이 전부**라 왕복도 스크립트도 늘지 않는다.
    // 틀려도 잃는 것이 없다 — 카드도 파일도 전부 그대로 서 있고 이름표만 엉뚱한 데 붙는다.

    /// <summary>이름표를 붙일 카드의 OS. 못 가렸거나 그 카드가 없으면 null 이다.</summary>
    private string? _mineOs;

    private bool IsMine(OsCard card) => card.Os == _mineOs;

    /// <summary>User-Agent 로 가린 OS. 아이폰·아이패드는 맞는 카드가 없으므로 가리지 않는다.</summary>
    internal static string? GuessClientOs(string? userAgent)
    {
        var ua = userAgent ?? string.Empty;

        // 차례가 중요하다 — 안드로이드 User-Agent 에는 Linux 가, 아이폰에는 Mac OS X 가 함께 들어 있다.
        if (Has(ua, "iPhone") || Has(ua, "iPad") || Has(ua, "iPod"))
        {
            return null;
        }

        if (Has(ua, "Android"))
        {
            return "android";
        }

        if (Has(ua, "Windows"))
        {
            return "windows";
        }

        if (Has(ua, "Macintosh") || Has(ua, "Mac OS X"))
        {
            return "macos";
        }

        if (Has(ua, "Ubuntu"))
        {
            return "ubuntu";
        }

        return Has(ua, "Linux") || Has(ua, "X11") ? "linux" : null;

        static bool Has(string s, string part) => s.Contains(part, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>가린 OS 의 카드가 없으면 리눅스 갈래끼리 한 번 양보한다 — 데스크톱 크롬은 「X11; Linux」 밖에 안 적어서, 우분투 카드만 있는 분류에서는 아무 데도 안 붙는다. 그 .deb 가 그 장비의 것이 맞다.</summary>
    private string? ResolveMine(string? os)
    {
        if (os is null || _cards.Count == 0)
        {
            return null;
        }

        if (_cards.Any(c => string.Equals(c.Os, os, StringComparison.Ordinal)))
        {
            return os;
        }

        if (os is not ("linux" or "ubuntu" or "debian"))
        {
            return null;
        }

        // 라즈베리파이는 넣지 않는다 — 책상 리눅스에 보드용 꾸러미를 「이 컴퓨터」라고 가리키게 된다.
        return new[] { "linux", "ubuntu", "debian" }
            .FirstOrDefault(alt => _cards.Any(c => string.Equals(c.Os, alt, StringComparison.Ordinal)));
    }

    /// <summary>탭 머리에 세울 판 번호와 날짜. 구워 온 설치 파일의 첫 항목에서 읽는다(한 분류는 한 판이다).</summary>
    private BundledItem? Lead => ShownBundled.FirstOrDefault();
}
