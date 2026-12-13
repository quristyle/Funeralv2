namespace JSini.Web.Admin.Components.Pages;

public class OrgNode
{
    public string Id { get; set; } = string.Empty;
    public string? ParentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsUser { get; set; }

    /// <summary>「미소속부서」·「미소속 사용자」처럼 DB 에 없는 묶음 노드인지.</summary>
    public bool IsVirtual { get; set; }

    public string? LoginId { get; set; }
    public string? CompanyName { get; set; }
    public string? DeptName { get; set; }
    public List<OrgNode> Children { get; set; } = new();
}
