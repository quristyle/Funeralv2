using System.Reflection;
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
/// 고인 화면(<c>/funeral/deceased/{id}</c>)의 상주 탭은 공통 그리드(<see cref="CommGrd{TItem}"/>)에 줄마다 고치는 칸을 둔다.
/// 그 주소는 권한표에 없으므로 아래 띠의 아이콘(＋ · 칸별 검색 · 엑셀 · 삭제)은 부모 메뉴(<c>/funeral/deceased</c>)의 권한으로 서야 한다(<c>AccessPath</c>).
/// 상세 주소에는 아무 권한도 없고 부모에만 있는 채로 그려 본다.
/// </summary>
public sealed class DeceasedMournerGridTests
{
    /// <summary>탭 차례에서 상주의 자리. 인적 사항 · 영정사진 · 추모 앨범 · 시설 사용 · 상주.</summary>
    private const int MournerTab = 4;

    [Fact]
    public async Task 상주_탭이_공통_그리드로_줄마다_칸과_관리_단추를_세운다()
    {
        var mourners = new List<DeceasedMourner>
        {
            new() { Id = "m-1", Name = "김장남", Relation = "장남", Contact = "010-1111-2222", IsChief = true },
            new() { Id = "m-2", Name = "김차남", Relation = "차남", Contact = "010-3333-4444", Email = "b@example.com", Address = "서울" },
        };

        var html = await RenderAsync(mourners);

        Assert.Contains("class=\"commgrd", html);
        Assert.Contains("Title=\"상주 추가\"", html);
        Assert.Contains("칸별 검색 줄 보이기", html);
        Assert.Contains("엑셀로 내려받기", html);
        Assert.Contains("Title=\"선택 삭제\"", html);

        foreach (var caption in new[] { "대표", "이름", "관계", "연락처", "이메일", "주소" })
        {
            Assert.Contains(caption, html);
        }

        Assert.Contains("김장남", html);
        Assert.Contains("b@example.com", html);
        Assert.Equal(mourners.Count, Count(html, "commgrd__more\""));
    }

    [Fact]
    public async Task 상주가_없으면_빈_안내가_선다()
    {
        var html = await RenderAsync([]);

        Assert.Contains("등록된 상주가 없습니다", html);
        Assert.Contains("Title=\"상주 추가\"", html);
    }

    [Fact]
    public async Task 부모_메뉴에_권한이_없으면_아이콘이_안_선다()
    {
        var html = await RenderAsync([new() { Name = "김장남", IsChief = true }], allowed: "/nowhere");

        Assert.DoesNotContain("Title=\"상주 추가\"", html);
        Assert.DoesNotContain("엑셀로 내려받기", html);
        Assert.DoesNotContain("Title=\"선택 삭제\"", html);
    }

    [Fact]
    public void 추가_빼기_옮기기는_목록을_새로_갈아_끼우고_대표를_잇는다()
    {
        var editor = new DeceasedEditor();
        var form = new DeceasedDetail();
        Set(editor, "_form", form);

        Call(editor, "AddMourner");
        Call(editor, "AddMourner");
        var first = form.Mourners[0];
        var second = form.Mourners[1];

        Assert.True(first.IsChief);
        Assert.False(second.IsChief);
        Assert.NotEqual(first.RowKey, second.RowKey);

        var before = form.Mourners;
        Call(editor, "MoveMourner", second, -1);
        Assert.NotSame(before, form.Mourners);
        Assert.Same(second, form.Mourners[0]);

        Call(editor, "AddMourner");
        var third = form.Mourners[2];

        before = form.Mourners;
        Call(editor, "RemoveMourners", new List<DeceasedMourner> { first, third });
        Assert.NotSame(before, form.Mourners);
        Assert.Single(form.Mourners);
        Assert.True(second.IsChief);
    }

    private static async Task<string> RenderAsync(List<DeceasedMourner> mourners, string allowed = "/funeral/deceased")
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext>(new ParentOnly(allowed));
        services.AddSingleton<ThemeSize>();
        services.AddSingleton<ScreenState>();
        services.AddSingleton<PageTransition>();
        services.AddSingleton<Toasts>();
        services.AddSingleton<ImagePreview>();
        services.AddSingleton(new GatewayClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:59999/") }));
        services.AddSingleton<FuneralApi>();
        services.AddSingleton(new FileUploadClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:59999/") }));

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        Filled.Next = new DeceasedDetail { Id = "d-1", Name = "고인", Mourners = mourners };

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<Filled>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedEditor.Inline)] = true,
                    [nameof(DeceasedEditor.DeceasedId)] = "d-1",
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    /// <summary>정적 렌더는 조회를 건너뛰므로(DataPage.CanLoad) 읽은 셈 치고 폼을 채워 상주 탭을 연다.</summary>
    private sealed class Filled : DeceasedEditor
    {
        public static DeceasedDetail? Next { get; set; }

        protected override Task OnParametersSetAsync()
        {
            Set(this, "_form", Next);
            Set(this, "_tab", MournerTab);
            return Task.CompletedTask;
        }
    }

    private static void Set(object target, string name, object? value) =>
        typeof(DeceasedEditor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private static void Call(object target, string name, params object[] args) =>
        typeof(DeceasedEditor).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);

    private static int Count(string text, string part) =>
        (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    /// <summary>상세 주소에는 권한이 없고 준 경로에만 모든 권한이 있다.</summary>
    private sealed class ParentOnly(string allowed) : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => action == MenuAction.View || path == allowed;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/deceased/d-1");
    }
}
