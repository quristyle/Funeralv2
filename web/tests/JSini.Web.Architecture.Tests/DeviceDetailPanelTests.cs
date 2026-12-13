using System.Text.RegularExpressions;
using JSini.Web.Funeral.Components.Shared;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 기기 상세(이름 · 저장 머리줄과 탭 다섯)는 <see cref="DeviceDetailPanel"/> 한 벌이고,
/// 목록 화면(<c>/funeral/building/device</c>)과 상세 화면(<c>/funeral/building/device/{id}</c>)이
/// 그것을 함께 쓴다. 한쪽에 다시 적히면 고칠 자리가 둘로 갈려 한쪽만 고쳐진다 — 그것을 막는다.
/// </summary>
public sealed class DeviceDetailPanelTests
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

    private static string FuneralPath(params string[] parts) => Path.Combine(
        [SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", .. parts]);

    private static string PanelRazor => FuneralPath("Components", "Shared", "DeviceDetailPanel.razor");
    private static string PanelCode => FuneralPath("Components", "Shared", "DeviceDetailPanel.razor.cs");
    private static string ListRazor => FuneralPath("Components", "Pages", "DeviceList.razor");
    private static string DetailPageRazor => FuneralPath("Components", "Pages", "DeviceDetailPage.razor");
    private static string FuneralCss => FuneralPath("wwwroot", "funeral.css");

    [Fact]
    public void 목록과_상세화면이_같은_상세판을_쓴다()
    {
        Assert.True(File.Exists(PanelRazor), "DeviceDetailPanel.razor 가 없습니다.");
        Assert.True(File.Exists(PanelCode), "DeviceDetailPanel.razor.cs 가 없습니다.");

        Assert.Contains("<DeviceDetailPanel", File.ReadAllText(ListRazor));
        Assert.Contains("<DeviceDetailPanel", File.ReadAllText(DetailPageRazor));

        // 탭 묶음은 상세 판에만 있다. 목록에 다시 적히면 고칠 자리가 둘이 된다.
        Assert.DoesNotContain("<DxTabs", File.ReadAllText(ListRazor));
    }

    [Fact]
    public void 상세판은_장비_id_를_받아_스스로_읽는다()
    {
        var code = File.ReadAllText(PanelCode);

        Assert.Contains("[Parameter, EditorRequired] public string DeviceId", code);
        Assert.Contains("GetDeviceAsync", code);
        Assert.Contains("GetDeviceAttributeAsync", code);
    }

    [Fact]
    public void 상세화면은_제_주소와_부모_메뉴_권한을_갖는다()
    {
        var razor = File.ReadAllText(DetailPageRazor);

        Assert.Contains("@page \"/funeral/building/device/{DeviceId}\"", razor);
        Assert.Contains("[RouteKey(\"funeral.building.device.detail\")]", razor);

        // 메뉴에 올릴 수 없는 상세 화면이라 부모 메뉴를 가리킨다(docs/screen-access.md).
        Assert.Contains("[ScreenAccess(\"funeral.building.device\")]", razor);
    }

    [Fact]
    public void 상세판의_권한은_목록_화면_경로로_따진다()
    {
        var code = File.ReadAllText(PanelCode);
        Assert.Contains("MenuPath = \"/funeral/building/device\"", code);

        // 상세 화면 주소는 권한표에 없다. 경로를 안 주면 「지금 화면」으로 따져 저장 단추가 사라진다.
        var razor = File.ReadAllText(PanelRazor);
        var views = Regex.Matches(razor, @"<PermissionView\b[^>]*>");
        Assert.NotEmpty(views);
        Assert.All(views, m => Assert.Contains("Path=\"@MenuPath\"", m.Value));
    }

    [Fact]
    public void 목록_머리줄에서_상세화면을_새_탭으로_연다()
    {
        var razor = File.ReadAllText(ListRazor);

        Assert.Contains("<HeaderActions>", razor);
        Assert.Contains("/funeral/building/device/{selected.Id}", razor);
        Assert.Contains("target=\"_blank\"", razor);
        Assert.Contains("새 탭으로 보기", razor);
    }

    [Fact]
    public void 상세화면은_분할판이_주던_높이를_스스로_세운다()
    {
        Assert.Contains("fn-devsolo", File.ReadAllText(DetailPageRazor));

        var css = File.ReadAllText(FuneralCss);
        Assert.Contains(".fn-devsolo", css);
        Assert.Contains(".fn-devsolo > .fn-devattr", css);
    }
}
