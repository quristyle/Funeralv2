using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 영정사진 썸네일을 셀에 꽉 채우는 화면 셋(고인 관리 · 호실 사용 이력 · 고인 정보 조회)이
/// `fn-thumb-grid` 묶음 하나를 함께 쓰는지 검증한다.
/// </summary>
public sealed class ThumbFillGridTests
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

    private static string PagePath(string file) => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", file);

    [Theory]
    [InlineData("DeceasedList.razor", "ThumbnailUrlOf")]
    [InlineData("FloorList.razor", "ThumbnailUrlOf")]
    [InlineData("RoomHistoryList.razor", "MemorialPhotoFileId")]
    [InlineData("DeceasedSearch.razor", "MemorialPhotoFileId")]
    public void 영정사진_칸이_공용_셀_가득채움_묶음을_쓴다(string file, string photoMarker)
    {
        var razor = File.ReadAllText(PagePath(file));

        Assert.Matches(@"<CommGrd\b[^>]*CssClass=""fn-thumb-grid""", razor);

        var photoColumn = Regex.Match(
            razor,
            @"<DxGridDataColumn\b(?:(?!</DxGridDataColumn>)[\s\S])*?" + Regex.Escape(photoMarker) + @"[\s\S]*?</DxGridDataColumn>");
        Assert.True(photoColumn.Success, $"{file} 에 영정사진 칸이 없습니다.");

        // 채움 규칙이 겨누는 클래스를 달아야 셀을 채운다.
        Assert.Contains("fn-thumb fn-thumb--portrait", photoColumn.Value);

        // 사진이 없는 줄도 같은 높이를 지키도록 빈 자리를 그린다.
        Assert.Contains("fn-thumb--none", photoColumn.Value);
    }
}
