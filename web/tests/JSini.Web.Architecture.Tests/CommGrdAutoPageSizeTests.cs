using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통그리드의 한 쪽 줄 수 「자동」. C# 과 grid-autopage.js 가 글자로 맞잡은 자리라(메서드 이름 · 모듈 경로)
/// 한쪽만 고치면 오류 없이 「자동」이 처음 값에서 안 움직인다.
/// </summary>
public sealed class CommGrdAutoPageSizeTests
{
    private static string Components(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine([dir!.FullName, "src", "Shared", "JSini.Web.Components", .. parts]);
    }

    private static string Grid() => RazorSource.Read(Components("Data", "CommGrd.razor"));

    [Fact]
    public void 자동이_기본값이다()
    {
        Assert.Matches(@"public bool AutoPageSize \{ get; set; \} = true;", Grid());
    }

    [Fact]
    public void 아래띠에_자동_항목이_든_고르개를_세우고_표의_고르개는_감춘다()
    {
        var grid = Grid();

        Assert.Contains("PageSizeSelectorVisible=\"@(PageSizeSelectorVisible && !OwnPageSizeSelector)\"", grid);
        Assert.Contains("class=\"commgrd__pagesize-select\"", grid);
        Assert.Contains("<option value=\"@AutoChoice\">@AutoChoiceText</option>", grid);
        Assert.Contains("$\"자동 ({_pageSize})\"", grid);
        Assert.Contains("|| OwnPageSizeSelector;", grid);
    }

    [Fact]
    public void 브라우저가_부르는_이름과_모듈_경로가_맞는다()
    {
        var grid = Grid();
        var jsPath = Components("wwwroot", "js", "grid-autopage.js");

        Assert.True(File.Exists(jsPath), "grid-autopage.js 가 없습니다.");
        Assert.Contains("./_content/JSini.Web.Components/js/grid-autopage.js", grid);

        var js = File.ReadAllText(jsPath);
        var called = Regex.Match(js, @"invokeMethodAsync\('(?<name>[A-Za-z]+)'");
        Assert.True(called.Success, "grid-autopage.js 가 C# 을 부르지 않습니다.");
        Assert.Matches(@"\[JSInvokable\]\s*public Task " + called.Groups["name"].Value + @"\(int rows\)", grid);

        Assert.Contains("export function watch(root, ref)", js);
        Assert.Contains("export function unwatch(root)", js);
    }
}
