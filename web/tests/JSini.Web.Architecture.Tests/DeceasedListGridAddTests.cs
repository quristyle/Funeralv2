using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/deceased 화면에서 조회영역의 「고인 등록」 버튼과 동일한 기능을
/// 공통그리드(CommGrd) 하단 아래 띠의 추가 아이콘(<see cref="GridIcon"/> <c>add</c>)에도 연결했는지 검증한다.
/// </summary>
public sealed class DeceasedListGridAddTests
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

    private static string DeceasedListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DeceasedList.razor");

    private static string DeceasedListCodePath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DeceasedList.razor.cs");

    [Fact]
    public void 조회영역과_공통그리드_하단_추가_버튼이_모두_동일한_고인등록_동작을_호출한다()
    {
        var text = File.ReadAllText(DeceasedListRazorPath);

        // 기존 조회영역 Actions 의 고인 등록 버튼 유지
        var actionsMatch = Regex.Match(text, @"<Actions>([\s\S]*?)</Actions>");
        Assert.True(actionsMatch.Success, "DeceasedList.razor 에 BuildingFilter Actions 가 없습니다.");
        Assert.Matches(
            @"<PermissionView\b[^>]*Action=""MenuAction\.Create""[^>]*>[\s\S]*?<DxButton\b[^>]*Text=""고인 등록""[^>]*Click=""@OpenNew""[\s\S]*?</PermissionView>",
            actionsMatch.Groups[1].Value);

        // 공통그리드 하단 띠 및 우클릭 메뉴에 동일한 OpenNew 동작의 추가 아이콘 연결
        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");
        Assert.True(gridMatch.Success, "DeceasedList.razor 에 CommGrd 가 없습니다.");

        var ctxMatch = Regex.Match(gridMatch.Value, @"<ContextMenuItems>([\s\S]*?)</ContextMenuItems>");
        Assert.True(ctxMatch.Success, "CommGrd 안에 ContextMenuItems 가 없습니다.");

        var ctx = ctxMatch.Groups[1].Value;
        Assert.Matches(
            @"<PermissionView\b[^>]*Action=""MenuAction\.Create""[^>]*>[\s\S]*?<CommMenuItem\b[^>]*Text=""고인 등록""[^>]*IconCssClass=""jsini-icon-plus""[^>]*GridIcon=""add""[^>]*Click=""@OpenNew""[\s\S]*?</PermissionView>",
            ctx);

        // add 아이콘이 공통그리드 어셈블리 SVG 로 실려 있어야 한다.
        var svg = GridIcon.Markup("add");
        Assert.False(svg is null, "ico_grid_add.svg 가 어셈블리에 실리지 않았습니다.");
        Assert.StartsWith("<svg", svg);
    }

    [Fact]
    public void OpenNew_메서드가_신규_고인등록_편집창을_연다()
    {
        var razor = File.ReadAllText(DeceasedListRazorPath);
        var code = File.ReadAllText(DeceasedListCodePath);

        Assert.Matches(@"<DeceasedEditor\b[^>]*@bind-Visible=""_editing""[^>]*DeceasedId=""@_editingId""", razor);
        Assert.Matches(
            @"private\s+void\s+OpenNew\s*\(\s*\)\s*\{[\s\S]*?_editingId\s*=\s*null;[\s\S]*?_editing\s*=\s*true;[\s\S]*?\}",
            code);
    }
}
