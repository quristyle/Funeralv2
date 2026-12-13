using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /admin/auth/role 화면의 공통그리드(역할 목록 · 지정 사용자) 하단 추가 아이콘이
/// /admin/system/common-code 의 등록 아이콘과 동일한 <see cref="GridIcon"/>(<c>add</c>) 을 사용하는지 검증한다.
/// </summary>
public sealed class RoleListGridAddTests
{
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

    private static string RoleListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Admin", "Components", "Pages", "RoleList.razor");

    [Fact]
    public void 역할_목록과_지정_사용자_그리드의_추가_아이콘이_GridIcon_add_를_사용한다()
    {
        var text = File.ReadAllText(RoleListRazorPath);

        Assert.Matches(
            @"<CommMenuItem\b[^>]*Text=""역할 등록""[^>]*IconCssClass=""jsini-icon-plus""[^>]*GridIcon=""add""[^>]*Click=""@OpenNew""",
            text);

        Assert.Matches(
            @"<CommMenuItem\b[^>]*Text=""사용자 추가""[^>]*IconCssClass=""jsini-icon-plus""[^>]*GridIcon=""add""[\s\S]*?Click=""@OpenPickerAsync""",
            text);

        var svg = GridIcon.Markup("add");
        Assert.False(svg is null, "ico_grid_add.svg 가 어셈블리에 실리지 않았습니다.");
        Assert.StartsWith("<svg", svg);
    }
}
