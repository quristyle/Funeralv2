using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/deceased 화면 그리드 맨 앞에 고인 영정사진 썸네일 컬럼이 배치되고,
/// 보정본 우선·중계 경로 규칙과 공통 미리보기 연결이 지켜지는지 검증한다.
/// </summary>
public sealed class DeceasedListThumbnailTests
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

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 그리드_가장_앞_컬럼이_고인_썸네일을_표현한다()
    {
        var razor = File.ReadAllText(DeceasedListRazorPath);
        var columnsMatch = Regex.Match(razor, @"<Columns>([\s\S]*?)</Columns>");
        Assert.True(columnsMatch.Success, "DeceasedList.razor 에 Columns 블록이 없습니다.");

        var columns = columnsMatch.Groups[1].Value;
        var columnMatches = Regex.Matches(columns, @"<DxGridDataColumn\b[^>]*/>|<DxGridDataColumn\b[^>]*>[\s\S]*?</DxGridDataColumn>");
        Assert.True(columnMatches.Count >= 2, "그리드 컬럼이 충분하지 않습니다.");

        var firstColumn = columnMatches[0].Value;
        Assert.Contains("ThumbnailUrlOf(d)", firstColumn);
        Assert.Contains("fn-thumb--portrait", firstColumn);
        Assert.Contains("OpenPortraitPreview(d)", firstColumn);
        Assert.Contains("fn-thumb--none", firstColumn);

        // 두 번째 컬럼이 고인명인지 확인하여 썸네일이 고인명보다 앞에 있음을 보장한다.
        Assert.Contains("nameof(Deceased.Name)", columnMatches[1].Value);

        // 세로 영정 비율 스타일이 정의되어 있어야 한다.
        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-thumb--portrait", css);
    }

    [Fact]
    public void 썸네일_이미지가_셀에_꽉_차도록_여백을_제거하고_크기를_채운다()
    {
        var razor = File.ReadAllText(DeceasedListRazorPath);
        Assert.Matches(@"<CommGrd\b[^>]*CssClass=""fn-deceased-grid""", razor);

        var css = File.ReadAllText(FuneralCssPath);

        // 사진 셀의 안쪽 여백을 제거하고 배치 기준을 설정한다.
        Assert.Matches(
            @"\.fn-deceased-grid\s+\.dxbl-grid-table\s*>\s*tbody\s*>\s*tr\[data-visible-index\]\s*>\s*td:has\(\s*>\s*\.fn-thumb-btn,\s*>\s*\.fn-thumb--portrait\)\s*\{[^}]*padding:\s*0\s*!important;[^}]*position:\s*relative;",
            css);

        // 썸네일 버튼과 이미지가 셀 전체(100% × 100%)를 빈틈없이 채우고 모서리 여백을 없앤다.
        Assert.Matches(
            @"\.fn-deceased-grid\s+\.dxbl-grid-table\s*>\s*tbody\s*>\s*tr\[data-visible-index\]\s*>\s*td\s*>\s*\.fn-thumb-btn,\s*\.fn-deceased-grid\s+\.dxbl-grid-table\s*>\s*tbody\s*>\s*tr\[data-visible-index\]\s*>\s*td\s*>\s*\.fn-thumb--portrait\s*\{[^}]*inset:\s*0;[^}]*width:\s*100%;[^}]*height:\s*100%;[^}]*border-radius:\s*0;",
            css);

        Assert.Matches(
            @"\.fn-deceased-grid\s+\.dxbl-grid-table\s*>\s*tbody\s*>\s*tr\[data-visible-index\]\s*>\s*td\s*>\s*\.fn-thumb-btn\s*>\s*\.fn-thumb--portrait\s*\{[^}]*width:\s*100%;[^}]*height:\s*100%;[^}]*object-fit:\s*cover;",
            css);

        // 모바일 카드 모드에서는 셀 가득 채움과 고정 높이를 해제한다.
        Assert.Contains(".commgrd--cards .fn-deceased-grid", css);
    }

    [Fact]
    public void 썸네일_주소는_보정본을_우선하고_파일아이디로_썸네일_중계경로를_만든다()
    {
        const string editedId = "11111111-1111-1111-1111-111111111111";
        const string photoId = "22222222-2222-2222-2222-222222222222";

        var both = new Deceased
        {
            MemorialEditedPhotoFileId = editedId,
            MemorialEditedPhotoUrl = $"/api/file/download/{editedId}",
            MemorialPhotoFileId = photoId,
            MemorialPhotoUrl = $"/api/file/download/{photoId}",
        };

        Assert.Equal($"/files/thumbnail/{editedId}", DeceasedList.ThumbnailUrlOf(both));
        Assert.Equal($"/files/{editedId}", DeceasedList.PortraitUrlOf(both));

        var onlyPhotoId = new Deceased
        {
            MemorialPhotoFileId = photoId,
        };

        Assert.Equal($"/files/thumbnail/{photoId}", DeceasedList.ThumbnailUrlOf(onlyPhotoId));
        Assert.Equal($"/files/{photoId}", DeceasedList.PortraitUrlOf(onlyPhotoId));

        var onlyApiUrl = new Deceased
        {
            MemorialPhotoUrl = $"/api/file/download/{photoId}",
        };

        Assert.Equal($"/files/thumbnail/{photoId}", DeceasedList.ThumbnailUrlOf(onlyApiUrl));
        Assert.Equal($"/files/{photoId}", DeceasedList.PortraitUrlOf(onlyApiUrl));

        var externalUrl = new Deceased
        {
            MemorialPhotoUrl = "https://cdn.example.com/portrait.jpg",
        };

        Assert.Equal("https://cdn.example.com/portrait.jpg", DeceasedList.ThumbnailUrlOf(externalUrl));
        Assert.Equal("https://cdn.example.com/portrait.jpg", DeceasedList.PortraitUrlOf(externalUrl));

        var none = new Deceased();
        Assert.Null(DeceasedList.ThumbnailUrlOf(none));
        Assert.Null(DeceasedList.PortraitUrlOf(none));
    }
}
