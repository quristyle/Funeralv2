using ProjMngServer.Models;

namespace ProjMngServer.Services;

/// <summary>
/// 프로젝트 시작일·종료일을 기준으로 표준 WBS 기본 항목(56건)을 생성한다.
/// 프로젝트 관리의 상시 활동(1.2~1.6)은 전체 기간에 걸치고, 착수·계획(1·1.1)은 초반에 배치하며,
/// 요구사항 분석(2)부터 프로젝트 종료(8)까지는 단계별 비중으로 순차 배분한다.
/// </summary>
internal static class WbsDefaultStructure
{
    internal sealed record Entry(string Code, string Major, string Minor);

    private sealed record Phase(int Weight, Entry[] Items);

    /// <summary>시작일 또는 종료일이 비어 있을 때 적용하는 기본 기간(개월).</summary>
    private const int FallbackMonths = 3;

    private static readonly Entry[] ManagementItems =
    [
        new("1",   "프로젝트 관리", "프로젝트 착수"),
        new("1.1", "프로젝트 관리", "프로젝트 계획 수립"),
        new("1.2", "프로젝트 관리", "일정 및 진척 관리"),
        new("1.3", "프로젝트 관리", "인력 및 자원 관리"),
        new("1.4", "프로젝트 관리", "위험 및 이슈 관리"),
        new("1.5", "프로젝트 관리", "회의 및 보고"),
        new("1.6", "프로젝트 관리", "품질 및 변경 관리"),
    ];

    private static readonly Phase[] SequentialPhases =
    [
        new(15, [
            new("2",   "요구사항 분석", "현행 업무 분석"),
            new("2.1", "요구사항 분석", "업무 인터뷰"),
            new("2.2", "요구사항 분석", "현행 업무 프로세스 분석"),
            new("2.3", "요구사항 분석", "사용자 요구사항 수집"),
            new("2.4", "요구사항 분석", "기능 요구사항 정의"),
            new("2.5", "요구사항 분석", "비기능 요구사항 정의"),
            new("2.6", "요구사항 분석", "요구사항 검토 및 확정"),
        ]),
        new(20, [
            new("3",   "시스템 설계", "시스템 아키텍처 설계"),
            new("3.1", "시스템 설계", "시스템 구성 설계"),
            new("3.2", "시스템 설계", "기술 및 개발 환경 설계"),
            new("3.3", "시스템 설계", "데이터베이스 설계"),
            new("3.4", "시스템 설계", "화면 설계"),
            new("3.5", "시스템 설계", "프로그램 상세 설계"),
            new("3.6", "시스템 설계", "API 및 인터페이스 설계"),
            new("3.7", "시스템 설계", "보안 및 권한 설계"),
        ]),
        new(35, [
            new("4",   "시스템 개발", "개발 환경 구축"),
            new("4.1", "시스템 개발", "프로젝트 기본 환경 구성"),
            new("4.2", "시스템 개발", "공통 모듈 개발"),
            new("4.3", "시스템 개발", "사용자 및 권한 개발"),
            new("4.4", "시스템 개발", "업무 기능 개발"),
            new("4.5", "시스템 개발", "화면 및 UI 개발"),
            new("4.6", "시스템 개발", "API 개발"),
            new("4.7", "시스템 개발", "데이터베이스 구현"),
            new("4.8", "시스템 개발", "외부 시스템 연계 개발"),
            new("4.9", "시스템 개발", "배치 및 스케줄 개발"),
        ]),
        new(15, [
            new("5",   "테스트", "테스트 계획 수립"),
            new("5.1", "테스트", "단위 테스트"),
            new("5.2", "테스트", "통합 테스트"),
            new("5.3", "테스트", "시스템 테스트"),
            new("5.4", "테스트", "성능 테스트"),
            new("5.5", "테스트", "보안 테스트"),
            new("5.6", "테스트", "사용자 인수 테스트(UAT)"),
            new("5.7", "테스트", "결함 수정 및 재테스트"),
        ]),
        new(5, [
            new("6",   "배포 및 전환", "배포 준비"),
            new("6.1", "배포 및 전환", "운영 환경 구성"),
            new("6.2", "배포 및 전환", "데이터 이관"),
            new("6.3", "배포 및 전환", "배포 및 설치"),
            new("6.4", "배포 및 전환", "운영 전환"),
            new("6.5", "배포 및 전환", "오픈 점검"),
        ]),
        new(6, [
            new("7",   "교육 및 안정화", "사용자 교육"),
            new("7.1", "교육 및 안정화", "사용자 교육 자료 작성"),
            new("7.2", "교육 및 안정화", "사용자 교육 실시"),
            new("7.3", "교육 및 안정화", "초기 운영 지원"),
            new("7.4", "교육 및 안정화", "장애 및 오류 대응"),
        ]),
        new(4, [
            new("8",   "프로젝트 종료", "최종 검수"),
            new("8.1", "프로젝트 종료", "최종 산출물 제출"),
            new("8.2", "프로젝트 종료", "운영 및 기술 인수인계"),
            new("8.3", "프로젝트 종료", "프로젝트 완료 보고"),
            new("8.4", "프로젝트 종료", "프로젝트 종료"),
        ]),
    ];

    /// <summary>프로젝트 시작일·종료일이 일부 또는 전부 비어 있어도 유효한 기간을 계산한다.</summary>
    internal static (DateOnly Start, DateOnly End) ResolveRange(
        DateOnly? projectStart, DateOnly? projectEnd, DateOnly today)
    {
        if (projectStart is { } s && projectEnd is { } e)
        {
            return e < s ? (s, s) : (s, e);
        }

        if (projectStart is { } onlyStart)
        {
            return (onlyStart, onlyStart.AddMonths(FallbackMonths).AddDays(-1));
        }

        if (projectEnd is { } onlyEnd)
        {
            return (onlyEnd.AddMonths(-FallbackMonths).AddDays(1), onlyEnd);
        }

        return (today, today.AddMonths(FallbackMonths).AddDays(-1));
    }

    /// <summary>주어진 기간에 맞춰 기본 WBS 56건을 생성한다.</summary>
    internal static IReadOnlyList<WbsItem> Build(int prjRid, DateOnly startDate, DateOnly endDate)
    {
        if (endDate < startDate)
        {
            endDate = startDate;
        }

        var totalDays = endDate.DayNumber - startDate.DayNumber + 1;
        var result = new List<WbsItem>(56);

        // 1. 프로젝트 관리 — 착수(5%) · 계획(10%)은 초반, 상시 관리(1.2~1.6)는 전체 기간
        foreach (var entry in ManagementItems)
        {
            var (itemStart, itemEnd) = entry.Code switch
            {
                "1"   => SlicePrefix(startDate, totalDays, 0.05),
                "1.1" => SlicePrefix(startDate, totalDays, 0.10),
                _     => (startDate, endDate),
            };

            result.Add(CreateItem(prjRid, entry, itemStart, itemEnd));
        }

        // 2~8. 실행 단계 — 비중 합(100)에 따라 전체 기간을 빈틈없이 분할하고 단계 내 항목을 균등 배분
        var totalWeight = SequentialPhases.Sum(p => p.Weight);
        var cumulativeWeight = 0;

        foreach (var phase in SequentialPhases)
        {
            var phaseStartOffset = (int)Math.Round(cumulativeWeight * (double)totalDays / totalWeight, MidpointRounding.AwayFromZero);
            cumulativeWeight += phase.Weight;
            var phaseEndExclusive = (int)Math.Round(cumulativeWeight * (double)totalDays / totalWeight, MidpointRounding.AwayFromZero);

            var (phaseStart, phaseEnd) = OffsetRange(startDate, totalDays, phaseStartOffset, phaseEndExclusive);
            var phaseDays = phaseEnd.DayNumber - phaseStart.DayNumber + 1;
            var count = phase.Items.Length;

            for (var i = 0; i < count; i++)
            {
                var subStartOffset = (int)Math.Round(i * (double)phaseDays / count, MidpointRounding.AwayFromZero);
                var subEndExclusive = (int)Math.Round((i + 1) * (double)phaseDays / count, MidpointRounding.AwayFromZero);
                var (itemStart, itemEnd) = OffsetRange(phaseStart, phaseDays, subStartOffset, subEndExclusive);

                result.Add(CreateItem(prjRid, phase.Items[i], itemStart, itemEnd));
            }
        }

        return result;
    }

    private static (DateOnly Start, DateOnly End) SlicePrefix(DateOnly startDate, int totalDays, double ratio)
    {
        var days = Math.Clamp((int)Math.Round(totalDays * ratio, MidpointRounding.AwayFromZero), 1, totalDays);
        return (startDate, startDate.AddDays(days - 1));
    }

    private static (DateOnly Start, DateOnly End) OffsetRange(
        DateOnly baseStart, int spanDays, int startOffset, int endExclusive)
    {
        var clampedStart = Math.Clamp(startOffset, 0, spanDays - 1);
        var clampedEnd = endExclusive > startOffset
            ? Math.Clamp(endExclusive - 1, clampedStart, spanDays - 1)
            : clampedStart;

        return (baseStart.AddDays(clampedStart), baseStart.AddDays(clampedEnd));
    }

    private static WbsItem CreateItem(int prjRid, Entry entry, DateOnly startDate, DateOnly endDate) => new()
    {
        PrjRid = prjRid,
        ProcId = entry.Code,
        Gb1 = entry.Major,
        Gb2 = entry.Minor,
        ProcNm = entry.Minor,
        ProcLvl = entry.Code.Contains('.') ? "2" : "1",
        DevUser = string.Empty,
        PlanSdt = DateTime.SpecifyKind(startDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc),
        PlanEdt = DateTime.SpecifyKind(endDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc),
        ScheduleType = "WBS",
    };
}
