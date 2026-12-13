namespace funeralv2Api.DTOs;

/// <summary>건물-사용자 배정 한 건.</summary>
public class BuildingUserMappingDto
{
    public string Id { get; set; } = string.Empty;
    public string BuildingId { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public string? BuildingShortName { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}

/// <summary>건물 하나에 배정할 사용자 목록을 통째로 저장할 때 쓴다.</summary>
public class BuildingUserSaveByBuildingDto
{
    /// <summary>배정할 사용자 로그인 아이디 목록. 여기 없는 사용자는 배정이 풀린다.</summary>
    public List<string> UserIds { get; set; } = new();
}

/// <summary>사용자 한 명에게 배정할 건물 목록을 통째로 저장할 때 쓴다.</summary>
public class BuildingUserSaveByUserDto
{
    /// <summary>배정할 건물 아이디 목록. 여기 없는 건물은 배정이 풀린다.</summary>
    public List<string> BuildingIds { get; set; } = new();
}

/// <summary>
/// 건물 또는 사용자 한쪽을 기준으로 배정을 증분 추가·해제한다.
/// <see cref="BuildingId"/> 와 <see cref="UserId"/> 중 정확히 하나만 채운다.
/// </summary>
public class BuildingUserBatchDto
{
    /// <summary>건물 기준일 때의 건물 아이디. 이 경우 <see cref="Add"/>·<see cref="Remove"/> 는 사용자 아이디다.</summary>
    public string? BuildingId { get; set; }

    /// <summary>사용자 기준일 때의 사용자 로그인 아이디. 이 경우 <see cref="Add"/>·<see cref="Remove"/> 는 건물 아이디다.</summary>
    public string? UserId { get; set; }

    /// <summary>새로 배정할 상대 키 목록.</summary>
    public List<string> Add { get; set; } = new();

    /// <summary>배정을 해제할 상대 키 목록.</summary>
    public List<string> Remove { get; set; } = new();
}

/// <summary>증분 배정 처리 결과.</summary>
public class BuildingUserBatchResultDto
{
    public int Added { get; set; }
    public int Removed { get; set; }
}
