using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace JSini.Web.Components.Data;

/// <summary>브라우저가 칸 크기에 맞춰 줄여 보낸 그림 한 장. 너비·높이는 엑셀에 앉힐 크기(px)이고 바이트는 그보다 촘촘할 수 있다.</summary>
public sealed record XlsxImage(byte[] Data, int Width, int Height);

/// <summary>시트의 한 칸(0 부터 센 줄·칸)에 앉힐 그림.</summary>
public sealed record XlsxPicture(int Row, int Column, XlsxImage Image);

/// <summary>
/// 다 만든 xlsx 에 그림을 얹고 그림이 앉은 줄을 그림 높이로 키운다.
/// DevExpress 의 그림 넣기(IXlPicture)는 DXImage 를 거쳐야 하는데 리눅스 컨테이너에는 그 그리기 엔진이 없어서,
/// 그림 부분(drawing)은 OOXML 을 직접 쓴다.
/// </summary>
public static class XlsxPictures
{
    private const int EmuPerPixel = 9525;

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    private const string DrawingType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing";
    private const string ImageType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image";

    /// <summary>
    /// 그림을 얹은 새 바이트. 시트에 이미 그림판(drawing)이 있으면 손대지 않고 그대로 돌려준다 — 섞으면 깨진 파일이 된다.
    /// </summary>
    /// <param name="xlsx">DevExpress 가 만든 파일.</param>
    /// <param name="pictures">앉힐 그림들.</param>
    /// <param name="columnWidth">그림 칸의 너비(px). 그림을 가로 가운데에 세우는 데 쓴다.</param>
    /// <param name="pad">그림 위아래에 남길 여백(px).</param>
    public static byte[] Add(byte[] xlsx, IReadOnlyList<XlsxPicture> pictures, int columnWidth, int pad)
    {
        if (pictures.Count == 0)
        {
            return xlsx;
        }

        using var stream = new MemoryStream();
        stream.Write(xlsx);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var sheetPath = FirstSheetPath(zip);
            if (sheetPath is null)
            {
                return xlsx;
            }

            var sheet = Load(zip, sheetPath);
            var root = sheet.Root!;
            if (root.Element(Main + "drawing") is not null)
            {
                return xlsx;
            }

            var sheetRelsPath = RelsPathOf(sheetPath);
            var sheetRels = zip.GetEntry(sheetRelsPath) is null
                ? new XDocument(new XElement(Pkg + "Relationships"))
                : Load(zip, sheetRelsPath);

            var drawingNo = 1;
            while (zip.GetEntry($"xl/drawings/drawing{drawingNo}.xml") is not null)
            {
                drawingNo++;
            }

            var drawingPath = $"xl/drawings/drawing{drawingNo}.xml";
            var drawing = new XElement(Xdr + "wsDr",
                new XAttribute(XNamespace.Xmlns + "xdr", Xdr),
                new XAttribute(XNamespace.Xmlns + "a", A));
            var drawingRels = new XElement(Pkg + "Relationships");

            // 같은 그림(같은 주소)은 한 번만 싣는다.
            var media = new Dictionary<XlsxImage, string>(ReferenceEqualityComparer.Instance);
            var mediaNo = 1;
            var rowHeights = new Dictionary<int, int>();
            var id = 1;

            foreach (var picture in pictures)
            {
                var image = picture.Image;
                if (!media.TryGetValue(image, out var relId))
                {
                    string name;
                    do
                    {
                        name = $"xl/media/jsini-image{mediaNo++}.jpeg";
                    }
                    while (zip.GetEntry(name) is not null);

                    var entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
                    using (var output = entry.Open())
                    {
                        output.Write(image.Data);
                    }

                    relId = $"rId{media.Count + 1}";
                    drawingRels.Add(new XElement(Pkg + "Relationship",
                        new XAttribute("Id", relId),
                        new XAttribute("Type", ImageType),
                        new XAttribute("Target", $"../media/{Path.GetFileName(name)}")));
                    media[image] = relId;
                }

                var offsetX = Math.Max(0, (columnWidth - image.Width) / 2);
                drawing.Add(Anchor(picture, offsetX, pad, relId, id++));

                var needed = image.Height + pad * 2;
                rowHeights[picture.Row] = Math.Max(needed, rowHeights.GetValueOrDefault(picture.Row));
            }

            Save(zip, drawingPath, new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), drawing));
            Save(zip, RelsPathOf(drawingPath), new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), drawingRels));

            var sheetRelId = NextRelId(sheetRels.Root!);
            sheetRels.Root!.Add(new XElement(Pkg + "Relationship",
                new XAttribute("Id", sheetRelId),
                new XAttribute("Type", DrawingType),
                new XAttribute("Target", $"../drawings/drawing{drawingNo}.xml")));
            Save(zip, sheetRelsPath, sheetRels);

            SetRowHeights(root, rowHeights);
            InsertDrawing(root, sheetRelId);
            Save(zip, sheetPath, sheet);

            AddContentTypes(zip, drawingPath);
        }

        return stream.ToArray();
    }

    private static XElement Anchor(XlsxPicture picture, int offsetX, int offsetY, string relId, int id) =>
        new(Xdr + "oneCellAnchor",
            new XElement(Xdr + "from",
                new XElement(Xdr + "col", picture.Column),
                new XElement(Xdr + "colOff", (long)offsetX * EmuPerPixel),
                new XElement(Xdr + "row", picture.Row),
                new XElement(Xdr + "rowOff", (long)offsetY * EmuPerPixel)),
            new XElement(Xdr + "ext",
                new XAttribute("cx", (long)picture.Image.Width * EmuPerPixel),
                new XAttribute("cy", (long)picture.Image.Height * EmuPerPixel)),
            new XElement(Xdr + "pic",
                new XElement(Xdr + "nvPicPr",
                    new XElement(Xdr + "cNvPr", new XAttribute("id", id + 1), new XAttribute("name", $"그림 {id}")),
                    new XElement(Xdr + "cNvPicPr", new XElement(A + "picLocks", new XAttribute("noChangeAspect", 1)))),
                new XElement(Xdr + "blipFill",
                    new XElement(A + "blip", new XAttribute(XNamespace.Xmlns + "r", Rel), new XAttribute(Rel + "embed", relId)),
                    new XElement(A + "stretch", new XElement(A + "fillRect"))),
                new XElement(Xdr + "spPr",
                    new XElement(A + "xfrm",
                        new XElement(A + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                        new XElement(A + "ext",
                            new XAttribute("cx", (long)picture.Image.Width * EmuPerPixel),
                            new XAttribute("cy", (long)picture.Image.Height * EmuPerPixel))),
                    new XElement(A + "prstGeom", new XAttribute("prst", "rect"), new XElement(A + "avLst")))),
            new XElement(Xdr + "clientData"));

    /// <summary>그림이 앉은 줄을 그림 높이만큼 키운다. 원래 더 높은 줄은 그대로 둔다.</summary>
    private static void SetRowHeights(XElement worksheet, IReadOnlyDictionary<int, int> heights)
    {
        var data = worksheet.Element(Main + "sheetData");
        if (data is null)
        {
            return;
        }

        foreach (var row in data.Elements(Main + "row"))
        {
            if (!int.TryParse((string?)row.Attribute("r"), out var r) || !heights.TryGetValue(r - 1, out var px))
            {
                continue;
            }

            var points = px * 0.75;
            if (double.TryParse((string?)row.Attribute("ht"), NumberStyles.Float, CultureInfo.InvariantCulture, out var current) && current >= points)
            {
                continue;
            }

            row.SetAttributeValue("ht", points.ToString("0.##", CultureInfo.InvariantCulture));
            row.SetAttributeValue("customHeight", "1");
        }
    }

    /// <summary>&lt;drawing&gt; 은 시트 안에서 자리가 정해져 있다(뒤에 와야 하는 것들보다 앞).</summary>
    private static void InsertDrawing(XElement worksheet, string relId)
    {
        var element = new XElement(Main + "drawing", new XAttribute(XNamespace.Xmlns + "r", Rel), new XAttribute(Rel + "id", relId));
        string[] after = ["legacyDrawing", "legacyDrawingHF", "drawingHF", "picture", "oleObjects", "controls", "webPublishItems", "tableParts", "extLst"];
        var before = worksheet.Elements().FirstOrDefault(e => e.Name.Namespace == Main && after.Contains(e.Name.LocalName));
        if (before is null)
        {
            worksheet.Add(element);
        }
        else
        {
            before.AddBeforeSelf(element);
        }
    }

    private static void AddContentTypes(ZipArchive zip, string drawingPath)
    {
        var doc = Load(zip, "[Content_Types].xml");
        var root = doc.Root!;
        if (!root.Elements(Types + "Default").Any(e => string.Equals((string?)e.Attribute("Extension"), "jpeg", StringComparison.OrdinalIgnoreCase)))
        {
            root.AddFirst(new XElement(Types + "Default",
                new XAttribute("Extension", "jpeg"),
                new XAttribute("ContentType", "image/jpeg")));
        }

        root.Add(new XElement(Types + "Override",
            new XAttribute("PartName", "/" + drawingPath),
            new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.drawing+xml")));
        Save(zip, "[Content_Types].xml", doc);
    }

    /// <summary>통에서 첫 시트의 경로. 이름(sheet1.xml)을 짐작하지 않고 workbook 의 관계를 따라간다.</summary>
    private static string? FirstSheetPath(ZipArchive zip)
    {
        if (zip.GetEntry("xl/workbook.xml") is null || zip.GetEntry("xl/_rels/workbook.xml.rels") is null)
        {
            return null;
        }

        var workbook = Load(zip, "xl/workbook.xml");
        var first = workbook.Root?.Element(Main + "sheets")?.Elements(Main + "sheet").FirstOrDefault();
        var relId = (string?)first?.Attribute(Rel + "id");
        if (relId is null)
        {
            return null;
        }

        var rels = Load(zip, "xl/_rels/workbook.xml.rels");
        var target = rels.Root?.Elements(Pkg + "Relationship")
            .FirstOrDefault(e => (string?)e.Attribute("Id") == relId)?
            .Attribute("Target")?.Value;
        if (target is null)
        {
            return null;
        }

        var path = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
        return zip.GetEntry(path) is null ? null : path;
    }

    private static string RelsPathOf(string partPath)
    {
        var dir = Path.GetDirectoryName(partPath)!.Replace('\\', '/');
        return $"{dir}/_rels/{Path.GetFileName(partPath)}.rels";
    }

    private static string NextRelId(XElement relationships)
    {
        var used = relationships.Elements(Pkg + "Relationship")
            .Select(e => (string?)e.Attribute("Id"))
            .ToHashSet(StringComparer.Ordinal);
        var n = used.Count + 1;
        while (used.Contains($"rId{n}"))
        {
            n++;
        }

        return $"rId{n}";
    }

    private static XDocument Load(ZipArchive zip, string path)
    {
        using var input = zip.GetEntry(path)!.Open();
        return XDocument.Load(input);
    }

    private static void Save(ZipArchive zip, string path, XDocument doc)
    {
        zip.GetEntry(path)?.Delete();
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var output = entry.Open();
        doc.Save(output, SaveOptions.DisableFormatting);
    }
}
