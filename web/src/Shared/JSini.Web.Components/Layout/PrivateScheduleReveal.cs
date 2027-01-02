using Microsoft.Extensions.DependencyInjection;
using JSini.Web.Http;

namespace JSini.Web.Components.Layout;

/// <summary>「내 개인일정」 서랍을 여닫는 손잡이. 단추는 HeaderTools, 판은 PrivateScheduleDrawer 에 있어 사이에 둔다(QuickAskReveal 과 같은 구도). scoped — 한 사람이 열었다고 모두의 서랍이 열리면 안 된다.</summary>
public sealed class PrivateScheduleReveal : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly RightDrawerGroup _group;

    public PrivateScheduleReveal(IServiceProvider services, RightDrawerGroup group)
    {
        _services = services;
        _group = group;
        _group.Register(this, "jsini-private-schedule-drawer", "내 개인일정", "jsini-icon-calendar-user", Open, Close);
    }

    /// <summary>서랍이 펴져 있는지를 알맹이에게 흘려 주는 이름. 서랍은 닫아도 알맹이를 지우지 않으므로, 알맹이는 거짓 → 참으로 갈리는 순간 목록을 다시 읽는다.</summary>
    public const string OpenCascade = "PrivateScheduleOpen";

    /// <summary>지금 펴져 있나.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>여닫힘이 갈렸다.</summary>
    public event Action? Changed;

    /// <summary>서랍에 그릴 부품. 업무 모듈이 등록하지 않았으면 <c>null</c> 이다.</summary>
    public Type? PanelType => _services.GetService<PrivateScheduleContent>()?.PanelType;

    /// <summary>서랍을 열 수 있나(알맹이가 등록됐나).</summary>
    public bool CanOpen => PanelType is not null;

    /// <summary>대기 중인 개인일정 수. 세지 못했으면 직전 값 그대로다.</summary>
    public int Pending { get; private set; }

    private IPrivateScheduleCounter? _counter;
    private bool _counterResolved;
    private int _counting;
    private int _again;

    /// <summary>세는 쪽. 처음 물을 때 찾아 바뀜 알림을 붙인다 — 만들 때 찾으면 회로가 서기도 전에 모듈 서비스를 끌어올린다.</summary>
    private IPrivateScheduleCounter? Counter
    {
        get
        {
            if (!_counterResolved)
            {
                _counterResolved = true;
                _counter = _services.GetService<IPrivateScheduleCounter>();
                if (_counter is not null) _counter.Stale += OnStale;
            }

            return _counter;
        }
    }

    /// <summary>다시 세야 한다. 바뀜 알림은 고친 사람의 회로에서 울리므로 여기서 바로 세지 않는다 — 받는 부품이 제 회로로 넘겨 <see cref="RecountAsync"/> 를 부른다.</summary>
    public event Action? Stale;

    private void OnStale() => Stale?.Invoke();

    /// <summary>다시 센다. 값이 바뀌었을 때만 <see cref="Changed"/> 를 울린다. 못 세면 조용히 지나간다 — 숫자 하나 때문에 상단 띠에 오류를 띄우지 않는다.
    /// 세는 중에 또 불리면 겹쳐 묻지 않고, 끝난 뒤 한 번 더 센다(화면 이동 · 시계 · 바뀜 알림이 몰린다 — 버리면 방금 끝낸 일이 숫자에 안 빠진다).</summary>
    public async Task RecountAsync()
    {
        if (Counter is not { } counter) return;

        Volatile.Write(ref _again, 1);
        if (Interlocked.Exchange(ref _counting, 1) == 1) return;

        try
        {
            while (Interlocked.Exchange(ref _again, 0) == 1)
            {
                var n = await counter.CountPendingAsync();
                if (n != Pending)
                {
                    Pending = n;
                    Changed?.Invoke();
                }
            }
        }
        catch (Exception ex) when (ex is ApiException or ObjectDisposedException or OperationCanceledException or HttpRequestException)
        {
        }
        finally
        {
            Interlocked.Exchange(ref _counting, 0);
        }

        // 고리를 빠져나온 뒤 · 깃발을 내리기 전 사이에 들어온 요청을 줍는다.
        if (Volatile.Read(ref _again) == 1) await RecountAsync();
    }

    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        Open();
    }

    /// <summary>편다. 다른 오른쪽 판을 먼저 접는다 — 뒤에 접으면 방금 편 것까지 함께 접힌다.</summary>
    public void Open()
    {
        if (IsOpen)
        {
            return;
        }

        _group.CloseOthers(this);

        IsOpen = true;
        Changed?.Invoke();
        _group.NotifyOpened(this);
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        Changed?.Invoke();
        _group.NotifyClosed(this);
    }

    public void Dispose()
    {
        if (_counter is not null) _counter.Stale -= OnStale;
    }
}
