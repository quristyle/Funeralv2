using JSini.Web.Http;

namespace JSini.Web.LifeEnv.Api;

/// <summary>
/// 만다라트(9x9 목표 계획표) 보드 조회·저장·삭제 클라이언트.
/// 계정별 개인 목표 자료라 백엔드는 AuthServer(<c>auth/mandalart</c>)에 둔다.
/// </summary>
public sealed class MandalartClient(GatewayClient gateway)
{
    public Task<IReadOnlyList<MandalartUserModel>> GetUsersAsync(CancellationToken ct = default)
        => gateway.GetListAsync<MandalartUserModel>("auth/mandalart/users", ct);

    public Task<IReadOnlyList<MandalartBoardModel>> GetBoardsAsync(string? accountId = null, CancellationToken ct = default)
    {
        var path = string.IsNullOrWhiteSpace(accountId)
            ? "auth/mandalart"
            : $"auth/mandalart?accountId={Uri.EscapeDataString(accountId.Trim())}";
        return gateway.GetListAsync<MandalartBoardModel>(path, ct);
    }

    public Task<MandalartBoardModel?> CreateAsync(
        MandalartSaveModel body,
        string? accountId = null,
        CancellationToken ct = default)
    {
        var path = string.IsNullOrWhiteSpace(accountId)
            ? "auth/mandalart"
            : $"auth/mandalart?accountId={Uri.EscapeDataString(accountId.Trim())}";
        return gateway.PostAsync<MandalartBoardModel>(path, body, ct);
    }

    public Task<MandalartBoardModel?> UpdateAsync(Guid id, MandalartSaveModel body, CancellationToken ct = default)
        => gateway.PutAsync<MandalartBoardModel>($"auth/mandalart/{id}", body, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
        => gateway.DeleteAsync($"auth/mandalart/{id}", ct);

    public Task<IReadOnlyList<MandalartWishModel>> GetWishesAsync(Guid boardId, CancellationToken ct = default)
        => gateway.GetListAsync<MandalartWishModel>($"auth/mandalart/{boardId}/wishes", ct);

    public Task<MandalartWishModel?> CreateWishAsync(
        Guid boardId,
        MandalartWishSaveModel body,
        CancellationToken ct = default)
        => gateway.PostAsync<MandalartWishModel>($"auth/mandalart/{boardId}/wishes", body, ct);

    public Task<MandalartWishModel?> UpdateWishAsync(
        Guid boardId,
        Guid wishId,
        MandalartWishSaveModel body,
        CancellationToken ct = default)
        => gateway.PutAsync<MandalartWishModel>($"auth/mandalart/{boardId}/wishes/{wishId}", body, ct);

    public Task DeleteWishAsync(Guid boardId, Guid wishId, CancellationToken ct = default)
        => gateway.DeleteAsync($"auth/mandalart/{boardId}/wishes/{wishId}", ct);
}

/// <summary>시스템 관리자가 상단 조회부에서 선택할 수 있는 사용자 항목.</summary>
public sealed class MandalartUserModel
{
    public string AccountId { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? CompanyName { get; set; }

    public string? DepartmentName { get; set; }

    public int BoardCount { get; set; }

    public bool IsMe { get; set; }

    /// <summary>사용자 고르개 표시 문구(이름 · 아이디 · 본인 표시 · 보유 보드 수).</summary>
    public string OptionText
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(DisplayName) ? UserId : DisplayName.Trim();
            var label = !string.IsNullOrWhiteSpace(UserId)
                && !string.Equals(name, UserId, StringComparison.OrdinalIgnoreCase)
                ? $"{name} ({UserId})"
                : name;

            if (IsMe)
            {
                label += " [나]";
            }

            if (BoardCount > 0)
            {
                label += $" · {BoardCount}개";
            }

            return label;
        }
    }
}

/// <summary>만다라트 보드 한 장의 데이터 모델.</summary>
public sealed class MandalartBoardModel
{
    public Guid Id { get; set; }

    public string AccountId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Core { get; set; } = string.Empty;

    public List<string> SubGoals { get; set; } = MandalartGrid.CreateEmptySubGoals();

    public List<List<string>> Actions { get; set; } = MandalartGrid.CreateEmptyActions();

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>응답이 비거나 길이가 모자라도 8 / 8x8 격자 크기를 보장한다.</summary>
    public void Normalize()
    {
        Core ??= string.Empty;
        Title ??= string.Empty;

        SubGoals ??= [];
        while (SubGoals.Count < MandalartGrid.SubGoalCount)
        {
            SubGoals.Add(string.Empty);
        }

        if (SubGoals.Count > MandalartGrid.SubGoalCount)
        {
            SubGoals.RemoveRange(MandalartGrid.SubGoalCount, SubGoals.Count - MandalartGrid.SubGoalCount);
        }

        for (var i = 0; i < MandalartGrid.SubGoalCount; i++)
        {
            SubGoals[i] ??= string.Empty;
        }

        Actions ??= [];
        while (Actions.Count < MandalartGrid.SubGoalCount)
        {
            Actions.Add(MandalartGrid.CreateEmptySubGoals());
        }

        if (Actions.Count > MandalartGrid.SubGoalCount)
        {
            Actions.RemoveRange(MandalartGrid.SubGoalCount, Actions.Count - MandalartGrid.SubGoalCount);
        }

        for (var b = 0; b < MandalartGrid.SubGoalCount; b++)
        {
            Actions[b] ??= [];
            while (Actions[b].Count < MandalartGrid.SubGoalCount)
            {
                Actions[b].Add(string.Empty);
            }

            if (Actions[b].Count > MandalartGrid.SubGoalCount)
            {
                Actions[b].RemoveRange(MandalartGrid.SubGoalCount, Actions[b].Count - MandalartGrid.SubGoalCount);
            }

            for (var c = 0; c < MandalartGrid.SubGoalCount; c++)
            {
                Actions[b][c] ??= string.Empty;
            }
        }
    }

    /// <summary>편집용 독립 복사본을 만든다.</summary>
    public MandalartBoardModel Clone()
    {
        Normalize();
        return new MandalartBoardModel
        {
            Id = Id,
            AccountId = AccountId,
            Title = Title,
            Core = Core,
            SubGoals = [.. SubGoals],
            Actions = Actions.Select(row => new List<string>(row)).ToList(),
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt,
        };
    }

    public MandalartSaveModel ToSaveModel()
    {
        Normalize();
        return new MandalartSaveModel
        {
            Title = Title,
            Core = Core,
            SubGoals = [.. SubGoals],
            Actions = Actions.Select(row => new List<string>(row)).ToList(),
        };
    }
}

/// <summary>만다라트 보드 저장 요청 본문.</summary>
public sealed class MandalartSaveModel
{
    public string Title { get; set; } = string.Empty;

    public string Core { get; set; } = string.Empty;

    public List<string> SubGoals { get; set; } = MandalartGrid.CreateEmptySubGoals();

    public List<List<string>> Actions { get; set; } = MandalartGrid.CreateEmptyActions();
}

/// <summary>만다라트 항목에 연결된 위시리스트 모델.</summary>
public sealed class MandalartWishModel
{
    public Guid Id { get; set; }

    public Guid BoardId { get; set; }

    public string SlotKey { get; set; } = MandalartGrid.CoreSlotKey;

    public string Title { get; set; } = string.Empty;

    public string Memo { get; set; } = string.Empty;

    public string LinkUrl { get; set; } = string.Empty;

    public long? TargetPrice { get; set; }

    public bool IsCompleted { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

/// <summary>위시리스트 생성·수정 요청 본문.</summary>
public sealed class MandalartWishSaveModel
{
    public string? SlotKey { get; set; }

    public string? Title { get; set; }

    public string? Memo { get; set; }

    public string? LinkUrl { get; set; }

    public long? TargetPrice { get; set; }

    public bool? IsCompleted { get; set; }

    public int? SortOrder { get; set; }
}

/// <summary>위시리스트 패널 머리말 등에 표시할 슬롯 표시 정보.</summary>
public readonly record struct MandalartSlotDisplay(
    string KindLabel,
    string ParentLabel,
    string ItemLabel,
    bool IsEmpty);

/// <summary>
/// 9x9 만다라트 좌표(3x3 블록 × 3x3 칸)와 73개 데이터 슬롯(핵심 1 · 세부 8 · 실천 64) 사이의 변환 규칙.
/// 중앙 블록의 바깥 8칸과 외곽 8블록의 중앙 칸이 같은 <see cref="MandalartBoardModel.SubGoals"/> 원소를 가리키므로
/// 어느 쪽을 고쳐도 즉시 양방향으로 연동된다.
/// </summary>
public static class MandalartGrid
{
    public const int BlockDim = 3;
    public const int SubGoalCount = 8;
    public const int TotalUniqueSlots = 1 + SubGoalCount + (SubGoalCount * SubGoalCount);
    public const string CoreSlotKey = "core";

    public static string SubSlotKey(int subIndex) => $"sub:{subIndex}";

    public static string ActionSlotKey(int blockIndex, int cellIndex) => $"act:{blockIndex}:{cellIndex}";

    /// <summary>
    /// 9x9 시각 좌표를 73개 고유 슬롯 키로 바꾼다.
    /// 중앙 블록의 세부 목표 칸과 외곽 블록의 중심 칸은 같은 <c>sub:i</c> 키를 돌려준다.
    /// </summary>
    public static string GetSlotKey(int blockRow, int blockCol, int cellRow, int cellCol)
    {
        var blockIdx = OuterIndex(blockRow, blockCol);
        var cellIdx = OuterIndex(cellRow, cellCol);

        if (blockIdx < 0)
        {
            return cellIdx < 0 ? CoreSlotKey : SubSlotKey(cellIdx);
        }

        return cellIdx < 0 ? SubSlotKey(blockIdx) : ActionSlotKey(blockIdx, cellIdx);
    }

    public static bool IsValidSlotKey(string? slotKey)
        => TryParseSlotKey(slotKey, out _, out _, out _, out _);

    /// <summary>슬롯 키를 대표 시각 좌표(핵심은 중앙, 세부 목표는 외곽 블록 중심)로 되돌린다.</summary>
    public static bool TryParseSlotKey(
        string? slotKey,
        out int blockRow,
        out int blockCol,
        out int cellRow,
        out int cellCol)
    {
        blockRow = 1;
        blockCol = 1;
        cellRow = 1;
        cellCol = 1;

        if (string.IsNullOrWhiteSpace(slotKey))
        {
            return false;
        }

        var trimmed = slotKey.Trim();
        if (string.Equals(trimmed, CoreSlotKey, StringComparison.Ordinal))
        {
            return true;
        }

        if (trimmed.StartsWith("sub:", StringComparison.Ordinal))
        {
            if (int.TryParse(trimmed.AsSpan(4), out var idx) && idx is >= 0 and < SubGoalCount)
            {
                (blockRow, blockCol) = OuterCoords(idx);
                cellRow = 1;
                cellCol = 1;
                return true;
            }

            return false;
        }

        if (trimmed.StartsWith("act:", StringComparison.Ordinal))
        {
            var parts = trimmed.Split(':');
            if (parts.Length == 3
                && int.TryParse(parts[1], out var bIdx) && bIdx is >= 0 and < SubGoalCount
                && int.TryParse(parts[2], out var cIdx) && cIdx is >= 0 and < SubGoalCount)
            {
                (blockRow, blockCol) = OuterCoords(bIdx);
                (cellRow, cellCol) = OuterCoords(cIdx);
                return true;
            }
        }

        return false;
    }

    /// <summary>슬롯 키가 가리키는 만다라트 항목의 종류·상위 목표·이름을 돌려준다.</summary>
    public static MandalartSlotDisplay GetSlotDisplay(MandalartBoardModel board, string slotKey)
    {
        board.Normalize();

        if (string.Equals(slotKey, CoreSlotKey, StringComparison.Ordinal))
        {
            var empty = string.IsNullOrWhiteSpace(board.Core);
            return new MandalartSlotDisplay("핵심 목표", string.Empty, empty ? "핵심 목표" : board.Core.Trim(), empty);
        }

        if (slotKey.StartsWith("sub:", StringComparison.Ordinal)
            && int.TryParse(slotKey.AsSpan(4), out var subIdx)
            && subIdx is >= 0 and < SubGoalCount)
        {
            var raw = board.SubGoals[subIdx];
            var empty = string.IsNullOrWhiteSpace(raw);
            var parent = string.IsNullOrWhiteSpace(board.Core) ? string.Empty : board.Core.Trim();
            return new MandalartSlotDisplay("세부 목표", parent, empty ? $"세부 목표 {subIdx + 1}" : raw.Trim(), empty);
        }

        if (slotKey.StartsWith("act:", StringComparison.Ordinal))
        {
            var parts = slotKey.Split(':');
            if (parts.Length == 3
                && int.TryParse(parts[1], out var bIdx) && bIdx is >= 0 and < SubGoalCount
                && int.TryParse(parts[2], out var cIdx) && cIdx is >= 0 and < SubGoalCount)
            {
                var subRaw = board.SubGoals[bIdx];
                var parent = string.IsNullOrWhiteSpace(subRaw) ? $"세부 목표 {bIdx + 1}" : subRaw.Trim();
                var actRaw = board.Actions[bIdx][cIdx];
                var empty = string.IsNullOrWhiteSpace(actRaw);
                return new MandalartSlotDisplay("실천 항목", parent, empty ? $"실천 항목 {cIdx + 1}" : actRaw.Trim(), empty);
            }
        }

        return new MandalartSlotDisplay("항목", string.Empty, "선택된 항목", true);
    }

    public static List<string> CreateEmptySubGoals() =>
        Enumerable.Repeat(string.Empty, SubGoalCount).ToList();

    public static List<List<string>> CreateEmptyActions() =>
        Enumerable.Range(0, SubGoalCount)
            .Select(_ => CreateEmptySubGoals())
            .ToList();

    public static MandalartBoardModel CreateBlank(string title) => new()
    {
        Id = Guid.Empty,
        Title = title,
        Core = string.Empty,
        SubGoals = CreateEmptySubGoals(),
        Actions = CreateEmptyActions(),
    };

    /// <summary>
    /// 3x3 격자 좌표(row, col)를 중앙(1,1)을 제외한 0..7 순번으로 바꾼다. 중앙이면 -1.
    /// (0,0)=0, (0,1)=1, (0,2)=2, (1,0)=3, (1,2)=4, (2,0)=5, (2,1)=6, (2,2)=7.
    /// </summary>
    public static int OuterIndex(int row, int col)
    {
        if (row == 1 && col == 1)
        {
            return -1;
        }

        var flat = (row * BlockDim) + col;
        return flat < 4 ? flat : flat - 1;
    }

    /// <summary>0..7 순번을 3x3 좌표로 되돌린다.</summary>
    public static (int Row, int Col) OuterCoords(int index)
    {
        var flat = index < 4 ? index : index + 1;
        return (flat / BlockDim, flat % BlockDim);
    }

    public static bool IsCenter(int row, int col) => row == 1 && col == 1;

    /// <summary>해당 칸이 연결된 세부 목표 순번(0..7)을 돌려준다. 핵심 목표 칸이면 -1.</summary>
    public static int LinkedSubGoalIndex(int blockRow, int blockCol, int cellRow, int cellCol)
    {
        var blockIdx = OuterIndex(blockRow, blockCol);
        if (blockIdx >= 0)
        {
            return blockIdx;
        }

        return OuterIndex(cellRow, cellCol);
    }

    public static string GetCellValue(MandalartBoardModel board, int blockRow, int blockCol, int cellRow, int cellCol)
    {
        board.Normalize();
        var blockIdx = OuterIndex(blockRow, blockCol);
        var cellIdx = OuterIndex(cellRow, cellCol);

        if (blockIdx < 0)
        {
            return cellIdx < 0 ? board.Core : board.SubGoals[cellIdx];
        }

        return cellIdx < 0 ? board.SubGoals[blockIdx] : board.Actions[blockIdx][cellIdx];
    }

    public static void SetCellValue(
        MandalartBoardModel board,
        int blockRow,
        int blockCol,
        int cellRow,
        int cellCol,
        string? value)
    {
        board.Normalize();
        var text = value ?? string.Empty;
        var blockIdx = OuterIndex(blockRow, blockCol);
        var cellIdx = OuterIndex(cellRow, cellCol);

        if (blockIdx < 0)
        {
            if (cellIdx < 0)
            {
                board.Core = text;
            }
            else
            {
                board.SubGoals[cellIdx] = text;
            }

            return;
        }

        if (cellIdx < 0)
        {
            board.SubGoals[blockIdx] = text;
        }
        else
        {
            board.Actions[blockIdx][cellIdx] = text;
        }
    }

    /// <summary>비어 있지 않은 고유 슬롯 수(최대 73)를 센다.</summary>
    public static int CountFilledSlots(MandalartBoardModel board)
    {
        board.Normalize();
        var count = string.IsNullOrWhiteSpace(board.Core) ? 0 : 1;

        foreach (var sub in board.SubGoals)
        {
            if (!string.IsNullOrWhiteSpace(sub))
            {
                count++;
            }
        }

        foreach (var row in board.Actions)
        {
            foreach (var item in row)
            {
                if (!string.IsNullOrWhiteSpace(item))
                {
                    count++;
                }
            }
        }

        return count;
    }
}
