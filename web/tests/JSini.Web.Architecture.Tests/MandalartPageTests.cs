using JSini.Web.LifeEnv.Api;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 만다라트(9x9 목표 계획표) 좌표 매핑·양방향 연동·화면 계약을 검증한다.
/// </summary>
public sealed class MandalartPageTests
{
    [Fact]
    public void 중앙_블록_세부목표와_외곽_블록_중심칸이_양방향으로_연동된다()
    {
        var board = MandalartGrid.CreateBlank("2027");

        // 중앙 핵심 목표(1,1)-(1,1)
        MandalartGrid.SetCellValue(board, 1, 1, 1, 1, "2027");
        Assert.Equal("2027", board.Core);
        Assert.Equal("2027", MandalartGrid.GetCellValue(board, 1, 1, 1, 1));

        // 중앙 블록 좌상(0,0)에 입력 → 좌상 외곽 블록(0,0)의 중심(1,1)에 즉시 반영
        MandalartGrid.SetCellValue(board, 1, 1, 0, 0, "외모");
        Assert.Equal("외모", MandalartGrid.GetCellValue(board, 0, 0, 1, 1));

        // 우하 외곽 블록(2,2)의 중심(1,1)에서 수정 → 중앙 블록 우하(2,2)에 즉시 반영
        MandalartGrid.SetCellValue(board, 2, 2, 1, 1, "냄새");
        Assert.Equal("냄새", MandalartGrid.GetCellValue(board, 1, 1, 2, 2));

        // 외곽 블록 실천 항목(0,0)-(0,1)
        MandalartGrid.SetCellValue(board, 0, 0, 0, 1, "퇴근과 동시 샤워");
        Assert.Equal("퇴근과 동시 샤워", MandalartGrid.GetCellValue(board, 0, 0, 0, 1));
        Assert.Equal("퇴근과 동시 샤워", board.Actions[0][1]);

        // 고유 채움 카운트: 핵심 1 + 세부 2 + 실천 1 = 4
        Assert.Equal(4, MandalartGrid.CountFilledSlots(board));
    }

    [Fact]
    public void 외곽_8칸_순번과_좌표가_서로_역변환된다()
    {
        Assert.Equal(-1, MandalartGrid.OuterIndex(1, 1));

        for (var i = 0; i < MandalartGrid.SubGoalCount; i++)
        {
            var (r, c) = MandalartGrid.OuterCoords(i);
            Assert.False(r == 1 && c == 1);
            Assert.Equal(i, MandalartGrid.OuterIndex(r, c));
        }
    }

    [Fact]
    public void MandalartPage_는_정규_라우트와_한글_IME_안전_입력칸을_갖춘다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Apps", "JSini.Web.LifeEnv", "Components", "Pages", "MandalartPage.razor"));

        Assert.Contains("@page \"/life/mandalart\"", razor, StringComparison.Ordinal);
        Assert.Contains("@attribute [RouteKey(\"life.mandalart\")]", razor, StringComparison.Ordinal);
        Assert.Contains("@onchange=", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("@oninput=", razor, StringComparison.Ordinal);
    }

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
}
