using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// CSS 는 charset 없이(<c>text/css</c>) 내려가서, 브라우저가 문서 인코딩을 물려받지 못하는 때가 있으면
/// <c>content: "쪽당 줄 수"</c> 같은 한글이 「ìª½ë‹¹」으로 깨진다. 화면에 찍히는 글자는 <c>\00CABD</c> 처럼
/// 이스케이프로 적어 파일 인코딩과 무관하게 한다. 주석의 한글은 화면에 안 나오므로 상관없다.
/// </summary>
public sealed partial class CssContentAsciiTests
{
    [GeneratedRegex("""content\s*:\s*(["'])(?<text>.*?)\1""")]
    private static partial Regex ContentValue();

    [Fact]
    public void CSS_의_content_문자열에는_ASCII_가_아닌_글자가_없다()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var src = Path.Combine(dir!.FullName, "src");

        var offenders = Directory
            .EnumerateFiles(src, "*.css", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.EndsWith(".min.css", StringComparison.OrdinalIgnoreCase))
            .SelectMany(f => ContentValue().Matches(File.ReadAllText(f))
                .Select(m => m.Groups["text"].Value)
                .Where(t => t.Any(c => c > 127))
                .Select(t => $"{Path.GetRelativePath(src, f)}: \"{t}\""))
            .ToList();

        Assert.True(offenders.Count == 0,
            "content 의 글자는 \\XXXXXX 이스케이프로 적는다:\n" + string.Join('\n', offenders));
    }
}
