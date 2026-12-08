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

    private Device? _form;

    protected override void OnParametersSet()
    {
        if (!Visible)
        {
            _form = null;
            return;
        }

        _form ??= new Device { DeviceType = "FUNERAL_PORTRAIT" };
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
