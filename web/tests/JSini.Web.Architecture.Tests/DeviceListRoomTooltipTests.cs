using System.Text.RegularExpressions;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using JSini.Web.Funeral.Components.Shared;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/device 화면 왼쪽 그리드의 호실 컬럼에 마우스를 올렸을 때
/// 건물·층·연결된 장비 목록 툴팁(DxFlyout)이 올바르게 구성되고 표시되는지 검증한다.
/// </summary>
public sealed class DeviceListRoomTooltipTests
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

    private static string DeviceListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "DeviceList.razor");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 호실_컬럼에_마우스_호버_핸들러와_표_밖_툴팁_플라이아웃이_연결되어_있다()
    {
        var text = File.ReadAllText(DeviceListRazorPath);

        var roomCol = Regex.Match(
            text,
            @"<DxGridDataColumn\b[^>]*Caption=""호실""[\s\S]*?</DxGridDataColumn>");

        Assert.True(roomCol.Success, "DeviceList.razor 에 호실 컬럼 템플릿이 없습니다.");
        Assert.Contains("fn-dev-room", roomCol.Value);
        Assert.Contains("@onmouseenter", roomCol.Value);
        Assert.Contains("@onmouseleave", roomCol.Value);
        Assert.Contains("@d.RoomName", roomCol.Value);

        var flyout = Regex.Match(text, @"<DxFlyout\b[\s\S]*?</DxFlyout>");
        Assert.True(flyout.Success, "DeviceList.razor 에 호실 툴팁용 DxFlyout 이 없습니다.");
        Assert.Contains("CssClass=\"fn-room-tip\"", flyout.Value);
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
    }

    [Fact]
    public void funeral_css에_호실_호버_툴팁_스타일이_정의되어_있다()
    {
        var css = File.ReadAllText(FuneralCssPath);

        Assert.Contains(".fn-dev-room", css);
        Assert.Contains(".fn-room-tip", css);
        Assert.Matches(@"\.fn-room-tip\s*\{[^}]*pointer-events:\s*none", css);
        Assert.Contains(".fn-room-tip__meta", css);
        Assert.Contains(".fn-room-tip__list", css);
    }

    [Fact]
    public void 호실_툴팁_데이터는_건물_층과_같은_호실에_연결된_장비_목록만_정렬해_담는다()
    {
        var d1 = new Device
        {
            Id = "dev-1",
            Code = "BG-01-02",
            Name = "빈소 입구 2",
            DeviceType = "ROOM_GUIDE",
            Status = "OFFLINE",
            SortOrder = 2,
            BuildingId = "b-1",
            BuildingName = "본관",
            FloorId = "f-2",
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
            BuildingId = "b-1",
            BuildingName = "본관",
            FloorId = "f-2",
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
            BuildingId = "b-1",
            BuildingName = "본관",
            FloorId = "f-2",
            FloorName = "2층",
            RoomId = "r-102",
            RoomName = "특실 2호",
        };

        var tip = DeviceList.BuildRoomTooltip(d1, [d1, d2, otherRoom]);

        Assert.NotNull(tip);
        Assert.Equal("특실 1호", tip!.RoomName);
        Assert.Equal("본관", tip.BuildingName);
        Assert.Equal("2층", tip.FloorName);
        Assert.Equal("dev-1", tip.CurrentDeviceId);
        Assert.Equal(["dev-2", "dev-1"], tip.Devices.Select(x => x.Id).ToArray());
    }

    [Fact]
    public void 호실명이_비어있으면_툴팁을_만들지_않고_건물_층_누락은_약칭이나_대시로_보완한다()
    {
        var unassigned = new Device
        {
            Id = "dev-kiosk",
            Name = "로비 키오스크",
            RoomId = null,
            RoomName = null,
        };
        Assert.Null(DeviceList.BuildRoomTooltip(unassigned, [unassigned]));

        var fallbackDevice = new Device
        {
            Id = "dev-fallback",
            Name = "영정",
            BuildingShortName = "신관",
            FloorShortName = null,
            RoomId = "r-201",
            RoomName = "201호",
        };

        var tip = DeviceList.BuildRoomTooltip(fallbackDevice, [fallbackDevice]);

        Assert.NotNull(tip);
        Assert.Equal("신관", tip!.BuildingName);
        Assert.Equal("-", tip.FloorName);
        Assert.Single(tip.Devices);
    }

    [Fact]
    public void DeviceInfoForm_복사는_건물명과_층명을_보존한다()
    {
        var src = new Device
        {
            Id = "d-1",
            Name = "영정",
            BuildingName = "본관",
            FloorName = "3층",
            RoomName = "301호",
        };

        var copy = DeviceInfoForm.Copy(src);

        Assert.Equal("본관", copy.BuildingName);
        Assert.Equal("3층", copy.FloorName);
        Assert.Equal("301호", copy.RoomName);
    }
}
