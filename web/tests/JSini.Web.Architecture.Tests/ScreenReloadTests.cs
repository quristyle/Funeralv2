using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 헤더의 「화면 새로 고침」과 탭 메뉴의 「새로 고침」이 실제로 화면을 새로 만드는 길.
/// </summary>
/// <remarks>
/// 이 길은 <b>끊어져도 오류가 없다</b> — 눌러도 아무 일이 없을 뿐이라 「원래 그런가 보다」로 지나간다.
/// 실제로 같은 주소로 NavigateTo 하던 동안 한 번도 동작하지 않았다(라우터는 같은 화면 형식이면 부품을 그대로 둔다).
/// </remarks>
public sealed class ScreenReloadTests
{
    private sealed class PageA : ComponentBase;

    private sealed class Rows;

    [Fact]
    public void 새로_고치면_그_화면의_짐만_버린다()
    {
        var state = new ScreenState { Screen = "/a" };
        state.Get<Rows>("a:rows");
        state.Set("a:rows", new Rows());

        state.Screen = "/b";
        state.Get<Rows>("b:rows");
        state.Set("b:rows", new Rows());

        state.Forget("/A");

        Assert.Null(state.Get<Rows>("a:rows"));
        Assert.NotNull(state.Get<Rows>("b:rows"));
    }

    /// <summary>버려지는 화면의 Dispose 는 새 화면이 뜬 뒤에 맡긴다 — 받으면 다음 방문에 옛 목록이 되살아난다.</summary>
    [Fact]
    public void 버린_화면이_떠나며_맡기는_짐은_받지_않고_그림이_끝나면_다시_받는다()
    {
        var state = new ScreenState { Screen = "/a" };
        state.Get<Rows>("a:rows");
        state.Set("a:rows", new Rows());

        state.Forget("/a");
        state.Set("a:rows", new Rows());
        Assert.Null(state.Get<Rows>("a:rows"));

        state.Unmute();
        var fresh = new Rows();
        state.Set("a:rows", fresh);
        Assert.Same(fresh, state.Get<Rows>("a:rows"));
    }

    [Fact]
    public void 살려_둔_화면은_key_가_바뀌어_새로_만들어진다()
    {
        var screens = new KeepAliveScreens { Route = new RouteData(typeof(PageA), new Dictionary<string, object?>()) };
        screens.Show("/a", keepAlive: true, typeof(MainLayout));
        var item = Assert.Single(screens.Items);
        var before = item.Key;

        Assert.True(screens.Renew("/A"));
        Assert.NotEqual(before, item.Key);

        // 보이지 않는 화면은 레이아웃이 그리로 옮긴 뒤 새로 만든다 — 여기서는 손대지 않는다.
        screens.Show("/b", keepAlive: false, typeof(MainLayout));
        Assert.False(screens.Renew("/a"));
    }

    [Fact]
    public void 헤더와_탭메뉴는_같은_주소로_옮기지_않고_새로_고침을_부탁한다()
    {
        var header = File.ReadAllText(LayoutFile("HeaderTools.razor.cs"));
        var tabBar = File.ReadAllText(LayoutFile("TabBar.razor.cs"));

        Assert.Contains("Reload.Request()", header, StringComparison.Ordinal);
        Assert.Contains("Reload.Request(tab.Href)", tabBar, StringComparison.Ordinal);
        Assert.DoesNotContain("NavigateTo(Navigation.Uri", header, StringComparison.Ordinal);
        Assert.DoesNotContain("NavigateTo(tab.Href, forceLoad: false, replace: true)", tabBar, StringComparison.Ordinal);
    }

    [Fact]
    public void 레이아웃이_부탁을_받아_본문의_key_를_바꾼다()
    {
        var razor = File.ReadAllText(LayoutFile("MainLayout.razor"));
        var cs = File.ReadAllText(LayoutFile("MainLayout.razor.cs"));
        var app = File.ReadAllText(Path.Combine(SolutionRoot(), "src", "Shared", "JSini.Web.Components", "JSiniWebApp.cs"));

        Assert.Contains("<main @key=\"_bodyGeneration\"", razor, StringComparison.Ordinal);
        Assert.Contains("Reload.Requested += OnReloadRequested", cs, StringComparison.Ordinal);
        Assert.Contains("Reload.Requested -= OnReloadRequested", cs, StringComparison.Ordinal);
        Assert.Contains("State.Screen = CurrentHref()", cs, StringComparison.Ordinal);
        Assert.Contains("State.Unmute()", cs, StringComparison.Ordinal);
        Assert.Contains("AddScoped<ScreenReload>()", app, StringComparison.Ordinal);
    }

    private static string LayoutFile(string name) =>
        Path.Combine(SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Layout", name);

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
