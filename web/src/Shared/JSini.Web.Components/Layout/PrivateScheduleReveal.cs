using Microsoft.Extensions.DependencyInjection;

namespace JSini.Web.Components.Layout;

/// <summary>「내 개인일정」 서랍을 여닫는 손잡이. 단추는 HeaderTools, 판은 PrivateScheduleDrawer 에 있어 사이에 둔다(QuickAskReveal 과 같은 구도). scoped — 한 사람이 열었다고 모두의 서랍이 열리면 안 된다.</summary>
public sealed class PrivateScheduleReveal
{
    private readonly IServiceProvider _services;
    private readonly RightDrawerGroup _group;

    public PrivateScheduleReveal(IServiceProvider services, RightDrawerGroup group)
    {
        _services = services;
        _group = group;
        _group.Register(this, Close);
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
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        Changed?.Invoke();
    }
}
