using System.Net;
using System.Text.Json;
using AIAgentServer.DTOs;
using AIAgentServer.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AIAgentServer.Tests;

public sealed class ExaoneProviderTests
{
    [Fact]
    public void Appsettings_Exaone_공급자가_기본_규격으로_등록되어_있다()
    {
        var appSettingsPath = Path.Combine(
            RepoRoot(), "microservices", "AIAgentServer", "appsettings.json");
        Assert.True(File.Exists(appSettingsPath), $"파일 없음: {appSettingsPath}");

        var config = new ConfigurationBuilder()
            .AddJsonFile(appSettingsPath, optional: false)
            .Build();

        var registry = new AiProviderRegistry(config);
        var exaone = registry.Resolve(AiProviderRegistry.ExaoneKey);

        Assert.Equal("exaone", exaone.Key);
        Assert.Equal("https://api.exaone.ai/v1/chat/completions", exaone.ApiBase);
        Assert.Equal("k-exaone", exaone.Model);
        Assert.Equal("low", exaone.Effort);
        Assert.Equal(4096, exaone.MaxTokens);
        Assert.False(exaone.AllowAutoFailover);
        // 추적 파일에는 자리표시자만 남아 있어 키 없이 바로 호출되지 않는다.
        Assert.False(exaone.IsConfigured);
    }

    [Fact]
    public void ApiKeyOverride_가_자리표시자_ApiKey_를_우선_덮는다()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:Providers:exaone:DisplayName"] = "EXAONE (K-EXAONE)",
                ["AI:Providers:exaone:ApiBase"] = "https://api.exaone.ai/v1/chat/completions",
                ["AI:Providers:exaone:ApiKey"] = "__SET_IN_appsettings.Local.json__",
                ["AI:Providers:exaone:ApiKeyOverride"] = "sk-test-override-key",
                ["AI:Providers:exaone:Model"] = "k-exaone",
                ["AI:Providers:exaone:Effort"] = "low",
            })
            .Build();

        var registry = new AiProviderRegistry(config);
        var exaone = registry.Resolve(AiProviderRegistry.ExaoneKey);

        Assert.True(exaone.IsConfigured);
        Assert.Equal("sk-test-override-key", exaone.ApiKey);
    }

    [Fact]
    public void 운영_설정_순서에서_환경변수_ApiKeyOverride_가_Local_json_보다_우선한다()
    {
        var appSettingsPath = Path.Combine(
            RepoRoot(), "microservices", "AIAgentServer", "appsettings.json");
        var tempLocalPath = Path.Combine(
            Path.GetTempPath(), $"ai-local-{Guid.NewGuid():N}.json");
        const string envVarName = "AI__Providers__exaone__ApiKeyOverride";
        var previousEnv = Environment.GetEnvironmentVariable(envVarName);

        try
        {
            File.WriteAllText(
                tempLocalPath,
                """
                {
                  "AI": {
                    "Providers": {
                      "exaone": {
                        "ApiKey": "__SET_IN_appsettings.Local.json__"
                      }
                    }
                  }
                }
                """);
            Environment.SetEnvironmentVariable(envVarName, "  sk-secret-from-github  ");

            // Program.cs 와 동일한 적재 순서: appsettings.json → 환경변수 → appsettings.Local.json
            var config = new ConfigurationBuilder()
                .AddJsonFile(appSettingsPath, optional: false)
                .AddEnvironmentVariables()
                .AddJsonFile(tempLocalPath, optional: false)
                .Build();

            var registry = new AiProviderRegistry(config);
            var exaone = registry.Resolve(AiProviderRegistry.ExaoneKey);

            Assert.True(exaone.IsConfigured);
            Assert.Equal("sk-secret-from-github", exaone.ApiKey);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVarName, previousEnv);
            if (File.Exists(tempLocalPath)) File.Delete(tempLocalPath);
        }
    }

    [Fact]
    public void 환경변수_ApiKeyOverride_가_비어있으면_Local_json_ApiKey_로_폴백한다()
    {
        var appSettingsPath = Path.Combine(
            RepoRoot(), "microservices", "AIAgentServer", "appsettings.json");
        var tempLocalPath = Path.Combine(
            Path.GetTempPath(), $"ai-local-{Guid.NewGuid():N}.json");
        const string envVarName = "AI__Providers__exaone__ApiKeyOverride";
        var previousEnv = Environment.GetEnvironmentVariable(envVarName);

        try
        {
            File.WriteAllText(
                tempLocalPath,
                """
                {
                  "AI": {
                    "Providers": {
                      "exaone": {
                        "ApiKey": "sk-local-file-key"
                      }
                    }
                  }
                }
                """);
            Environment.SetEnvironmentVariable(envVarName, string.Empty);

            var config = new ConfigurationBuilder()
                .AddJsonFile(appSettingsPath, optional: false)
                .AddEnvironmentVariables()
                .AddJsonFile(tempLocalPath, optional: false)
                .Build();

            var registry = new AiProviderRegistry(config);
            var exaone = registry.Resolve(AiProviderRegistry.ExaoneKey);

            Assert.True(exaone.IsConfigured);
            Assert.Equal("sk-local-file-key", exaone.ApiKey);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVarName, previousEnv);
            if (File.Exists(tempLocalPath)) File.Delete(tempLocalPath);
        }
    }

    [Fact]
    public void BuildRequest_는_Effort_가_있을_때만_reasoning_effort_를_직렬화한다()
    {
        var messages = new List<Message> { new() { role = "user", content = "안녕" } };

        var exaone = new AiProvider
        {
            Key = "exaone",
            Model = "k-exaone",
            Effort = "low",
            MaxTokens = 4096,
        };
        var exaoneReq = LLMService.BuildRequest(exaone, exaone.Model, messages, 0.7, null, stream: true);
        var exaoneJson = JsonSerializer.Serialize(exaoneReq);

        Assert.Contains("\"reasoning_effort\":\"low\"", exaoneJson);
        Assert.Equal(4096, exaoneReq.max_tokens);

        var jsini = new AiProvider
        {
            Key = "jsini",
            Model = "local-model",
            Effort = "",
            MaxTokens = 2000,
        };
        var jsiniReq = LLMService.BuildRequest(jsini, jsini.Model, messages, 0.7, null, stream: true);
        var jsiniJson = JsonSerializer.Serialize(jsiniReq);

        Assert.DoesNotContain("reasoning_effort", jsiniJson);
    }

    [Fact]
    public void ReadRetryAfterSeconds_는_retry_after_ms_를_초_단위로_올림_환산한다()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.TryAddWithoutValidation("retry-after-ms", "1250");

        Assert.Equal(2, LLMService.ReadRetryAfterSeconds(response));
    }

    [Fact]
    public void RecordUsage_는_EXAONE_일일_한도_헤더를_폴백으로_기록한다()
    {
        var provider = new AiProvider { Key = "exaone-test-quota" };
        using var response = new HttpResponseMessage(HttpStatusCode.OK);
        response.Headers.TryAddWithoutValidation("x-day-rate-limit", "86400");
        response.Headers.TryAddWithoutValidation("x-day-rate-limit-remaining", "86399");

        LLMService.RecordUsage(provider, response, latencyMs: 320);

        var snapshot = AiUsageTracker.Get("exaone-test-quota");
        Assert.NotNull(snapshot);
        Assert.Equal("86400", snapshot!.LimitRequests);
        Assert.Equal("86399", snapshot.RemainingRequests);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "jsini.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
