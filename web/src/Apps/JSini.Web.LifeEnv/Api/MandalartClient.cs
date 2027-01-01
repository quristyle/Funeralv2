using JSini.Web.Http;

namespace JSini.Web.LifeEnv.Api;

/// <summary>
/// 만다라트(9x9 목표 계획표) 보드 조회·저장·삭제 클라이언트.
/// 계정별 개인 목표 자료라 백엔드는 AuthServer(<c>auth/mandalart</c>)에 둔다.
/// </summary>
public sealed class MandalartClient(GatewayClient gateway)
{
    public Task<IReadOnlyList<MandalartBoardModel>> GetBoardsAsync(CancellationToken ct = default)
        => gateway.GetListAsync<MandalartBoardModel>("auth/mandalart", ct);

    public Task<MandalartBoardModel?> CreateAsync(MandalartSaveModel body, CancellationToken ct = default)
        => gateway.PostAsync<MandalartBoardModel>("auth/mandalart", body, ct);

    public Task<MandalartBoardModel?> UpdateAsync(Guid id, MandalartSaveModel body, CancellationToken ct = default)
        => gateway.PutAsync<MandalartBoardModel>($"auth/mandalart/{id}", body, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
        => gateway.DeleteAsync($"auth/mandalart/{id}", ct);
}

/// <summary>만다라트 보드 한 장의 데이터 모델.</summary>
public sealed class MandalartBoardModel
{
    public Guid Id { get; set; }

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
