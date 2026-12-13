using System.Text.Json;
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

    [Fact]
    public void 기본_영정_장식_투명배경_PNG와_FileServer_시더가_정합하다()
    {
        var fileServerDir = Path.Combine(RepoRoot(), "microservices", "FileServer");
        var seedDir = Path.Combine(fileServerDir, "SeedAssets", "decorations");
        var manifestPath = Path.Combine(seedDir, "manifest.json");
        Assert.True(File.Exists(manifestPath), "SeedAssets/decorations/manifest.json 이 없습니다.");

        using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var items = doc.RootElement.EnumerateArray().ToList();
        Assert.True(items.Count >= 70, $"기본 영정 장식 항목이 70종 이상이어야 합니다(현재 {items.Count}종).");

        byte[] pngSig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        var seenFileIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenMediaIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            var fileName = item.GetProperty("file").GetString();
            var expectedSize = item.GetProperty("size").GetInt64();
            var fileId = item.GetProperty("fileId").GetString();
            var mediaSourceId = item.GetProperty("mediaSourceId").GetString();

            Assert.False(string.IsNullOrWhiteSpace(fileName));
            Assert.True(Guid.TryParse(fileId, out _), $"유효한 GUID 가 아닙니다: {fileId}");
            Assert.False(string.IsNullOrWhiteSpace(mediaSourceId));
            Assert.True(seenFileIds.Add(fileId!), $"중복된 fileId 입니다: {fileId}");
            Assert.True(seenMediaIds.Add(mediaSourceId!), $"중복된 mediaSourceId 입니다: {mediaSourceId}");

            var fullPath = Path.Combine(seedDir, fileName!);
            Assert.True(File.Exists(fullPath), $"동봉 장식 PNG 파일이 없습니다: {fileName}");

            var bytes = File.ReadAllBytes(fullPath);
            Assert.Equal(expectedSize, bytes.LongLength);
            Assert.True(bytes.Length > 26 && bytes.AsSpan(0, 8).SequenceEqual(pngSig), $"PNG 시그니처 불일치: {fileName}");
            // PNG IHDR(바이트 오프셋 25)의 ColorType 이 6(RGBA, 알파 채널 포함)이어야 투명 배경이다.
            Assert.Equal(6, bytes[25]);
        }

        var csproj = File.ReadAllText(Path.Combine(fileServerDir, "FileServer.csproj"));
        var programCs = File.ReadAllText(Path.Combine(fileServerDir, "Program.cs"));
        Assert.Contains("SeedAssets", csproj);
        Assert.Contains("DecorationAssetSeeder.SeedAsync", programCs);
    }

    [Fact]
    public void 장식관리_화면은_다중_태그_분류와_태그_관리_팝업을_지원한다()
    {
        var decorationRazor = File.ReadAllText(DecorationRazorPath);
        var mediaRazor = File.ReadAllText(MediaSourceRazorPath);
        var mediaCs = File.ReadAllText(MediaSourceCsPath);
        var screenEditorRazor = File.ReadAllText(Path.Combine(
            RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Shared", "DeviceScreenEditor.razor"));
        var screenEditorCs = File.ReadAllText(DeviceScreenEditorCsPath);

        Assert.Contains("EnableTags=\"true\"", decorationRazor);

        Assert.Contains("fn-tagbar", mediaRazor);
        Assert.Contains("fn-tag-badge", mediaRazor);
        Assert.Contains("@bind-Values=\"m.EditTagNames\"", mediaRazor);
        Assert.Contains("AllowCustomTags=\"true\"", mediaRazor);
        Assert.Contains("OpenTagManager", mediaRazor);

        Assert.Contains("GetMediaSourceTagsAsync", mediaCs);
        Assert.Contains("CreateMediaSourceTagAsync", mediaCs);
        Assert.Contains("UpdateMediaSourceTagAsync", mediaCs);
        Assert.Contains("DeleteMediaSourceTagAsync", mediaCs);

        Assert.Contains("fn-scred__tagbar", screenEditorRazor);
        Assert.Contains("DecorationPaletteTags", screenEditorCs);
    }

    [Fact]
    public void 백엔드_장식_다중_태그_엔티티와_API_엔드포인트가_정합하다()
    {
        var apiDir = Path.Combine(RepoRoot(), "microservices", "funeralv2Api");
        var tagEntity = File.ReadAllText(Path.Combine(apiDir, "Entities", "MediaSourceTag.cs"));
        var mapEntity = File.ReadAllText(Path.Combine(apiDir, "Entities", "MediaSourceTagMap.cs"));
        var serviceCs = File.ReadAllText(MediaSourceServicePath);
        var endpointsCs = File.ReadAllText(Path.Combine(apiDir, "Endpoints", "MediaSourceEndpoints.cs"));
        var seedSql = File.ReadAllText(Path.Combine(RepoRoot(), "deploy", "sql", "decoration-tags-2026-12-12.sql"));

        Assert.Contains("media_source_tags", tagEntity);
        Assert.Contains("media_source_tag_maps", mapEntity);
        Assert.Contains("SyncTagsForSourceAsync", serviceCs);
        Assert.Contains("GetTagsAsync", serviceCs);
        Assert.Contains("CreateTagAsync", serviceCs);
        Assert.Contains("UpdateTagAsync", serviceCs);
        Assert.Contains("DeleteTagAsync", serviceCs);

        Assert.Contains("MapGet(\"/tags\"", endpointsCs);
        Assert.Contains("MapPost(\"/tags\"", endpointsCs);
        Assert.Contains("MapPut(\"/tags/{tagId}\"", endpointsCs);
        Assert.Contains("MapDelete(\"/tags/{tagId}\"", endpointsCs);
        Assert.Contains("MapPut(\"/{id}/tags\"", endpointsCs);

        Assert.Contains("IF NOT EXISTS", seedSql);
        Assert.Contains("ON CONFLICT", seedSql);
    }

    [Fact]
    public void 장식관리_썸네일_클릭시_공통_이미지_미리보기_컴포넌트를_연다()
    {
        var razor = File.ReadAllText(MediaSourceRazorPath);
        var cs = File.ReadAllText(MediaSourceCsPath);
        var css = File.ReadAllText(Path.Combine(
            RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css"));

        Assert.Contains("fn-thumb-btn", razor);
        Assert.Contains("OpenImagePreview(m)", razor);
        Assert.Contains("@onclick:stopPropagation=\"true\"", razor);

        Assert.Contains("[Inject] private ImagePreview ImgPreview", cs);
        Assert.Contains("ImgPreview.OpenAll", cs);
        Assert.DoesNotContain("Checkerboard", cs);
        Assert.Contains("OriginalImageUrl", cs);

        Assert.Contains(".fn-thumb-btn", css);
        Assert.Contains("cursor: zoom-in;", css);
        Assert.Contains(".fn-preview__player--deco {\n  object-fit: contain;\n  background: transparent;\n}", css.Replace("\r\n", "\n"));
    }

    [Fact]
    public void 자료목록_그리드_상단에는_중복_파일고르기_버튼이_없고_편집팝업에서만_파일을_고른다()
    {
        var razor = File.ReadAllText(MediaSourceRazorPath);
        var cs = File.ReadAllText(MediaSourceCsPath);

        var gridIndex = razor.IndexOf("<CommGrd", StringComparison.Ordinal);
        var editFormIndex = razor.IndexOf("<EditFormTemplate", StringComparison.Ordinal);
        Assert.True(gridIndex > 0, "MediaSourceList.razor 에 <CommGrd 가 있어야 합니다.");
        Assert.True(editFormIndex > gridIndex, "MediaSourceList.razor 에 <EditFormTemplate 이 있어야 합니다.");

        var beforeGrid = razor[..gridIndex];
        var inEditForm = razor[editFormIndex..];

        Assert.DoesNotContain("<FilePicker", beforeGrid);
        Assert.DoesNotContain("<DxUpload", beforeGrid);
        Assert.DoesNotContain("OnPickedAsync", razor);
        Assert.DoesNotContain("private async Task UploadAsync", cs);
        Assert.Contains("<FilePicker", inEditForm);
        Assert.Contains("OnEditPicked(files, m)", inEditForm);
    }

    [Theory]
    [InlineData("VideoList.razor", "/funeral/building/video", "VIDEO")]
    [InlineData("BackgroundList.razor", "/funeral/building/background", "BACKGROUND")]
    [InlineData("AudioList.razor", "/funeral/building/audio", "AUDIO")]
    [InlineData("DecorationList.razor", "/funeral/building/decoration", "IMAGE")]
    public void 영상_배경_음원_장식_네_화면은_모두_공용_MediaSourceList를_쓰며_별도_상단_파일고르기가_없다(
        string pageFile, string route, string sourceType)
    {
        var pagePath = Path.Combine(
            RepoRoot(), "web", "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", pageFile);
        var pageRazor = File.ReadAllText(pagePath);

        Assert.Contains($"@page \"{route}\"", pageRazor);
        Assert.Contains("<MediaSourceList", pageRazor);
        Assert.Contains($"SourceType=\"{sourceType}\"", pageRazor);
        Assert.DoesNotContain("<FilePicker", pageRazor);
        Assert.DoesNotContain("<DxUpload", pageRazor);
    }
}
