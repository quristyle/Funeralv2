using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/player-download 화면의 OS 별 탭 구분, 자산 매칭, curl 설치 명령 생성 및 클립보드 복사 구성을 검증한다.
/// </summary>
public sealed class PlayerDownloadTests
{
    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string RazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "PlayerDownload.razor");

    private static string CodeBehindPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "PlayerDownload.razor.cs");

    private static string CssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void OsTabs_는_OS_별_다섯_탭으로_모든_릴리스_자산을_중복없이_짝짓는다()
    {
        Assert.Equal(["windows", "raspberrypi", "ubuntu", "lowend", "android"], PlayerDownload.OsTabs.Select(t => t.Key));

        var assets = new List<PlayerAsset>
        {
            new() { Name = "funeralv2_player-1.0.4-windows-x64.zip", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-windows-x64.zip", Size = 20_000_000 },
            new() { Name = "funeralv2-player_1.0.4_debian13_arm64.deb", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2-player_1.0.4_debian13_arm64.deb", Size = 18_000_000 },
            new() { Name = "funeralv2_player-1.0.4-debian13-arm64.tar.gz", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-debian13-arm64.tar.gz", Size = 18_000_000 },
            new() { Name = "funeralv2-player_1.0.4_ubuntu24_amd64.deb", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2-player_1.0.4_ubuntu24_amd64.deb", Size = 19_000_000 },
            new() { Name = "funeralv2-player_1.0.4_ubuntu24_arm64.deb", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2-player_1.0.4_ubuntu24_arm64.deb", Size = 19_000_000 },
            new() { Name = "funeralv2_player-1.0.4-ubuntu24-amd64.tar.gz", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-ubuntu24-amd64.tar.gz", Size = 19_000_000 },
            new() { Name = "funeralv2_player-1.0.4-ubuntu24-arm64.tar.gz", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-ubuntu24-arm64.tar.gz", Size = 19_000_000 },
            // bookworm arm64 짝. 영상판과 경량판이 이름만 한 낱말 다르다 — 갈래 표식(novideo)을
            // 보지 않으면 서로 엉키고, 라즈베리파이·Ubuntu 카드와도 엉킨다.
            new() { Name = "funeralv2-player_1.0.4_debian12_arm64.deb", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2-player_1.0.4_debian12_arm64.deb", Size = 19_000_000 },
            new() { Name = "funeralv2_player-1.0.4-debian12-arm64.tar.gz", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-debian12-arm64.tar.gz", Size = 28_000_000 },
            new() { Name = "funeralv2-player_1.0.4_debian12-novideo_arm64.deb", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2-player_1.0.4_debian12-novideo_arm64.deb", Size = 12_000_000 },
            new() { Name = "funeralv2_player-1.0.4-debian12-novideo-arm64.tar.gz", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-debian12-novideo-arm64.tar.gz", Size = 12_000_000 },
            new() { Name = "funeralv2_player-1.0.4-android-releasesigned.apk", DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-android-releasesigned.apk", Size = 25_000_000 },
        };

        var matchedNames = new HashSet<string>(StringComparer.Ordinal);
        var allPlatforms = PlayerDownload.OsTabs.SelectMany(t => t.Platforms).ToArray();

        Assert.Equal(assets.Count, allPlatforms.Length);

        foreach (var platform in allPlatforms)
        {
            var matched = PlayerDownload.MatchAsset(assets, platform);
            Assert.NotNull(matched);
            Assert.True(matchedNames.Add(matched!.Name), $"자산이 두 카드에 중복 매칭됨: {matched.Name}");

            var cmd = PlayerDownload.InstallCommand(platform, matched);
            Assert.False(string.IsNullOrWhiteSpace(cmd));
            Assert.Contains("curl", cmd, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(matched.DownloadUrl, cmd, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void InstallCommand_는_OS_별_다운로드와_설치_명령을_만들고_자산이_없으면_null_을_돌려준다()
    {
        var winAsset = new PlayerAsset
        {
            Name = "funeralv2_player-1.0.4-windows-x64.zip",
            DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-windows-x64.zip",
        };
        var winCmd = PlayerDownload.BuildWindowsInstallCommand(winAsset);
        Assert.Contains("curl.exe -fSL", winCmd);
        Assert.Contains("Expand-Archive", winCmd);
        Assert.Contains(winAsset.DownloadUrl, winCmd);

        var debAsset = new PlayerAsset
        {
            Name = "funeralv2-player_1.0.4_debian13_arm64.deb",
            DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2-player_1.0.4_debian13_arm64.deb",
        };
        var debCmd = PlayerDownload.BuildDebInstallCommand(debAsset);
        Assert.Contains("curl -fSL -o '/tmp/funeralv2-player_1.0.4_debian13_arm64.deb'", debCmd);
        Assert.Contains("sudo apt-get update && sudo apt-get install -y '/tmp/funeralv2-player_1.0.4_debian13_arm64.deb'", debCmd);
        Assert.Contains("rm -f '/tmp/funeralv2-player_1.0.4_debian13_arm64.deb'", debCmd);

        var tarAsset = new PlayerAsset
        {
            Name = "funeralv2_player-1.0.4-ubuntu24-amd64.tar.gz",
            DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-ubuntu24-amd64.tar.gz",
        };
        var tarCmd = PlayerDownload.BuildTarInstallCommand(tarAsset);
        Assert.Contains("curl -fSL", tarCmd);
        Assert.Contains("| tar -xz -C /tmp", tarCmd);
        Assert.Contains("cd '/tmp/funeralv2_player-1.0.4-ubuntu24-amd64'", tarCmd);
        Assert.Contains("sudo systemctl daemon-reload", tarCmd);

        var apkAsset = new PlayerAsset
        {
            Name = "funeralv2_player-1.0.4-android-releasesigned.apk",
            DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.4/funeralv2_player-1.0.4-android-releasesigned.apk",
        };
        var apkCmd = PlayerDownload.BuildAndroidInstallCommand(apkAsset);
        Assert.Contains("curl -fSL -o \"funeralv2_player-1.0.4-android-releasesigned.apk\"", apkCmd);
        Assert.Contains("adb install -r \"funeralv2_player-1.0.4-android-releasesigned.apk\"", apkCmd);

        var firstPlatform = PlayerDownload.OsTabs[0].Platforms[0];
        Assert.Null(PlayerDownload.InstallCommand(firstPlatform, null));
        Assert.Null(PlayerDownload.InstallCommand(firstPlatform, new PlayerAsset { Name = "a.zip", DownloadUrl = "" }));
    }

    [Fact]
    public void 짧은_이름이_있으면_설치_명령이_GitHub_대신_포털의_짧은_주소를_싣는다()
    {
        Assert.Equal("https://portal.jsini.co.kr/dl/ubuntu24-amd64.deb",
            PlayerDownload.ShortDownloadUrl("https://portal.jsini.co.kr/", "ubuntu24-amd64.deb"));
        Assert.Null(PlayerDownload.ShortDownloadUrl("https://portal.jsini.co.kr/", ""));

        var deb = new PlayerAsset
        {
            Name = "funeralv2-player_1.0.16_ubuntu24_amd64.deb",
            DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.16/funeralv2-player_1.0.16_ubuntu24_amd64.deb",
            ShortName = "ubuntu24-amd64.deb",
            InstallUrl = "https://portal.jsini.co.kr/dl/ubuntu24-amd64.deb",
        };
        var debCmd = PlayerDownload.BuildDebInstallCommand(deb);
        Assert.Equal(
            "curl -fSL -o '/tmp/ubuntu24-amd64.deb' 'https://portal.jsini.co.kr/dl/ubuntu24-amd64.deb' && sudo apt-get update && sudo apt-get install -y '/tmp/ubuntu24-amd64.deb' && rm -f '/tmp/ubuntu24-amd64.deb'",
            debCmd);
        Assert.DoesNotContain("github.com", debCmd);

        // tar 는 묶음 속 폴더 이름이 자산 이름이라 cd 자리는 그대로다 — 주소만 짧아진다.
        var tar = new PlayerAsset
        {
            Name = "funeralv2_player-1.0.16-ubuntu24-amd64.tar.gz",
            DownloadUrl = "https://github.com/quristyle/Funeralv2/releases/download/v1.0.16/funeralv2_player-1.0.16-ubuntu24-amd64.tar.gz",
            ShortName = "ubuntu24-amd64.tar.gz",
            InstallUrl = "https://portal.jsini.co.kr/dl/ubuntu24-amd64.tar.gz",
        };
        var tarCmd = PlayerDownload.BuildTarInstallCommand(tar);
        Assert.Contains("curl -fSL 'https://portal.jsini.co.kr/dl/ubuntu24-amd64.tar.gz' | tar -xz -C /tmp", tarCmd);
        Assert.Contains("cd '/tmp/funeralv2_player-1.0.16-ubuntu24-amd64'", tarCmd);
        Assert.DoesNotContain("github.com", tarCmd);

        var win = new PlayerAsset
        {
            Name = "funeralv2_player-1.0.16-windows-x64.zip",
            DownloadUrl = "https://github.com/x",
            ShortName = "windows-x64.zip",
            InstallUrl = "https://portal.jsini.co.kr/dl/windows-x64.zip",
        };
        Assert.Contains("curl.exe -fSL -o $zip 'https://portal.jsini.co.kr/dl/windows-x64.zip'",
            PlayerDownload.BuildWindowsInstallCommand(win));
    }

    [Fact]
    public void PlayerDownload_화면에_OS_탭_설치명령_클립보드복사_스타일이_정의되어_있다()
    {
        var razor = File.ReadAllText(RazorPath);
        var cs = File.ReadAllText(CodeBehindPath);
        var css = File.ReadAllText(CssPath);

        Assert.Contains("<DxTabs", razor);
        Assert.Contains("<DxTabPage", razor);
        Assert.Contains("OsTabs", razor);
        Assert.Contains("fn-pd__cmd", razor);
        Assert.Contains("CopyCommandAsync", razor);
        Assert.Contains("jsini-icon-copy", razor);
        Assert.Contains("jsini-icon-check", razor);

        Assert.Contains("jsiniClipboard.copy", cs);

        Assert.Contains(".fn-pd__tabs", css);
        Assert.Contains(".fn-pd__cmd", css);
        Assert.Contains(".fn-pd__cmd-code", css);
    }

    [Fact]
    public void 삭제_명령은_접어_두고_펼쳐서_쓴다()
    {
        var razor = File.ReadAllText(RazorPath);
        var css = File.ReadAllText(CssPath);

        // 설치 명령 옆에 지우는 명령이 펼쳐져 있으면 잘못 복사하기 쉽다. open 을 적으면 처음부터 펼쳐진다.
        Assert.Contains("<details class=\"fn-pd__remove\">", razor);
        Assert.Contains("<summary class=\"fn-pd__remove-title\">", razor);
        Assert.DoesNotContain("<details class=\"fn-pd__remove\" open", razor);
        Assert.Contains(".fn-pd__remove[open]", css);
    }

    [Fact]
    public void 브라우저판_카드는_브라우저별로_한_장씩이고_명령에_플레이어_주소를_싣는다()
    {
        Assert.Equal(["chrome", "edge", "chromium-linux", "firefox", "safari", "other"],
            PlayerDownload.BrowserTargets.Select(t => t.Key));

        var url = PlayerDownload.BrowserPlayerUrl("https://portal.jsini.co.kr/");
        Assert.Equal("https://portal.jsini.co.kr/player/?device=장비코드", url);

        foreach (var target in PlayerDownload.BrowserTargets)
        {
            var cmd = target.BuildLaunchCommand(url);
            Assert.Contains(url, cmd, StringComparison.Ordinal);
        }

        // 키오스크로 띄우는 셋은 소리 있는 자동 재생을 함께 연다 — 빠지면 영상이 멈춰 있다.
        foreach (var key in new[] { "chrome", "edge", "chromium-linux" })
        {
            var cmd = PlayerDownload.BrowserTargets.Single(t => t.Key == key).BuildLaunchCommand(url);
            Assert.Contains("--kiosk", cmd);
            Assert.Contains("--autoplay-policy=no-user-gesture-required", cmd);
            Assert.Contains("--user-data-dir=", cmd);
        }

        var firefox = PlayerDownload.BrowserTargets.Single(t => t.Key == "firefox").BuildLaunchCommand(url);
        Assert.Contains("media.autoplay.default", firefox);
        Assert.Contains("--kiosk", firefox);

        var razor = File.ReadAllText(RazorPath);
        Assert.Contains("BrowserTargets", razor);
        Assert.Contains("href=\"/player/\"", razor);
    }
}
