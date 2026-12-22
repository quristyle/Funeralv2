using JSini.Web.Components.Data;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

public partial class RefreshCountdown
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    /// <summary>다음 자동 갱신 시각(UTC). 비어 있으면 아무것도 그리지 않는다.</summary>
    [Parameter] public DateTime? DueAt { get; set; }

    private Timer? _tick;
    private bool _disposed;

    private string Label => $"{SecondsLeft(DueAt, AppTime.UtcNow)}초 후 갱신";

    /// <summary>남은 초. 올림으로 세어 갱신 직전까지 1 이 보이고, 지난 시각은 0 으로 둔다(방송 묶기로 0.8초 늦게 읽는 사이).</summary>
    internal static int SecondsLeft(DateTime? dueAt, DateTime nowUtc)
    {
        if (dueAt is null)
        {
            return 0;
        }

        var left = (dueAt.Value - nowUtc).TotalSeconds;
        return left <= 0 ? 0 : (int)Math.Ceiling(left);
    }

    /// <summary>시계는 회로가 붙은 뒤에 건다. 프리렌더에서 걸면 버려질 그림을 위해 시계가 돈다.</summary>
    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            _tick = new Timer(_ => _ = RedrawAsync(), null, Tick, Tick);
        }
    }

    private async Task RedrawAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(StateHasChanged);
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
        {
            // 화면이 막 닫혔다.
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _tick?.Dispose();
    }
}
