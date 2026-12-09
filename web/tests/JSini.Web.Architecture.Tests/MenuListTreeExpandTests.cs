using System.Reflection;
using JSini.Web.Admin.Components.Pages;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /admin/system/menu 화면의 트리 그리드 모두 펼치기/접기 및 선택 하위 펼치기/접기 기능 검증.
/// </summary>
public sealed class MenuListTreeExpandTests
{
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

    private static string MenuListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Admin", "Components", "Pages", "MenuList.razor");

    private static string AppCssPath => Path.Combine(
        SolutionRoot(), "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css");

    [Fact]
    public void MenuList_화면에_트리_펼침_접기_아이콘_단추가_정의되어_있다()
    {
        var text = File.ReadAllText(MenuListRazorPath);

        Assert.Contains("jsini-icon-unfold", text);
        Assert.Contains("jsini-icon-fold", text);
        Assert.Contains("jsini-icon-child-unfold", text);
        Assert.Contains("jsini-icon-child-fold", text);

        Assert.Contains("Title=\"모두 펼치기\"", text);
        Assert.Contains("Title=\"모두 접기\"", text);
        Assert.Contains("Title=\"선택 하위 모두 펼치기\"", text);
        Assert.Contains("Title=\"선택 하위 모두 접기\"", text);
    }

    /// <summary>
    /// 나무 아래 띠·오른쪽 클릭 창의 「선택 하위 펼치기」는 CommTree 기본 단추(「선택 하위 모두 열기」)가 맡는다.
    /// 화면이 같은 항목을 또 넘기면 단추가 하나 늘어 휴대폰 폭에서 페이저와 겹친다.
    /// </summary>
    [Fact]
    public void MenuList_나무의_선택_하위_펼치기는_CommTree_기본_단추가_맡는다()
    {
        var text = File.ReadAllText(MenuListRazorPath);

        var start = text.IndexOf("<ContextMenuItems>", StringComparison.Ordinal);
        var end = text.IndexOf("</ContextMenuItems>", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "MenuList 의 ContextMenuItems 블록을 찾지 못했습니다.");
        var menu = text[start..end];

        Assert.DoesNotContain("ExpandSelectedSubtree", menu);
        Assert.DoesNotContain("선택 하위 모두 펼치기", menu);
        Assert.Contains("CollapseSelectedSubtree", menu);

        // 기본 단추를 끄면 그 기능이 나무에서 통째로 사라진다.
        Assert.DoesNotContain("ShowExpandButtons=\"false\"", text);

        var tree = File.ReadAllText(Path.Combine(
            SolutionRoot(), "src", "Shared", "JSini.Web.Components", "Data", "CommTree.razor"));
        Assert.Contains("Title=\"선택 하위 모두 열기\"", tree);
        Assert.Contains("Click=\"@ExpandSelectedSubtree\"", tree);
    }

    [Fact]
    public void MenuList_코드비하인드에_트리_펼침_접기_메서드가_존재한다()
    {
        var type = typeof(MenuList);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        Assert.NotNull(type.GetMethod("ExpandAll", flags));
        Assert.NotNull(type.GetMethod("CollapseAll", flags));
        Assert.NotNull(type.GetMethod("ExpandSelectedSubtree", flags));
        Assert.NotNull(type.GetMethod("CollapseSelectedSubtree", flags));
    }

    [Fact]
    public void CommTree에_공개_ExpandAll_CollapseAll_메서드가_존재한다()
    {
        var type = typeof(CommTree<object>);
        Assert.NotNull(type.GetMethod(nameof(CommTree<object>.ExpandAll), BindingFlags.Instance | BindingFlags.Public));
        Assert.NotNull(type.GetMethod(nameof(CommTree<object>.CollapseAll), BindingFlags.Instance | BindingFlags.Public));
    }

    [Fact]
    public void AppCss에_선택_하위_펼치기_접기_아이콘_클래스가_정의되어_있다()
    {
        var css = File.ReadAllText(AppCssPath);

        Assert.Contains(".jsini-icon-child-unfold", css);
        Assert.Contains(".jsini-icon-child-fold", css);
    }
}
