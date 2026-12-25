using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class PlayerDownload : IDisposable
{
    [Inject] private HelpApi Api { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>OS 별 탭 한 장. 같은 OS 계열의 설치 카드(.deb · .tar.gz 등)를 한 탭에 묶는다.</summary>
    internal sealed record OsTab(
        string Key,
        string Label,
        string Description,
        Platform[] Platforms);

    /// <summary>OS 별 설치 카드 한 장. Matches 는 자산 이름(소문자)을 받아 이 카드의 파일인지 답한다.</summary>
    internal sealed record Platform(
        string Key,
        string Title,
        string Subtitle,
        string ShellLabel,
        Func<string, bool> Matches,
        Func<PlayerAsset, string> BuildInstallCommand,
        string[] Requirements,
        string[] Steps);

    internal static readonly OsTab[] OsTabs =
    [
        new("windows",
            "Windows",
            "Windows 10 / 11 PC 에 설치해 실행합니다. PowerShell 에서 curl.exe 로 내려받아 바로 압축을 풀 수 있습니다.",
            [
                new("windows-x64",
                    "Windows",
                    "10 / 11 · 64비트 (x64) · .zip",
                    "PowerShell (curl.exe)",
                    n => n.Contains("windows") && n.EndsWith(".zip"),
                    BuildWindowsInstallCommand,
                    ["Windows 10 / 11 (64비트)", "Visual C++ 2015-2022 재배포 패키지"],
                    ["PowerShell 에 위 명령을 붙여넣어 실행하면 %LOCALAPPDATA%\\funeralv2_player 에 설치됩니다.",
                     "설치 폴더의 funeralv2_player.exe 를 실행합니다. (직접 내려받은 경우 압축 해제 후 실행)"]),
            ]),

        new("raspberrypi",
            "라즈베리파이",
            "Raspberry Pi OS Lite 64비트 (Debian 13 trixie) 전용 빌드입니다. Ubuntu 24.04 와 glibc 가 달라 섞어 쓰지 않습니다.",
            [
                new("rpi-deb",
                    "라즈베리파이 (.deb · 권장)",
                    "Raspberry Pi OS 64비트 · Debian 13 · .deb",
                    "터미널 (curl)",
                    n => n.Contains("debian13") && n.Contains("arm64") && n.EndsWith(".deb"),
                    BuildDebInstallCommand,
                    ["Raspberry Pi OS Lite 64비트 (Debian 13 trixie)", "Raspberry Pi 4 이상"],
                    ["위 명령을 터미널에 붙여넣어 실행하면 의존 패키지까지 함께 설치됩니다.",
                     "sudo reboot  (처음 설치한 경우 재부팅하면 화면에 자동 실행)"]),

                new("rpi-tar",
                    "라즈베리파이 수동 설치 (.tar.gz)",
                    "deb 를 못 쓰는 Debian 13 arm64 환경 · .tar.gz",
                    "터미널 (curl)",
                    n => n.Contains("debian13") && n.Contains("arm64") && n.EndsWith(".tar.gz"),
                    BuildTarInstallCommand,
                    ["deb 를 쓸 수 없는 Debian 13 계열 arm64 환경",
                     "의존 패키지(libmpv2, libgtk-3-0t64, cage 등) 수동 설치 필요"],
                    ["위 명령으로 내려받아 배치한 뒤 동봉된 README.txt 절차대로 실행 계정을 지정합니다.",
                     "sudo systemctl enable --now funeral-player.service"]),
            ]),

        new("ubuntu",
            "Ubuntu",
            "Ubuntu 24.04 LTS 이상(x64 미니PC · arm64 보드)용 빌드입니다. 패키지 의존성이 자동 처리되는 .deb 설치를 권장합니다.",
            [
                new("ubuntu-amd64-deb",
                    "Ubuntu x64 (.deb · 권장)",
                    "24.04 LTS · 미니PC · .deb",
                    "터미널 (curl)",
                    n => n.Contains("ubuntu24") && n.Contains("amd64") && n.EndsWith(".deb"),
                    BuildDebInstallCommand,
                    ["Ubuntu 24.04 LTS 이상 (64비트)",
                     "서버 · 최소 설치 권장 (데스크톱이면 디스플레이 매니저를 끈다)"],
                    ["위 명령을 터미널에 붙여넣어 실행하면 의존 패키지까지 함께 설치됩니다.",
                     "sudo systemctl disable --now gdm3 && sudo systemctl set-default multi-user.target  (데스크톱 설치인 경우)",
                     "sudo reboot"]),

                new("ubuntu-arm64-deb",
                    "Ubuntu arm64 (.deb · 권장)",
                    "24.04 LTS · Jetson 등 · .deb",
                    "터미널 (curl)",
                    n => n.Contains("ubuntu24") && n.Contains("arm64") && n.EndsWith(".deb"),
                    BuildDebInstallCommand,
                    ["Ubuntu 24.04 LTS 이상 (arm64)",
                     "Ubuntu 를 올린 arm 보드 (라즈베리파이는 라즈베리파이 탭 사용)"],
                    ["위 명령을 터미널에 붙여넣어 실행하면 의존 패키지까지 함께 설치됩니다.",
                     "sudo reboot"]),

                new("ubuntu-amd64-tar",
                    "Ubuntu 수동 설치 x64 (.tar.gz)",
                    "deb 를 못 쓰는 x64 환경 · .tar.gz",
                    "터미널 (curl)",
                    n => n.Contains("ubuntu24") && n.Contains("amd64") && n.EndsWith(".tar.gz"),
                    BuildTarInstallCommand,
                    ["deb 를 쓸 수 없는 Ubuntu 24.04 호환 x64 환경",
                     "의존 패키지(libmpv2, libgtk-3-0t64, cage 등) 수동 설치 필요"],
                    ["위 명령으로 내려받아 배치한 뒤 동봉된 README.txt 절차대로 실행 계정을 지정합니다.",
                     "sudo systemctl enable --now funeral-player.service"]),

                new("ubuntu-arm64-tar",
                    "Ubuntu 수동 설치 arm64 (.tar.gz)",
                    "deb 를 못 쓰는 arm64 환경 · .tar.gz",
                    "터미널 (curl)",
                    n => n.Contains("ubuntu24") && n.Contains("arm64") && n.EndsWith(".tar.gz"),
                    BuildTarInstallCommand,
                    ["deb 를 쓸 수 없는 Ubuntu 24.04 호환 arm64 환경",
                     "의존 패키지(libmpv2, libgtk-3-0t64, cage 등) 수동 설치 필요"],
                    ["위 명령으로 내려받아 배치한 뒤 동봉된 README.txt 절차대로 실행 계정을 지정합니다.",
                     "sudo systemctl enable --now funeral-player.service"]),
            ]),

        new("lowend",
            "저사양 보드",
            "arm64 TV 박스 · 보드(Armbian Debian 12 bookworm)용 빌드입니다. 영상을 돌릴 수 있는 보드는 「영상 있음」을, X96 Mini 처럼 RAM 1GB 급이라 영상이 버거운 보드는 「영상 없음」을 받습니다. trixie(라즈베리파이 탭) 파일은 glibc 가 높아 bookworm 에서 실행되지 않습니다.",
            [
                new("lowend-arm64-video-deb",
                    "저사양 arm64 · 영상 있음 (.deb)",
                    "Debian 12 bookworm · 배경 영상 · 추모곡 · .deb",
                    "터미널 (curl)",
                    n => n.Contains("debian12") && !n.Contains("novideo") && n.Contains("arm64") && n.EndsWith(".deb"),
                    BuildDebInstallCommand,
                    ["Armbian / Debian 12 bookworm (arm64)",
                     "배경 영상 · 추모곡(BGM)을 재생합니다 (libmpv 를 함께 설치)",
                     "RAM 1GB 급 보드에서는 영상이 끊길 수 있습니다 — 그때는 「영상 없음」"],
                    ["위 명령을 터미널에 붙여넣어 실행하면 의존 패키지까지 함께 설치됩니다.",
                     "sudo reboot"]),

                new("lowend-arm64-deb",
                    "저사양 arm64 · 영상 없음 (.deb)",
                    "Debian 12 bookworm · 1GB 급 · .deb",
                    "터미널 (curl)",
                    n => n.Contains("debian12") && n.Contains("novideo") && n.Contains("arm64") && n.EndsWith(".deb"),
                    BuildDebInstallCommand,
                    ["Armbian / Debian 12 bookworm (arm64)",
                     "RAM 1GB 급 TV 박스 (X96 Mini · Amlogic S905W 등)",
                     "배경 영상 · 추모곡(BGM)을 재생하지 않습니다"],
                    ["위 명령을 터미널에 붙여넣어 실행하면 의존 패키지까지 함께 설치됩니다. (libmpv 는 받지 않습니다)",
                     "sudo reboot"]),

                new("lowend-arm64-video-tar",
                    "저사양 arm64 수동 설치 · 영상 있음 (.tar.gz)",
                    "deb 를 못 쓰는 bookworm arm64 환경 · .tar.gz",
                    "터미널 (curl)",
                    n => n.Contains("debian12") && !n.Contains("novideo") && n.Contains("arm64") && n.EndsWith(".tar.gz"),
                    BuildTarInstallCommand,
                    ["deb 를 쓸 수 없는 Debian 12 계열 arm64 환경",
                     "의존 패키지(libmpv1, libgtk-3-0, cage 등) 수동 설치 필요"],
                    ["위 명령으로 내려받아 배치한 뒤 동봉된 README.txt 절차대로 실행 계정을 지정합니다.",
                     "sudo systemctl enable --now funeral-player.service"]),

                new("lowend-arm64-tar",
                    "저사양 arm64 수동 설치 · 영상 없음 (.tar.gz)",
                    "deb 를 못 쓰는 bookworm arm64 환경 · .tar.gz",
                    "터미널 (curl)",
                    n => n.Contains("debian12") && n.Contains("novideo") && n.Contains("arm64") && n.EndsWith(".tar.gz"),
                    BuildTarInstallCommand,
                    ["deb 를 쓸 수 없는 Debian 12 계열 arm64 환경",
                     "의존 패키지(libgtk-3-0, cage 등) 수동 설치 필요"],
                    ["위 명령으로 내려받아 배치한 뒤 동봉된 README.txt 절차대로 실행 계정을 지정합니다.",
                     "sudo systemctl enable --now funeral-player.service"]),
            ]),

        new("android",
            "Android TV",
            "Android TV 박스 · 태블릿용 APK 입니다. PC 에서 curl + adb 로 설치하거나 APK 를 직접 내려받습니다.",
            [
                new("android-apk",
                    "Android TV",
                    "TV 박스 · 태블릿 · .apk",
                    "터미널 (curl + adb)",
                    n => n.EndsWith(".apk"),
                    BuildAndroidInstallCommand,
                    ["Android 5.0 이상 (TV 박스 · 태블릿)", "알 수 없는 출처 설치 허용 필요"],
                    ["PC 에서 adb connect <기기IP> 로 연결한 뒤 위 명령을 실행합니다.",
                     "또는 아래 내려받기 버튼으로 APK 를 받아 USB · Downloader 앱으로 설치합니다.",
                     "debugsigned 는 업데이트 시 기존 앱을 지우고 다시 설치합니다."]),
            ]),
    ];

    /// <summary>브라우저판 카드 한 장. 내려받을 파일이 없고, 명령은 플레이어 주소를 키오스크로 띄우는 줄이다.</summary>
    internal sealed record BrowserTarget(
        string Key,
        string Title,
        string Subtitle,
        string ShellLabel,
        Func<string, string> BuildLaunchCommand,
        string[] Requirements,
        string[] Steps);

    /// <summary>브라우저판 주소에서 사람이 갈아 끼울 자리. 장비 코드는 화면이 모른다.</summary>
    internal const string DeviceCodePlaceholder = "장비코드";

    /// <summary>
    /// 브라우저판(Flutter web)은 **한 벌**이고 포털이 /player/ 에서 내준다 — 브라우저마다 다른 것은
    /// 띄우는 방법(키오스크 · 자동 재생 허용)뿐이다. 그래서 카드는 브라우저별로, 파일은 하나다.
    /// 전용 프로필(--user-data-dir)을 주는 까닭: 이미 떠 있는 브라우저에 붙으면 키오스크 인자가 버려지고,
    /// 장비 코드가 그 프로필의 저장소에 남아 평소 브라우징과 섞이지 않는다.
    /// </summary>
    internal static readonly BrowserTarget[] BrowserTargets =
    [
        new("chrome",
            "Chrome",
            "Windows · 키오스크 전체화면",
            "PowerShell",
            url => "Start-Process chrome.exe -ArgumentList " +
                   "'--kiosk','--autoplay-policy=no-user-gesture-required','--no-first-run'," +
                   "'--disable-session-crashed-bubble','--disable-features=Translate'," +
                   "\"--user-data-dir=`\"$env:LOCALAPPDATA\\jsini-player-chrome`\"\"," +
                   $"'{EscapePowerShellSingle(url)}'",
            ["Chrome 119 이상", "장비 코드(빈소현황 · 기기 관리에서 확인)"],
            ["명령의 장비코드를 실제 코드로 바꿔 PowerShell 에서 실행합니다. 전체화면으로 뜨고 영상 소리도 자동 재생됩니다.",
             "닫기: Alt+F4 · 자동 실행: 같은 명령을 바로가기로 만들어 시작프로그램(shell:startup)에 둡니다."]),

        new("edge",
            "Microsoft Edge",
            "Windows 10 / 11 기본 브라우저 · 키오스크",
            "PowerShell",
            url => "Start-Process msedge.exe -ArgumentList " +
                   $"'--kiosk','{EscapePowerShellSingle(url)}','--edge-kiosk-type=fullscreen'," +
                   "'--autoplay-policy=no-user-gesture-required','--no-first-run'," +
                   "\"--user-data-dir=`\"$env:LOCALAPPDATA\\jsini-player-edge`\"\"",
            ["Edge 119 이상 (Windows 10 / 11 에 기본 설치)", "장비 코드"],
            ["따로 설치할 것이 없어 Windows 장비에서 가장 손이 덜 갑니다.",
             "닫기: Alt+F4 · 자동 실행: 시작프로그램(shell:startup)에 바로가기를 둡니다."]),

        new("chromium-linux",
            "Chrome · Chromium (Linux)",
            "Ubuntu · 라즈베리파이 OS 데스크톱",
            "터미널",
            url => "chromium --kiosk --autoplay-policy=no-user-gesture-required --no-first-run " +
                   "--disable-session-crashed-bubble --user-data-dir=\"$HOME/.jsini-player-chromium\" " +
                   $"'{EscapePosixSingle(url)}'",
            ["Chromium 또는 Chrome (Chrome 이면 chromium 을 google-chrome 으로 바꿉니다)",
             "데스크톱 세션이 있는 장비 — 콘솔 부팅 장비는 .deb 플레이어를 씁니다"],
            ["옛 라즈베리파이 OS 는 명령 이름이 chromium-browser 입니다.",
             "자동 실행: ~/.config/autostart 에 이 명령을 넣은 .desktop 파일을 둡니다."]),

        new("firefox",
            "Firefox",
            "Windows · 키오스크 전체화면",
            "PowerShell",
            url => "$p = Join-Path $env:LOCALAPPDATA 'jsini-player-firefox'; " +
                   "New-Item -ItemType Directory -Force $p | Out-Null; " +
                   "Set-Content (Join-Path $p 'user.js') 'user_pref(\"media.autoplay.default\", 0);'; " +
                   "Start-Process firefox.exe -ArgumentList '--kiosk','--new-instance','-profile',\"`\"$p`\"\"," +
                   $"'{EscapePowerShellSingle(url)}'",
            ["Firefox 119 이상", "장비 코드"],
            ["전용 프로필을 만들고 그 프로필에만 「소리 있는 자동 재생 허용」을 넣은 뒤 키오스크로 띄웁니다.",
             "Firefox 는 화면 켜 두기(Wake Lock)가 126 부터라, 그 아래 판은 Windows 전원 설정에서 화면 끄기를 「안 함」으로 둡니다."]),

        new("safari",
            "Safari",
            "macOS · iPad",
            "터미널 (macOS)",
            url => $"open -a Safari '{EscapePosixSingle(url)}'",
            ["macOS 14 / iPadOS 17 이상", "자동 재생 허용을 손으로 켜야 합니다"],
            ["Safari 설정 → 웹사이트 → 자동 재생 → 이 사이트를 「모두 허용」으로 바꿉니다. 안 바꾸면 영상이 멈춰 있습니다.",
             "macOS 전체화면: ⌃⌘F · iPad: 공유 → 「홈 화면에 추가」로 앱처럼 띄우고 손쉬운 사용 → 사용법 유도로 화면을 묶습니다."]),

        new("other",
            "웨일 · 삼성 인터넷 · 기타",
            "스마트 TV · 태블릿의 내장 브라우저",
            "주소",
            url => url,
            ["최근 2년 안의 판 (WebAssembly 를 지원해야 합니다)"],
            ["주소창에 이 주소를 넣고 엽니다. 처음 한 번 화면을 누르면 전체화면으로 바뀝니다.",
             "웨일은 Chromium 계열이라 Chrome 명령의 chrome.exe 를 whale.exe 로 바꾸면 같게 뜹니다(설치 경로 확인 필요)."]),
    ];

    /// <summary>브라우저 카드가 보여 줄 플레이어 주소. 포털이 곧 서버라 지금 주소의 뿌리를 쓴다.</summary>
    internal static string BrowserPlayerUrl(string baseUri) =>
        $"{baseUri.TrimEnd('/')}/player/?device={DeviceCodePlaceholder}";

    private string PlayerUrl => BrowserPlayerUrl(Navigation.BaseUri);

    /// <summary>
    /// 설치 명령에 싣는 짧은 주소(<c>https://portal.jsini.co.kr/dl/ubuntu24-amd64.deb</c>). 포털이 최신 판의 GitHub 주소로 302 를 준다.
    /// 짧은 이름이 없으면(옛 AuthServer) <c>null</c> — 명령은 GitHub 주소로 돌아간다.
    /// </summary>
    internal static string? ShortDownloadUrl(string baseUri, string? shortName) =>
        string.IsNullOrWhiteSpace(shortName)
            ? null
            : $"{baseUri.TrimEnd('/')}/dl/{Uri.EscapeDataString(shortName)}";

    /// <summary>
    /// 장비 앞에서 손으로 치는 짧은 명령. 포털의 <c>/p.sh</c> · <c>/p.ps1</c> 이 배포판·아키텍처를 스스로 가려 <c>/dl/{이름}</c> 에서 받는다.
    /// 주소에 scheme 을 안 붙인다 — 칠 글자가 줄고, http 로 들어와도 nginx 가 https 로 넘긴다(curl -L · irm 모두 따라간다).
    /// 옵션 이름의 정본은 셸 <c>Install/player-install.sh</c> 다. 소개 사이트 자료실(<c>Downloads.PlayerQuickCommand</c>)도 같은 줄을 들고 있다.
    /// </summary>
    internal static string? QuickInstallCommand(string platformKey, string baseUri)
    {
        var host = new Uri(baseUri).Authority;
        var sh = $"curl -fsSL {host}/p.sh | sh";

        return platformKey switch
        {
            "windows-x64" => $"irm {host}/p.ps1 | iex",
            "rpi-deb" or "ubuntu-amd64-deb" or "ubuntu-arm64-deb" or "lowend-arm64-video-deb" => sh,
            "rpi-tar" or "ubuntu-amd64-tar" or "ubuntu-arm64-tar" or "lowend-arm64-video-tar" => sh + " -s tar",
            "lowend-arm64-deb" => sh + " -s novideo",
            "lowend-arm64-tar" => sh + " -s novideo tar",
            "android-apk" => sh + " -s apk",
            _ => null,
        };
    }

    private string? Quick(Platform platform) => QuickInstallCommand(platform.Key, Navigation.BaseUri);

    /// <summary>삭제 안내 한 벌. 명령이 없는 자리(Safari · 기타 브라우저)는 안내만 선다.</summary>
    internal sealed record Removal(string? Command, string[] Steps);

    // 패키지 이름 · 배치 경로 · 앱 아이디의 정본은 packaging/build_deb.sh · android/app/build.gradle.kts ·
    // windows/runner/Runner.rc(설정 폴더 = %APPDATA%\회사\제품)다. 셸 Install/ 의 삭제 스크립트도 같은 값을 든다.
    private const string LinuxDataNote =
        "장비 설정(장비 코드 등)은 실행 계정의 ~/.local/share/com.quristyle.funeralv2_player 에 남습니다. 다시 쓸 일이 없으면 그 폴더도 지웁니다.";

    /// <summary>
    /// 설치 카드의 삭제 명령과 안내. 파일과 무관하다 — 이 판에 그 OS 파일이 없어도 예전에 깐 것은 지울 수 있어야 한다.
    /// </summary>
    internal static Removal RemovalFor(string platformKey) => platformKey switch
    {
        "windows-x64" => new(
            "Get-Process funeralv2_player -ErrorAction SilentlyContinue | Stop-Process -Force; " +
            "Remove-Item -Recurse -Force -ErrorAction SilentlyContinue " +
            "(Join-Path $env:LOCALAPPDATA 'funeralv2_player'), (Join-Path $env:APPDATA 'com.quristyle\\JSINI'); " +
            "Write-Host '삭제 완료'",
            ["PowerShell 에 붙여넣으면 실행 중인 플레이어를 끄고 설치 폴더(%LOCALAPPDATA%\\funeralv2_player)와 설정 폴더(%APPDATA%\\com.quristyle\\JSINI)를 지웁니다.",
             "시작프로그램(shell:startup)에 바로가기를 두었다면 그것도 지웁니다.",
             "설정 폴더가 함께 지워지므로 다시 설치하면 장비 코드를 새로 넣어야 합니다."]),

        "android-apk" => new(
            "adb uninstall com.quristyle.funeralv2_player",
            ["PC 에서 adb connect <기기IP> 로 연결한 뒤 실행하면 앱과 앱 데이터(장비 코드 등)가 함께 지워집니다.",
             "기기에서 직접 지우려면: 설정 → 앱 → JSINI → 제거"]),

        _ when platformKey.EndsWith("-deb", StringComparison.Ordinal) => new(
            "sudo apt-get purge -y funeralv2-player && sudo systemctl daemon-reload",
            [.. new[]
            {
                "자동 실행 서비스를 끄고 패키지와 설정(/etc/funeralv2-player · 업데이트 폴더 · sudoers 한 줄)을 함께 지웁니다.",
                "sudo apt-get autoremove -y  (함께 깔린 cage · libmpv 등 의존 패키지 정리)",
            },
            .. platformKey == "ubuntu-amd64-deb"
                ? new[] { "sudo systemctl set-default graphical.target && sudo systemctl enable gdm3 && sudo reboot  (설치 때 데스크톱 화면을 껐던 경우 되돌리기)" }
                : [],
            LinuxDataNote]),

        _ when platformKey.EndsWith("-tar", StringComparison.Ordinal) => new(
            "sudo systemctl disable --now funeral-player.service; " +
            "sudo rm -rf /opt/funeralv2-player /etc/systemd/system/funeral-player.service.d /etc/funeralv2-player " +
            "&& sudo rm -f /usr/bin/funeralv2-player-session /lib/systemd/system/funeral-player.service /etc/default/funeralv2-player " +
            "&& sudo systemctl daemon-reload",
            ["자동 실행 서비스를 끄고 /opt/funeralv2-player 와 함께 배치한 실행 스크립트 · 서비스 유닛 · 기본 설정 파일을 지웁니다.",
             "손으로 설치한 의존 패키지(libmpv · cage 등)는 남습니다. 필요 없으면 sudo apt-get remove 로 지웁니다.",
             LinuxDataNote]),

        _ => new(null, []),
    };

    /// <summary>장비 앞에서 손으로 치는 짧은 삭제 명령. 리눅스·Android 는 <c>/p.sh</c> 의 <c>uninstall</c>, Windows 는 <c>/u.ps1</c>.</summary>
    internal static string? QuickUninstallCommand(string platformKey, string baseUri)
    {
        var host = new Uri(baseUri).Authority;

        return platformKey switch
        {
            "windows-x64" => $"irm {host}/u.ps1 | iex",
            "android-apk" => $"curl -fsSL {host}/p.sh | sh -s apk uninstall",
            _ when platformKey.EndsWith("-deb", StringComparison.Ordinal)
                || platformKey.EndsWith("-tar", StringComparison.Ordinal) => $"curl -fsSL {host}/p.sh | sh -s uninstall",
            _ => null,
        };
    }

    private string? QuickRemove(Platform platform) => QuickUninstallCommand(platform.Key, Navigation.BaseUri);

    /// <summary>브라우저판은 깐 것이 없다 — 지울 것은 명령이 만든 전용 프로필(장비 코드 · 캐시)과 자동 실행 자리뿐이다.</summary>
    internal static Removal BrowserRemovalFor(string targetKey) => targetKey switch
    {
        "chrome" => new(
            "Remove-Item -Recurse -Force \"$env:LOCALAPPDATA\\jsini-player-chrome\"",
            ["플레이어 창을 Alt+F4 로 닫은 뒤 실행하면 전용 프로필(장비 코드 · 캐시)이 지워집니다. Chrome 자체는 그대로입니다.",
             "시작프로그램(shell:startup)에 둔 바로가기도 지웁니다."]),
        "edge" => new(
            "Remove-Item -Recurse -Force \"$env:LOCALAPPDATA\\jsini-player-edge\"",
            ["플레이어 창을 Alt+F4 로 닫은 뒤 실행하면 전용 프로필(장비 코드 · 캐시)이 지워집니다. Edge 자체는 그대로입니다.",
             "시작프로그램(shell:startup)에 둔 바로가기도 지웁니다."]),
        "chromium-linux" => new(
            "rm -rf \"$HOME/.jsini-player-chromium\"",
            ["플레이어 창을 닫은 뒤 실행하면 전용 프로필(장비 코드 · 캐시)이 지워집니다.",
             "자동 실행으로 ~/.config/autostart 에 넣은 .desktop 파일도 지웁니다."]),
        "firefox" => new(
            "Remove-Item -Recurse -Force \"$env:LOCALAPPDATA\\jsini-player-firefox\"",
            ["플레이어 창을 Alt+F4 로 닫은 뒤 실행하면 전용 프로필(자동 재생 허용 · 장비 코드)이 지워집니다. Firefox 자체는 그대로입니다.",
             "시작프로그램(shell:startup)에 둔 바로가기도 지웁니다."]),
        "safari" => new(null,
            ["iPad 홈 화면에 추가했다면 아이콘을 길게 눌러 「앱 제거」로 지웁니다.",
             "Safari 설정 → 웹사이트 → 자동 재생에서 이 사이트의 「모두 허용」을 되돌립니다.",
             "저장된 장비 코드는 Safari 설정 → 개인정보 보호 → 웹사이트 데이터 관리에서 이 사이트를 지우면 사라집니다."]),
        _ => new(null,
            ["브라우저 설정의 사이트 데이터(쿠키 · 저장소)에서 이 주소를 지우면 저장된 장비 코드가 사라집니다."]),
    };

    private PlayerLatest _latest = new();
    private int _tabIndex;
    private string? _copiedKey;
    private CancellationTokenSource? _copyResetCts;

    private string PublishedText =>
        _latest.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? string.Empty;

    protected override Task OnInitializedAsync() => ReloadAsync();

    /// <summary>릴리스가 없어도 실패가 아니다. 서버가 까닭을 Warning 으로 주고 화면은 카드를 「파일 없음」으로 그린다.</summary>
    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _latest = await Api.GetPlayerLatestAsync();

        foreach (var asset in _latest.Assets)
        {
            asset.InstallUrl = ShortDownloadUrl(Navigation.BaseUri, asset.ShortName) ?? string.Empty;
        }

        // 서버가 릴리스를 읽으며 알아낸 것이다 — 조회의 **결과**라 토스트다.
        Say(_latest.Warning, NoticeTone.Warning);

        return 1;
    }, failMessage: "릴리스 정보를 읽지 못했습니다");

    private void OnActiveTabIndexChanged(int index)
    {
        _tabIndex = index;
        ClearCopiedState();
    }

    internal static PlayerAsset? MatchAsset(IEnumerable<PlayerAsset> assets, Platform platform) =>
        assets.FirstOrDefault(a => platform.Matches(a.Name.ToLowerInvariant()));

    private PlayerAsset? Match(Platform platform) => MatchAsset(_latest.Assets, platform);

    internal static string? InstallCommand(Platform platform, PlayerAsset? asset)
    {
        if (asset is null
            || string.IsNullOrWhiteSpace(asset.DownloadUrl)
            || string.IsNullOrWhiteSpace(asset.Name))
        {
            return null;
        }

        return platform.BuildInstallCommand(asset);
    }

    private bool IsCopied(string key) => string.Equals(_copiedKey, key, StringComparison.Ordinal);

    private Task CopyCommandAsync(Platform platform, string command) =>
        CopyTextAsync(platform.Key, platform.Title, command);

    private async Task CopyTextAsync(string key, string title, string command)
    {
        bool copied;

        try
        {
            copied = await Js.InvokeAsync<bool>("jsiniClipboard.copy", command);
        }
        catch (JSException)
        {
            copied = false;
        }
        catch (JSDisconnectedException)
        {
            return;
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (!copied)
        {
            Say("자동 복사가 막혔습니다. 명령 영역을 직접 선택해 복사하십시오.", NoticeTone.Warning);
            return;
        }

        _copiedKey = key;
        Say($"{title} 명령을 클립보드에 복사했습니다.");
        ScheduleCopyReset();
    }

    private Task CopyBrowserCommandAsync(BrowserTarget target, string command) =>
        CopyTextAsync(target.Key, target.Title, command);

    private void ScheduleCopyReset()
    {
        _copyResetCts?.Cancel();
        _copyResetCts?.Dispose();

        var cts = new CancellationTokenSource();
        _copyResetCts = cts;

        _ = ResetCopiedAfterDelayAsync(cts.Token);
    }

    private async Task ResetCopiedAfterDelayAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(2500, ct);
            _copiedKey = null;
            await InvokeAsync(StateHasChanged);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void ClearCopiedState()
    {
        _copyResetCts?.Cancel();
        _copyResetCts?.Dispose();
        _copyResetCts = null;
        _copiedKey = null;
    }

    internal static string BuildWindowsInstallCommand(PlayerAsset asset)
    {
        var file = EscapePowerShellSingle(asset.CommandFileName);
        var url = EscapePowerShellSingle(asset.CommandUrl);

        return $"$zip = Join-Path $env:TEMP '{file}'; " +
               "$dst = Join-Path $env:LOCALAPPDATA 'funeralv2_player'; " +
               $"curl.exe -fSL -o $zip '{url}'; " +
               "if ($LASTEXITCODE -eq 0) { Expand-Archive -Path $zip -DestinationPath $dst -Force; Remove-Item $zip -Force; Write-Host \"설치 완료: $dst\\funeralv2_player.exe\" }";
    }

    internal static string BuildDebInstallCommand(PlayerAsset asset)
    {
        var file = EscapePosixSingle($"/tmp/{asset.CommandFileName}");
        var url = EscapePosixSingle(asset.CommandUrl);

        return $"curl -fSL -o '{file}' '{url}' && sudo apt-get update && sudo apt-get install -y '{file}' && rm -f '{file}'";
    }

    internal static string BuildTarInstallCommand(PlayerAsset asset)
    {
        var dir = asset.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            ? asset.Name[..^".tar.gz".Length]
            : Path.GetFileNameWithoutExtension(asset.Name);
        var url = EscapePosixSingle(asset.CommandUrl);
        var target = EscapePosixSingle($"/tmp/{dir}");

        return $"curl -fSL '{url}' | tar -xz -C /tmp " +
               $"&& cd '{target}' " +
               "&& sudo rm -rf /opt/funeralv2-player " +
               "&& sudo cp -a bundle /opt/funeralv2-player " +
               "&& sudo install -m 755 bin/funeralv2-player-session /usr/bin/ " +
               "&& sudo install -m 644 systemd/funeral-player.service /lib/systemd/system/ " +
               "&& sudo install -m 644 funeralv2-player.default /etc/default/funeralv2-player " +
               "&& sudo systemctl daemon-reload";
    }

    internal static string BuildAndroidInstallCommand(PlayerAsset asset)
    {
        var file = EscapeDoubleQuoted(asset.CommandFileName);
        var url = EscapeDoubleQuoted(asset.CommandUrl);

        return $"curl -fSL -o \"{file}\" \"{url}\" && adb install -r \"{file}\"";
    }

    private static string EscapePosixSingle(string value) =>
        value.Replace("'", "'\\''");

    private static string EscapePowerShellSingle(string value) =>
        value.Replace("'", "''");

    private static string EscapeDoubleQuoted(string value) =>
        value.Replace("\\", "\\\\")
             .Replace("\"", "\\\"")
             .Replace("$", "\\$")
             .Replace("`", "\\`");

    private static string Size(long bytes) =>
        bytes >= 1024 * 1024
            ? $"{bytes / 1024d / 1024d:0.0} MB"
            : $"{bytes / 1024d:0} KB";

    public void Dispose()
    {
        ClearCopiedState();
    }
}
