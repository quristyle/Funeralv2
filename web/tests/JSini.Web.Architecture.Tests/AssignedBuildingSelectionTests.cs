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

        Assert.Contains("GetBuildingIdsInScopeAsync(user", floorEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBuildingIdsInScopeAsync(user", roomEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBuildingIdsInScopeAsync(user", deviceEndpoints, StringComparison.Ordinal);
    }

    [Fact]
    public void 시스템관리자는_배정과_무관하게_모든_건물을_본다()
    {
        var userContext = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "UserContext.cs"));
        var endpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "BuildingEndpoints.cs"));
        var buildingUserService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "BuildingUserService.cs"));

        Assert.Contains("\"SYSTEM_ADMINISTRATOR\"", userContext, StringComparison.Ordinal);
        Assert.Contains("SeesAllBuildings", userContext, StringComparison.Ordinal);

        // /building/info/mine 과 범위 아이디(층·호실·장비·현황) 둘 다 같은 판정을 쓴다.
        Assert.Contains("user.SeesAllBuildings", endpoints, StringComparison.Ordinal);
        Assert.Contains("user.SeesAllBuildings", buildingUserService, StringComparison.Ordinal);
    }

    [Fact]
    public void 건물이_하나뿐인_사용자는_조건줄에_그_건물이_채워진다()
    {
        var filterRazor = RazorSource.Read(Path.Combine(FuneralRoot, "Components", "Shared", "BuildingFilter.razor"));
        var filterCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "BuildingFilter.razor.cs"));

        Assert.Contains("_buildings.Count == 1", filterCs, StringComparison.Ordinal);
        Assert.Contains("BuildingId = _buildings[0].Id", filterCs, StringComparison.Ordinal);
        Assert.Contains("ReadOnly=\"@IsSingleBuilding\"", filterRazor, StringComparison.Ordinal);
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
        Assert.Contains("if (!_buildingsLoaded) return;", filterCs, StringComparison.Ordinal);
    }

    [Fact]
    public void 빈소현황_화면과_현황_API는_로그인_사용자에게_할당된_건물만_표시한다()
    {
        var roomStatusRazor = RazorSource.Read(Path.Combine(FuneralRoot, "Components", "Pages", "RoomStatus.razor"));
        var roomStatusCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "RoomStatus.razor.cs"));
        var statusEndpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "StatusEndpoints.cs"));
        var statusService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "StatusService.cs"));

        // /funeral/room-status 화면은 공용 BuildingFilter(할당 건물 전용)를 사용하고 전체 건물 목록을 직접 조회하지 않는다.
        Assert.Contains("@page \"/funeral/room-status\"", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("<BuildingFilter", roomStatusRazor, StringComparison.Ordinal);
        Assert.DoesNotContain("Api.GetBuildingsAsync(", roomStatusCs, StringComparison.Ordinal);

        // /status/room-board 및 현황 API는 로그인 사용자의 할당 건물 아이디로 범위를 강제한다.
        Assert.Contains("group.MapGet(\"/room-board\"", statusEndpoints, StringComparison.Ordinal);
        Assert.Contains("Results.Unauthorized()", statusEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBuildingIdsInScopeAsync(user", statusEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetRoomBoardAsync(query, assignedBuildingIds)", statusEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBoardAsync(buildingId, floorId, onlyInUse ?? false, assignedBuildingIds)", statusEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetRoomStatusAsync(roomId, assignedBuildingIds)", statusEndpoints, StringComparison.Ordinal);

        Assert.Contains("allowedBuildingIds", statusService, StringComparison.Ordinal);
        Assert.Contains("allowed.Contains(r.BuildingId)", statusService, StringComparison.Ordinal);
        Assert.Contains("allowedBuildingIds.Contains(d.BuildingId)", statusService, StringComparison.Ordinal);
    }

    [Fact]
    public void 층관리_화면과_층_호실_API는_로그인_사용자에게_할당된_건물만_조회한다()
    {
        var floorRazor = RazorSource.Read(Path.Combine(FuneralRoot, "Components", "Pages", "FloorList.razor"));
        var floorCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "FloorList.razor.cs"));
        var filterCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "BuildingFilter.razor.cs"));
        var api = File.ReadAllText(Path.Combine(FuneralRoot, "Api", "FuneralApi.cs"));
        var floorEndpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "FloorEndpoints.cs"));
        var floorService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "FloorService.cs"));
        var roomEndpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "RoomEndpoints.cs"));
        var roomService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "RoomService.cs"));

        // /funeral/building/floor 화면은 전체 층 목록이 아니라 할당 건물 전용 GetMyFloorsAsync 를 호출하고 방어 필터도 적용한다.
        Assert.Contains("@page \"/funeral/building/floor\"", floorRazor, StringComparison.Ordinal);
        Assert.Contains("Api.GetMyBuildingsAsync()", floorCs, StringComparison.Ordinal);
        Assert.Contains("Api.GetMyFloorsAsync(_buildingId)", floorCs, StringComparison.Ordinal);
        Assert.DoesNotContain("Api.GetFloorsAsync(", floorCs, StringComparison.Ordinal);
        Assert.Contains("assignedBuildingIds.Contains(f.BuildingId)", floorCs, StringComparison.Ordinal);
        Assert.Contains("assignedBuildingIds.Contains(r.BuildingId)", floorCs, StringComparison.Ordinal);

        Assert.Contains("Api.GetMyFloorsAsync(BuildingId)", filterCs, StringComparison.Ordinal);
        Assert.Contains("GetMyFloorsAsync(", api, StringComparison.Ordinal);
        Assert.Contains("funeral/building/floor/mine", api, StringComparison.Ordinal);

        // 백엔드 /building/floor/mine 및 /building/room/list 는 로그인 사용자의 할당 건물 범위만 반환한다.
        Assert.Contains("group.MapGet(\"/mine\"", floorEndpoints, StringComparison.Ordinal);
        Assert.Contains("Results.Unauthorized()", floorEndpoints, StringComparison.Ordinal);
        Assert.Contains("GetBuildingIdsInScopeAsync(user", floorEndpoints, StringComparison.Ordinal);
        Assert.Contains("floorService.GetFloorsAsync(buildingId, assignedBuildingIds)", floorEndpoints, StringComparison.Ordinal);
        Assert.Contains("allowedBuildingIds", floorService, StringComparison.Ordinal);
        Assert.Contains("allowed.Contains(f.BuildingId)", floorService, StringComparison.Ordinal);

        Assert.Contains("Results.Unauthorized()", roomEndpoints, StringComparison.Ordinal);
        Assert.Contains("roomService.GetRoomsAsync(companyId, buildingId, floorId, assignedBuildingIds)", roomEndpoints, StringComparison.Ordinal);
        Assert.Contains("allowedBuildingIds", roomService, StringComparison.Ordinal);
        Assert.Contains("allowed.Contains(r.BuildingId)", roomService, StringComparison.Ordinal);
    }
}
