using System.Net;
using System.Text;
using System.Text.Json;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>AI 채팅 화면의 JSINI 로컬 LLM ↔ EXAONE LLM 전환 계약 검증.</summary>
public sealed class AiChatProviderSwitchTests
{
    [Fact]
    public void AiChatProviderKey_가_PortalBoot_LocalKeys_에_포함되어_상태를_복원한다()
    {
        var bootSource = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "PortalBoot.cs"));

        var start = bootSource.IndexOf("private static readonly string[] LocalKeys", StringComparison.Ordinal);
        var end = bootSource.IndexOf("];", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        Assert.Contains(nameof(PortalBoot.AiChatProviderKey), bootSource[start..end]);

        var exaoneState = PortalBoot.BrowserState.From(new PortalBoot.BootWire
        {
            Local = new Dictionary<string, string?>
            {
                [PortalBoot.AiChatProviderKey] = "exaone",
            },
        });
        Assert.Equal("exaone", exaoneState.AiChatProvider);

        var fallbackState = PortalBoot.BrowserState.From(new PortalBoot.BootWire
        {
            Local = new Dictionary<string, string?>
            {
                [PortalBoot.AiChatProviderKey] = "unknown",
            },
        });
        Assert.Equal("jsini", fallbackState.AiChatProvider);
    }

    [Theory]
    [InlineData("exaone", "exaone")]
    [InlineData("EXAONE", "exaone")]
    [InlineData(" exaone ", "exaone")]
    [InlineData("jsini", "jsini")]
    [InlineData("", "jsini")]
    [InlineData(null, "jsini")]
    [InlineData("other", "jsini")]
    public void NormalizeAiChatProvider_는_전환_가능한_공급자만_허용한다(string? raw, string expected)
    {
        Assert.Equal(expected, PortalBoot.NormalizeAiChatProvider(raw));
    }

    [Fact]
    public async Task AiChatClient_GetProvidersAsync_는_jsini_와_exaone_목록을_읽는다()
    {
        var payload = """
            {
              "data": {
                "result": [
                  {
                    "defaultProvider": "jsini",
                    "providers": [
                      { "key": "jsini", "displayName": "JSINI (로컬 LLM)", "model": "qwen", "configured": true, "isDefault": true },
                      { "key": "exaone", "displayName": "EXAONE (K-EXAONE)", "model": "k-exaone", "configured": true, "isDefault": false }
                    ]
                  }
                ]
              }
            }
            """;

        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        });
        var client = new AiChatClient(new HttpClient(handler) { BaseAddress = new Uri("http://ai.test/api/") });

        var providers = await client.GetProvidersAsync();

        Assert.Equal(2, providers.Count);
        Assert.Contains(providers, p => p.Key == "jsini" && p.IsDefault && p.Configured);
        Assert.Contains(providers, p => p.Key == "exaone" && p.Model == "k-exaone" && p.Configured);
    }

    [Fact]
    public async Task AiChatClient_StreamAsync_는_선택한_provider_를_요청_본문에_싣는다()
    {
        string? capturedBody = null;
        var handler = new StubHandler(req =>
        {
            capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "data: {\"notice\":\"EXAONE (K-EXAONE) · k-exaone\",\"kind\":\"used\"}\n\ndata: \"안녕하세요\"\n\n",
                    Encoding.UTF8,
                    "text/event-stream"),
            };
        });
        var client = new AiChatClient(new HttpClient(handler) { BaseAddress = new Uri("http://ai.test/api/") });

        var parts = new List<AiChatPart>();
        await foreach (var part in client.StreamAsync(
            [new AiChatMessage("user", "안녕")],
            sessionId: "sess-1",
            provider: "exaone"))
        {
            parts.Add(part);
        }

        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody!);
        Assert.Equal("exaone", doc.RootElement.GetProperty("provider").GetString());
        Assert.Contains(parts, p => p.IsUsedMarker && p.Notice == "EXAONE (K-EXAONE) · k-exaone");
        Assert.Contains(parts, p => p.Text == "안녕하세요");
    }

    [Fact]
    public void AiChatPanel_화면에_JSINI_로컬과_EXAONE_전환_버튼과_스타일이_있다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor"));
        var css = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));

        Assert.Contains("jsini-chat__provider-switch", razor);
        Assert.Contains("SelectProviderAsync(JsiniProviderKey)", razor);
        Assert.Contains("SelectProviderAsync(ExaoneProviderKey)", razor);
        Assert.Contains(".jsini-chat__provider-switch", css);
        Assert.Contains(".jsini-chat__provider-btn.is-active", css);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }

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
}
