using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 호실 사용 이력(/funeral/info/room-history)은 관리하는 건물이 여럿이면 첫 건물을 골라 둔 채 연다.
/// 처음 조회를 화면의 OnInitializedAsync 에 두면 건물을 읽기 전이라 「전체」로 나가고,
/// 콤보에는 첫 건물이 보이는데 표에는 모든 건물이 깔린다.
/// </summary>
public sealed class RoomHistoryFirstBuildingTests
{
    private static string FuneralRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                dir = dir.Parent;
            }

            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "src", "Apps", "JSini.Web.Funeral");
        }
    }

    [Fact]
    public void 건물조건은_첫_건물을_골라_두고_그_뒤에_처음_조회한다()
    {
        var razor = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "RoomHistoryList.razor"));
        var cs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "RoomHistoryList.razor.cs"));

        var filter = Regex.Match(razor, @"<BuildingFilter\b[^>]*>");
        Assert.True(filter.Success, "RoomHistoryList.razor 에 BuildingFilter 가 없습니다.");
        Assert.Contains("SelectFirstBuilding=\"true\"", filter.Value, StringComparison.Ordinal);
        Assert.Contains("Ready=\"@ReloadAsync\"", filter.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("OnInitializedAsync", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildingFilter는_건물을_고른_뒤에_Ready를_부른다()
    {
        var cs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "BuildingFilter.razor.cs"));

        var select = cs.IndexOf("SelectFirstBuilding && string.IsNullOrEmpty(BuildingId)", StringComparison.Ordinal);
        var ready = cs.IndexOf("await Ready.InvokeAsync()", StringComparison.Ordinal);
        Assert.True(select > 0, "SelectFirstBuilding 판정이 없습니다.");
        Assert.True(ready > select, "Ready 는 첫 건물을 골라 둔 뒤에 불러야 합니다.");
    }
}
