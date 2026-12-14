using DevExpress.Blazor;
using DevExpress.Export;
using DevExpress.Export.Xl;
using Microsoft.JSInterop;

namespace JSini.Web.Components.Data;

// 엑셀 내려받기. DevExpress 가 만든 xlsx 를 메모리에서 받아 칸 너비를 화면에서 잰 값으로 맞추고,
// 그림 칸(ExportImageColumn)에 그림을 얹은 뒤 브라우저로 넘긴다.
public partial class CommGrd<TItem>
{
    /// <summary>한 번에 넘겨받는 그림 수. 그림 묶음이 회로의 수신 한도(4MB)를 넘지 않게 자른다.</summary>
    private const int ImageBatch = 20;

    /// <summary>한 파일에 담는 그림의 상한. 넘는 줄은 그림 없이 나간다.</summary>
    private const int MaxImages = 1000;

    /// <summary>그림이 앉을 자리의 높이 상한(px). 세로로 긴 그림이 줄 하나를 화면만 하게 키우지 않게 한다.</summary>
    private const int ImageMaxHeight = 160;

    /// <summary>그림 칸의 너비를 모를 때(px).</summary>
    private const int DefaultImageWidth = 120;

    /// <summary>그림과 칸 테두리 사이(px).</summary>
    private const int ImagePad = 4;

    private IJSObjectReference? _exportJs;

    /// <summary>지금 보이는 그대로(정렬·필터가 걸린 상태) 내린다.</summary>
    private async Task ExportAsync()
    {
        if (_grid is null)
        {
            return;
        }

        try
        {
            _exportJs ??= await Js.InvokeAsync<IJSObjectReference>(
                "import", "./_content/JSini.Web.Components/js/grid-export.js");

            var measured = await _exportJs.InvokeAsync<double[]?>("measure", _root);
            var columns = ExportColumns();
            var widths = ExportWidths(columns, measured);
            var images = await LoadExportImagesAsync(columns, widths);

            var bytes = await BuildXlsxAsync(columns, widths, images);
            using var stream = new MemoryStream(bytes);
            using var streamRef = new DotNetStreamReference(stream);
            await _exportJs.InvokeVoidAsync("save", $"{ExportName}.xlsx", streamRef);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // 덧붙이는 길에서 막히면 DevExpress 가 만든 그대로라도 내린다 — 아무것도 안 받는 것보다 낫다.
            await _grid.ExportToXlsxAsync($"{ExportName}.xlsx", new GridXlExportOptions { ExportSelectedRowsOnly = false });
        }
    }

    /// <summary>
    /// 엑셀로 나가는 칸. DevExpress 는 FieldName 이 없는 칸(템플릿만 있는 칸)을 시트에서 통째로 뺀다 —
    /// 그래서 그림 칸에도 FieldName 이 있어야 한다(값은 비워 내보낸다).
    /// </summary>
    internal IReadOnlyList<ExportColumn> ExportColumns()
    {
        var list = new List<ExportColumn>();
        if (_grid is null)
        {
            return list;
        }

        var visible = _grid.GetVisibleColumns();
        for (var i = 0; i < visible.Count; i++)
        {
            if (visible[i] is IGridDataColumn { ExportEnabled: true } column && !string.IsNullOrEmpty(column.FieldName))
            {
                list.Add(new(column, i));
            }
        }

        return list;
    }

    /// <summary>
    /// 칸(FieldName)마다 너비(px). 화면에서 잰 머리 칸 너비가 먼저고, 못 쟀으면(카드로 펴진 휴대폰) 칸에 적힌 Width 를 쓴다.
    /// 시트의 칸 차례로 맞추지 않는다 — 시트에서 빠지는 칸이 있어 차례가 어긋난다.
    /// </summary>
    internal static Dictionary<string, int> ExportWidths(IReadOnlyList<ExportColumn> columns, IReadOnlyList<double>? measured)
    {
        var widths = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (column, at) in columns)
        {
            int? px = measured is not null && at < measured.Count && measured[at] >= 8
                ? (int)Math.Round(measured[at])
                : PixelsOf(column.Width) ?? (column.MinWidth > 0 ? column.MinWidth : null);

            if (px is int value)
            {
                widths.TryAdd(column.FieldName, value);
            }
        }

        return widths;
    }

    /// <summary>「142」·「142px」만 읽는다. %·auto 는 화면 폭을 알아야 셈할 수 있어 비워 둔다.</summary>
    internal static int? PixelsOf(string? width)
    {
        var text = width?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^2].Trim();
        }

        return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var px) && px > 0
            ? (int)Math.Round(px)
            : null;
    }

    /// <summary>그림 칸의 FieldName. 그림 칸이 없거나 시트로 안 나가는 칸이면 null.</summary>
    private string? ImageField(IReadOnlyList<ExportColumn> columns)
    {
        if (string.IsNullOrEmpty(ExportImageColumn) || ExportImageUrl is null)
        {
            return null;
        }

        return columns.FirstOrDefault(c => c.Column.Name == ExportImageColumn)?.Column.FieldName;
    }

    /// <summary>줄마다 그림을 브라우저에서 받아 둔다. 시트를 쓰는 동안(CustomizeCell)은 기다릴 수 없어서 먼저 다 받는다.</summary>
    private async Task<Dictionary<string, XlsxImage>> LoadExportImagesAsync(IReadOnlyList<ExportColumn> columns, IReadOnlyDictionary<string, int> widths)
    {
        var images = new Dictionary<string, XlsxImage>(StringComparer.Ordinal);
        var field = ImageField(columns);
        if (field is null || _exportJs is null || Data is not IEnumerable<TItem> items)
        {
            return images;
        }

        var urls = items
            .Select(item => ExportImageUrl!(item))
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => url!)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxImages)
            .ToList();

        var boxWidth = Math.Max(16, widths.GetValueOrDefault(field, DefaultImageWidth) - ImagePad * 2);
        for (var start = 0; start < urls.Count; start += ImageBatch)
        {
            var batch = urls.GetRange(start, Math.Min(ImageBatch, urls.Count - start));
            var loaded = await _exportJs.InvokeAsync<XlsxImage?[]>("images", batch, boxWidth, ImageMaxHeight);
            for (var i = 0; i < batch.Count && i < loaded.Length; i++)
            {
                if (loaded[i] is { Data.Length: > 0, Width: > 0, Height: > 0 } image)
                {
                    images[batch[i]] = image;
                }
            }
        }

        return images;
    }

    /// <summary>DevExpress 로 시트를 만들고 너비·그림을 덧붙인 xlsx 바이트.</summary>
    internal async Task<byte[]> BuildXlsxAsync(IReadOnlyList<ExportColumn> columns, IReadOnlyDictionary<string, int> widths, IReadOnlyDictionary<string, XlsxImage> images)
    {
        var imageField = images.Count > 0 ? ImageField(columns) : null;
        var pictures = new List<XlsxPicture>();
        IXlSheet? sheet = null;

        using var raw = new MemoryStream();
        await _grid!.ExportToXlsxAsync(raw, new GridXlExportOptions
        {
            ExportSelectedRowsOnly = false,
            CustomizeSheet = e => sheet = e.Sheet,
            CustomizeColumn = e =>
            {
                if (e.FieldName is { Length: > 0 } name && widths.TryGetValue(name, out var px))
                {
                    e.Column.WidthInPixels = px;
                }
            },
            CustomizeCell = e =>
            {
                if (imageField is null
                    || sheet is null
                    || e.AreaType != SheetAreaType.DataArea
                    || e.ColumnFieldName != imageField
                    || e.DataItem is not TItem item)
                {
                    return;
                }

                // 템플릿 칸은 값이 없거나 엉뚱한 값이다 — 그림 칸의 글자는 비운다.
                e.Value = null;
                e.Handled = true;

                if (ExportImageUrl!(item) is { Length: > 0 } url && images.TryGetValue(url, out var image))
                {
                    // 지금 쓰고 있는 칸의 자리다(0 부터, 머리 줄 포함).
                    pictures.Add(new(sheet.CurrentRowIndex, sheet.CurrentColumnIndex, image));
                }
            },
        });

        var bytes = raw.ToArray();
        if (pictures.Count == 0)
        {
            return bytes;
        }

        return XlsxPictures.Add(bytes, pictures, widths.GetValueOrDefault(imageField!, DefaultImageWidth), ImagePad);
    }

    /// <summary>시트로 나가는 칸 하나와 그 칸의 보이는 차례(머리 칸을 잰 배열의 자리).</summary>
    internal sealed record ExportColumn(IGridDataColumn Column, int VisibleIndex);
}
