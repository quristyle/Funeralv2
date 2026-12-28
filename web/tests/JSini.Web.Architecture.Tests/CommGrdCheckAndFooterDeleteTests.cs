using DevExpress.Blazor;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통 그리드의 기본 모양 — 맨 앞 체크 칸 · 아래 띠의 「삭제」 · 관리 칸에서 연필·휴지통이 빠진 것.
/// 빠지거나 두 벌이 되어도 오류가 안 나고 생김새만 틀리므로 실제로 그려 센다.
/// </summary>
public sealed class CommGrdCheckAndFooterDeleteTests
{
    public sealed class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private static readonly Row[] Rows = [new() { Id = 1, Name = "[가]" }, new() { Id = 2, Name = "[나]" }];

    [Fact]
    public async Task 기본으로_줄마다_체크_칸이_서고_아래_띠에_삭제가_선다()
    {
        var html = await RenderAsync(new()
        {
            [nameof(CommGrd<Row>.OnDelete)] = EventCallback.Factory.Create<Row>(this, _ => { }),
            [nameof(CommGrd<Row>.OnSave)] = EventCallback.Factory.Create<(Row, bool)>(this, _ => { }),
            [nameof(CommGrd<Row>.EditFormTemplate)] = (RenderFragment<GridEditFormTemplateContext>)(_ => _ => { }),
        });

        Assert.Contains("[가]", html);
        Assert.Equal(Rows.Length, Count(html, "class=\"commgrd__check\""));
        Assert.Contains("선택 삭제", html);

        // 고치기는 줄 두 번 누르기, 지우기는 아래 띠 — 관리 칸(「⋮」)이 설 까닭이 없다.
        Assert.DoesNotContain("commgrd__more", html);
        Assert.DoesNotContain("jsini-icon-edit", html);
        Assert.DoesNotContain("jsini-icon-trash", html);
    }

    [Fact]
    public async Task 여러_줄_고르기는_DevExpress_고르기_칸_하나만_선다()
    {
        var html = await RenderAsync(new()
        {
            [nameof(CommGrd<Row>.SelectionMode)] = GridSelectionMode.Multiple,
            [nameof(CommGrd<Row>.OnDeleteSelected)] = EventCallback.Factory.Create<IReadOnlyList<Row>>(this, _ => { }),
        });

        Assert.DoesNotContain("class=\"commgrd__check\"", html);
        Assert.Contains("dxbl-grid-selection-cell", html);
        Assert.Contains("선택 삭제", html);
    }

    [Fact]
    public async Task 체크_칸을_끄면_서지_않고_지울_길이_없으면_삭제도_없다()
    {
        var html = await RenderAsync(new() { [nameof(CommGrd<Row>.ShowCheckColumn)] = false });

        Assert.DoesNotContain("commgrd__check", html);
        Assert.DoesNotContain("선택 삭제", html);
    }

    [Fact]
    public async Task 배경_목록은_썸네일이_칸을_채우는_표다()
    {
        await using var provider = Services();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<MediaSourceList>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(MediaSourceList.SourceType)] = "BACKGROUND",
                [nameof(MediaSourceList.Title)] = "배경",
                [nameof(MediaSourceList.ShowThumbnail)] = true,
                [nameof(MediaSourceList.FillThumbnail)] = true,
            }));
            return root.ToHtmlString();
        });

        Assert.Contains("fn-thumb-grid", html);
    }

    [Fact]
    public async Task 영상_목록은_재생_칸을_따로_두고_관리_칸에는_재처리_아이콘만_둔다()
    {
        await using var provider = Services();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<MediaSourceList>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(MediaSourceList.SourceType)] = "VIDEO",
                [nameof(MediaSourceList.Title)] = "영상",
                [nameof(MediaSourceList.ShowThumbnail)] = true,
            }));
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains(">재생<", html);

        // 관리 칸(RowActions)에는 재생이 없고, 재처리 단추는 글자 없이 그림과 Title 만 갖는다.
        var razor = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "MediaSourceList.razor"));
        var start = razor.IndexOf("<RowActions", StringComparison.Ordinal);
        var end = razor.IndexOf("</RowActions>", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var actions = razor[start..end];
        Assert.DoesNotContain("Preview(", actions);
        Assert.DoesNotContain("Text=", actions);
        Assert.Contains("IconCssClass=\"@RetryIcon(kind)\"", actions);
    }

    [Fact]
    public async Task 칸_안의_편집기_글자는_칸의_정렬을_따른다()
    {
        // 고른 줄을 그 자리에서 고치는 표(일정표)는 그 줄에만 입력칸이 선다. 입력칸은 칸의 text-align 을 물려받지 않아
        // CSS 가 따로 맞춰 주지 않으면 고른 줄만 왼쪽으로 붙는다 — 칸 클래스와 입력칸 클래스가 그 규칙이 겨누는 그대로인지 센다.
        static RenderFragment Column(GridTextAlignment align) => b =>
        {
            b.OpenComponent<DxGridDataColumn>(0);
            b.AddAttribute(1, nameof(DxGridDataColumn.FieldName), nameof(Row.Name));
            b.AddAttribute(2, nameof(DxGridDataColumn.TextAlignment), align);
            b.AddAttribute(3, nameof(DxGridDataColumn.CellDisplayTemplate), (RenderFragment<GridDataColumnCellDisplayTemplateContext>)(cell => e =>
            {
                e.OpenComponent<DxTextBox>(0);
                e.AddAttribute(1, nameof(DxTextBox.Text), ((Row)cell.DataItem).Name);
                e.CloseComponent();
            }));
            b.CloseComponent();
        };

        var html = await RenderAsync(new()
        {
            [nameof(CommGrd<Row>.Columns)] = (RenderFragment)(b =>
            {
                b.AddContent(0, Column(GridTextAlignment.Auto));
                b.AddContent(1, Column(GridTextAlignment.Right));
            }),
        });

        Assert.Matches(new System.Text.RegularExpressions.Regex("<td[^>]*class=\"[^\"]*commgrd__cell--center[^\"]*\"[^>]*>(?:(?!</td>).)*dxbl-text-edit-input", System.Text.RegularExpressions.RegexOptions.Singleline), html);
        Assert.Matches(new System.Text.RegularExpressions.Regex("<td[^>]*class=\"[^\"]*dxbl-align-right[^\"]*\"[^>]*>(?:(?!</td>).)*dxbl-text-edit-input", System.Text.RegularExpressions.RegexOptions.Singleline), html);

        var css = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "Shared", "JSini.Web.Components", "wwwroot", "app.css"));
        var right = css.IndexOf("td.dxbl-align-right .dxbl-text-edit-input", StringComparison.Ordinal);
        var center = css.IndexOf("td.commgrd__cell--center .dxbl-text-edit-input", StringComparison.Ordinal);
        Assert.True(right >= 0 && center > right, "가운데 규칙이 자료형 정렬 규칙보다 뒤에 있어야 한다");
    }

    private static int Count(string text, string part) =>
        (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    private static async Task<string> RenderAsync(Dictionary<string, object?> extra)
    {
        await using var provider = Services();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var parameters = new Dictionary<string, object?>
        {
            [nameof(CommGrd<Row>.Data)] = Rows,
            [nameof(CommGrd<Row>.Columns)] = (RenderFragment)(b =>
            {
                b.OpenComponent<DxGridDataColumn>(0);
                b.AddAttribute(1, nameof(DxGridDataColumn.FieldName), nameof(Row.Name));
                b.CloseComponent();
            }),
        };

        foreach (var (key, value) in extra)
        {
            parameters[key] = value;
        }

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CommGrd<Row>>(ParameterView.FromDictionary(parameters));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext, AllowAllPermissions>();
        services.AddSingleton<ThemeSize>();
        services.AddSingleton<ScreenState>();
        services.AddSingleton<PageTransition>();
        services.AddSingleton<Toasts>();
        services.AddSingleton<ImagePreview>();
        services.AddSingleton(new GatewayClient(new HttpClient { BaseAddress = new Uri("http://localhost/") }));
        services.AddSingleton<FuneralApi>();
        services.AddSingleton(new FileUploadClient(new HttpClient { BaseAddress = new Uri("http://localhost/") }));
        return services.BuildServiceProvider();
    }

    private sealed class AllowAllPermissions : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => true;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/building/background");
    }
}
