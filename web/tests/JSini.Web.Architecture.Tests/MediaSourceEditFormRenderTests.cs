using System.Reflection;
using DevExpress.Blazor;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 자료 목록(<see cref="MediaSourceList"/>)의 그리드에서 수정(연필) 단추를 눌렀을 때
/// 팝업 편집 폼(<c>EditFormTemplate</c>)이 예외 없이 실제로 그려지는지 검증한다.
/// 편집 폼 안의 DevExpress 입력기가 <c>*Expression</c> 없이 단방향 바인딩되면
/// 빌드는 통과하지만 수정 팝업을 여는 순간 Blazor 회로가 끊긴다.
/// </summary>
public sealed class MediaSourceEditFormRenderTests
{
    [Theory]
    [InlineData("VIDEO", "영상", true, false)]
    [InlineData("AUDIO", "음원", false, false)]
    [InlineData("BACKGROUND", "배경", true, false)]
    [InlineData("IMAGE", "장식", true, true)]
    public async Task 기존_자료의_수정_팝업을_열어도_회로_예외_없이_편집_폼이_그려진다(
        string sourceType, string title, bool showThumbnail, bool enableTags)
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

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var sample = new MediaSource
        {
            Id = "video-1",
            Name = "빈소 안내 영상",
            ShortName = "안내",
            SourceType = sourceType,
            Url = "/api/file/download/abc123",
            ThumbnailUrl = "/api/file/thumbnail/abc123",
            FileSize = 12_345_678,
            SortOrder = 1,
            Remark = "테스트 비고",
            Status = "COMPLETED",
            Tags = enableTags
                ? [new MediaSourceTag { Id = "t-1", Name = "불교", SourceType = sourceType, Color = "#2e7d32" }]
                : [],
        };

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var listRoot = await renderer.RenderComponentAsync<MediaSourceList>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(MediaSourceList.SourceType)] = sourceType,
                    [nameof(MediaSourceList.Title)] = title,
                    [nameof(MediaSourceList.ShowThumbnail)] = showThumbnail,
                    [nameof(MediaSourceList.EnableTags)] = enableTags,
                }));

            var gridWrapper = FindComponent<CommGrd<MediaSource>>(renderer);
            Assert.NotNull(gridWrapper);
            Assert.NotNull(gridWrapper!.EditFormTemplate);
            Assert.NotNull(gridWrapper.OnEditOpen);

            DxGrid? hostGrid = null;
            var hostRoot = await renderer.RenderComponentAsync<EditFormGridHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(EditFormGridHost.Items)] = new[] { sample },
                    [nameof(EditFormGridHost.Template)] = gridWrapper.EditFormTemplate,
                    [nameof(EditFormGridHost.OnEditOpen)] = gridWrapper.OnEditOpen,
                    [nameof(EditFormGridHost.Captured)] = (Action<DxGrid>)(g => hostGrid = g),
                }));

            Assert.NotNull(hostGrid);
            Assert.Equal(1, hostGrid!.GetVisibleRowCount());

            await hostGrid.StartEditRowAsync(0);
            await hostRoot.QuiescenceTask;

            return System.Net.WebUtility.HtmlDecode(hostRoot.ToHtmlString());
        });

        Assert.Contains("fn-editform", html);
        Assert.Contains(sample.Name, html);
        Assert.Contains(sample.Url, html);
    }

    [Fact]
    public async Task 선택_필드가_비어_있는_영상_자료의_수정과_신규_등록_팝업도_예외_없이_그려진다()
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

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var minimal = new MediaSource
        {
            Id = "video-min",
            Name = "최소 영상",
            SourceType = "VIDEO",
            Url = "/api/file/download/min-video",
            SortOrder = null,
            ShortName = null,
            Remark = null,
            ThumbnailUrl = null,
        };

        var (editHtml, newHtml) = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<MediaSourceList>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(MediaSourceList.SourceType)] = "VIDEO",
                    [nameof(MediaSourceList.Title)] = "영상",
                    [nameof(MediaSourceList.ShowThumbnail)] = true,
                    [nameof(MediaSourceList.EnableTags)] = false,
                }));

            var gridWrapper = FindComponent<CommGrd<MediaSource>>(renderer);
            Assert.NotNull(gridWrapper);

            DxGrid? hostGrid = null;
            var hostRoot = await renderer.RenderComponentAsync<EditFormGridHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(EditFormGridHost.Items)] = new[] { minimal },
                    [nameof(EditFormGridHost.Template)] = gridWrapper!.EditFormTemplate,
                    [nameof(EditFormGridHost.OnEditOpen)] = gridWrapper.OnEditOpen,
                    [nameof(EditFormGridHost.Captured)] = (Action<DxGrid>)(g => hostGrid = g),
                }));

            await hostGrid!.StartEditRowAsync(0);
            await hostRoot.QuiescenceTask;
            var editRendered = System.Net.WebUtility.HtmlDecode(hostRoot.ToHtmlString());

            await hostGrid.StartEditNewRowAsync();
            await hostRoot.QuiescenceTask;
            var newRendered = System.Net.WebUtility.HtmlDecode(hostRoot.ToHtmlString());

            return (editRendered, newRendered);
        });

        Assert.Contains("fn-editform", editHtml);
        Assert.Contains(minimal.Url, editHtml);
        Assert.Contains("fn-editform", newHtml);
        Assert.Contains("파일 고르기", newHtml);
    }

    private sealed class EditFormGridHost : ComponentBase
    {
        [Parameter] public IReadOnlyList<MediaSource> Items { get; set; } = [];
        [Parameter] public RenderFragment<GridEditFormTemplateContext> Template { get; set; } = default!;
        [Parameter] public Action<MediaSource, bool> OnEditOpen { get; set; } = default!;
        [Parameter] public Action<DxGrid> Captured { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<DxGrid>(0);
            builder.AddAttribute(1, nameof(DxGrid.Data), Items);
            builder.AddAttribute(2, nameof(DxGrid.EditMode), GridEditMode.EditForm);
            builder.AddAttribute(3, nameof(DxGrid.CustomizeEditModel),
                EventCallback.Factory.Create<GridCustomizeEditModelEventArgs>(this, e =>
                {
                    if (e.EditModel is MediaSource m)
                    {
                        OnEditOpen(m, e.IsNew);
                    }
                }));
            builder.AddAttribute(4, nameof(DxGrid.Columns), (RenderFragment)(cols =>
            {
                cols.OpenComponent<DxGridDataColumn>(0);
                cols.AddAttribute(1, nameof(DxGridDataColumn.FieldName), nameof(MediaSource.Name));
                cols.CloseComponent();
            }));
            builder.AddAttribute(5, nameof(DxGrid.EditFormTemplate), Template);
            builder.AddComponentReferenceCapture(6, r => Captured((DxGrid)r));
            builder.CloseComponent();
        }
    }

    private static T? FindComponent<T>(HtmlRenderer renderer) where T : class
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var queue = new Queue<object>();
        queue.Enqueue(renderer);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (!seen.Add(cur))
            {
                continue;
            }

            if (cur is T match)
            {
                return match;
            }

            for (var type = cur.GetType(); type is not null && type != typeof(object); type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                {
                    if (field.Name.Contains("componentState", StringComparison.OrdinalIgnoreCase)
                        || field.Name.Contains("htmlRenderer", StringComparison.OrdinalIgnoreCase)
                        || field.Name.Contains("renderer", StringComparison.OrdinalIgnoreCase))
                    {
                        var val = field.GetValue(cur);
                        if (val is System.Collections.IDictionary dict)
                        {
                            foreach (var entry in dict.Values)
                            {
                                if (entry is null) continue;
                                var compProp = entry.GetType().GetProperty("Component", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                                if (compProp?.GetValue(entry) is T found)
                                {
                                    return found;
                                }
                            }
                        }
                        else if (val is not null && !val.GetType().IsPrimitive && val is not string)
                        {
                            queue.Enqueue(val);
                        }
                    }
                }
            }
        }

        return null;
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
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/building/video");
    }
}
