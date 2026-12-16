namespace funeralv2Api.DTOs;

/// <summary>공통 시설 한 줄</summary>
public class FacilityDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string ChargeUnit { get; set; } = "ONCE";
    public decimal UnitPrice { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }

    /// <summary>이 시설을 지정한 건물 수</summary>
    public int BuildingCount { get; set; }
}

/// <summary>공통 시설 등록·수정 본문</summary>
public class FacilitySaveDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string ChargeUnit { get; set; } = "ONCE";
    public decimal UnitPrice { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }
}

/// <summary>
/// 건물 하나에서 본 시설 한 줄. 지정 화면은 살아 있는 시설 전부를 지정 여부와 함께 받고,
/// 고인 등록은 지정된 것(<c>assignedOnly</c>)만 받는다.
/// </summary>
public class BuildingFacilityDto
{
    public string FacilityId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string ChargeUnit { get; set; } = "ONCE";

    /// <summary>시설의 기본 단가</summary>
    public decimal DefaultPrice { get; set; }

    /// <summary>이 건물에서 따로 정한 단가. 비어 있으면 기본 단가를 쓴다.</summary>
    public decimal? UnitPrice { get; set; }

    /// <summary>실제로 적용할 단가</summary>
    public decimal EffectivePrice => UnitPrice ?? DefaultPrice;

    public int SortOrder { get; set; }
    public bool Assigned { get; set; }
    public string? Remark { get; set; }
}

/// <summary>건물의 시설 지정을 통째로 바꾸는 본문. 목록에 없는 시설은 지정이 풀린다.</summary>
public class BuildingFacilitySaveDto
{
    public List<BuildingFacilityItemDto> Items { get; set; } = new();
}

public class BuildingFacilityItemDto
{
    public string FacilityId { get; set; } = string.Empty;
    public decimal? UnitPrice { get; set; }
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}
