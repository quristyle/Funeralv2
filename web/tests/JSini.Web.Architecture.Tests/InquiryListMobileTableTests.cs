using System.Reflection;
using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /site/inquiries 화면의 공통그리드(CommGrd)가 모바일에서도 표 형태로 보이도록
/// MobileCards="false" 옵션이 켜져 있는지 검증한다.
/// </summary>
public sealed class InquiryListMobileTableTests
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

    private static string InquiryListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Site", "Components", "Pages", "InquiryList.razor");

    [Fact]
    public void 사이트_문의내역_그리드에_모바일_표형태_옵션이_켜져_있다()
    {
        var text = File.ReadAllText(InquiryListRazorPath);
        var gridOpenTag = Regex.Match(text, @"<CommGrd\b[^>]*>");

        Assert.True(gridOpenTag.Success, "InquiryList.razor 에 CommGrd 가 없습니다.");
        Assert.Matches(@"\bMobileCards=""false""", gridOpenTag.Value);
    }

    [Fact]
    public void MobileCards가_false면_모바일에서도_카드_클래스와_카드_모드가_꺼진다()
    {
#pragma warning disable BL0005
        var grid = new CommGrd<object>
        {
            MobileCards = false,
            ShowExcelExport = false,
        };
#pragma warning restore BL0005

        var isPhoneField = typeof(CommGrd<object>).GetField("_isPhone", BindingFlags.NonPublic | BindingFlags.Instance);
        var cardedProp = typeof(CommGrd<object>).GetProperty("Carded", BindingFlags.NonPublic | BindingFlags.Instance);
        var hasCardClassProp = typeof(CommGrd<object>).GetProperty("HasCardClass", BindingFlags.NonPublic | BindingFlags.Instance);

        Assert.NotNull(isPhoneField);
        Assert.NotNull(cardedProp);
        Assert.NotNull(hasCardClassProp);

        isPhoneField!.SetValue(grid, true);

        Assert.False((bool)cardedProp!.GetValue(grid)!);
        Assert.False((bool)hasCardClassProp!.GetValue(grid)!);
    }
}
