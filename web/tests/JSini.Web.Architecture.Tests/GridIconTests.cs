using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통그리드 아래 띠 기본 단추 중 등록·다시읽기·검색·검색지우기는 <c>wwwroot/icons/grid</c> 의 SVG 를 인라인으로 그린다(<see cref="GridIcon"/>).
/// 엑셀 내려받기 단추는 Font Awesome Sharp Solid(<c>fa-sharp fa-solid fa-download</c>)로 그린다.
/// SVG 원본은 저장소 루트의 <c>icos/imgs</c> 이고 생성기(make_grid_icons.py)가 거기에 굽는다 —
/// 원본만 고치고 복사를 잊으면 화면은 옛 그림 그대로라 눈으로는 못 잡는다.
/// </summary>
public sealed class GridIconTests
{
    private static readonly string[] FooterIcons = ["add", "refresh", "filter", "filter-off"];

    /// <summary>아래 띠가 GridIcon 으로 그리는 단추. 칸별 검색(filter)은 fa-thin fa-filter 로 옮겼다.</summary>
    private static readonly string[] FooterGridIcons = ["add", "refresh", "filter-off"];

    /// <summary>나무(CommTree) 아래 띠에만 서는 단추 셋.</summary>
    private static readonly string[] TreeIcons = ["expand-all", "collapse-all", "expand-children"];

    // 그림 격자. app.css 가 이 크기 그대로(1:1) 세워야 1px 선이 흐려지지 않는다.
    private const int GridW = 14;
    private const int GridH = 13;

    private static DirectoryInfo WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!;
    }

    private static string Components(params string[] rest) =>
        Path.Combine([WebRoot().FullName, "src", "Shared", "JSini.Web.Components", .. rest]);

    private static string ManagedDir() => Components("wwwroot", "icons", "grid");

    // 줄 끝은 체크아웃 설정(autocrlf)에 따라 갈릴 수 있어 견주기 전에 맞춘다.
    private static string Normalize(string path) => File.ReadAllText(path).Replace("\r\n", "\n").Trim();

    private static string FooterActions()
    {
        var razor = File.ReadAllText(Components("Data", "CommGrd.razor"));
        var start = razor.IndexOf("@if (ShowFooterActions)", StringComparison.Ordinal);
        var end = razor.IndexOf("@FooterLeft", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "CommGrd 아래 띠의 동작 단추 구역을 찾지 못했습니다.");
        return razor[start..end];
    }

    [Fact]
    public void 아래띠_기본_단추는_GridIcon_과_엑셀_다운로드_아이콘으로_그린다()
    {
        var footer = FooterActions();

        foreach (var name in FooterGridIcons)
        {
            Assert.Contains($"<GridIcon Name=\"{name}\" />", footer);
        }

        // 칸별 검색 단추는 Font Awesome Thin(fa-thin fa-filter) 아이콘을 쓴다.
        Assert.DoesNotContain("<GridIcon Name=\"filter\" />", footer);
        Assert.Matches(
            @"<i\b[^>]*class=""[^""]*\bfa-thin\b[^""]*\bfa-filter\b[^""]*\bcommgrd__gicon\b[^""]*""[^>]*aria-hidden=""true""[^>]*></i>",
            footer);

        // 엑셀 내려받기 단추는 Font Awesome Sharp Solid(fa-sharp fa-solid fa-download) 아이콘을 쓴다.
        Assert.Matches(
            @"<i\b[^>]*class=""[^""]*\bfa-sharp\b[^""]*\bfa-solid\b[^""]*\bfa-download\b[^""]*\bcommgrd__gicon\b[^""]*""[^>]*aria-hidden=""true""[^>]*></i>",
            footer);

        // 옛 마스크 아이콘이 되살아나면 강조색(검색 지우기 ×)과 엑셀 다운로드 아이콘이 어긋난다.
        Assert.DoesNotMatch(
            @"IconCssClass=""jsini-icon-(plus|refresh|filter|filter-off|excel)""",
            footer);

        // 툴팁·읽을 이름은 단추의 Title 이 맡는다 — 그림으로 옮기면서 빠뜨리기 쉽다.
        foreach (var title in new[] { "Title=\"@CreateTitle\"", "Title=\"다시 읽기\"", "칸별 검색 줄 보이기", "Title=\"칸별 검색 지우기\"", "엑셀로 내려받기" })
        {
            Assert.Contains(title, footer);
        }

        // 화면이 넘기는 확장 단추는 마스크 방식 그대로다.
        Assert.Contains("IconCssClass=\"@mine.IconCssClass\"", footer);
    }

    [Fact]
    public void 선택_삭제는_아이콘_줄_맨_오른쪽에_무채색으로_선다()
    {
        var footer = FooterActions();
        var trash = footer.IndexOf("fa-solid fa-trash-can commgrd__gicon", StringComparison.Ordinal);

        Assert.True(trash >= 0, "아래 띠에 선택 삭제(fa-solid fa-trash-can) 아이콘이 없습니다.");
        Assert.True(trash > footer.IndexOf("fa-download", StringComparison.Ordinal), "선택 삭제가 엑셀 내려받기보다 앞에 섰습니다.");
        Assert.DoesNotContain("<DxButton", footer[trash..]);

        // 빨강(--warn)을 주면 다크 모드 값과 따로 놀고 띠에서 혼자 튄다 — 그림 통의 --grid-icon-fg 를 그대로 받는다.
        var css = RazorSource.Read(Components("wwwroot", "app.css"));
        Assert.DoesNotMatch(@"fa-trash-can[^{]*\{[^}]*--grid-icon-warn", css);
    }

    [Fact]
    public void 엑셀_다운로드_아이콘_CSS_규칙이_로컬_마스크로_정의되어_있다()
    {
        var css = RazorSource.Read(Components("wwwroot", "app.css"));
        var rule = Regex.Match(css, @"\.fa-sharp\.fa-solid\.fa-download\s*\{(?<body>[^}]*)\}");

        Assert.True(rule.Success, "app.css 에 .fa-sharp.fa-solid.fa-download 규칙이 없습니다.");
        Assert.Contains("background-color: currentColor", rule.Groups["body"].Value);
        Assert.Contains("mask:", rule.Groups["body"].Value);
        Assert.Matches(@"\.commgrd__gicon\.fa-sharp\.fa-solid\.fa-download\s*\{[^}]*width\s*:\s*14px\s*;[^}]*height\s*:\s*14px\s*;", css);
    }

    [Fact]
    public void 칸별_검색_아이콘_CSS_규칙이_가는선_마스크로_정의되어_있다()
    {
        var css = RazorSource.Read(Components("wwwroot", "app.css"));
        var rule = Regex.Match(css, @"\.fa-thin\.fa-filter\s*\{(?<body>[^}]*)\}");

        Assert.True(rule.Success, "app.css 에 .fa-thin.fa-filter 규칙이 없습니다.");
        Assert.Contains("background-color: currentColor", rule.Groups["body"].Value);
        Assert.Contains("mask:", rule.Groups["body"].Value);
        Assert.Contains("stroke-width", rule.Groups["body"].Value);
        Assert.Matches(@"\.commgrd__gicon\.fa-thin\.fa-filter\s*\{[^}]*width\s*:\s*14px\s*;[^}]*height\s*:\s*14px\s*;", css);
    }

    [Fact]
    public void 아래띠가_부르는_그림은_모두_어셈블리에_실려_있다()
    {
        foreach (var name in FooterIcons.Concat(TreeIcons))
        {
            var svg = GridIcon.Markup(name);
            Assert.False(svg is null, $"ico_grid_{name}.svg 가 어셈블리에 실리지 않았습니다(csproj 의 EmbeddedResource).");
            Assert.StartsWith("<svg", svg);
            Assert.Contains($"viewBox=\"0 0 {GridW} {GridH}\"", svg);
            Assert.Contains("currentColor", svg);
        }
    }

    [Fact]
    public void 실린_그림은_관리_폴더의_파일과_같다()
    {
        var files = Directory.GetFiles(ManagedDir(), "ico_grid_*.svg");
        Assert.NotEmpty(files);

        var names = files.Select(f => Path.GetFileNameWithoutExtension(f)["ico_grid_".Length..]).Order().ToArray();
        Assert.Equal(names, GridIcon.Names.Order().ToArray());

        foreach (var file in files)
        {
            var name = Path.GetFileNameWithoutExtension(file)["ico_grid_".Length..];
            Assert.Equal(Normalize(file), GridIcon.Markup(name)!.Replace("\r\n", "\n"));
        }
    }

    [Fact]
    public void 관리_폴더의_SVG_는_icos_imgs_원본과_같다()
    {
        var origin = Path.Combine(WebRoot().Parent!.FullName, "icos", "imgs");
        Assert.True(Directory.Exists(origin), $"원본 폴더가 없습니다: {origin}");

        var originals = Directory.GetFiles(origin, "ico_grid_*.svg").Select(Path.GetFileName).Order().ToArray();
        var copies = Directory.GetFiles(ManagedDir(), "ico_grid_*.svg").Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(originals, copies);

        var differ = copies
            .Where(n => Normalize(Path.Combine(origin, n!)) != Normalize(Path.Combine(ManagedDir(), n!)))
            .ToList();

        Assert.True(differ.Count == 0,
            "icos/imgs 원본과 복사본이 다릅니다 — 원본을 고친 뒤 web/src/Shared/JSini.Web.Components/wwwroot/icons/grid 로 다시 복사하십시오: "
            + string.Join(", ", differ));
    }

    [Fact]
    public void 그림은_격자_크기_그대로_배율_없이_선다()
    {
        var css = RazorSource.Read(Components("wwwroot", "app.css"));
        var rule = Regex.Match(css, @"\.commgrd__gicon\s*>\s*svg\s*\{(?<body>[^}]*)\}");

        Assert.True(rule.Success, ".commgrd__gicon > svg 크기 규칙이 없습니다.");
        Assert.Matches($@"(^|[;\s])width\s*:\s*{GridW}px\s*;", rule.Groups["body"].Value);
        Assert.Matches($@"(^|[;\s])height\s*:\s*{GridH}px\s*;", rule.Groups["body"].Value);

        // 비정수 배율(글자 크기 단계의 chrome-scale)을 곱하면 정수 격자가 반 픽셀로 번진다.
        Assert.DoesNotContain("chrome-scale", rule.Groups["body"].Value);
    }

    [Fact]
    public void 평소는_옅은_색이고_올리면_진해진다()
    {
        var css = RazorSource.Read(Components("wwwroot", "app.css"));
        var light = Regex.Match(css, @"(?m)^\.commgrd__footer\s*\{(?<body>[^}]*--grid-icon-fg:[^}]*)\}");

        Assert.True(light.Success, "밝은 테마의 .commgrd__footer 그림색 규칙이 없습니다.");
        Assert.Matches(@"--grid-icon-fg:\s*#5c6469;", light.Groups["body"].Value);
        Assert.Matches(@"--grid-icon-fg-hover:\s*#333333;", light.Groups["body"].Value);

        // 올림 때 강조색도 변수로 바뀐다 — 값을 박으면 어두운 테마의 강조색이 밝은 쪽 값으로 덮인다.
        Assert.Matches(@"\.commgrd__gbtn:hover \.commgrd__gicon\s*\{[^}]*--grid-icon-accent:\s*var\(--grid-icon-accent-hover\)", css);
    }

    [Fact]
    public void 어두운_테마에서_그림색과_강조색을_다시_정한다()
    {
        var css = RazorSource.Read(Components("wwwroot", "app.css"));
        var dark = Regex.Match(css, @":root\[data-theme='dark'\]\s+\.commgrd__footer\s*\{(?<body>[^}]*)\}");

        Assert.True(dark.Success, "어두운 테마의 .commgrd__footer 그림색 규칙이 없습니다.");
        foreach (var v in new[] { "--grid-icon-fg:", "--grid-icon-fg-hover:", "--grid-icon-accent-hover:", "--grid-icon-warn:", "--grid-icon-excel:" })
        {
            Assert.Contains(v, dark.Groups["body"].Value);
        }

        // 켜짐·비활성이 평소와 갈려 보여야 한다.
        Assert.Matches(@"\.commgrd__gbtn\.commgrd__icon--on\s*\{[^}]*background", css);
        Assert.Matches(@"\.commgrd__gbtn:is\(:disabled, \.dxbl-disabled\) \.commgrd__gicon\s*\{[^}]*opacity", css);
    }
}
