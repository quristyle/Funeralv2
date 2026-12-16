using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// AI 채팅 입력칸의 한글 IME 조합 안정성 계약 검증.
/// <para>
/// <c>DxMemo(BindValueMode.OnInput)</c> + Blazor <c>@onkeydown</c> 조합은 한글 조합 중
/// 매 키마다 회로 왕복·재렌더와 음성/전송 단추 DOM 교체를 일으켜 조합이 끊기고 음성 단추가
/// 깜빡인다. 비제어 <c>&lt;textarea&gt;</c> 와 <c>jsiniChat.initInput</c>, CSS
/// <c>data-has-text</c> 전환이 유지되는지 검사한다.
/// </para>
/// </summary>
public sealed class AiChatInputImeTests
{
    [Fact]
    public void AiChatPanel_입력칸은_비제어_textarea_를_쓰고_Blazor_onkeydown_과_OnInput_바인딩을_걸지_않는다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor"));

        Assert.Contains("<textarea class=\"jsini-chat__textarea\"", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("jsini-chat__input-container\" @ref=\"_inputRef\" @onkeydown", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("<DxMemo", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("@bind-Text=\"@_input\"", razor, StringComparison.Ordinal);
        Assert.Contains("jsini-chat__circle-btn--voice", razor, StringComparison.Ordinal);
        Assert.Contains("jsini-chat__circle-btn--send", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void AiChatPanel_코드비하인드와_theme_js_가_IME_조합중_Enter_를_거르고_단추를_브라우저에서_전환한다()
    {
        var cs = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", "AiChatPanel.razor.cs"));
        var js = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "theme.js"));
        var css = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));

        Assert.Contains("jsiniChat.initInput", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.getInputValue", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.setInputValue", cs, StringComparison.Ordinal);
        Assert.Contains("jsiniChat.disposeInput", cs, StringComparison.Ordinal);
        Assert.Contains("SubmitFromInputAsync", cs, StringComparison.Ordinal);

        Assert.Contains("initInput: function", js, StringComparison.Ordinal);
        Assert.Contains("compositionstart", js, StringComparison.Ordinal);
        Assert.Contains("compositionend", js, StringComparison.Ordinal);
        Assert.Contains("e.isComposing || e.keyCode === 229 || state.composing", js, StringComparison.Ordinal);
        Assert.Contains("data-has-text", js, StringComparison.Ordinal);
        // Assistant.razor 가 여전히 쓰는 armEnter 는 보존한다.
        Assert.Contains("armEnter: function", js, StringComparison.Ordinal);

        Assert.Contains(".jsini-chat__capsule[data-has-text=\"1\"] .jsini-chat__circle-btn--voice", css, StringComparison.Ordinal);
        Assert.Contains(".jsini-chat__capsule:not([data-has-text=\"1\"]) .jsini-chat__circle-btn--voice ~ .jsini-chat__circle-btn--send", css, StringComparison.Ordinal);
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
