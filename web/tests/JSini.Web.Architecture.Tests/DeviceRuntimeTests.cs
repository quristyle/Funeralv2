using System.Net;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 기기 상세 머리줄의 실행 프로그램(「Windows 앱 · v1.0.7」 · 「브라우저(Chrome 159 / Windows) · v1.0.7」) 표시와
/// 플레이어 → 허브 → 장비 줄 → 포털로 이어지는 계약을 검증한다.
/// </summary>
public sealed class DeviceRuntimeTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Directory.GetParent(dir!.FullName)!.FullName;
    }

    private const string ChromeUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0.0.0 Safari/537.36";
    private const string DartUa = "Dart/3.12 (dart:io)";

    [Theory]
    [InlineData("windows", "1.0.7", "\"Windows 10 Pro\" 10.0 (Build 19045)", DartUa, "Windows 앱 · v1.0.7")]
    [InlineData("web", "1.0.7", "Chrome 159 / Windows", ChromeUa, "브라우저(Chrome 159 / Windows) · v1.0.7")]
    [InlineData("android", "1.0.8", null, DartUa, "Android 앱 · v1.0.8")]
    [InlineData("linux", null, "Linux ubuntu24 amd64", null, "Linux 앱")]
    [InlineData(null, "1.0.6", null, null, "v1.0.6")]
    [InlineData(null, "1.0.6", null, DartUa, "설치형 앱 · v1.0.6")]
    [InlineData("WEB", "v1.0.7", null, null, "브라우저 · v1.0.7")]
    [InlineData(null, null, null, null, null)]
    public void 실행_프로그램을_한_줄로_짓는다(string? platform, string? version, string? runtime, string? agent, string? expected)
    {
        var device = new Device { PlayerPlatform = platform, PlayerVersion = version, PlayerRuntime = runtime, PlayerAgent = agent };
        Assert.Equal(expected, DeviceRuntime.Describe(device));
    }

    [Theory]
    [InlineData("ONLINE", "windows", "fn-devrt--online", "v1.0.7", "Windows 앱 · v1.0.7 로 실행 중", "windows")]
    [InlineData("OFFLINE", "windows", "fn-devrt--offline", "v1.0.7", "마지막 실행: Windows 앱 · v1.0.7", "windows")]
    [InlineData("ONLINE", null, "fn-devrt--none", "정보 없음", "보고한 적이 없습니다", "none")]
    public async Task 머리줄_딱지가_연결_상태별로_갈린다(string status, string? platform, string css, string value, string title, string icon)
    {
        var device = new Device
        {
            Id = "dev-1",
            Name = "영정 1",
            Code = "MAIN-01-0001",
            Status = status,
            PlayerPlatform = platform,
            PlayerVersion = platform is null ? null : "1.0.7",
            PlayerRuntime = platform is null ? null : "Windows 10 Pro",
            PlayerReportedAt = platform is null ? null : new DateTime(2026, 12, 22, 1, 0, 0, DateTimeKind.Utc),
        };

        var services = new ServiceCollection();
        services.AddLogging();
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DeviceRuntime>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { ["Device"] = device }));
            await root.QuiescenceTask;
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains($"fn-devrt {css}", html);
        // 프로그램은 글자가 아니라 그림으로 선다 — 이름은 풍선 도움말(title)에 남는다.
        Assert.DoesNotContain("fn-devrt__label", html);
        Assert.Contains($"<span class=\"fn-devrt__icon jsini-icon-os-{icon}\" aria-hidden=\"true\"></span>", html);
        Assert.Contains($"<span class=\"fn-devrt__value\">{value}</span>", html);
        Assert.Contains(title, html);
        if (platform is not null)
        {
            Assert.Contains("보고 2026-12-22 10:00:00", html);
        }
    }

    [Theory]
    [InlineData("windows", DartUa, "windows")]
    [InlineData("android", DartUa, "android")]
    [InlineData("linux", null, "linux")]
    [InlineData("macos", null, "apple")]
    [InlineData("ios", null, "apple")]
    [InlineData("web", ChromeUa, "browser")]
    [InlineData("WEB", null, "browser")]
    [InlineData("tizen", null, "app")]
    [InlineData(null, DartUa, "app")]
    [InlineData(null, null, "none")]
    public void 실행_프로그램의_그림_갈래를_고른다(string? platform, string? agent, string expected)
    {
        var device = new Device { PlayerPlatform = platform, PlayerAgent = agent };
        Assert.Equal(expected, DeviceRuntime.IconKind(device));
    }

    [Fact]
    public void 그림마다_모양이_정의되어_있다()
    {
        // 정의가 없으면 오류 없이 빈 네모가 선다.
        var css = File.ReadAllText(Path.Combine(RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css"));
        foreach (var kind in new[] { "windows", "android", "linux", "apple", "browser", "app", "none" })
        {
            Assert.Contains($".jsini-icon-os-{kind} {{", css);
        }
    }

    [Fact]
    public void 기기_상세_판_머리줄에_실행_환경이_선다()
    {
        var panel = File.ReadAllText(Path.Combine(RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral",
            "Components", "Shared", "DeviceDetailPanel.razor"));
        var title = panel[panel.IndexOf("<TitleTemplate>", StringComparison.Ordinal)..panel.IndexOf("</TitleTemplate>", StringComparison.Ordinal)];
        Assert.Contains("<DeviceRuntime Device=\"@device\" />", title);
    }

    [Fact]
    public void 플레이어와_백엔드가_실행_환경_보고_계약을_갖춘다()
    {
        var apiRoot = Path.Combine(RepoRoot(), "microservices", "funeralv2Api");

        var hub = File.ReadAllText(Path.Combine(apiRoot, "Hubs", "DeviceHub.cs"));
        Assert.Contains("public Task ReportRuntime(string deviceCode, string platform, string version, string? runtime)", hub, StringComparison.Ordinal);
        Assert.Contains("UpdatePlayerRuntimeAsync", hub, StringComparison.Ordinal);
        // 플랫폼을 안 보내는 옛 플레이어도 접속 UA 로 브라우저판·설치본을 가른다.
        Assert.Contains("Request.Headers.UserAgent", hub, StringComparison.Ordinal);

        var entity = File.ReadAllText(Path.Combine(apiRoot, "Entities", "Device.cs"));
        foreach (var column in new[] { "player_platform", "player_version", "player_runtime", "player_reported_at", "player_agent" })
        {
            Assert.Contains($"[Column(\"{column}\")]", entity, StringComparison.Ordinal);
        }

        var service = File.ReadAllText(Path.Combine(apiRoot, "Services", "DeviceService.cs"));
        Assert.Contains("PlayerPlatform = d.PlayerPlatform", service, StringComparison.Ordinal);
        Assert.Contains("PlayerAgent = d.PlayerAgent", service, StringComparison.Ordinal);
        Assert.Contains("PlayerAgentSniffer.Sniff(agent)", service, StringComparison.Ordinal);

        var signalr = File.ReadAllText(Path.Combine(RepoRoot(), "funeralv2_player", "lib", "services", "signalr", "signalr_service.dart"));
        Assert.Contains("'ReportRuntime'", signalr, StringComparison.Ordinal);
        // 옛 서버(메서드 없음)에는 버전만이라도 남기도록 돌아간다.
        Assert.Contains("await _reportVersion(deviceCode)", signalr, StringComparison.Ordinal);
    }
}
