using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// DevExpress 는 Caption 이 빈 문자면 FieldName 을 머리글로 쓴다(thumb → 「Thumb」).
/// FieldName 이 있는 열의 머리글을 비우려면 Caption=" " 로 적는다.
/// </summary>
public sealed class GridEmptyCaptionTests
{
    [Fact]
    public void FieldName_이_있는_열은_Caption_을_빈_문자로_두지_않는다()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var src = Path.Combine(dir!.FullName, "src");
        var column = new Regex(@"<Dx(?:Grid|TreeList)DataColumn\b[^>]*>", RegexOptions.Singleline);

        var offenders = Directory.EnumerateFiles(src, "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => column.Matches(File.ReadAllText(file))
                .Where(m => m.Value.Contains("FieldName=", StringComparison.Ordinal)
                         && m.Value.Contains("Caption=\"\"", StringComparison.Ordinal))
                .Select(m => $"{Path.GetRelativePath(src, file)}: {m.Value.Split('\n')[0].Trim()}"))
            .ToList();

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }
}
