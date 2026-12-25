using JSini.Web.Funeral.Components.Pages;
using JSini.Web.Shell.Install;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>포털 /p.sh · /p.ps1 — 장비 앞에서 손으로 치는 짧은 설치 명령과 그것이 받아 가는 스크립트.</summary>
public sealed class PlayerInstallScriptTests
{
    [Fact]
    public void 스크립트가_요청한_포털_주소로_채워지고_줄끝이_LF_다()
    {
        var sh = PlayerInstallScript.Render(PlayerInstallScript.ShellResource, "https://portal.jsini.co.kr");

        Assert.StartsWith("#!/bin/sh\n", sh);
        Assert.DoesNotContain("\r", sh);
        Assert.DoesNotContain("__PORTAL__", sh);
        Assert.Contains("PORTAL='https://portal.jsini.co.kr'", sh);
        Assert.Contains("$PORTAL/dl/$1", sh);

        var ps = PlayerInstallScript.Render(PlayerInstallScript.PowerShellResource, "https://portal.jsini.co.kr");
        Assert.Contains("$portal = 'https://portal.jsini.co.kr'", ps);
        Assert.Contains("$portal/dl/windows-x64.zip", ps);
    }

    [Fact]
    public void 주소는_nginx_가_알려준_scheme_과_안전한_호스트만_쓴다()
    {
        var ok = new DefaultHttpContext();
        ok.Request.Scheme = "http";
        ok.Request.Host = new HostString("portal.jsini.co.kr");
        ok.Request.Headers["X-Forwarded-Proto"] = "https";
        Assert.Equal("https://portal.jsini.co.kr", PlayerInstallScript.PortalBase(ok.Request));

        var dev = new DefaultHttpContext();
        dev.Request.Scheme = "http";
        dev.Request.Host = new HostString("localhost:5557");
        Assert.Equal("http://localhost:5557", PlayerInstallScript.PortalBase(dev.Request));

        var evil = new DefaultHttpContext();
        evil.Request.Host = new HostString("x';rm -rf ~;'");
        Assert.Null(PlayerInstallScript.PortalBase(evil.Request));
    }

    [Fact]
    public void 화면의_짧은_명령은_모든_설치_카드에_있고_스크립트가_아는_옵션만_쓴다()
    {
        var sh = PlayerInstallScript.Render(PlayerInstallScript.ShellResource, "https://p");

        foreach (var platform in PlayerDownload.OsTabs.SelectMany(t => t.Platforms))
        {
            var quick = PlayerDownload.QuickInstallCommand(platform.Key, "https://portal.jsini.co.kr/");
            Assert.NotNull(quick);
            Assert.True(quick!.Length <= 60, $"{platform.Key}: {quick}");

            var idx = quick.IndexOf(" -s ", StringComparison.Ordinal);
            if (idx < 0) continue;
            foreach (var option in quick[(idx + 4)..].Split(' '))
            {
                Assert.Matches($@"\b{option}\)|\|{option}\b|\b{option}\|", sh);
            }
        }

        Assert.Equal("curl -fsSL portal.jsini.co.kr/p.sh | sh",
            PlayerDownload.QuickInstallCommand("ubuntu-amd64-deb", "https://portal.jsini.co.kr/"));
        Assert.Equal("irm portal.jsini.co.kr/p.ps1 | iex",
            PlayerDownload.QuickInstallCommand("windows-x64", "https://portal.jsini.co.kr/"));
        Assert.Equal("curl -fsSL localhost:5557/p.sh | sh -s novideo",
            PlayerDownload.QuickInstallCommand("lowend-arm64-deb", "http://localhost:5557/"));
    }

    [Fact]
    public void 모든_설치_카드에_삭제_명령과_안내가_있고_짧은_삭제_명령은_스크립트가_받는다()
    {
        var sh = PlayerInstallScript.Render(PlayerInstallScript.ShellResource, "https://p");
        Assert.Matches(@"\buninstall\|", sh);
        Assert.Contains("apt-get purge -y \"$DEB_PKG\"", sh);
        Assert.Contains("adb uninstall \"$APK_ID\"", sh);

        foreach (var platform in PlayerDownload.OsTabs.SelectMany(t => t.Platforms))
        {
            var removal = PlayerDownload.RemovalFor(platform.Key);
            Assert.False(string.IsNullOrWhiteSpace(removal.Command), platform.Key);
            Assert.NotEmpty(removal.Steps);

            var quick = PlayerDownload.QuickUninstallCommand(platform.Key, "https://portal.jsini.co.kr/");
            Assert.NotNull(quick);
            Assert.True(quick!.Length <= 60, $"{platform.Key}: {quick}");
        }

        Assert.Equal("curl -fsSL portal.jsini.co.kr/p.sh | sh -s uninstall",
            PlayerDownload.QuickUninstallCommand("rpi-deb", "https://portal.jsini.co.kr/"));
        Assert.Equal("irm portal.jsini.co.kr/u.ps1 | iex",
            PlayerDownload.QuickUninstallCommand("windows-x64", "https://portal.jsini.co.kr/"));
        Assert.Contains("purge -y funeralv2-player", PlayerDownload.RemovalFor("ubuntu-arm64-deb").Command);
        Assert.Equal("adb uninstall com.quristyle.funeralv2_player", PlayerDownload.RemovalFor("android-apk").Command);

        foreach (var target in PlayerDownload.BrowserTargets)
        {
            Assert.NotEmpty(PlayerDownload.BrowserRemovalFor(target.Key).Steps);
        }

        var ps = PlayerInstallScript.Render(PlayerInstallScript.PowerShellUninstallResource, "https://portal.jsini.co.kr");
        Assert.Contains("$portal = 'https://portal.jsini.co.kr'", ps);
        Assert.Contains("'funeralv2_player'", ps);
        Assert.Contains("com.quristyle\\JSINI", ps);
        Assert.Contains("\r\n", ps);
    }
}
