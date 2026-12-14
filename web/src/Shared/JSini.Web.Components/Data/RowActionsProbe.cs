#pragma warning disable BL0006 // 렌더 트리 프레임을 읽기만 한다. 그려진 결과는 손대지 않는다.
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using JSini.Web.Abstractions;
using JSini.Web.Components.Security;

namespace JSini.Web.Components.Data;

/// <summary>
/// 관리 칸의 단추 조각이 그 줄에서 무엇이라도 그리는지 미리 따진다. 화면은 단추를
/// <see cref="PermissionView"/>·<c>@if</c>·<c>Visible="false"</c> 로 가리므로 조각이
/// 있다고 단추가 있는 것이 아니다 — 빈 「⋮」 를 누르면 빈 판만 뜬다.
/// 조각을 한 겹만 펴 본다: 부품은 그려 보지 않고 <see cref="PermissionView"/> 는
/// 같은 판정으로 안쪽을, 그 밖의 부품은 <c>Visible</c> 이 false 가 아니면 「있다」로 본다.
/// </summary>
internal static class RowActionsProbe
{
    public static bool HasContent(RenderFragment? fragment, IPermissionContext? permissions, NavigationManager? navigation)
    {
        if (fragment is null)
        {
            return false;
        }

        var builder = new RenderTreeBuilder();

        try
        {
            fragment(builder);
        }
        catch
        {
            // 따지다 깨지면 감추지 않는다 — 있는 단추를 못 누르게 되는 쪽이 더 나쁘다.
            return true;
        }

        var frames = builder.GetFrames();
        var i = 0;

        while (i < frames.Count)
        {
            ref var f = ref frames.Array[i];

            switch (f.FrameType)
            {
                case RenderTreeFrameType.Element:
                    return true;

                case RenderTreeFrameType.Text when !string.IsNullOrWhiteSpace(f.TextContent):
                case RenderTreeFrameType.Markup when !string.IsNullOrWhiteSpace(f.MarkupContent):
                    return true;

                case RenderTreeFrameType.Component:
                    if (ComponentShows(frames, i, permissions, navigation))
                    {
                        return true;
                    }

                    i += f.ComponentSubtreeLength;
                    continue;
            }

            i++;
        }

        return false;
    }

    private static bool ComponentShows(ArrayRange<RenderTreeFrame> frames, int at, IPermissionContext? permissions, NavigationManager? navigation)
    {
        var component = frames.Array[at];
        var attrs = new Dictionary<string, object?>(StringComparer.Ordinal);

        for (var j = at + 1; j < at + component.ComponentSubtreeLength; j++)
        {
            ref var a = ref frames.Array[j];

            if (a.FrameType == RenderTreeFrameType.Attribute)
            {
                attrs[a.AttributeName] = a.AttributeValue;
            }
        }

        if (component.ComponentType == typeof(PermissionView))
        {
            if (permissions is null || navigation is null)
            {
                return true;
            }

            var action = attrs.TryGetValue(nameof(PermissionView.Action), out var act) && act is MenuAction m ? m : MenuAction.View;
            var path = attrs.TryGetValue(nameof(PermissionView.Path), out var p) && p is string s && !string.IsNullOrWhiteSpace(s)
                ? s
                : PermissionPath.Current(navigation);
            var inner = permissions.Can(path, action)
                ? nameof(PermissionView.ChildContent)
                : nameof(PermissionView.NotAllowed);

            return HasContent(attrs.GetValueOrDefault(inner) as RenderFragment, permissions, navigation);
        }

        return !(attrs.TryGetValue("Visible", out var visible) && visible is false);
    }
}
