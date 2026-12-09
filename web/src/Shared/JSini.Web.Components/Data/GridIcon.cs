using System.Collections.Frozen;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace JSini.Web.Components.Data;

/// <summary>
/// 공통그리드(CommGrd)·공통나무(CommTree) 아래 띠 단추의 그림. <c>wwwroot/icons/grid/ico_grid_{Name}.svg</c> 를
/// 그대로 인라인으로 넣는다.
/// </summary>
/// <remarks>
/// CSS mask(다른 <c>jsini-icon-*</c> 방식)로 그리면 한 색으로 칠해져 검색 지우기의 ×·엑셀
/// 초록 머리 같은 강조색 path 가 사라진다. 파일은 어셈블리에 실어 두고(csproj 의
/// EmbeddedResource) 처음 한 번만 읽는다 — 회로마다 디스크를 읽지 않고, 배포 이미지에
/// wwwroot 경로가 어디로 가든 상관없다.
/// </remarks>
public sealed class GridIcon : ComponentBase
{
    private const string Prefix = "JSini.GridIcons.ico_grid_";

    private static readonly Lazy<FrozenDictionary<string, string>> Svgs = new(Load);

    /// <summary>파일 이름의 <c>ico_grid_</c> 뒤, 확장자 앞 (예: <c>add</c>, <c>filter-off</c>).</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>실려 있는 그림 이름. 테스트가 단추와 파일을 맞춰 본다.</summary>
    internal static IReadOnlyCollection<string> Names => Svgs.Value.Keys;

    /// <summary>이름에 맞는 SVG 원문. 없으면 null.</summary>
    internal static string? Markup(string name) => Svgs.Value.GetValueOrDefault(name);

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Markup(Name) is not { } svg)
        {
            return;
        }

        // 툴팁·읽을 이름은 단추의 Title 이 맡는다. 그림까지 읽히면 화면 읽기가 두 번 말한다.
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", $"commgrd__gicon commgrd__gicon--{Name}");
        builder.AddAttribute(2, "aria-hidden", "true");
        builder.AddMarkupContent(3, svg);
        builder.CloseElement();
    }

    private static FrozenDictionary<string, string> Load()
    {
        var asm = typeof(GridIcon).Assembly;
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var res in asm.GetManifestResourceNames())
        {
            if (!res.StartsWith(Prefix, StringComparison.Ordinal) || !res.EndsWith(".svg", StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = asm.GetManifestResourceStream(res)!;
            using var reader = new StreamReader(stream);
            map[res[Prefix.Length..^".svg".Length]] = reader.ReadToEnd().Trim();
        }

        return map.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
