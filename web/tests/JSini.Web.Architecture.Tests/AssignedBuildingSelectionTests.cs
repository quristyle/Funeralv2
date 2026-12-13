using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 장례식장 관리시스템 하위 모든 메뉴의 건물 선택 콤보박스가
/// 로그인 사용자에게 할당된 건물(GET /building/info/mine)만 조회·선택하도록
/// 강제되어 있는지 검증한다.
/// </summary>
public sealed class AssignedBuildingSelectionTests
{
    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string RepoRoot() => Directory.GetParent(WebRoot())!.FullName;

    private static string FuneralRoot => Path.Combine(WebRoot(), "src", "Apps", "JSini.Web.Funeral");

    private static string ApiRoot => Path.Combine(RepoRoot(), "microservices", "funeralv2Api");

    [Fact]
    public void 백엔드는_로그인_사용자에게_할당된_건물만_반환하는_mine_엔드포인트와_저장_검증을_제공한다()
    {
        var endpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "BuildingEndpoints.cs"));
        var service = File.ReadAllText(Path.Combine(ApiRoot, "Services", "BuildingService.cs"));
        var floorEndpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "FloorEndpoints.cs"));
        var roomEndpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "RoomEndpoints.cs"));
        var deviceEndpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "DeviceEndpoints.cs"));

        Assert.Contains("group.MapGet(\"/mine\"", endpoints, StringComparison.Ordinal);
        Assert.Contains("Results.Unauthorized()", endpoints, StringComparison.Ordinal);
        Assert.Contains("GetAssignedBuildingsAsync(user.UserId", endpoints, StringComparison.Ordinal);

        Assert.Contains("GetAssignedBuildingsAsync", service, StringComparison.Ordinal);
        Assert.Contains("_context.BuildingUsers", service, StringComparison.Ordinal);
        Assert.Contains("!bu.IsDeleted && !b.IsDeleted", service, StringComparison.Ordinal);

        Assert.Contains("GetBuildingIdsForUserAsync", floorEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBuildingIdsForUserAsync", roomEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBuildingIdsForUserAsync", deviceEndpoints, StringComparison.Ordinal);
    }

    [Fact]
    public void FuneralApi는_할당된_건물_목록_조회_메서드를_제공한다()
    {
        var api = File.ReadAllText(Path.Combine(FuneralRoot, "Api", "FuneralApi.cs"));

        Assert.Contains("GetMyBuildingsAsync(", api, StringComparison.Ordinal);
        Assert.Contains("funeral/building/info/mine", api, StringComparison.Ordinal);
    }

    [Fact]
    public void 장례식장_모듈의_모든_건물_콤보박스는_전체목록이_아니라_할당된_건물만_읽는다()
    {
        var componentsDir = Path.Combine(FuneralRoot, "Components");
        var razorFiles = Directory.GetFiles(componentsDir, "*.razor", SearchOption.AllDirectories);

        var buildingComboComponents = new List<string>();

        foreach (var razorPath in razorFiles)
        {
            var razor = RazorSource.Read(razorPath);

            // <DxComboBox ... ValueFieldName="@nameof(Building.Id)" ...> 형태를 가진 모든 컴포넌트를 검사한다.
            var hasBuildingCombo = Regex.IsMatch(
                razor,
                @"<DxComboBox\b(?:(?!<[A-Za-z/])[\s\S])*?ValueFieldName=""@nameof\(Building\.Id\)""",
                RegexOptions.Singleline);

            if (!hasBuildingCombo)
            {
                continue;
            }

            var codeBehindPath = razorPath + ".cs";
            Assert.True(File.Exists(codeBehindPath), $"건물 콤보박스 컴포넌트에 코드비하인드가 없습니다: {razorPath}");

            var cs = File.ReadAllText(codeBehindPath);
            var name = Path.GetFileName(razorPath);
            buildingComboComponents.Add(name);

            Assert.Contains("Api.GetMyBuildingsAsync(", cs, StringComparison.Ordinal);
            Assert.DoesNotContain("Api.GetBuildingsAsync(", cs, StringComparison.Ordinal);
        }

        Assert.Contains("BuildingFilter.razor", buildingComboComponents);
        Assert.Contains("FloorList.razor", buildingComboComponents);
        Assert.Contains("RoomList.razor", buildingComboComponents);
        Assert.Contains("DeviceInfoForm.razor", buildingComboComponents);
    }

    [Fact]
    public void 공용_BuildingFilter와_고인관리_화면은_할당되지_않은_건물의_층_호실도_차단한다()
    {
        var filterCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "BuildingFilter.razor.cs"));
        var deceasedCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "DeceasedList.razor.cs"));

        Assert.Contains("_assignedBuildingIds", filterCs, StringComparison.Ordinal);
        Assert.Contains("Api.GetMyBuildingsAsync()", filterCs, StringComparison.Ordinal);
        Assert.DoesNotContain("Api.GetBuildingsAsync(", filterCs, StringComparison.Ordinal);

        Assert.Contains("Api.GetMyBuildingsAsync()", deceasedCs, StringComparison.Ordinal);
        Assert.Contains("assignedBuildingIds.Contains(r.BuildingId)", deceasedCs, StringComparison.Ordinal);
    }
}
