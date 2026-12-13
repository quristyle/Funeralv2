using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/room 화면이 좌우 분할(DxSplitter)로 호실 목록(왼쪽)과
/// 선택한 호실에 연결된 장비 목록(오른쪽)을 보여 주는지 검증한다.
/// </summary>
public sealed class RoomListDevicePanelTests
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

    private static string RoomListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "RoomList.razor");

    private static string RoomListCodeBehindPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "RoomList.razor.cs");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 호실관리_화면은_DxSplitter_좌우_분할로_호실과_연결장비를_배치한다()
    {
        var razor = RazorSource.Read(RoomListRazorPath);

        Assert.Contains("@page \"/funeral/building/room\"", razor, StringComparison.Ordinal);
        Assert.Matches(@"<DxSplitter\b[^>]*CssClass=""fn-vsplit""[^>]*>", razor);
        Assert.Contains("<Panes>", razor, StringComparison.Ordinal);

        var panes = Regex.Matches(razor, @"<DxSplitterPane\b[\s\S]*?</DxSplitterPane>");
        Assert.Equal(2, panes.Count);

        var leftPane = panes[0].Value;
        var rightPane = panes[1].Value;

        Assert.Contains(@"TItem=""Room""", leftPane, StringComparison.Ordinal);
        Assert.Contains(@"SelectedItem=""@_selected""", leftPane, StringComparison.Ordinal);
        Assert.Contains(@"SelectedItemChanged=""@OnRoomSelectedAsync""", leftPane, StringComparison.Ordinal);

        Assert.Contains(@"TItem=""Device""", rightPane, StringComparison.Ordinal);
        Assert.Contains("<DeviceLed Status=\"@d.Status\"", rightPane, StringComparison.Ordinal);
        Assert.Contains("이 호실에 연결된 장비가 없습니다.", rightPane, StringComparison.Ordinal);
    }

    [Fact]
    public void 호실관리_코드비하인드는_선택한_호실의_장비목록을_조회하고_실시간_상태를_구독한다()
    {
        var cs = File.ReadAllText(RoomListCodeBehindPath);

        Assert.Contains("Api.GetDevicesAsync(roomId:", cs, StringComparison.Ordinal);
        Assert.Contains("Status.Subscribe(OnStatusChanged)", cs, StringComparison.Ordinal);
        Assert.Contains("_statusWatch?.Dispose()", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void funeral_css는_양쪽_분할판의_CommCont와_CommGrd에_높이_규칙을_적용한다()
    {
        var css = File.ReadAllText(FuneralCssPath);

        Assert.Contains(".fn-vsplit__pane > .commcont__body", css, StringComparison.Ordinal);
        Assert.Contains(".fn-vsplit__pane > .commcont__body > .commgrd", css, StringComparison.Ordinal);
        Assert.Contains(".fn-vsplit__pane--empty > .commcont__body > .fn-board-empty", css, StringComparison.Ordinal);
    }
}
