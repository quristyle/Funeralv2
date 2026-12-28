using System.Reflection;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>빈소현황 조건영역의 「연결된 장비만」 — 온라인 장비가 붙은 호실과 온라인 장비카드만 남긴다.</summary>
public sealed class RoomStatusConnectedFilterTests
{
    private static Device Dev(string id, string status, string? roomId = null)
        => new() { Id = id, Name = id, Status = status, RoomId = roomId, BuildingId = "bld-1", BuildingName = "본관" };

    private static RoomStatus Page(bool onlyConnected)
    {
        var page = new RoomStatus();
        var rooms = new List<FuneralStatus>
        {
            new() { RoomId = "r-on", RoomName = "1호실", BuildingId = "bld-1", BuildingName = "본관",
                    Devices = [Dev("d1", "ONLINE", "r-on"), Dev("d2", "OFFLINE", "r-on")] },
            new() { RoomId = "r-off", RoomName = "2호실", BuildingId = "bld-1", BuildingName = "본관",
                    Devices = [Dev("d3", "OFFLINE", "r-off")] },
            new() { RoomId = "r-none", RoomName = "3호실", BuildingId = "bld-1", BuildingName = "본관" },
        };
        var board = new RoomBoard { CommonDevices = [Dev("c1", "ONLINE"), Dev("c2", "OFFLINE")] };

        Set(page, "_rooms", (IReadOnlyList<FuneralStatus>)rooms);
        Set(page, "_board", board);
        Set(page, "_onlyConnected", onlyConnected);
        return page;
    }

    private static void Set(object target, string field, object value)
        => typeof(RoomStatus).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private static IReadOnlyList<FuneralStatus> Shown(RoomStatus page)
        => (IReadOnlyList<FuneralStatus>)typeof(RoomStatus)
            .GetProperty("Shown", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!;

    [Fact]
    public void 켜면_온라인_장비가_붙은_호실과_온라인_장비만_남는다()
    {
        var page = Page(onlyConnected: true);

        var shown = Shown(page);
        Assert.Equal(["r-on"], shown.Select(r => r.RoomId));
        Assert.Equal(["d1"], page.ShownRoomDevices(shown[0]).Select(d => d.Id));
        Assert.Equal(["c1"], page.ShownOtherDevices(shown).Select(d => d.Id));
    }

    [Fact]
    public void 끄면_그대로_다_보인다()
    {
        var page = Page(onlyConnected: false);

        var shown = Shown(page);
        Assert.Equal(3, shown.Count);
        Assert.Equal(2, page.ShownRoomDevices(shown[0]).Count);
        Assert.Equal(2, page.ShownOtherDevices(shown).Count);
    }
}
