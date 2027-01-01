namespace AuthServer.DTOs;

/// <summary>만다라트 보드 한 장의 조회/저장 응답.</summary>
public sealed class MandalartBoardDto
{
    public Guid Id { get; set; }

    /// <summary>보드 소유 계정 식별자(<c>scom.accounts.id</c>).</summary>
    public string AccountId { get; set; } = string.Empty;

    /// <summary>보드 제목.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>중앙 핵심 목표.</summary>
    public string Core { get; set; } = string.Empty;

    /// <summary>중앙 블록 주위 8개 세부 목표(좌상→우하, 중앙 제외).</summary>
    public List<string> SubGoals { get; set; } = CreateEmptySubGoals();

    /// <summary>각 세부 목표별 실천 항목 8개(외곽 8블록 × 8칸, 좌상→우하, 중앙 제외).</summary>
    public List<List<string>> Actions { get; set; } = CreateEmptyActions();

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public static List<string> CreateEmptySubGoals() =>
        Enumerable.Repeat(string.Empty, 8).ToList();

    public static List<List<string>> CreateEmptyActions() =>
        Enumerable.Range(0, 8).Select(_ => Enumerable.Repeat(string.Empty, 8).ToList()).ToList();
}

/// <summary>시스템 관리자가 만다라트 보드를 조회·편집할 대상 사용자 항목.</summary>
public sealed class MandalartUserDto
{
    public string AccountId { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? CompanyName { get; set; }

    public string? DepartmentName { get; set; }

    public int BoardCount { get; set; }

    public bool IsMe { get; set; }
}

/// <summary>만다라트 보드 생성·수정 요청.</summary>
public sealed class MandalartSaveRequest
{
    /// <summary>시스템 관리자가 다른 사용자의 새 보드를 만들 때 지정하는 소유 계정 ID.</summary>
    public string? AccountId { get; set; }

    public string? Title { get; set; }

    public string? Core { get; set; }

    public List<string>? SubGoals { get; set; }

    public List<List<string>>? Actions { get; set; }
}

/// <summary>DB <c>cells_json</c> 에 직렬화되는 내부 구조.</summary>
public sealed class MandalartCellsPayload
{
    public string Core { get; set; } = string.Empty;

    public List<string> SubGoals { get; set; } = MandalartBoardDto.CreateEmptySubGoals();

    public List<List<string>> Actions { get; set; } = MandalartBoardDto.CreateEmptyActions();
}

/// <summary>만다라트 슬롯에 연결된 위시리스트 항목 조회/저장 응답.</summary>
public sealed class MandalartWishDto
{
    public Guid Id { get; set; }

    public Guid BoardId { get; set; }

    public string SlotKey { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Memo { get; set; } = string.Empty;

    public string LinkUrl { get; set; } = string.Empty;

    public long? TargetPrice { get; set; }

    public bool IsCompleted { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

/// <summary>위시리스트 항목 생성·수정 요청.</summary>
public sealed class MandalartWishSaveRequest
{
    public string? SlotKey { get; set; }

    public string? Title { get; set; }

    public string? Memo { get; set; }

    public string? LinkUrl { get; set; }

    public long? TargetPrice { get; set; }

    public bool? IsCompleted { get; set; }

    public int? SortOrder { get; set; }
}
