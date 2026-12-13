using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/floor 화면이 좌우 분할(DxSplitter)로 층 목록(왼쪽)과
/// 선택한 층에 소속된 호실 목록(오른쪽)을 보여 주는지 검증한다.
/// </summary>
public sealed class FloorListRoomPanelTests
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

    private static string FloorListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "FloorList.razor");

    private static string FloorListCodeBehindPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "FloorList.razor.cs");

    [Fact]
    public void 층관리_화면은_DxSplitter_좌우_분할로_층과_소속호실을_배치한다()
    {
        var razor = RazorSource.Read(FloorListRazorPath);

        Assert.Contains("@page \"/funeral/building/floor\"", razor, StringComparison.Ordinal);
        Assert.Matches(@"<DxSplitter\b[^>]*CssClass=""fn-vsplit""[^>]*>", razor);
        Assert.Contains("<Panes>", razor, StringComparison.Ordinal);

        var panes = Regex.Matches(razor, @"<DxSplitterPane\b[\s\S]*?</DxSplitterPane>");
        Assert.Equal(2, panes.Count);

        var leftPane = panes[0].Value;
        var rightPane = panes[1].Value;

        Assert.Contains(@"TItem=""Floor""", leftPane, StringComparison.Ordinal);
        Assert.Contains(@"SelectedItem=""@_selected""", leftPane, StringComparison.Ordinal);
        Assert.Contains(@"SelectedItemChanged=""@OnFloorSelectedAsync""", leftPane, StringComparison.Ordinal);

        Assert.Contains(@"TItem=""Room""", rightPane, StringComparison.Ordinal);
        Assert.Contains("이 층에 소속된 호실이 없습니다.", rightPane, StringComparison.Ordinal);
    }

    [Fact]
    public void 층관리_코드비하인드는_건물별_호실수와_선택한_층의_호실목록을_조회한다()
    {
        var cs = File.ReadAllText(FloorListCodeBehindPath);

        Assert.Contains("Api.GetRoomsAsync(buildingId: _buildingId)", cs, StringComparison.Ordinal);
        Assert.Contains("Api.GetRoomsAsync(floorId: targetId)", cs, StringComparison.Ordinal);
        Assert.Contains("Codes.GetAsync(\"ROOM_TYPE\")", cs, StringComparison.Ordinal);
    }
}
