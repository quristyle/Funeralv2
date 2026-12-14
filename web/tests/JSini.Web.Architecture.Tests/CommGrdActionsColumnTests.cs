using DevExpress.Blazor;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Components.Security;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 관리 칸(「⋮」)은 보일 단추가 있을 때만 선다. 권한·조건으로 다 가려진 칸을 세우면
/// 누를 때마다 빈 판만 뜨는데 오류는 없으므로, 실제로 그려 「⋮」 수를 센다.
/// </summary>
public sealed class CommGrdActionsColumnTests
{
    public sealed class Row
    {
        public int Id { get; set; }
        public bool Done { get; set; }
    }

    private static readonly Row[] Rows = [new() { Id = 1 }, new() { Id = 2, Done = true }, new() { Id = 3 }];

    [Fact]
    public async Task 단추가_있으면_줄마다_관리_칸이_선다()
    {
        var html = await RenderAsync(_ => Button, allow: true);

        Assert.Equal(Rows.Length, Count(html, "commgrd__more\""));
    }

    [Fact]
    public async Task 권한으로_다_가려지면_관리_칸이_서지_않는다()
    {
        var html = await RenderAsync(_ => Guarded(Button), allow: false);

        Assert.DoesNotContain("commgrd__more", html);
        Assert.DoesNotContain("commgrd__actmenu", html);
    }

    [Fact]
    public async Task 권한이_있으면_감싼_단추로_관리_칸이_선다()
    {
        var html = await RenderAsync(_ => Guarded(Button), allow: true);

        Assert.Equal(Rows.Length, Count(html, "commgrd__more\""));
    }

    [Fact]
    public async Task 조건으로_빈_줄은_관리_단추를_두지_않는다()
    {
        var html = await RenderAsync(r => r.Done ? (_ => { }) : Button, allow: true);

        Assert.Equal(Rows.Count(r => !r.Done), Count(html, "commgrd__more\""));
    }

    [Fact]
    public async Task 모든_줄이_비면_관리_칸이_서지_않는다()
    {
        var html = await RenderAsync(_ => b => b.AddMarkupContent(0, "\n    "), allow: true);

        Assert.DoesNotContain("commgrd__more", html);
    }

    [Fact]
    public async Task 감춘_단추만_있으면_관리_칸이_서지_않는다()
    {
        var html = await RenderAsync(_ => b =>
        {
            b.OpenComponent<DxButton>(0);
            b.AddAttribute(1, nameof(DxButton.Text), "결합");
            b.AddAttribute(2, nameof(DxButton.Visible), false);
            b.CloseComponent();
        }, allow: true);

        Assert.DoesNotContain("commgrd__more", html);
    }

    private static readonly RenderFragment Button = b =>
    {
        b.OpenComponent<DxButton>(0);
        b.AddAttribute(1, nameof(DxButton.Text), "처리");
        b.CloseComponent();
    };

    private static RenderFragment Guarded(RenderFragment inner) => b =>
    {
        b.AddMarkupContent(0, "\n");
        b.OpenComponent<PermissionView>(1);
        b.AddAttribute(2, nameof(PermissionView.Action), MenuAction.Update);
        b.AddAttribute(3, nameof(PermissionView.ChildContent), inner);
        b.CloseComponent();
    };

    private static int Count(string text, string part) =>
        (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    private static async Task<string> RenderAsync(Func<Row, RenderFragment> actions, bool allow)
    {
        await using var provider = Services(allow);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var parameters = new Dictionary<string, object?>
        {
            [nameof(CommGrd<Row>.Data)] = Rows,
            [nameof(CommGrd<Row>.Columns)] = (RenderFragment)(b =>
            {
                b.OpenComponent<DxGridDataColumn>(0);
                b.AddAttribute(1, nameof(DxGridDataColumn.FieldName), nameof(Row.Id));
                b.CloseComponent();
            }),
            [nameof(CommGrd<Row>.RowActions)] = (RenderFragment<Row>)(r => actions(r)),
        };

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CommGrd<Row>>(ParameterView.FromDictionary(parameters));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static ServiceProvider Services(bool allow)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext>(new FixedPermissions(allow));
        services.AddSingleton<ThemeSize>();
        services.AddSingleton<ScreenState>();
        services.AddSingleton<PageTransition>();
        services.AddSingleton<Toasts>();
        services.AddSingleton<ImagePreview>();
        return services.BuildServiceProvider();
    }

    private sealed class FixedPermissions(bool allow) : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => action == MenuAction.View || allow;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("http://localhost/", "http://localhost/cargoadmin/dispute");
    }
}
