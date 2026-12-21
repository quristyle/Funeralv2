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
/// 고인 화면(<c>/funeral/deceased/{id}</c>) 인적 사항 탭의 성별 스위치와
/// 호실 선택 아래쪽의 연결 장비 목록 및 장비 상세관리 링크를 검증한다.
/// </summary>
public sealed class DeceasedPersonalInfoTests
{
    [Fact]
    public async Task 인적사항_탭의_성별은_스위치로_표시되고_남여가_전환된다()
    {
        var maleHtml = await RenderAsync(new DeceasedDetail { Id = "d-1", Name = "고인", Gender = "MALE" }, []);
        Assert.Contains("fn-gender-switch", maleHtml);
        Assert.Contains("fn-gender-switch__ctrl", maleHtml);
        Assert.Contains("class=\"fn-gender-switch__opt is-active\" aria-pressed=\"true\">남</button>", maleHtml);
        Assert.Contains("class=\"fn-gender-switch__opt\" aria-pressed=\"false\">여</button>", maleHtml);

        var femaleHtml = await RenderAsync(new DeceasedDetail { Id = "d-1", Name = "고인", Gender = "FEMALE" }, []);
        Assert.Contains("class=\"fn-gender-switch__opt\" aria-pressed=\"false\">남</button>", femaleHtml);
        Assert.Contains("class=\"fn-gender-switch__opt is-active\" aria-pressed=\"true\">여</button>", femaleHtml);

        var editor = new DeceasedEditor();
        var form = new DeceasedDetail { Gender = "MALE" };
        Set(editor, "_form", form);

        Call(editor, "OnGenderSwitchChanged", true);
        Assert.Equal("FEMALE", form.Gender);

        Call(editor, "OnGenderSwitchChanged", false);
        Assert.Equal("MALE", form.Gender);

        Call(editor, "SetGender", "FEMALE");
        Assert.Equal("FEMALE", form.Gender);
    }

    [Fact]
    public async Task 호실_선택_아래에_연결장비_목록과_장비상세관리_링크를_표시한다()
    {
        var devices = new List<Device>
        {
            new()
            {
                Id = "dev-1",
                Name = "특1호실 영정",
                Code = "DEV-101",
                DeviceType = "FUNERAL_PORTRAIT",
                Status = "ONLINE",
            },
            new()
            {
                Id = "dev-2",
                Name = "특1호실 입구",
                Code = "DEV-102",
                DeviceType = "MULTIMEDIA",
                Status = "OFFLINE",
            },
        };

        var html = await RenderAsync(
            new DeceasedDetail { Id = "d-1", Name = "고인", RoomId = "room-1" },
            devices);

        var roomIndex = html.IndexOf("fn-decedit-room", StringComparison.Ordinal);
        var devicesIndex = html.IndexOf("fn-decedit-devices", StringComparison.Ordinal);
        Assert.True(roomIndex >= 0 && devicesIndex > roomIndex,
            "연결 장비 목록은 호실 선택 영역 아래에 배치되어야 합니다.");

        Assert.Contains("연결 장비", html);
        Assert.Contains("2대", html);
        Assert.Contains("특1호실 영정", html);
        Assert.Contains("영정사진 · DEV-101", html);
        Assert.Contains("특1호실 입구", html);
        Assert.Contains("멀티미디어 · DEV-102", html);
        Assert.Contains("fn-dev-led--on", html);
        Assert.Contains("fn-dev-led--off", html);
        Assert.Contains("href=\"/funeral/building/device/dev-1\"", html);
        Assert.Contains("href=\"/funeral/building/device/dev-2\"", html);
        Assert.Contains("장비 상세관리", html);
    }

    [Fact]
    public async Task 호실이_없거나_연결장비가_없으면_상태_안내를_표시한다()
    {
        var noRoomHtml = await RenderAsync(
            new DeceasedDetail { Id = "d-1", Name = "고인", RoomId = null },
            []);
        Assert.Contains("호실을 선택하면 연결된 장비 목록이 표시됩니다.", noRoomHtml);

        var emptyDevicesHtml = await RenderAsync(
            new DeceasedDetail { Id = "d-1", Name = "고인", RoomId = "room-1" },
            []);
        Assert.Contains("이 호실에 연결된 장비가 없습니다.", emptyDevicesHtml);
    }

    [Fact]
    public void 장비_상세관리_링크는_식별자를_이스케이프한다()
    {
        Assert.Equal("/funeral/building/device/dev-123", DeceasedEditor.DeviceDetailHref("dev-123"));
        Assert.Equal("/funeral/building/device/dev%201", DeceasedEditor.DeviceDetailHref("dev 1"));
    }

    [Fact]
    public void 고인_화면을_열면_영정사진_탭이_가장_먼저_보인다()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var razor = File.ReadAllText(Path.Combine(
            dir!.FullName, "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeceasedEditor.razor"));

        // 여는 탭은 _tab = 0 이므로 첫 DxTabPage 가 곧 처음 보이는 탭이다.
        var firstPage = razor.IndexOf("<DxTabPage ", StringComparison.Ordinal);
        Assert.True(firstPage >= 0);
        Assert.Equal(firstPage, razor.IndexOf("<DxTabPage Text=\"영정사진\">", StringComparison.Ordinal));
    }

    private static async Task<string> RenderAsync(DeceasedDetail detail, IReadOnlyList<Device> roomDevices)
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

        Filled.NextForm = detail;
        Filled.NextRoomDevices = roomDevices;

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<Filled>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedEditor.Inline)] = true,
                    [nameof(DeceasedEditor.DeceasedId)] = detail.Id,
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class Filled : DeceasedEditor
    {
        public static DeceasedDetail? NextForm { get; set; }
        public static IReadOnlyList<Device> NextRoomDevices { get; set; } = [];

        protected override Task OnParametersSetAsync()
        {
            Set(this, "_form", NextForm);
            Set(this, "_tab", 1); // 인적 사항 — 첫 탭은 영정사진이다
            Set(this, "_roomDevices", NextRoomDevices);
            Set(this, "_roomDevicesFor", NextForm?.RoomId);
            Set(this, "_roomDevicesLoading", false);
            return Task.CompletedTask;
        }
    }

    private static void Set(object target, string name, object? value) =>
        typeof(DeceasedEditor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private static void Call(object target, string name, params object[] args) =>
        typeof(DeceasedEditor).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);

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
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/deceased/d-1");
    }
}
