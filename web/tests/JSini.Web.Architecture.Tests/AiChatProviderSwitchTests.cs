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

    [Fact]
    public async Task AiChatClient_세션_조회_생성_공급자변경이_대화별_AI를_유지한다()
    {
        string? createBody = null;
        string? updateUrl = null;
        string? updateBody = null;

        var handler = new StubHandler(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath.EndsWith("/ai/chat/sessions"))
            {
                const string listJson = """
                    {
                      "data": {
                        "result": [
                          { "id": "s-exaone", "title": "영문 번역", "updatedAt": "2026-12-16T10:00:00Z", "provider": "exaone" },
                          { "id": "s-legacy", "title": "기존 대화", "updatedAt": "2026-12-15T10:00:00Z" }
                        ]
                      }
                    }
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(listJson, Encoding.UTF8, "application/json"),
                };
            }

            if (req.Method == HttpMethod.Post && req.RequestUri!.AbsolutePath.EndsWith("/ai/chat/sessions"))
            {
                createBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                const string createdJson = """
                    {
                      "data": {
                        "result": [
                          { "id": "s-new", "title": null, "updatedAt": "2026-12-16T11:00:00Z", "provider": "exaone" }
                        ]
                      }
                    }
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(createdJson, Encoding.UTF8, "application/json"),
                };
            }

            if (req.Method == HttpMethod.Put && req.RequestUri!.AbsolutePath.EndsWith("/provider"))
            {
                updateUrl = req.RequestUri.AbsolutePath;
                updateBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                var status = req.RequestUri.AbsolutePath.Contains("s-locked")
                    ? HttpStatusCode.Conflict
                    : HttpStatusCode.OK;
                return new HttpResponseMessage(status);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var client = new AiChatClient(new HttpClient(handler) { BaseAddress = new Uri("http://ai.test/api/") });

        var sessions = await client.ListSessionsAsync();
        Assert.Equal(2, sessions.Count);
        Assert.Equal("exaone", sessions[0].Provider);
        Assert.Null(sessions[1].Provider);

        var created = await client.CreateSessionAsync("exaone");
        Assert.NotNull(created);
        Assert.Equal("exaone", created!.Provider);
        Assert.NotNull(createBody);
        using (var doc = JsonDocument.Parse(createBody!))
        {
            Assert.Equal("exaone", doc.RootElement.GetProperty("provider").GetString());
        }

        Assert.True(await client.UpdateSessionProviderAsync("s-empty", "exaone"));
        Assert.Equal("/api/ai/chat/sessions/s-empty/provider", updateUrl);
        using (var doc = JsonDocument.Parse(updateBody!))
        {
            Assert.Equal("exaone", doc.RootElement.GetProperty("provider").GetString());
        }

        Assert.False(await client.UpdateSessionProviderAsync("s-locked", "jsini"));
    }

    [Fact]
    public void AiChatPanel_은_대화별_AI_유지와_새_대화_시작_시_AI_선택_계약을_지킨다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor"));
        var cs = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor.cs"));
        var css = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));

        // 새 대화 시작 시 AI 선택 카드 · 헤더 새 대화 버튼 · 대화 목록 AI 배지
        Assert.Contains("jsini-chat__welcome-provider", razor);
        Assert.Contains("jsini-chat__header-btn--new", razor);
        Assert.Contains("jsini-chat__history-item-ai", razor);
        Assert.Contains("IsProviderLocked", razor);

        // 코드비하인드: OpenAsync 에서 세션 provider 복원, 이미 시작된 대화 잠금, 새 세션 생성 시 provider 전달
        Assert.Contains("private bool IsProviderLocked => _messages.Count > 0;", cs);
        Assert.Contains("Chat.CreateSessionAsync(_selectedProvider)", cs);
        Assert.Contains("Chat.UpdateSessionProviderAsync(_sessionId, normalized)", cs);
        Assert.Contains("PortalBoot.NormalizeAiChatProvider(session?.Provider)", cs);

        // 스타일 존재 확인
        Assert.Contains(".jsini-chat__welcome-provider", css);
        Assert.Contains(".jsini-chat__history-item-ai", css);
        Assert.Contains(".jsini-chat__provider-switch.is-locked", css);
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
