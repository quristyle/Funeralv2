using JSini.Web.Components.Layout;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>오른쪽 판의 세로 탭(<see cref="RightDrawerTabs"/>)이 기대는 <see cref="RightDrawerGroup"/> 의 규칙 —
/// 가려진 판은 탭에 남고, 사람이 닫은 판만 빠지고, 새로고침 뒤 같은 모습으로 되살아난다.</summary>
public sealed class RightDrawerTabsTests
{
    private const string Ask = "jsini-quick-ask-drawer";
    private const string Chat = "jsini-ai-chat-drawer";
    private const string Theme = "jsini-theme-drawer";

    private static (RightDrawerGroup Group, QuickAskReveal Ask, AiChatReveal Chat, ThemeDrawer Theme) Make()
    {
        var group = new RightDrawerGroup();
        var services = new ServiceCollection().BuildServiceProvider();
        var ask = new QuickAskReveal(services, group);
        var chat = new AiChatReveal(group);
        var theme = new ThemeDrawer(group);

        // 판(RightSideDrawer)이 그려졌다고 알린다 — 안 알리면 탭이 안 보인다.
        group.Attach(Ask);
        group.Attach(Chat);
        group.Attach(Theme);
        return (group, ask, chat, theme);
    }

    [Fact]
    public void 다른_판에_가려진_판은_탭으로_남는다()
    {
        var (group, ask, chat, _) = Make();

        ask.Open();
        group.SetPinned(Ask, true);
        chat.Open();

        Assert.False(ask.IsOpen);
        Assert.True(chat.IsOpen);
        Assert.Equal([Ask, Chat], group.Tabs.Select(t => t.Key));
        Assert.Equal(Chat, group.Active);
        Assert.True(group.Tabs.Single(t => t.Key == Ask).IsPinned);
    }

    [Fact]
    public void 탭을_누르면_그_판이_펴지고_보이던_판은_탭에_남는다()
    {
        var (group, ask, chat, _) = Make();
        ask.Open();
        chat.Open();

        group.Activate(Ask);

        Assert.True(ask.IsOpen);
        Assert.False(chat.IsOpen);
        Assert.Equal(2, group.Tabs.Count);

        group.Hide(Ask);
        Assert.False(ask.IsOpen);
        Assert.Null(group.Active);
        Assert.Equal(2, group.Tabs.Count);
    }

    [Fact]
    public void 사람이_닫은_판은_탭에서_빠지고_밑에_못박힌_판이_되펴진다()
    {
        var (group, ask, chat, theme) = Make();
        ask.Open();
        group.SetPinned(Ask, true);
        theme.Open();
        chat.Open();

        chat.Close();

        Assert.DoesNotContain(group.Tabs, t => t.Key == Chat);
        Assert.True(ask.IsOpen);
        Assert.Equal(Ask, group.Active);
        Assert.Contains(group.Tabs, t => t.Key == Theme);
    }

    [Fact]
    public void 탭의_닫기는_숨은_판도_탭에서_뺀다()
    {
        var (group, ask, chat, _) = Make();
        ask.Open();
        chat.Open();

        group.Remove(Ask);

        Assert.Equal([Chat], group.Tabs.Select(t => t.Key));
        Assert.True(chat.IsOpen);
    }

    [Fact]
    public void 판이_안_그려진_사람에게는_탭이_안_보인다()
    {
        var (group, ask, _, _) = Make();
        ask.Open();

        group.Detach(Ask);

        Assert.Empty(group.Tabs);
    }

    [Fact]
    public void 새로고침_뒤_같은_모습으로_되살린다()
    {
        var (before, ask, chat, _) = Make();
        ask.Open();
        before.SetPinned(Ask, true);
        chat.Open();
        before.Activate(Ask);
        var snap = before.Capture();

        var (after, ask2, chat2, _) = Make();
        after.Restore(snap, openActive: true);

        Assert.True(ask2.IsOpen);
        Assert.False(chat2.IsOpen);
        Assert.True(after.IsPinned(Ask));
        Assert.Equal([Ask, Chat], after.Tabs.Select(t => t.Key));

        // 레이아웃이 다시 서도 두 번 되살리지 않는다.
        ask2.Close();
        after.Restore(snap, openActive: true);
        Assert.False(ask2.IsOpen);
    }

    [Fact]
    public void 휴대폰에서는_탭만_되살리고_판은_펴지_않는다()
    {
        var (group, ask, _, _) = Make();
        group.Restore(new RightDrawerGroup.Snapshot([Ask], Ask, [Ask]), openActive: false);

        Assert.False(ask.IsOpen);
        Assert.Single(group.Tabs);
    }

    [Fact]
    public void 탭은_레이아웃에_서고_오른쪽_탭을_누르는_것은_바깥_클릭이_아니다()
    {
        var root = Root();
        var layout = File.ReadAllText(Path.Combine(root, "src", "Shared", "JSini.Web.Components", "Layout", "MainLayout.razor"));
        var js = File.ReadAllText(Path.Combine(root, "src", "Shared", "JSini.Web.Components", "wwwroot", "js", "drawer-click.js"));
        var css = File.ReadAllText(Path.Combine(root, "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));

        Assert.Contains("<RightDrawerTabs", layout);
        Assert.Contains(".jsini-right-tabs", js);
        // 탭은 판의 왼쪽이 아니라 화면 오른쪽 끝에 서고, 판이 탭 띠 폭만큼 비켜 선다.
        Assert.Contains("body:has(.jsini-right-tabs) .jsini-right-drawer", css);
        Assert.DoesNotContain("body.jsini-has-open-drawer .jsini-right-tabs", css);
        Assert.Contains(PortalBoot.RightDrawersKey, File.ReadAllText(
            Path.Combine(root, "src", "Shared", "JSini.Web.Components", "Layout", "PortalBoot.cs")));
    }

    private static string Root()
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
