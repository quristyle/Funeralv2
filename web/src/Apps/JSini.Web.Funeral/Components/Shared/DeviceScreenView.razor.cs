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
    private static readonly Regex RotationPattern = new(
        @"(?:^|\s)rotation:(\d+)",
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
        var flip = (flipHorizontal, flipVertical) switch
        {
            (true, true) => "scale(-1, -1)",
            (true, false) => "scaleX(-1)",
            (false, true) => "scaleY(-1)",
            _ => string.Empty,
        };
        var rotate = deg == 0 ? string.Empty : $"rotate({deg}deg)";

        if (flip.Length == 0 && rotate.Length == 0)
        {
            return string.Empty;
        }

        return $"transform: {string.Join(' ', new[] { flip, rotate }.Where(p => p.Length > 0))};";
    }

    internal static string MemorialImageStyle(DeviceAttribute? attr)
    {
        var fit = attr?.IsMemorialPhotoKeepAspectRatio == true ? "contain" : "fill";
        var hPos = (attr?.PhotoHorizontalAlignment ?? "CENTER").ToUpperInvariant() switch
        {
            "LEFT" => "left",
            "RIGHT" => "right",
            _ => "center",
        };
        var vPos = (attr?.PhotoVerticalAlignment ?? "TOP").ToUpperInvariant() switch
        {
            "CENTER" => "center",
            "BOTTOM" => "bottom",
            _ => "top",
        };
        var transform = TransformStyle(
            OrientationDegrees(attr?.PortraitOrientation),
            attr?.PortraitFlipHorizontal ?? false,
            attr?.PortraitFlipVertical ?? false);

        return $"object-fit: {fit}; object-position: {hPos} {vPos};{(transform.Length == 0 ? string.Empty : " " + transform)}";
    }

    internal static string MultimediaImageStyle(DeviceAttribute? attr) =>
        attr?.IsMemorialPhotoKeepAspectRatio == false ? "object-fit: fill;" : "object-fit: contain;";

    internal static string BackgroundImageStyle(DeviceAttribute? attr) =>
        TransformStyle(
            OrientationDegrees(attr?.BackgroundOrientation),
            attr?.BackgroundFlipHorizontal ?? false,
            attr?.BackgroundFlipVertical ?? false);

    internal static string VideoLayerStyle(DeviceAttribute? attr) =>
        TransformStyle(
            VideoRotationDegrees(attr?.DisplayOrientation, attr?.VideoOrientation),
            attr?.VideoFlipHorizontal ?? false,
            attr?.VideoFlipVertical ?? false);

    internal static string RibbonItemStyle(DeviceRibbon r, DeviceAttribute? attr)
    {
        var itemDeg = ParseRotation(r.Remark);
        var deviceDeg = OrientationDegrees(attr?.PortraitOrientation);
        var finalDeg = (itemDeg + deviceDeg) % 360;

        return string.Format(
            CultureInfo.InvariantCulture,
            "left: {0}%; top: {1}%; width: {2}%; height: {3}%; z-index: {4}; --fn-item-rot: {5}deg;",
            r.PositionLeft, r.PositionTop, r.Width, r.Height, 20 + r.SortOrder, finalDeg);
    }

    internal static string OverlayItemStyle(DeviceTextOverlay o, DeviceAttribute? attr)
    {
        var itemDeg = ParseRotation(o.Remark);
        var deviceDeg = OrientationDegrees(attr?.PortraitOrientation);
        var finalDeg = (itemDeg + deviceDeg) % 360;
        var fontPx = Math.Max(8, CanvasGeometry(attr).Width * (o.FontSize / 100.0));
        var justify = (o.TextAlign ?? "center").ToLowerInvariant() switch
        {
            "left" => "flex-start",
            "right" => "flex-end",
            _ => "center",
        };
        var bg = string.Equals(o.BackgroundColor, "transparent", StringComparison.OrdinalIgnoreCase)
            ? "transparent"
            : o.BackgroundColor;

        return string.Format(
            CultureInfo.InvariantCulture,
            "left: {0}%; top: {1}%; width: {2}%; height: {3}%; z-index: {4}; --fn-item-rot: {5}deg; font-size: {6:0.##}px; color: {7}; background-color: {8}; justify-content: {9}; text-align: {10}; font-weight: {11}; text-shadow: {12};",
            o.PositionLeft, o.PositionTop, o.Width, o.Height, 40 + o.SortOrder, finalDeg,
            fontPx, o.FontColor, bg, justify, o.TextAlign, o.FontWeight, TextShadowForColor(o.FontColor));
    }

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
