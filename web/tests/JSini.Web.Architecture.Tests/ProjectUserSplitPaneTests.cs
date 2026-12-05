using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 프로젝트 참여자 화면(/projmng/proj/user)의 좌우 그리드가 고정 격자(pm-split)가 아니라
/// 끌어서 너비를 조절할 수 있는 SplitPane(DxSplitter)으로 배치되어 있는지 확인한다.
/// </summary>
public sealed class ProjectUserSplitPaneTests
{
    private static string ProjMngDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "Apps", "JSini.Web.ProjMng");
    }

    [Fact]
    public void 프로젝트_참여자_화면은_SplitPane_으로_좌우_그리드를_분할한다()
    {
        var boardPath = Path.Combine(ProjMngDir(), "Components", "Shared", "ParticipationBoard.razor");
        var razor = RazorSource.Read(boardPath);

        Assert.DoesNotMatch(@"class=""[^""]*\bpm-split\b", razor);
        Assert.Matches(@"<SplitPane\b[^>]*>", razor);
        Assert.Contains("<First>", razor, StringComparison.Ordinal);
        Assert.Contains("<Second>", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("pm-split__side", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("pm-split__main", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void SplitPane_은_DxSplitter_와_최소너비_매개변수를_연결한다()
    {
        var splitPath = Path.Combine(ProjMngDir(), "Components", "Shared", "SplitPane.razor");
        var razor = RazorSource.Read(splitPath);

        Assert.Contains("<DxSplitter", razor, StringComparison.Ordinal);
        Assert.Contains("<Panes>", razor, StringComparison.Ordinal);
        Assert.Contains("FirstMinSize", razor, StringComparison.Ordinal);
        Assert.Contains("SecondMinSize", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void 프로젝트_참여자_화면_그리드는_소스정보_화면과_같은_줄_높이를_유지한다()
    {
        var boardPath = Path.Combine(ProjMngDir(), "Components", "Shared", "ParticipationBoard.razor");
        var cssPath = Path.Combine(ProjMngDir(), "wwwroot", "projmng.css");

        var razor = RazorSource.Read(boardPath);
        var css = RazorSource.Read(cssPath);

        Assert.Matches(@"<SplitPane\b[^>]*CssClass=""[^""]*\bpm-board\b", razor);
        Assert.Contains(".pm-board .commgrd .dxbl-grid-table > tbody > tr[data-visible-index] > td", css, StringComparison.Ordinal);
        Assert.Contains("height: calc(2rem + var(--dxbl-grid-text-cell-padding-y, 0.625rem) * 2 + var(--dxbl-grid-border-width, 0px));", css, StringComparison.Ordinal);
        Assert.Contains(".pm-board .commgrd--cards .dxbl-grid-table > tbody > tr[data-visible-index] > td", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".pm-board .commgrd .dxbl-grid-table > tbody > tr[data-visible-index] > td .dxbl-btn", css, StringComparison.Ordinal);
        Assert.DoesNotContain("block-size: 1lh;", css, StringComparison.Ordinal);
    }
}
