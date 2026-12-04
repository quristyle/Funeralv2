using ProjMngServer.Services;
using Xunit;

namespace ProjMngServer.Tests;

/// <summary>기본 WBS 구조(56건) 항목 구성과 프로젝트 기간 배분을 검증한다.</summary>
public sealed class WbsDefaultStructureTests
{
    private static readonly (string Code, string Major, string Minor)[] ExpectedEntries =
    [
        ("1",   "프로젝트 관리", "프로젝트 착수"),
        ("1.1", "프로젝트 관리", "프로젝트 계획 수립"),
        ("1.2", "프로젝트 관리", "일정 및 진척 관리"),
        ("1.3", "프로젝트 관리", "인력 및 자원 관리"),
        ("1.4", "프로젝트 관리", "위험 및 이슈 관리"),
        ("1.5", "프로젝트 관리", "회의 및 보고"),
        ("1.6", "프로젝트 관리", "품질 및 변경 관리"),
        ("2",   "요구사항 분석", "현행 업무 분석"),
        ("2.1", "요구사항 분석", "업무 인터뷰"),
        ("2.2", "요구사항 분석", "현행 업무 프로세스 분석"),
        ("2.3", "요구사항 분석", "사용자 요구사항 수집"),
        ("2.4", "요구사항 분석", "기능 요구사항 정의"),
        ("2.5", "요구사항 분석", "비기능 요구사항 정의"),
        ("2.6", "요구사항 분석", "요구사항 검토 및 확정"),
        ("3",   "시스템 설계", "시스템 아키텍처 설계"),
        ("3.1", "시스템 설계", "시스템 구성 설계"),
        ("3.2", "시스템 설계", "기술 및 개발 환경 설계"),
        ("3.3", "시스템 설계", "데이터베이스 설계"),
        ("3.4", "시스템 설계", "화면 설계"),
        ("3.5", "시스템 설계", "프로그램 상세 설계"),
        ("3.6", "시스템 설계", "API 및 인터페이스 설계"),
        ("3.7", "시스템 설계", "보안 및 권한 설계"),
        ("4",   "시스템 개발", "개발 환경 구축"),
        ("4.1", "시스템 개발", "프로젝트 기본 환경 구성"),
        ("4.2", "시스템 개발", "공통 모듈 개발"),
        ("4.3", "시스템 개발", "사용자 및 권한 개발"),
        ("4.4", "시스템 개발", "업무 기능 개발"),
        ("4.5", "시스템 개발", "화면 및 UI 개발"),
        ("4.6", "시스템 개발", "API 개발"),
        ("4.7", "시스템 개발", "데이터베이스 구현"),
        ("4.8", "시스템 개발", "외부 시스템 연계 개발"),
        ("4.9", "시스템 개발", "배치 및 스케줄 개발"),
        ("5",   "테스트", "테스트 계획 수립"),
        ("5.1", "테스트", "단위 테스트"),
        ("5.2", "테스트", "통합 테스트"),
        ("5.3", "테스트", "시스템 테스트"),
        ("5.4", "테스트", "성능 테스트"),
        ("5.5", "테스트", "보안 테스트"),
        ("5.6", "테스트", "사용자 인수 테스트(UAT)"),
        ("5.7", "테스트", "결함 수정 및 재테스트"),
        ("6",   "배포 및 전환", "배포 준비"),
        ("6.1", "배포 및 전환", "운영 환경 구성"),
        ("6.2", "배포 및 전환", "데이터 이관"),
        ("6.3", "배포 및 전환", "배포 및 설치"),
        ("6.4", "배포 및 전환", "운영 전환"),
        ("6.5", "배포 및 전환", "오픈 점검"),
        ("7",   "교육 및 안정화", "사용자 교육"),
        ("7.1", "교육 및 안정화", "사용자 교육 자료 작성"),
        ("7.2", "교육 및 안정화", "사용자 교육 실시"),
        ("7.3", "교육 및 안정화", "초기 운영 지원"),
        ("7.4", "교육 및 안정화", "장애 및 오류 대응"),
        ("8",   "프로젝트 종료", "최종 검수"),
        ("8.1", "프로젝트 종료", "최종 산출물 제출"),
        ("8.2", "프로젝트 종료", "운영 및 기술 인수인계"),
        ("8.3", "프로젝트 종료", "프로젝트 완료 보고"),
        ("8.4", "프로젝트 종료", "프로젝트 종료"),
    ];

    [Fact]
    public void 표준_항목_56건이_정의된_순서와_명칭으로_생성된다()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 6, 30);

        var items = WbsDefaultStructure.Build(prjRid: 7, start, end);

        Assert.Equal(56, items.Count);

        for (var i = 0; i < ExpectedEntries.Length; i++)
        {
            var expected = ExpectedEntries[i];
            var actual = items[i];

            Assert.Equal(7, actual.PrjRid);
            Assert.Equal(expected.Code, actual.ProcId);
            Assert.Equal(expected.Major, actual.Gb1);
            Assert.Equal(expected.Minor, actual.Gb2);
            Assert.Equal(expected.Minor, actual.ProcNm);
            Assert.Equal(expected.Code.Contains('.') ? "2" : "1", actual.ProcLvl);
            Assert.Equal("WBS", actual.ScheduleType);
            Assert.Equal(string.Empty, actual.DevUser);
            Assert.Null(actual.DevSdt);
            Assert.Null(actual.DevEdt);
            Assert.NotNull(actual.PlanSdt);
            Assert.NotNull(actual.PlanEdt);
            Assert.Equal(DateTimeKind.Utc, actual.PlanSdt!.Value.Kind);
            Assert.Equal(DateTimeKind.Utc, actual.PlanEdt!.Value.Kind);
        }
    }

    [Fact]
    public void 프로젝트_기간_안에_모든_항목이_배치되고_단계가_순차적으로_이어진다()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 6, 30);

        var items = WbsDefaultStructure.Build(1, start, end);

        foreach (var item in items)
        {
            var s = DateOnly.FromDateTime(item.PlanSdt!.Value);
            var e = DateOnly.FromDateTime(item.PlanEdt!.Value);

            Assert.True(s >= start, $"{item.ProcId} 시작일({s})이 프로젝트 시작일({start})보다 앞입니다.");
            Assert.True(e <= end, $"{item.ProcId} 종료일({e})이 프로젝트 종료일({end})을 넘습니다.");
            Assert.True(s <= e, $"{item.ProcId} 시작일({s})이 종료일({e})보다 뒤입니다.");
        }

        // 프로젝트 관리 상시 항목(1.2~1.6)은 전체 기간에 걸친다.
        foreach (var code in new[] { "1.2", "1.3", "1.4", "1.5", "1.6" })
        {
            var item = items.Single(x => x.ProcId == code);
            Assert.Equal(start, DateOnly.FromDateTime(item.PlanSdt!.Value));
            Assert.Equal(end, DateOnly.FromDateTime(item.PlanEdt!.Value));
        }

        // 착수(1)와 계획(1.1)은 시작일에 맞춰 초반에 배치된다.
        var kickoff = items.Single(x => x.ProcId == "1");
        var planning = items.Single(x => x.ProcId == "1.1");
        Assert.Equal(start, DateOnly.FromDateTime(kickoff.PlanSdt!.Value));
        Assert.Equal(start, DateOnly.FromDateTime(planning.PlanSdt!.Value));
        Assert.True(kickoff.PlanEdt <= planning.PlanEdt);
        Assert.True(planning.PlanEdt < end.ToDateTime(TimeOnly.MinValue));

        // 2~8 실행 단계는 시작일부터 종료일까지 빈틈없이 순차적으로 배치된다.
        var execution = items.Where(x => !x.ProcId!.StartsWith("1", StringComparison.Ordinal)).ToList();
        Assert.Equal(start, DateOnly.FromDateTime(execution.First().PlanSdt!.Value));
        Assert.Equal(end, DateOnly.FromDateTime(execution.Last().PlanEdt!.Value));

        for (var i = 1; i < execution.Count; i++)
        {
            var prevEnd = DateOnly.FromDateTime(execution[i - 1].PlanEdt!.Value);
            var curStart = DateOnly.FromDateTime(execution[i].PlanSdt!.Value);
            Assert.True(curStart >= prevEnd, $"{execution[i].ProcId} 시작일({curStart})이 이전 종료일({prevEnd})보다 앞입니다.");
            Assert.True(curStart <= prevEnd.AddDays(1), $"{execution[i].ProcId} 시작일({curStart})과 이전 종료일({prevEnd}) 사이에 공백이 있습니다.");
        }
    }

    [Theory]
    [InlineData("2026-03-01", "2026-03-01")] // 1일짜리 프로젝트
    [InlineData("2026-03-01", "2026-03-10")] // 10일짜리 짧은 프로젝트
    [InlineData("2026-01-01", "2026-12-31")] // 1년짜리 프로젝트
    public void 짧은_기간과_긴_기간_모두_역전이나_범위_이탈이_없다(string startText, string endText)
    {
        var start = DateOnly.Parse(startText);
        var end = DateOnly.Parse(endText);

        var items = WbsDefaultStructure.Build(3, start, end);

        Assert.Equal(56, items.Count);
        Assert.All(items, item =>
        {
            var s = DateOnly.FromDateTime(item.PlanSdt!.Value);
            var e = DateOnly.FromDateTime(item.PlanEdt!.Value);
            Assert.InRange(s, start, end);
            Assert.InRange(e, s, end);
        });
    }

    [Fact]
    public void 시작일이나_종료일이_비어_있거나_뒤바뀌어도_유효한_기간을_구한다()
    {
        var today = new DateOnly(2026, 5, 1);

        var (s1, e1) = WbsDefaultStructure.ResolveRange(new DateOnly(2026, 2, 1), null, today);
        Assert.Equal(new DateOnly(2026, 2, 1), s1);
        Assert.Equal(new DateOnly(2026, 4, 30), e1);

        var (s2, e2) = WbsDefaultStructure.ResolveRange(null, new DateOnly(2026, 8, 31), today);
        Assert.Equal(new DateOnly(2026, 6, 1), s2);
        Assert.Equal(new DateOnly(2026, 8, 31), e2);

        var (s3, e3) = WbsDefaultStructure.ResolveRange(null, null, today);
        Assert.Equal(today, s3);
        Assert.Equal(new DateOnly(2026, 7, 31), e3);

        var (s4, e4) = WbsDefaultStructure.ResolveRange(new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), today);
        Assert.Equal(new DateOnly(2026, 6, 10), s4);
        Assert.Equal(new DateOnly(2026, 6, 10), e4);
    }
}
