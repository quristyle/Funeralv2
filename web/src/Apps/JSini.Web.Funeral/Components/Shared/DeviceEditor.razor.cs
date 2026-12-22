using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Shared;

public partial class DeviceEditor
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    [Parameter] public bool Visible { get; set; }

    [Parameter] public EventCallback<bool> VisibleChanged { get; set; }

    [Parameter] public EventCallback OnSaved { get; set; }

    /// <summary>새 기기의 처음 값을 채운다. 호실 화면처럼 자리가 이미 정해진 곳에서 건물·층·호실을 넣는다.</summary>
    [Parameter] public Action<Device>? OnNew { get; set; }

    private Device? _form;

    protected override void OnParametersSet()
    {
        if (!Visible)
        {
            _form = null;
            return;
        }

        if (_form is null)
        {
            var form = new Device { DeviceType = "FUNERAL_PORTRAIT" };
            OnNew?.Invoke(form);
            _form = form;
        }
    }

    private async Task SaveAsync()
    {
        if (_form is null)
        {
            return;
        }

        if (DeviceInfoForm.Validate(_form, isNew: true) is { } problem)
        {
            Say(problem, NoticeTone.Warning);
            return;
        }

        var saved = await RunAsync(
            () => Api.CreateDeviceAsync(_form),
            "등록했습니다.",
            "등록하지 못했습니다");

        if (saved)
        {
            await OnVisibleChanged(false);
            await OnSaved.InvokeAsync();
        }
    }

    private async Task OnVisibleChanged(bool visible)
    {
        Visible = visible;

        if (!visible)
        {
            _form = null;
        }

        await VisibleChanged.InvokeAsync(visible);
    }
}
