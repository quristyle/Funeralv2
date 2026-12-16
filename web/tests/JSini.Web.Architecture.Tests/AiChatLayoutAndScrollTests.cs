using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// AI 채팅 화면의 세로 공간 확보(답변 상단 발신자 라벨 및 답변 하단 복사 아이콘 제거)와
/// 새 질문 최상단 정렬 스크롤 계약 검증.
/// </summary>
public sealed class AiChatLayoutAndScrollTests
{
    [Fact]
    public void AiChatPanel_답변_영역에는_JSini_AI_발신자_라벨을_표시하지_않는다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor"));
        var css = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));

        Assert.DoesNotContain("jsini-chat__author-name", razor, StringComparison.Ordinal);
        Assert.DoesNotContain(".jsini-chat__author-name", css, StringComparison.Ordinal);
    }

    [Fact]
    public void AiChatPanel_답변_하단에는_복사_아이콘_도구바를_표시하지_않는다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor"));
        var cs = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor.cs"));
        var css = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));
        var js = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "theme.js"));

        Assert.DoesNotContain("jsini-chat__message-tools", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("jsini-chat__tool-btn", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("jsini-icon-copy", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("CopyMessageAsync", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("_copiedIndex", cs, StringComparison.Ordinal);
        Assert.DoesNotContain(".jsini-chat__message-tools", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".jsini-chat__tool-btn", css, StringComparison.Ordinal);
        Assert.DoesNotContain("copyText:", js, StringComparison.Ordinal);
    }

    [Fact]
    public void AiChatPanel_새_질문은_채팅_영역_최상단에_정렬하고_스트리밍_중_강제_하단_스크롤하지_않는다()
    {
        var cs = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor.cs"));
        var js = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "theme.js"));

        // 코드비하인드: 새 질문 전송 시 최상단 정렬, 스트리밍 중 여백만 동기화, 대화 전환 시 초기화
        Assert.Contains("ChatScrollAction.QuestionToTop", cs, StringComparison.Ordinal);
        Assert.Contains("ChatScrollAction.SyncQuestionSpacer", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.scrollQuestionToTop", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.syncQuestionSpacer", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.resetScroll", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.disposeLog", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("jsiniChat.toBottom", cs, StringComparison.Ordinal);

        // theme.js: 질문 최상단 정렬·여백 보정·초기화·정리 및 Assistant.razor 용 toBottom 유지
        Assert.Contains("_applyQuestionTail: function", js, StringComparison.Ordinal);
        Assert.Contains("scrollQuestionToTop: function", js, StringComparison.Ordinal);
        Assert.Contains("syncQuestionSpacer: function", js, StringComparison.Ordinal);
        Assert.Contains("resetScroll: function", js, StringComparison.Ordinal);
        Assert.Contains("disposeLog: function", js, StringComparison.Ordinal);
        Assert.Contains("toBottom: function", js, StringComparison.Ordinal);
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
