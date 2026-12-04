using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 소스 정보 화면(/projmng/proj/source)의 소스 뿌리·패턴 두 그리드가 고정 격자(pm-split)가 아니라
/// 끌어서 너비를 조절할 수 있는 SplitPane 으로 배치되어 있는지 확인한다.
/// </summary>
public sealed class SourceSplitPaneTests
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
    public void 소스_정보_화면은_SplitPane_으로_두_그리드를_분할한다()
    {
        var path = Path.Combine(ProjMngDir(), "Components", "Pages", "Source.razor");
        var razor = RazorSource.Read(path);

        Assert.DoesNotMatch(@"class=""[^""]*\bpm-split\b", razor);
        Assert.Matches(@"<SplitPane\b[^>]*>", razor);
        Assert.Contains("<First>", razor, StringComparison.Ordinal);
        Assert.Contains("<Second>", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("pm-split__side", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("pm-split__main", razor, StringComparison.Ordinal);
    }
}
