using AIAgentServer.Data;
using AIAgentServer.DTOs;
using AIAgentServer.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AIAgentServer.Tests;

public sealed class AiChatSessionProviderTests
{
    [Theory]
    [InlineData("exaone", "exaone")]
    [InlineData(" EXAONE ", "exaone")]
    [InlineData("Jsini", "jsini")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void NormalizeProvider_는_공백과_대소문자를_정규화한다(string? raw, string? expected)
    {
        Assert.Equal(expected, AiChatStore.NormalizeProvider(raw));
    }

    [Fact]
    public void AiUsageDbContext_는_ai_chat_sessions_provider_컬럼을_매핑한다()
    {
        var options = new DbContextOptionsBuilder<AiUsageDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options;

        using var db = new AiUsageDbContext(options);
        var entity = db.Model.FindEntityType(typeof(AiChatSessionRow));
        Assert.NotNull(entity);

        var prop = entity!.FindProperty(nameof(AiChatSessionRow.Provider));
        Assert.NotNull(prop);
        Assert.Equal("provider", prop!.GetColumnName());
        Assert.True(prop.IsNullable);
    }

    [Fact]
    public void SQL_마이그레이션_스크립트가_멱등하게_provider_컬럼을_추가한다()
    {
        var sqlPath = Path.Combine(
            RepoRoot(), "deploy", "sql", "ai-chat-session-provider-2026-12-16.sql");
        Assert.True(File.Exists(sqlPath), $"SQL 파일 없음: {sqlPath}");

        var sql = File.ReadAllText(sqlPath);
        Assert.Contains("ALTER TABLE scom.ai_chat_sessions", sql);
        Assert.Contains("ADD COLUMN IF NOT EXISTS provider text", sql);
    }

    [Fact]
    public void 세션_DTO_들이_공급자_필드를_보유한다()
    {
        var session = new AiChatSessionDto { Id = "s1", Title = "테스트", Provider = "exaone" };
        var create = new CreateAiChatSessionDto { Provider = "exaone" };
        var update = new UpdateAiChatSessionProviderDto { Provider = "jsini" };

        Assert.Equal("exaone", session.Provider);
        Assert.Equal("exaone", create.Provider);
        Assert.Equal("jsini", update.Provider);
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
