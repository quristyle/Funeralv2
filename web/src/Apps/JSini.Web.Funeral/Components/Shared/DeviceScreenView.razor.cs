using System.Globalization;
using System.Text.RegularExpressions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using Microsoft.AspNetCore.Components;

namespace JSini.Web.Funeral.Components.Shared;

/// <summary>
/// 장비에 설정된 자료로 플레이어 화면을 그대로 그린다(정지된 모습).
/// 화면 편집기와 미리보기 카드가 이 한 벌을 나눠 쓴다 — 갈라 두면 종류가 늘 때 한쪽만 고쳐진다.
/// 바깥쪽 무대·여백 상자(<c>fn-scred__stage</c> · <c>__pad</c> · <c>__canvas</c>)는 쓰는 쪽이 세운다.
/// 편집기는 자기 손잡이 달린 장식·문구를 따로 그리므로 <c>Items</c> 를 끈다.
/// </summary>
public partial class DeviceScreenView
{
    internal const string SourceDeceasedName = "DECEASED_NAME";
    internal const string SourceChiefMourner = "CHIEF_MOURNER";

    private static readonly Regex RotationPattern = new(
        @"(?:^|\s)rotation:(-?\d+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] KoreanWeekdays = ["일", "월", "화", "수", "목", "금", "토"];

    [Parameter, EditorRequired] public Device Device { get; set; } = default!;

    /// <summary>화면 표시 설정. 없으면 기본값으로 그린다.</summary>
    [Parameter] public DeviceAttribute? Attribute { get; set; }

    [Parameter] public IReadOnlyList<MediaSource> Backgrounds { get; set; } = [];
    [Parameter] public IReadOnlyList<MediaSource> Videos { get; set; } = [];

    /// <summary>배정된 고인. 없으면 플레이어가 실제로 내보내는 빈 모습을 그린다.</summary>
    [Parameter] public DeceasedDetail? Deceased { get; set; }

    /// <summary>입구 안내·키오스크가 훑는 호실 목록.</summary>
    [Parameter] public IReadOnlyList<EntranceGuideRoom> GuideRooms { get; set; } = [];

    /// <summary>장식·문구를 이 부품이 그릴지. 편집기는 손잡이 달린 제 것을 그리므로 끈다.</summary>
    [Parameter] public bool Items { get; set; } = true;

    /// <summary>영정 화면의 고정 고인명·상주 층을 감출지. 편집기에서 고인명·상주를 직접 선택·편집 가능 항목으로 그릴 때 켠다.</summary>
    [Parameter] public bool SuppressFixedInfo { get; set; }

    /// <summary>
    /// 사진이 비었을 때 점선 자리표를 그릴지. 플레이어는 레이어 자체를 안 그리므로 기본은 끔이고,
    /// 자리를 잡아야 하는 편집기에서만 켠다.
    /// </summary>
    [Parameter] public bool ShowPlaceholder { get; set; }

    [Parameter] public IReadOnlyList<DeviceRibbon> Ribbons { get; set; } = [];
    [Parameter] public IReadOnlyList<DeviceTextOverlay> Overlays { get; set; } = [];

    /// <summary>장식 매체 목록. 장식 줄에 주소가 실려 오지 않았을 때만 쓴다.</summary>
    [Parameter] public IReadOnlyList<MediaSource> Decorations { get; set; } = [];

    /// <summary>배경 영상을 실제로 틀지. 카드가 열 장이면 영상 열 개가 함께 도므로 카드는 포스터만 쓴다.</summary>
    [Parameter] public bool PlayVideo { get; set; }

    private bool IsPortrait =>
        string.Equals(Attribute?.DisplayOrientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);

    // ── 실제 화면 렌더링용 주소·스타일 (Flutter 플레이어와 동일) ──
    // 편집기도 같은 셈을 써야 해서 static 으로 둔다. 둘이 따로 셈하면 편집기에서 맞춘 자리가 카드에서 어긋난다.

    internal static string? BackgroundImageUrl(DeviceAttribute? attr, IReadOnlyList<MediaSource> backgrounds)
    {
        if (attr is not { IsBackgroundImageEnabled: true, BackgroundImageId: { Length: > 0 } bgId })
        {
            return null;
        }

        var bg = backgrounds.FirstOrDefault(b => string.Equals(b.Id, bgId, StringComparison.Ordinal));
        var url = bg?.Url ?? bg?.ThumbnailUrl;
        return string.IsNullOrWhiteSpace(url) ? null : FileDownload.RelayUrl(url);
    }

    internal static MediaSource? ActiveVideo(DeviceAttribute? attr, IReadOnlyList<MediaSource> videos)
    {
        if (attr is not { IsVideoEnabled: true, VideoId: { Length: > 0 } videoId })
        {
            return null;
        }

        return videos.FirstOrDefault(v => string.Equals(v.Id, videoId, StringComparison.Ordinal));
    }

    internal static string? ActiveVideoPosterUrl(DeviceAttribute? attr, IReadOnlyList<MediaSource> videos)
    {
        var video = ActiveVideo(attr, videos);
        return video is null || string.IsNullOrWhiteSpace(video.ThumbnailUrl)
            ? null
            : FileDownload.RelayUrl(video.ThumbnailUrl);
    }

    internal static string? ActiveVideoStreamUrl(DeviceAttribute? attr, IReadOnlyList<MediaSource> videos)
    {
        var video = ActiveVideo(attr, videos);
        if (video is null)
        {
            return null;
        }

        var raw = video.HasWebm && !string.IsNullOrWhiteSpace(video.WebmUrl) ? video.WebmUrl : video.Url;
        return string.IsNullOrWhiteSpace(raw) ? null : FileDownload.RelayUrl(raw);
    }

    internal static string? DeceasedPhotoUrl(DeceasedDetail? deceased)
    {
        if (deceased is null)
        {
            return null;
        }

        var raw = !string.IsNullOrWhiteSpace(deceased.MemorialEditedPhotoUrl)
            ? deceased.MemorialEditedPhotoUrl
            : deceased.MemorialPhotoUrl;

        return string.IsNullOrWhiteSpace(raw) ? null : FileDownload.RelayUrl(raw);
    }

    internal static string? MultimediaPhotoUrl(DeceasedDetail? deceased)
    {
        if (deceased?.FamilyPhotos is { Count: > 0 } photos)
        {
            return FileDownload.RelayUrl(photos[0]);
        }

        return DeceasedPhotoUrl(deceased);
    }

    // CSS 의 padding % 는 위·아래도 너비를 기준으로 잡아서 플레이어(위·아래는 높이 기준)와 어긋난다.
    // 그래서 여백은 padding 이 아니라 top·right·bottom·left % 로 세운다.

    internal static string DisplayPaddingStyle(DeviceAttribute? attr) =>
        attr is null
            ? "inset: 0;"
            : InsetStyle(attr.DisplayPaddingTop, attr.DisplayPaddingRight, attr.DisplayPaddingBottom, attr.DisplayPaddingLeft);

    internal static string MemorialPaddingStyle(DeviceAttribute? attr) =>
        attr is null
            ? "inset: 0;"
            : InsetStyle(attr.MemorialPaddingTop, attr.MemorialPaddingRight, attr.MemorialPaddingBottom, attr.MemorialPaddingLeft);

    private static string InsetStyle(double top, double right, double bottom, double left) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "inset: {0}% {1}% {2}% {3}%;",
            top, right, bottom, left);

    /// <summary>
    /// 플레이어 <c>SignageViewport</c> 와 같은 셈. 화면 여백을 뺀 상자 비율에 맞춰 기준 캔버스
    /// (1080×1920 · 1920×1080)의 한 변만 늘리고, 그 캔버스를 상자에 맞게 통째로 줄인다.
    /// 여백이 크면 글자·영정사진도 함께 작아지는 것이 이 셈이다.
    /// </summary>
    internal static (double Width, double Height, double Scale) CanvasGeometry(DeviceAttribute? attr)
    {
        var portrait = string.Equals(attr?.DisplayOrientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);
        double designW = portrait ? 1080 : 1920;
        double designH = portrait ? 1920 : 1080;

        var boxW = designW * Math.Max(1, 100 - (attr?.DisplayPaddingLeft ?? 0) - (attr?.DisplayPaddingRight ?? 0)) / 100;
        var boxH = designH * Math.Max(1, 100 - (attr?.DisplayPaddingTop ?? 0) - (attr?.DisplayPaddingBottom ?? 0)) / 100;

        var boxAspect = boxW / boxH;
        var designAspect = designW / designH;
        var (canvasW, canvasH) = Math.Abs(boxAspect - designAspect) < 1e-6
            ? (designW, designH)
            : boxAspect > designAspect
                ? (designH * boxAspect, designH)
                : (designW, designW / boxAspect);

        return (canvasW, canvasH, boxW / canvasW);
    }

    internal static string CanvasStyle(DeviceAttribute? attr)
    {
        var (w, h, scale) = CanvasGeometry(attr);
        return string.Format(
            CultureInfo.InvariantCulture,
            "width: {0:0.###}px; height: {1:0.###}px; transform: scale({2:0.######}); --fn-canvas-scale: {2:0.######};",
            w, h, scale);
    }

    /// <summary>
    /// 회전과 반전을 <c>transform</c> 한 줄로 묶는다. 셋 다 없으면 빈 글자라 기존 모양이 그대로 남는다.
    /// </summary>
    /// <remarks>
    /// CSS 는 transform 목록을 <b>오른쪽부터</b> 적용하므로 <c>scaleX(-1) rotate(90deg)</c> 가
    /// 「회전한 뒤 뒤집기」다 — 순서를 뒤집어 적으면 플레이어와 결과가 달라진다.
    /// </remarks>
    internal static string TransformStyle(int deg, bool flipHorizontal, bool flipVertical)
    {
        var flip = FlipFunction(flipHorizontal, flipVertical);
        var rotate = deg == 0 ? string.Empty : $"rotate({deg}deg)";

        if (flip.Length == 0 && rotate.Length == 0)
        {
            return string.Empty;
        }

        return $"transform: {string.Join(' ', new[] { flip, rotate }.Where(p => p.Length > 0))};";
    }

    private static string FlipFunction(bool flipHorizontal, bool flipVertical) =>
        (flipHorizontal, flipVertical) switch
        {
            (true, true) => "scale(-1, -1)",
            (true, false) => "scaleX(-1)",
            (false, true) => "scaleY(-1)",
            _ => string.Empty,
        };

    /// <summary>
    /// 플레이어의 <c>RotatedBox</c> 와 같은 뜻으로 <b>상자째</b> 돌린다 — 90°·270° 는 상자의 가로·세로를
    /// 맞바꿔 px 로 박고 가운데로 옮긴 뒤 돌리므로, 돌린 그림이 부모를 정확히 채운다.
    /// </summary>
    /// <remarks>
    /// CSS <c>rotate()</c> 는 그림만 돌리고 상자는 그대로라, 1080×1920 를 90° 돌리면 좌우가 잘리고
    /// 위아래에 검은 띠가 남는다. 0°·180° 는 상자가 달라지지 않으므로 <see cref="TransformStyle"/> 과
    /// 같은 글자를 그대로 돌려준다 — 멀쩡히 맞던 기기를 흔들지 않기 위해서다.
    /// <para><c>boxWidth</c>·<c>boxHeight</c> 는 <b>회전 전</b> 상자가 부모를 채웠을 때의 px 크기다.</para>
    /// </remarks>
    internal static string RotatedBoxStyle(int deg, bool flipHorizontal, bool flipVertical, double boxWidth, double boxHeight)
    {
        var norm = ((deg % 360) + 360) % 360;
        if (norm is not (90 or 270))
        {
            return TransformStyle(norm, flipHorizontal, flipVertical);
        }

        var parts = new[] { "translate(-50%, -50%)", FlipFunction(flipHorizontal, flipVertical), $"rotate({norm}deg)" }
            .Where(p => p.Length > 0);

        // inset:auto 를 먼저 적는 까닭 — 바탕 CSS 의 `inset: 0`(또는 여백 %)이 right·bottom 을 묶어 두면
        // 아래에서 박는 width·height 와 싸운다.
        return string.Format(
            CultureInfo.InvariantCulture,
            "position: absolute; inset: auto; top: 50%; left: 50%; width: {0:0.###}px; height: {1:0.###}px; transform: {2};",
            boxHeight, boxWidth, string.Join(' ', parts));
    }

    /// <summary>영정사진 상자(캔버스에서 영정 여백을 뺀 칸)의 px 크기.</summary>
    private static (double Width, double Height) MemorialBoxPx(DeviceAttribute? attr)
    {
        var (cw, ch, _) = CanvasGeometry(attr);
        var w = cw * Math.Max(1, 100 - (attr?.MemorialPaddingLeft ?? 0) - (attr?.MemorialPaddingRight ?? 0)) / 100;
        var h = ch * Math.Max(1, 100 - (attr?.MemorialPaddingTop ?? 0) - (attr?.MemorialPaddingBottom ?? 0)) / 100;
        return (w, h);
    }

    internal static string MemorialImageStyle(DeviceAttribute? attr)
    {
        // 값이 비었을 때 고르는 것은 플레이어가 정본이다 — contain · 세로 가운데.
        var fit = attr?.IsMemorialPhotoKeepAspectRatio == false ? "fill" : "contain";
        var hPos = (attr?.PhotoHorizontalAlignment ?? "CENTER").ToUpperInvariant() switch
        {
            "LEFT" => "left",
            "RIGHT" => "right",
            _ => "center",
        };
        var vPos = (attr?.PhotoVerticalAlignment ?? "CENTER").ToUpperInvariant() switch
        {
            "TOP" => "top",
            "BOTTOM" => "bottom",
            _ => "center",
        };
        var (boxW, boxH) = MemorialBoxPx(attr);
        var transform = RotatedBoxStyle(
            OrientationDegrees(attr?.PortraitOrientation),
            attr?.PortraitFlipHorizontal ?? false,
            attr?.PortraitFlipVertical ?? false,
            boxW,
            boxH);

        return $"object-fit: {fit}; object-position: {hPos} {vPos};{(transform.Length == 0 ? string.Empty : " " + transform)}";
    }

    /// <summary>사진 자리표는 상자를 채우지 않는 편집 보조물이라 상자째 돌리지 않는다(그림만 돌린다).</summary>
    internal static string MemorialPlaceholderStyle(DeviceAttribute? attr) =>
        TransformStyle(
            OrientationDegrees(attr?.PortraitOrientation),
            attr?.PortraitFlipHorizontal ?? false,
            attr?.PortraitFlipVertical ?? false);

    internal static string MultimediaImageStyle(DeviceAttribute? attr) =>
        attr?.IsMemorialPhotoKeepAspectRatio == false ? "object-fit: fill;" : "object-fit: contain;";

    internal static string BackgroundImageStyle(DeviceAttribute? attr)
    {
        var (w, h, _) = CanvasGeometry(attr);
        return RotatedBoxStyle(
            OrientationDegrees(attr?.BackgroundOrientation),
            attr?.BackgroundFlipHorizontal ?? false,
            attr?.BackgroundFlipVertical ?? false,
            w,
            h);
    }

    internal static string VideoLayerStyle(DeviceAttribute? attr)
    {
        var (w, h, _) = CanvasGeometry(attr);
        return RotatedBoxStyle(
            VideoRotationDegrees(attr?.DisplayOrientation, attr?.VideoOrientation),
            attr?.VideoFlipHorizontal ?? false,
            attr?.VideoFlipVertical ?? false,
            w,
            h);
    }

    /// <summary>항목에 적힌 회전과 기기(영정) 회전을 합친 각도.</summary>
    internal static int ItemDegrees(string? remark, DeviceAttribute? attr) =>
        (ParseRotation(remark) + OrientationDegrees(attr?.PortraitOrientation)) % 360;

    internal static string RibbonItemStyle(DeviceRibbon r, DeviceAttribute? attr) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "left: {0}%; top: {1}%; width: {2}%; height: {3}%; z-index: {4}; --fn-item-rot: {5}deg;",
            r.PositionLeft, r.PositionTop, r.Width, r.Height, 20 + r.SortOrder, ItemDegrees(r.Remark, attr));

    /// <summary>
    /// 장식 알맹이의 상자째 회전·반전. 바깥 상자는 끌어 옮기기 때문에 % 로 남겨 두고, 돌리는 일만 여기서 한다.
    /// </summary>
    internal static string RibbonInnerStyle(DeviceRibbon r, DeviceAttribute? attr)
    {
        var (cw, ch, _) = CanvasGeometry(attr);
        return RotatedBoxStyle(
            ItemDegrees(r.Remark, attr), r.FlipHorizontal, r.FlipVertical,
            cw * r.Width / 100, ch * r.Height / 100);
    }

    internal static string OverlayItemStyle(DeviceTextOverlay o, DeviceAttribute? attr)
    {
        var fontPx = Math.Max(8, CanvasGeometry(attr).Width * (o.FontSize / 100.0));
        var justify = (o.TextAlign ?? "center").ToLowerInvariant() switch
        {
            "left" => "flex-start",
            "right" => "flex-end",
            _ => "center",
        };

        // 문구는 고정 성함·상주 층(z-index 150)보다 위다 — 플레이어가 그 차례로 그린다.
        return string.Format(
            CultureInfo.InvariantCulture,
            "left: {0}%; top: {1}%; width: {2}%; height: {3}%; z-index: {4}; --fn-item-rot: {5}deg; font-size: {6:0.##}px; color: {7}; justify-content: {8}; text-align: {9}; font-weight: {10}; text-shadow: {11};",
            o.PositionLeft, o.PositionTop, o.Width, o.Height, 160 + o.SortOrder, ItemDegrees(o.Remark, attr),
            fontPx, o.FontColor, justify, o.TextAlign, o.FontWeight, TextShadowForColor(o.FontColor));
    }

    /// <inheritdoc cref="RibbonInnerStyle"/>
    internal static string OverlayInnerStyle(DeviceTextOverlay o, DeviceAttribute? attr)
    {
        var (cw, ch, _) = CanvasGeometry(attr);
        var rot = RotatedBoxStyle(
            ItemDegrees(o.Remark, attr), o.FlipHorizontal, o.FlipVertical,
            cw * o.Width / 100, ch * o.Height / 100);
        var bg = string.Equals(o.BackgroundColor, "transparent", StringComparison.OrdinalIgnoreCase)
                 || string.IsNullOrWhiteSpace(o.BackgroundColor)
            ? "transparent"
            : o.BackgroundColor;

        return string.IsNullOrEmpty(rot)
            ? $"background-color: {bg};"
            : $"{rot} background-color: {bg};";
    }

    /// <summary>적은 글자를 그대로 쓰는 문구인가(아니면 고인 자료에서 끌어온다).</summary>
    internal static bool IsPlainText(DeviceTextOverlay o) =>
        string.IsNullOrWhiteSpace(o.SourceKind)
        || string.Equals(o.SourceKind, "TEXT", StringComparison.OrdinalIgnoreCase);

    internal static bool IsOverlayKind(DeviceTextOverlay o, string kind) =>
        string.Equals(o.SourceKind, kind, StringComparison.OrdinalIgnoreCase);

    internal static bool HasOverlayKind(IEnumerable<DeviceTextOverlay> overlays, string kind) =>
        overlays.Any(o => IsOverlayKind(o, kind));

    /// <summary>영정사진 장비에서는 영정사진 탭의 고인 이름·상주 연락처 사용 여부가 해당 오버레이 표출도 제어한다.</summary>
    internal static bool IsOverlayVisible(DeviceTextOverlay o, DeviceAttribute? attr, string? deviceType)
    {
        if (!string.Equals(deviceType, "FUNERAL_PORTRAIT", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IsOverlayKind(o, SourceDeceasedName))
        {
            return attr?.IsDeceasedNameVisible ?? true;
        }

        if (IsOverlayKind(o, SourceChiefMourner))
        {
            return attr?.IsFamilyContactVisible ?? false;
        }

        return true;
    }

    internal static bool ShouldShowFixedDeceasedName(DeviceAttribute? attr, IEnumerable<DeviceTextOverlay> overlays) =>
        (attr?.IsDeceasedNameVisible ?? true) && !HasOverlayKind(overlays, SourceDeceasedName);

    internal static bool ShouldShowFixedChiefMourner(DeviceAttribute? attr, IEnumerable<DeviceTextOverlay> overlays) =>
        (attr?.IsFamilyContactVisible ?? false) && !HasOverlayKind(overlays, SourceChiefMourner);

    /// <summary>상주 이름. 요약 칸이 비면 상주 표시가 달린 사람에서 찾는다.</summary>
    internal static string? ChiefMournerName(DeceasedDetail? dec)
    {
        if (dec is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(dec.ChiefMourner))
        {
            return dec.ChiefMourner;
        }

        return dec.Mourners?.FirstOrDefault(m => m.IsChief && !string.IsNullOrWhiteSpace(m.Name))?.Name;
    }

    /// <summary>플레이어 고정 층·오버레이와 한 글자도 다르지 않게 같은 표기를 만든다.</summary>
    internal static string DeceasedNameText(string name) => $"故 {name} 魂靈";

    /// <inheritdoc cref="DeceasedNameText"/>
    internal static string ChiefMournerText(string name) => $"상주 : {name}";

    /// <summary>문구에 실제로 찍히는 글자. 자료가 없으면 자리를 잡을 수 있게 견본 표기를 보인다.</summary>
    internal static string OverlayText(DeviceTextOverlay o, DeceasedDetail? deceased) =>
        (o.SourceKind ?? "TEXT").ToUpperInvariant() switch
        {
            SourceDeceasedName => string.IsNullOrWhiteSpace(deceased?.Name)
                ? DeceasedNameText("고인 성함")
                : DeceasedNameText(deceased!.Name),
            SourceChiefMourner => ChiefMournerName(deceased) is { Length: > 0 } n
                ? ChiefMournerText(n)
                : ChiefMournerText("상주"),
            _ => o.TextContent,
        };

    /// <summary>장식 이미지 주소. 줄에 실려 온 주소가 비면 매체 목록에서 찾는다.</summary>
    internal static string? RibbonImageUrl(DeviceRibbon ribbon, IReadOnlyList<MediaSource> decorations)
    {
        var raw = !string.IsNullOrWhiteSpace(ribbon.MediaSourceUrl)
            ? ribbon.MediaSourceUrl
            : ribbon.MediaSourceThumbnailUrl;

        if (string.IsNullOrWhiteSpace(raw))
        {
            var src = decorations.FirstOrDefault(m => string.Equals(m.Id, ribbon.MediaSourceId, StringComparison.Ordinal));
            raw = src?.Url ?? src?.ThumbnailUrl;
        }

        return string.IsNullOrWhiteSpace(raw) ? null : FileDownload.RelayUrl(raw);
    }

    internal static string TextShadowForColor(string? color) =>
        IsLightHexColor(color)
            ? "2px 2px 4px rgba(0, 0, 0, 0.8)"
            : "2px 2px 4px rgba(255, 255, 255, 0.8)";

    internal static bool IsLightHexColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return true;
        }

        var hex = color.Trim().TrimStart('#');
        if (hex.Length != 6
            || !int.TryParse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r)
            || !int.TryParse(hex[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g)
            || !int.TryParse(hex[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return true;
        }

        return (0.299 * r + 0.587 * g + 0.114 * b) / 255.0 > 0.5;
    }

    internal static int ParseRotation(string? remark)
    {
        if (string.IsNullOrWhiteSpace(remark))
        {
            return 0;
        }

        var m = RotationPattern.Match(remark);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var deg))
        {
            return 0;
        }

        return ((deg % 360) + 360) % 360;
    }

    // 관리 화면은 'VERTICAL' 만 보내므로 VERTICAL_LEFT 와 같게 본다 — VideoRotationDegrees 의 선례를 따른다.
    internal static int OrientationDegrees(string? orientation) =>
        (orientation ?? string.Empty).ToUpperInvariant() switch
        {
            "VERTICAL" or "VERTICAL_LEFT" => 270,
            "VERTICAL_RIGHT" => 90,
            "INVERTED" => 180,
            _ => 0,
        };

    internal static int VideoRotationDegrees(string? displayOrientation, string? videoOrientation)
    {
        var isPortrait = string.Equals(displayOrientation, "PORTRAIT", StringComparison.OrdinalIgnoreCase);
        var v = (videoOrientation ?? string.Empty).ToUpperInvariant();

        if (isPortrait)
        {
            return v switch
            {
                "HORIZONTAL" => 270,
                "VERTICAL_RIGHT" => 180,
                "INVERTED" => 90,
                _ => 0,
            };
        }

        return v switch
        {
            "VERTICAL" or "VERTICAL_LEFT" => 90,
            "VERTICAL_RIGHT" => 270,
            "INVERTED" => 180,
            _ => 0,
        };
    }

    internal static string FormatKoreanDate(DateTime? utc)
    {
        if (utc is null)
        {
            return "-";
        }

        var kst = AppTime.ToKorea(utc.Value);
        return $"{kst.Year}년 {kst.Month:D2}월 {kst.Day:D2}일";
    }

    internal static string CurrentClockDate()
    {
        var kst = AppTime.ToKorea(AppTime.UtcNow);
        return $"{kst.Year}년 {kst.Month:D2}월 {kst.Day:D2}일 ({KoreanWeekdays[(int)kst.DayOfWeek]})";
    }

    internal static string CurrentClockTime() =>
        AppTime.ToKorea(AppTime.UtcNow).ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>
    /// 입구 안내판의 줄별 카드 수 — 플레이어 entrance_grid_layout.dart 의 entranceRowCounts 와 같은 셈.
    /// 가로 판은 줄 r 개에 r+2 장까지, 세로 판은 열 c 개에 2c+1 줄까지 싣고 남는 자리는 아랫줄이 덜 갖는다.
    /// </summary>
    internal static IReadOnlyList<int> EntranceRowCounts(int count, bool portrait)
    {
        if (count <= 0) return [];
        int rows;
        if (portrait)
        {
            var cols = 1;
            while (cols * (2 * cols + 1) < count) cols++;
            rows = (count + cols - 1) / cols;
        }
        else
        {
            rows = 1;
            while (rows * (rows + 2) < count) rows++;
        }
        var b = count / rows;
        var extra = count % rows;
        return Enumerable.Range(0, rows).Select(i => b + (i < extra ? 1 : 0)).ToArray();
    }

    /// <summary>입구 안내 카드 배율 — 플레이어 entranceCardScale 과 같다(600×430 칸이 1).</summary>
    internal static double EntranceCardScale(double width, double height, IReadOnlyList<int> rowCounts, double gap)
    {
        if (rowCounts.Count == 0 || width <= 0 || height <= 0) return 1.0;
        var maxCols = rowCounts.Max();
        var cellW = (width - gap * (maxCols - 1)) / maxCols;
        var cellH = (height - gap * (rowCounts.Count - 1)) / rowCounts.Count;
        return Math.Clamp(Math.Min(cellW / 600, cellH / 430), 0.45, 2.0);
    }

    internal static string FormatMourners(DeceasedDetail? dec)
    {
        if (dec is null)
        {
            return "-";
        }

        if (dec.Mourners is { Count: > 0 })
        {
            var grouped = dec.Mourners
                .Where(m => !string.IsNullOrWhiteSpace(m.Name))
                .GroupBy(m => string.IsNullOrWhiteSpace(m.RelationName) ? m.Relation : m.RelationName!)
                .Select(g => $"{g.Key}: {string.Join(", ", g.Select(m => m.IsChief ? $"[상주] {m.Name}" : m.Name))}")
                .ToList();

            if (grouped.Count > 0)
            {
                return string.Join("\n", grouped);
            }
        }

        return string.IsNullOrWhiteSpace(dec.ChiefMourner) ? "-" : dec.ChiefMourner;
    }

    internal static string GenderLabel(string? gender) =>
        string.Equals(gender, "MALE", StringComparison.OrdinalIgnoreCase)
        || string.Equals(gender, "M", StringComparison.OrdinalIgnoreCase)
            ? "남"
            : "여";

    internal static string EntranceLocationTitle(Device device)
    {
        if (!string.IsNullOrWhiteSpace(device.FloorShortName))
        {
            return device.FloorShortName;
        }

        return string.IsNullOrWhiteSpace(device.BuildingShortName) ? device.Name : device.BuildingShortName;
    }
}
