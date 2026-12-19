using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/deceased 화면 그리드의 호실 컬럼에 마우스를 올렸을 때
/// 건물·층·연결된 장비 목록 툴팁이 표시되는지 마크업·스타일·데이터 조합을 검증한다.
/// </summary>
public sealed class DeceasedListRoomTooltipTests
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

    private static string DeceasedListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DeceasedList.razor");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 호실_컬럼에_마우스_호버_핸들러와_표_밖_툴팁_플라이아웃이_연결되어_있다()
    {
        var text = File.ReadAllText(DeceasedListRazorPath);

        var roomColumn = Regex.Match(
            text,
            @"<DxGridDataColumn\b[^>]*FieldName=""@nameof\(Deceased\.RoomName\)""[^>]*>[\s\S]*?</DxGridDataColumn>");
        Assert.True(roomColumn.Success, "DeceasedList.razor 의 호실 컬럼에 CellDisplayTemplate 이 없습니다.");
        Assert.Contains("class=\"fn-dev-room fn-dev-room--pinnable", roomColumn.Value);
        Assert.Contains("@onclick=\"@(() => ToggleRoomTipPinAsync(d, anchorId))\"", roomColumn.Value);
        Assert.Contains("@onmouseenter", roomColumn.Value);
        Assert.Contains("@onmouseleave", roomColumn.Value);
        Assert.Contains("@d.RoomName", roomColumn.Value);

        var flyout = Regex.Match(text, @"<DxFlyout\b[\s\S]*?</DxFlyout>");
        Assert.True(flyout.Success, "DeceasedList.razor 에 호실 툴팁용 DxFlyout 이 없습니다.");
        Assert.Contains("fn-room-tip fn-room-tip--pinned", flyout.Value);
        Assert.Contains("href=\"@DeviceDetailHref(item.Id)\"", flyout.Value);
        Assert.Contains("PositionTarget=\"@_roomTipTarget\"", flyout.Value);
        Assert.Contains("<dt>건물</dt>", flyout.Value);
        Assert.Contains("<dt>층</dt>", flyout.Value);
        Assert.Contains("연결된 장비", flyout.Value);
        Assert.Contains("tip.BuildingName", flyout.Value);
        Assert.Contains("tip.FloorName", flyout.Value);
        Assert.Contains("tip.Devices", flyout.Value);

        var gridEnd = text.IndexOf("</CommGrd>", StringComparison.Ordinal);
        var flyoutStart = text.IndexOf("<DxFlyout", StringComparison.Ordinal);
        Assert.True(gridEnd >= 0 && flyoutStart > gridEnd, "DxFlyout 은 그리드 굴림 상자에 잘리지 않도록 CommGrd 밖에 위치해야 합니다.");

        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-dev-room", css);
        Assert.Contains(".fn-room-tip", css);
        Assert.Contains(".fn-room-tip.fn-room-tip--pinned", css);
    }

    [Fact]
    public void 고정된_툴팁의_장비코드는_장비_상세관리_화면으로_간다()
    {
        Assert.Equal(
            "/funeral/building/device/9ce27a7a-a0bd-4998-9a92-d0d0c8fdb3c3",
            DeceasedList.DeviceDetailHref("9ce27a7a-a0bd-4998-9a92-d0d0c8fdb3c3"));
    }

    [Fact]
    public void 호실_툴팁_데이터는_건물_층과_해당_호실에_연결된_장비_목록만_정렬해_담는다()
    {
        var deceased = new Deceased
        {
            Id = "dec-1",
            Name = "홍길동",
            RoomId = "r-101",
            RoomName = "특실 1호",
            BuildingId = "b-1",
            BuildingName = "본관",
            FloorId = "f-2",
            FloorName = "2층",
        };
        var d1 = new Device
        {
            Id = "dev-1",
            Code = "BG-01-02",
            Name = "빈소 입구 2",
            DeviceType = "ROOM_GUIDE",
            Status = "OFFLINE",
            SortOrder = 2,
            BuildingName = "본관",
            FloorName = "2층",
            RoomId = "r-101",
            RoomName = "특실 1호",
        };
        var d2 = new Device
        {
            Id = "dev-2",
            Code = "BG-01-01",
            Name = "빈소 영정 1",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            SortOrder = 1,
            BuildingName = "본관",
            FloorName = "2층",
            RoomId = "r-101",
            RoomName = "특실 1호",
        };
        var otherRoom = new Device
        {
            Id = "dev-3",
            Code = "BG-01-03",
            Name = "2호 영정",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            SortOrder = 1,
            BuildingName = "본관",
            FloorName = "2층",
            RoomId = "r-102",
            RoomName = "특실 2호",
        };

        var tip = DeceasedList.BuildRoomTooltip(deceased, [d1, d2, otherRoom]);

        Assert.NotNull(tip);
        Assert.Equal("특실 1호", tip!.RoomName);
        Assert.Equal("본관", tip.BuildingName);
        Assert.Equal("2층", tip.FloorName);
        Assert.Equal(["dev-2", "dev-1"], tip.Devices.Select(x => x.Id).ToArray());
    }

    [Fact]
    public void 연결_장비가_없어도_건물과_층을_표시하고_호실명이_비면_툴팁을_만들지_않는다()
    {
        var unassigned = new Deceased
        {
            Id = "dec-none",
            Name = "김철수",
            RoomId = null,
            RoomName = null,
        };
        Assert.Null(DeceasedList.BuildRoomTooltip(unassigned, []));

        var noDevices = new Deceased
        {
            Id = "dec-2",
            Name = "이영희",
            RoomId = "r-201",
            RoomName = "201호",
            BuildingShortName = "신관",
            FloorName = "2층",
        };

        var tip = DeceasedList.BuildRoomTooltip(noDevices, []);

        Assert.NotNull(tip);
        Assert.Equal("201호", tip!.RoomName);
        Assert.Equal("신관", tip.BuildingName);
        Assert.Equal("2층", tip.FloorName);
        Assert.Empty(tip.Devices);

        var fallbackFromDevice = new Deceased
        {
            Id = "dec-3",
            Name = "박민수",
            RoomId = "r-301",
            RoomName = "301호",
        };
        var device = new Device
        {
            Id = "dev-301",
            Code = "BG-03-01",
            Name = "301호 영정",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            RoomId = "r-301",
            BuildingName = "별관",
            FloorName = null,
        };

        var fallbackTip = DeceasedList.BuildRoomTooltip(fallbackFromDevice, [device]);

        Assert.NotNull(fallbackTip);
        Assert.Equal("별관", fallbackTip!.BuildingName);
        Assert.Equal("-", fallbackTip.FloorName);
        Assert.Single(fallbackTip.Devices);
    }
}
