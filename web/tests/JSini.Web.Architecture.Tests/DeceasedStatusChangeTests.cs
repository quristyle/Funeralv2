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
/// 고인 상세관리(<c>/funeral/deceased/{id}</c>)의 장례 상태 표시·변경 UI 와
/// 발인 고인 복구 시 같은 호실 입실자 충돌 확인·처리 계약을 검증한다.
/// </summary>
public sealed class DeceasedStatusChangeTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FuneralRoot = Path.Combine(RepoRoot, "web", "src", "Apps", "JSini.Web.Funeral");
    private static readonly string ApiRoot = Path.Combine(RepoRoot, "microservices", "funeralv2Api");

    [Fact]
    public async Task 발인_상태_고인의_상세화면은_상태_표시와_변경_컨트롤을_보여준다()
    {
        var html = await RenderAsync(
            new DeceasedDetail
            {
                Id = "9c544293-4d9a-4327-b2a5-7835bc7b40b7",
                Name = "홍길동",
                Status = "FUNERAL_DEPARTURE_COMPLETED",
                RoomId = "room-1",
                RoomName = "특1호실",
            },
            deceasedId: "9c544293-4d9a-4327-b2a5-7835bc7b40b7");

        Assert.Contains("fn-decedit-status-bar", html);
        Assert.Contains("장례 상태", html);
        Assert.Contains("발인 완료", html);
        Assert.Contains("jsini-badge--on", html);
        Assert.Contains("fn-decedit-status-bar__select", html);
        Assert.Contains("상태 변경", html);
    }

    [Fact]
    public async Task 진행중과_종료_고인도_각각_맞는_상태_배지를_표시한다()
    {
        var inProgressHtml = await RenderAsync(
            new DeceasedDetail { Id = "d-1", Name = "고인1", Status = "FUNERAL_IN_PROGRESS" },
            deceasedId: "d-1");
        Assert.Contains("진행 중", inProgressHtml);
        Assert.Contains("jsini-badge--warn", inProgressHtml);

        var completedHtml = await RenderAsync(
            new DeceasedDetail { Id = "d-2", Name = "고인2", Status = "COMPLETED" },
            deceasedId: "d-2");
        Assert.Contains("종료", completedHtml);
        Assert.Contains("jsini-badge--on", completedHtml);
    }

    [Fact]
    public async Task 신규_등록_화면에서는_상태_변경_바를_표시하지_않는다()
    {
        var html = await RenderAsync(
            new DeceasedDetail { Name = string.Empty, Status = "FUNERAL_IN_PROGRESS" },
            deceasedId: null);

        Assert.DoesNotContain("fn-decedit-status-bar", html);
    }

    [Fact]
    public void 발인_고인의_상태를_진행중으로_바꾸면_변경됨_판정과_호실선택이_열린다()
    {
        var editor = new DeceasedEditor();
        var form = new DeceasedDetail
        {
            Id = "d-1",
            Name = "홍길동",
            Status = "FUNERAL_DEPARTURE_COMPLETED",
            RoomId = "room-1",
        };

        SetProp(editor, nameof(DeceasedEditor.DeceasedId), "d-1");
        SetField(editor, "_form", form);
        SetField(editor, "_originalStatus", "FUNERAL_DEPARTURE_COMPLETED");

        Assert.False(GetBoolProp(editor, "IsStatusDirty"));
        Assert.False(GetBoolProp(editor, "CanPickRoom"));

        Call(editor, "OnStatusChanged", "FUNERAL_IN_PROGRESS");

        Assert.Equal("FUNERAL_IN_PROGRESS", form.Status);
        Assert.True(GetBoolProp(editor, "IsStatusDirty"));
        Assert.True(GetBoolProp(editor, "CanPickRoom"));
    }

    [Fact]
    public void 같은_호실에_입실중인_고인이_있을때_안내와_발인처리_여부_확인문구를_구성한다()
    {
        var conflict = new DeceasedStatusConflict
        {
            RoomId = "room-101",
            RoomName = "특1호실",
            OccupyingDeceasedId = "d-2",
            OccupyingDeceasedName = "김철수",
        };

        var message = DeceasedEditor.BuildRoomConflictConfirmMessage(conflict, "홍길동", "FUNERAL_IN_PROGRESS");

        Assert.Contains("특1호실", message);
        Assert.Contains("故 김철수", message);
        Assert.Contains("입실 중입니다", message);
        Assert.Contains("발인 처리하고", message);
        Assert.Contains("故 홍길동", message);
        Assert.Contains("진행 중", message);
    }

    [Fact]
    public void 프론트와_백엔드는_상태변경과_호실충돌_기존고인발인_계약을_갖춘다()
    {
        var editorRazor = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "DeceasedEditor.razor"));
        var editorCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "DeceasedEditor.razor.cs"));
        var funeralApi = File.ReadAllText(Path.Combine(FuneralRoot, "Api", "FuneralApi.cs"));
        var endpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "DeceasedEndpoints.cs"));
        var service = File.ReadAllText(Path.Combine(ApiRoot, "Services", "DeceasedService.cs"));

        // 프론트: 상태 바·확인창·충돌 체크·상태 변경 호출
        Assert.Contains("<ConfirmDialog @ref=\"_confirm\" />", editorRazor, StringComparison.Ordinal);
        Assert.Contains("fn-decedit-status-bar", editorRazor, StringComparison.Ordinal);
        Assert.Contains("ChangeStatusAsync", editorCs, StringComparison.Ordinal);
        Assert.Contains("Api.ChangeDeceasedStatusAsync(", editorCs, StringComparison.Ordinal);
        Assert.Contains("Api.CheckDeceasedRoomConflictAsync(", editorCs, StringComparison.Ordinal);
        Assert.Contains("DepartExistingOccupant = true", editorCs, StringComparison.Ordinal);
        Assert.Contains("/room-conflict", funeralApi, StringComparison.Ordinal);
        Assert.Contains("/status", funeralApi, StringComparison.Ordinal);

        // 백엔드: 마지막 호실 복원, 호실 충돌 조회, 상태 변경 및 기존 입실자 발인 처리
        Assert.Contains("group.MapGet(\"/{id}/room-conflict\"", endpoints, StringComparison.Ordinal);
        Assert.Contains("group.MapPut(\"/{id}/status\"", endpoints, StringComparison.Ordinal);
        Assert.Contains("ResolveLastRoomAssignmentAsync(", service, StringComparison.Ordinal);
        Assert.Contains("CheckRoomConflictAsync(", service, StringComparison.Ordinal);
        Assert.Contains("ChangeStatusAsync(", service, StringComparison.Ordinal);
        Assert.Contains("DepartOccupantsAsync(", service, StringComparison.Ordinal);
        Assert.Contains("dto.DepartExistingOccupant", service, StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(DeceasedDetail detail, string? deceasedId)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext>(new AllowAll());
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

        StubEditor.NextForm = detail;

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubEditor>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedEditor.Inline)] = true,
                    [nameof(DeceasedEditor.DeceasedId)] = deceasedId,
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class StubEditor : DeceasedEditor
    {
        public static DeceasedDetail? NextForm { get; set; }

        protected override Task OnParametersSetAsync()
        {
            SetField(this, "_form", NextForm);
            SetField(this, "_originalStatus", NextForm?.Status);
            SetField(this, "_originalRoomId", NextForm?.RoomId);
            SetField(this, "_tab", 1); // 인적 사항 — 첫 탭은 영정사진이다
            SetField(this, "_roomDevices", Array.Empty<Device>());
            SetField(this, "_roomDevicesFor", NextForm?.RoomId);
            SetField(this, "_roomDevicesLoading", false);
            return Task.CompletedTask;
        }
    }

    private static void SetField(object target, string name, object? value) =>
        typeof(DeceasedEditor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private static void SetProp(object target, string name, object? value) =>
        typeof(DeceasedEditor).GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(target, value);

    private static bool GetBoolProp(object target, string name) =>
        (bool)typeof(DeceasedEditor).GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(target)!;

    private static void Call(object target, string name, params object[] args) =>
        typeof(DeceasedEditor).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "jsini.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("저장소 루트를 찾지 못했습니다.");
    }

    private sealed class AllowAll : IPermissionContext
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
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/deceased/9c544293-4d9a-4327-b2a5-7835bc7b40b7");
    }
}
