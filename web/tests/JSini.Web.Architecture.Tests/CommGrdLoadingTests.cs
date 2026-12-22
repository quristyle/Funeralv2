using DevExpress.Blazor;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 표의 「불러오는 중」 덮개. DxGrid 에는 Loading 이 없어 splat 으로 흘리면 HTML 속성으로만 붙고 아무것도 안 보인다 —
/// 빌드도 글자 검사도 통과하므로 실제로 그려 센다.
/// </summary>
public sealed class CommGrdLoadingTests
{
    public sealed class Row
    {
        public string Name { get; set; } = "";
    }

    [Fact]
    public async Task Loading_이면_덮개가_서고_아니면_없다()
    {
        var on = await RenderAsync(loading: true);
        var off = await RenderAsync(loading: false);

        Assert.Contains("commgrd__busy", on, StringComparison.Ordinal);
        Assert.Contains("불러오는 중", on, StringComparison.Ordinal);
        Assert.DoesNotContain("commgrd__busy", off, StringComparison.Ordinal);

        // DxGrid 로 흘러가 속성으로 붙으면 안 된다.
        Assert.DoesNotContain("loading=\"", on, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string> RenderAsync(bool loading)
    {
        await using var provider = Services();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var parameters = new Dictionary<string, object?>
        {
            [nameof(CommGrd<Row>.Data)] = new[] { new Row { Name = "가" } },
            [nameof(CommGrd<Row>.Loading)] = loading,
            [nameof(CommGrd<Row>.Columns)] = (RenderFragment)(b =>
            {
                b.OpenComponent<DxGridDataColumn>(0);
                b.AddAttribute(1, nameof(DxGridDataColumn.FieldName), nameof(Row.Name));
                b.CloseComponent();
            }),
        };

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
        public Nav() => Initialize("http://localhost/", "http://localhost/helpdesk/hanju/procedure-result");
    }
}
