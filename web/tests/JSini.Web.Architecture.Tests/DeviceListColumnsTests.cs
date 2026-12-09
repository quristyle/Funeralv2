using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/device 화면의 그리드 컬럼 구성(데스크톱 전체 7컬럼, 모바일 코드·기기명·종류 3컬럼)과
/// 모바일 환경(≤767px)에서 상태 컬럼을 숨기고 코드 앞에 LED 표시등으로 상태를 나타내는 규칙을 검증한다.
/// </summary>
public sealed class DeviceListColumnsTests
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

    private static string DeviceListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DeviceList.razor");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 기기관리_그리드_컬럼은_상태_코드_기기명_호실_종류_순으로_배치된다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");

        Assert.True(gridMatch.Success, "DeviceList.razor 에 CommGrd 가 없습니다.");

        var columnsMatch = Regex.Match(gridMatch.Value, @"<Columns>([\s\S]*?)</Columns>");
        Assert.True(columnsMatch.Success, "CommGrd 안에 Columns 가 없습니다.");

        var captions = Regex.Matches(columnsMatch.Groups[1].Value, @"<DxGridDataColumn\b[^>]*\bCaption=""([^""]+)""")
            .Select(m => m.Groups[1].Value)
            .ToArray();

        Assert.Equal(["상태", "코드", "기기명", "호실", "종류", "IP", "최근 연결"], captions);
    }

    [Fact]
    public void 기기관리_그리드는_모바일에서_코드_기기명_종류_컬럼만_표시하고_나머지는_숨긴다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        Assert.Matches(@"<DxLayoutBreakpoint\b[^>]*MaxWidth=""767""[^>]*IsActive=""_isPhone""", text);

        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");
        Assert.True(gridMatch.Success);

        var columnsMatch = Regex.Match(gridMatch.Value, @"<Columns>([\s\S]*?)</Columns>");
        Assert.True(columnsMatch.Success);

        var columnTags = Regex.Matches(columnsMatch.Groups[1].Value, @"<DxGridDataColumn\b[\s\S]*?>")
            .Select(m => m.Value)
            .ToList();

        var mobileVisibleCaptions = new List<string>();
        var mobileHiddenCaptions = new List<string>();

        foreach (var tag in columnTags)
        {
            var captionMatch = Regex.Match(tag, @"\bCaption=""([^""]+)""");
            Assert.True(captionMatch.Success);

            var caption = captionMatch.Groups[1].Value;
            if (Regex.IsMatch(tag, @"\bVisible=""@\(!_isPhone\)"""))
            {
                mobileHiddenCaptions.Add(caption);
            }
            else
            {
                mobileVisibleCaptions.Add(caption);
            }
        }

        Assert.Equal(["코드", "기기명", "종류"], mobileVisibleCaptions);
        Assert.Equal(["상태", "호실", "IP", "최근 연결"], mobileHiddenCaptions);
    }

    [Fact]
    public void 기기관리_코드_컬럼은_코드_앞에_LED_표시등_마크업을_갖춘다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);
        var gridMatch = Regex.Match(text, @"<CommGrd\b[\s\S]*?</CommGrd>");
        Assert.True(gridMatch.Success);

        var codeCol = Regex.Match(
            gridMatch.Value,
            @"<DxGridDataColumn\b[^>]*Caption=""코드""[\s\S]*?</DxGridDataColumn>");

        Assert.True(codeCol.Success, "코드 컬럼을 찾지 못했습니다.");
        Assert.Contains("fn-dev-code", codeCol.Value);
        Assert.Contains("fn-dev-led", codeCol.Value);
        Assert.Contains("fn-dev-led--on", codeCol.Value);
        Assert.Contains("fn-dev-led--off", codeCol.Value);

        var ledIdx = codeCol.Value.IndexOf("fn-dev-led", StringComparison.Ordinal);
        var codeIdx = codeCol.Value.IndexOf("@d.Code", StringComparison.Ordinal);
        Assert.True(ledIdx >= 0 && codeIdx > ledIdx, "LED 표시등은 코드 텍스트 앞에 위치해야 합니다.");
    }

    [Fact]
    public void funeral_css가_데스크톱에서는_LED를_숨기고_모바일에서_표시등으로_보인다()
    {
        var css = File.ReadAllText(FuneralCssPath);

        Assert.Matches(@"\.fn-dev-led\s*\{[^}]*display:\s*none", css);
        Assert.Matches(@"\.fn-dev-led\s*\{[^}]*border-radius:\s*50%", css);
        Assert.Contains(".fn-dev-led--on", css);
        Assert.Contains(".fn-dev-led--off", css);

        var mobileBlock = Regex.Match(
            css,
            @"@media\s*\(max-width:\s*767px\)\s*\{\s*\.fn-dev-led\s*\{[^}]*display:\s*inline-block[^}]*\}\s*\}");

        Assert.True(mobileBlock.Success, "funeral.css 에 767px 모바일 LED 표시 규칙이 없습니다.");
    }
}
