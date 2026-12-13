using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// <c>DxTagBox</c> 에 빈 목록을 <c>Data</c> 로 주지 않는다.
/// </summary>
/// <remarks>
/// 빈 목록을 주면 이미 들어 있는 값(<c>Values</c>)이 한 장도 안 그려진다 — 오류는 없고
/// 「칸이 비어 보인다」 하나로만 나타난다. 그 자리에 한 줄을 새로 치면 저장이 나머지를
/// 통째로 덮어쓰므로, 틀리는 쪽이 늘 「값이 소리 없이 없어지는」 쪽이다.
/// </remarks>
public sealed class TagBoxDataTests
{
    [Fact]
    public void 빈_목록을_Data_로_주지_않는다()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);

        var bad = new List<string>();

        foreach (var path in Directory.EnumerateFiles(Path.Combine(dir!.FullName, "src"), "*.razor", SearchOption.AllDirectories))
        {
            var text = RazorSource.Read(path);

            foreach (Match m in Regex.Matches(text, @"<DxTagBox\b[^>]*", RegexOptions.Singleline))
            {
                if (Regex.IsMatch(m.Value, @"Data=""@?\(?\s*new\s+List<"))
                {
                    bad.Add(Path.GetFileName(path));
                }
            }
        }

        Assert.True(bad.Count == 0, "DxTagBox 의 Data 에 빈 목록을 주었습니다: " + string.Join(", ", bad));
    }
}
