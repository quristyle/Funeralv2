using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/decoration 장식관리 화면이 기기 편집 탭(/funeral/building/device)과 같은
/// IMAGE 소스 유형을 쓰고, 장식 목록 조회·등록·수정·썸네일 표출이 일관되게 연결되어 있는지 검증한다.
/// </summary>
public sealed class DecorationListTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "microservices")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string DecorationRazorPath => Path.Combine(
        RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DecorationList.razor");

    private static string MediaSourceRazorPath => Path.Combine(
        RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "MediaSourceList.razor");

    private static string MediaSourceCsPath => Path.Combine(
        RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "MediaSourceList.razor.cs");

    private static string DeviceScreenEditorCsPath => Path.Combine(
        RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceScreenEditor.razor.cs");

    private static string DeviceRibbonEditorCsPath => Path.Combine(
        RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceRibbonEditor.razor.cs");

    private static string MediaSourceServicePath => Path.Combine(
        RepoRoot(), "microservices", "funeralv2Api", "Services", "MediaSourceService.cs");

    [Fact]
    public void 장식관리_화면은_기기편집기와_동일한_IMAGE_소스유형과_decoration_업무구분을_쓴다()
    {
        var decorationRazor = File.ReadAllText(DecorationRazorPath);
        var screenEditorCs = File.ReadAllText(DeviceScreenEditorCsPath);
        var ribbonEditorCs = File.ReadAllText(DeviceRibbonEditorCsPath);

        Assert.Contains("SourceType=\"IMAGE\"", decorationRazor);
        Assert.DoesNotContain("SourceType=\"DECORATION\"", decorationRazor);
        Assert.Contains("UploadBizType=\"decoration\"", decorationRazor);

        Assert.Contains("GetMediaSourcesAsync(\"IMAGE\")", screenEditorCs);
        Assert.Contains("GetMediaSourcesAsync(\"IMAGE\")", ribbonEditorCs);
    }

    [Fact]
    public void 자료목록_컴포넌트는_이미지_썸네일_폴백과_팝업_등록_수정을_지원한다()
    {
        var razor = File.ReadAllText(MediaSourceRazorPath);
        var cs = File.ReadAllText(MediaSourceCsPath);

        Assert.Contains("OnEditOpen=\"@OnEditOpen\"", razor);
        Assert.Contains("ThumbUrl(m)", razor);
        Assert.Contains("fn-thumb--deco", razor);
        Assert.Contains("fn-preview__player--deco", razor);
        Assert.Contains("OnEditPicked(files, m)", razor);

        Assert.Contains("CreateMediaSourceAsync", cs);
        Assert.Contains("UpdateMediaSourceAsync", cs);
        Assert.Contains("/api/file/thumbnail/", cs);
        Assert.Contains("UploadBizType", cs);
    }

    [Fact]
    public void 백엔드_미디어소스_서비스는_DECORATION과_IMAGE_유형을_정규화해_함께_조회한다()
    {
        var serviceCs = File.ReadAllText(MediaSourceServicePath);

        Assert.Contains("NormalizeSourceType", serviceCs);
        Assert.Contains("x.SourceType == \"IMAGE\" || x.SourceType == \"DECORATION\"", serviceCs);
    }
}
