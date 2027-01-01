using JSini.Web.LifeEnv.Api;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 만다라트(9x9 목표 계획표) 좌표 매핑·양방향 연동·위시리스트 슬롯·화면 계약을 검증한다.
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
    public void 위시리스트_슬롯키가_73개_고유_칸을_정확히_가리키고_세부목표_쌍이_같은_키를_공유한다()
    {
        var board = MandalartGrid.CreateBlank("2027");
        MandalartGrid.SetCellValue(board, 1, 1, 1, 1, "2027");
        MandalartGrid.SetCellValue(board, 1, 1, 0, 0, "외모");
        MandalartGrid.SetCellValue(board, 0, 0, 0, 1, "퇴근과 동시 샤워");

        Assert.Equal("core", MandalartGrid.GetSlotKey(1, 1, 1, 1));

        // 중앙 블록 세부목표 칸과 외곽 블록 빨간 중심 칸은 같은 위시리스트 슬롯 키(sub:0)를 공유한다.
        Assert.Equal("sub:0", MandalartGrid.GetSlotKey(1, 1, 0, 0));
        Assert.Equal("sub:0", MandalartGrid.GetSlotKey(0, 0, 1, 1));

        // 실천 항목
        Assert.Equal("act:0:1", MandalartGrid.GetSlotKey(0, 0, 0, 1));

        // 역변환 검증
        Assert.True(MandalartGrid.TryParseSlotKey("core", out var br, out var bc, out var cr, out var cc));
        Assert.Equal((1, 1, 1, 1), (br, bc, cr, cc));

        Assert.True(MandalartGrid.TryParseSlotKey("sub:0", out br, out bc, out cr, out cc));
        Assert.Equal((0, 0, 1, 1), (br, bc, cr, cc));

        Assert.True(MandalartGrid.TryParseSlotKey("act:0:1", out br, out bc, out cr, out cc));
        Assert.Equal((0, 0, 0, 1), (br, bc, cr, cc));

        Assert.False(MandalartGrid.IsValidSlotKey(""));
        Assert.False(MandalartGrid.IsValidSlotKey("sub:8"));
        Assert.False(MandalartGrid.IsValidSlotKey("act:0:9"));
        Assert.False(MandalartGrid.IsValidSlotKey("unknown"));

        // 표시 정보 검증
        var actDisplay = MandalartGrid.GetSlotDisplay(board, "act:0:1");
        Assert.Equal("실천 항목", actDisplay.KindLabel);
        Assert.Equal("외모", actDisplay.ParentLabel);
        Assert.Equal("퇴근과 동시 샤워", actDisplay.ItemLabel);
        Assert.False(actDisplay.IsEmpty);
    }

    [Fact]
    public void MandalartPage_는_정규_라우트와_한글_IME_안전_입력칸_및_위시리스트_패널을_갖춘다()
    {
        var razor = RazorSource.Read(Path.Combine(
            SolutionRoot(), "src", "Apps", "JSini.Web.LifeEnv", "Components", "Pages", "MandalartPage.razor"));

        Assert.Contains("@page \"/life/mandalart\"", razor, StringComparison.Ordinal);
        Assert.Contains("@attribute [RouteKey(\"life.mandalart\")]", razor, StringComparison.Ordinal);
        Assert.Contains("@onchange=", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("@oninput=", razor, StringComparison.Ordinal);
        Assert.Contains("class=\"md-wishlist\"", razor, StringComparison.Ordinal);
        Assert.Contains("class=\"md-cell__sizer\"", razor, StringComparison.Ordinal);
        Assert.Contains("ToggleWishlistPanel", razor, StringComparison.Ordinal);
        Assert.Contains("title=\"@(string.IsNullOrWhiteSpace(cellValue) ? null : cellValue)\"", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void Mandalart_스타일은_가로세로_중앙정렬과_빨간박스_강조_및_저해상도_가독성_규칙을_유지한다()
    {
        var css = File.ReadAllText(Path.Combine(
            SolutionRoot(), "src", "Apps", "JSini.Web.LifeEnv", "wwwroot", "lifeenv.css"));

        // 브라우저 가용 공간 맞춤 + 저해상도 모니터 최소 가독 크기(43rem × 31rem) 보장
        Assert.Contains("container-type: size;", css, StringComparison.Ordinal);
        Assert.Contains("container-name: md-page;", css, StringComparison.Ordinal);
        Assert.Contains("width: max(43rem, min(100cqi, calc(max(31rem, 100cqb) * 1.45)));", css, StringComparison.Ordinal);
        Assert.Contains("height: max(31rem, min(100cqb, 100cqi));", css, StringComparison.Ordinal);

        // 가로·세로 정중앙 정렬 + 좁은 칸에서 글자 세로 세워짐·스크롤바 폭 잠식 방지
        Assert.Contains(".md-cell__center", css, StringComparison.Ordinal);
        Assert.Contains("grid-template-columns: minmax(0, 1fr);", css, StringComparison.Ordinal);
        Assert.Contains("grid-template-rows: minmax(0, 1fr);", css, StringComparison.Ordinal);
        Assert.Contains("place-items: center;", css, StringComparison.Ordinal);
        Assert.Contains("align-items: safe center;", css, StringComparison.Ordinal);
        Assert.Contains("text-align: center;", css, StringComparison.Ordinal);
        Assert.Contains("overflow-wrap: break-word;", css, StringComparison.Ordinal);
        Assert.Contains("scrollbar-width: none;", css, StringComparison.Ordinal);

        // 빨간 박스 굵고 큰 글씨
        Assert.Contains(".md-cell--core .md-cell__center", css, StringComparison.Ordinal);
        Assert.Contains("font-weight: 900;", css, StringComparison.Ordinal);
        Assert.Contains(".md-cell--sub-center .md-cell__center", css, StringComparison.Ordinal);
        Assert.Contains("font-weight: 800;", css, StringComparison.Ordinal);

        // 오른쪽 위시리스트 2단 배치 + 좁은 화면(컨테이너 쿼리) · 낮은 해상도 대응
        Assert.Contains(".md-workspace", css, StringComparison.Ordinal);
        Assert.Contains(".md-workspace--board-only", css, StringComparison.Ordinal);
        Assert.Contains(".md-wishlist", css, StringComparison.Ordinal);
        Assert.Contains("@container md-page (max-width: 980px)", css, StringComparison.Ordinal);
        Assert.Contains("@media (max-height: 760px)", css, StringComparison.Ordinal);
        Assert.Contains(".md-user-picker", css, StringComparison.Ordinal);
        Assert.Contains(".md-badge--saved", css, StringComparison.Ordinal);
    }

    [Fact]
    public void MandalartUserModel_표시문구는_이름_아이디_본인여부_보드건수를_조합한다()
    {
        var meWithBoards = new MandalartUserModel
        {
            AccountId = "acc-1",
            UserId = "admin",
            DisplayName = "관리자",
            BoardCount = 2,
            IsMe = true,
        };
        Assert.Equal("관리자 (admin) [나] · 2개", meWithBoards.OptionText);

        var sameNameEmpty = new MandalartUserModel
        {
            AccountId = "acc-2",
            UserId = "hong",
            DisplayName = "hong",
            BoardCount = 0,
            IsMe = false,
        };
        Assert.Equal("hong", sameNameEmpty.OptionText);
    }

    [Fact]
    public void MandalartPage_는_즉시_자동저장과_시스템관리자_전용_사용자_선택을_갖춘다()
    {
        var root = SolutionRoot();
        var razor = RazorSource.Read(Path.Combine(
            root, "src", "Apps", "JSini.Web.LifeEnv", "Components", "Pages", "MandalartPage.razor"));
        var codeBehind = File.ReadAllText(Path.Combine(
            root, "src", "Apps", "JSini.Web.LifeEnv", "Components", "Pages", "MandalartPage.razor.cs"));
        var endpoints = File.ReadAllText(Path.Combine(
            root, "..", "microservices", "AuthServer", "Endpoints", "MandalartEndpoints.cs"));

        // 상단 조회부 사용자 목록은 시스템관리자에게만 노출
        Assert.Contains("@if (IsSystemAdmin)", razor, StringComparison.Ordinal);
        Assert.Contains("OnUserSelectedAsync", razor, StringComparison.Ordinal);
        Assert.Contains("CurrentUser.IsSystemAdmin", codeBehind, StringComparison.Ordinal);

        // 내용 수정 시 즉시 자동저장. 보드 이름 칸은 보드 고르개와 겹쳐 조회부에 두지 않는다(이름은 핵심 목표에서 따라온다).
        Assert.Contains("OnCellChangedAsync", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("OnTitleChangedAsync", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("Label=\"보드 이름\"", razor, StringComparison.Ordinal);
        Assert.Contains("TriggerAutoSaveAsync", codeBehind, StringComparison.Ordinal);

        // 서버 측에서도 시스템관리자 역할(SYSTEM_ADMINISTRATOR)을 검증해 일반 사용자의 타인 접근을 막는다
        Assert.Contains("MapGet(\"/users\"", endpoints, StringComparison.Ordinal);
        Assert.Contains("SYSTEM_ADMINISTRATOR", endpoints, StringComparison.Ordinal);
        Assert.Contains("ResolveTargetAccountAsync", endpoints, StringComparison.Ordinal);
        Assert.Contains("FindAccessibleBoardAsync", endpoints, StringComparison.Ordinal);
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
