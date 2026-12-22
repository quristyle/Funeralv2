using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Shared;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>빈소현황 자동 갱신 — 남은 초 표시와, 방송으로 다시 읽을 때 남의 신원으로 나가지 않는 것.</summary>
public sealed class RoomStatusAutoRefreshTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 3, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(60.0, 60)]
    [InlineData(59.2, 60)]
    [InlineData(0.4, 1)]
    [InlineData(0.0, 0)]
    [InlineData(-0.8, 0)]
    public void 남은_초는_올림으로_세고_지나면_0이다(double secondsAhead, int expected)
    {
        var due = Now.AddSeconds(secondsAhead);

        Assert.Equal(expected, RefreshCountdown.SecondsLeft(due, Now));
    }

    [Fact]
    public void 갱신_시각이_없으면_0이다()
    {
        Assert.Equal(0, RefreshCountdown.SecondsLeft(null, Now));
    }

    private static readonly AsyncLocal<string?> Circuit = new();

    [Fact]
    public void 방송은_구독한_화면의_문맥에서_불린다()
    {
        // 화면 A 가 자기 회로 문맥에서 구독한다.
        Circuit.Value = "A";
        string? seen = null;
        var listener = new DeviceStatusRelay.Listener<Action<string>>(
            _ => seen = Circuit.Value, ExecutionContext.Capture());

        // 허브 수신 고리는 처음 붙인 다른 사람(B)의 문맥으로 돈다.
        Circuit.Value = "B";
        DeviceStatusRelay.Invoke(listener, h => h("room-1"));

        Assert.Equal("A", seen);
    }

    [Fact]
    public void 문맥이_없는_구독은_그대로_불린다()
    {
        var called = false;
        var listener = new DeviceStatusRelay.Listener<Action<string>>(_ => called = true, null);

        DeviceStatusRelay.Invoke(listener, h => h("room-1"));

        Assert.True(called);
    }
}
