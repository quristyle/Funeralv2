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

    private async Task CopyCommandAsync(Platform platform, string command)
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

        _copiedKey = platform.Key;
        Say($"{platform.Title} 설치 명령을 클립보드에 복사했습니다.");
        ScheduleCopyReset();
    }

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
        var file = EscapePowerShellSingle(asset.Name);
        var url = EscapePowerShellSingle(asset.DownloadUrl);

        return $"$zip = Join-Path $env:TEMP '{file}'; " +
               "$dst = Join-Path $env:LOCALAPPDATA 'funeralv2_player'; " +
               $"curl.exe -fSL -o $zip '{url}'; " +
               "if ($LASTEXITCODE -eq 0) { Expand-Archive -Path $zip -DestinationPath $dst -Force; Remove-Item $zip -Force; Write-Host \"설치 완료: $dst\\funeralv2_player.exe\" }";
    }

    internal static string BuildDebInstallCommand(PlayerAsset asset)
    {
        var file = EscapePosixSingle($"/tmp/{asset.Name}");
        var url = EscapePosixSingle(asset.DownloadUrl);

        return $"curl -fSL -o '{file}' '{url}' && sudo apt-get update && sudo apt-get install -y '{file}' && rm -f '{file}'";
    }

    internal static string BuildTarInstallCommand(PlayerAsset asset)
    {
        var dir = asset.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            ? asset.Name[..^".tar.gz".Length]
            : Path.GetFileNameWithoutExtension(asset.Name);
        var url = EscapePosixSingle(asset.DownloadUrl);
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
        var file = EscapeDoubleQuoted(asset.Name);
        var url = EscapeDoubleQuoted(asset.DownloadUrl);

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
