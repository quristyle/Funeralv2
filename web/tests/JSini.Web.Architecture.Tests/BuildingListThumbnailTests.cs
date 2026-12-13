using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/info 화면 그리드 맨 앞에 건물사진 썸네일 컬럼이 배치되고,
/// 셀 가득 채움 스타일과 중계 경로 규칙·미리보기 연결이 지켜지는지 검증한다.
/// </summary>
public sealed class BuildingListThumbnailTests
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

    private static string BuildingListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "BuildingList.razor");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 그리드_가장_앞_컬럼이_건물사진_썸네일을_표현한다()
    {
        var razor = File.ReadAllText(BuildingListRazorPath);
        Assert.Matches(@"<CommGrd\b[^>]*CssClass=""fn-thumb-grid""", razor);

        var columnsMatch = Regex.Match(razor, @"<Columns>([\s\S]*?)</Columns>");
        Assert.True(columnsMatch.Success, "BuildingList.razor 에 Columns 블록이 없습니다.");

        var columns = columnsMatch.Groups[1].Value;
        var columnMatches = Regex.Matches(columns, @"<DxGridDataColumn\b[^>]*/>|<DxGridDataColumn\b[^>]*>[\s\S]*?</DxGridDataColumn>");
        Assert.True(columnMatches.Count >= 2, "그리드 컬럼이 충분하지 않습니다.");

        var firstColumn = columnMatches[0].Value;
        Assert.Contains("ThumbnailUrlOf(b)", firstColumn);
        Assert.Contains("fn-thumb--landscape", firstColumn);
        Assert.Contains("OpenBuildingPhotos(b)", firstColumn);
        Assert.Contains("fn-thumb--none", firstColumn);

        // 두 번째 컬럼이 건물명인지 확인해 썸네일이 건물명 앞에 위치함을 보장한다.
        Assert.Contains("nameof(Building.Name)", columnMatches[1].Value);

        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-thumb--landscape", css);
        Assert.Contains(".fn-thumb-badge", css);
    }

    [Fact]
    public void 건물사진_썸네일과_원본_중계경로를_만든다()
    {
        const string firstId = "11111111-1111-1111-1111-111111111111";
        const string secondId = "22222222-2222-2222-2222-222222222222";

        var building = new Building
        {
            BuildingPhotos =
            [
                "   ",
                $"/api/file/thumbnail/{firstId}",
                $"/api/file/download/{secondId}",
            ],
        };

        Assert.Equal($"/files/thumbnail/{firstId}", BuildingList.ThumbnailUrlOf(building));
        Assert.Equal($"/files/{firstId}", BuildingList.OriginalUrlOf($"/api/file/thumbnail/{firstId}"));
        Assert.Equal($"/files/{secondId}", BuildingList.OriginalUrlOf($"/api/file/download/{secondId}"));

        var external = new Building
        {
            BuildingPhotos = ["https://cdn.example.com/building.jpg"],
        };

        Assert.Equal("https://cdn.example.com/building.jpg", BuildingList.ThumbnailUrlOf(external));
        Assert.Equal("https://cdn.example.com/building.jpg", BuildingList.OriginalUrlOf("https://cdn.example.com/building.jpg"));

        var empty = new Building();
        Assert.Null(BuildingList.ThumbnailUrlOf(empty));
        Assert.Null(BuildingList.OriginalUrlOf("   "));
    }
}
