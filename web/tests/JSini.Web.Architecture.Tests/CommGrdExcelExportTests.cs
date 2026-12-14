using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DevExpress.Blazor;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 공통 그리드의 엑셀 — 그림 칸에 그림이 앉고, 칸 너비가 화면의 너비를 따른다.
/// 빠져도 오류 없이 「그림 없는 엑셀」이 나가므로 실제로 만들어 xlsx 속을 연다.
/// </summary>
public sealed partial class CommGrdExcelExportTests
{
    public sealed class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Pic { get; set; }
    }

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";

    private static readonly Row[] Rows =
    [
        new() { Id = 1, Name = "가", Pic = "/p/1" },
        new() { Id = 2, Name = "나" },
        new() { Id = 3, Name = "다", Pic = "/p/1" },
    ];

    // 머리 칸을 잰 값 — 체크 칸 · 그림 · 이름 · 번호 · 관리 칸 차례(보이는 칸 그대로).
    private static readonly double[] Measured = [40, 150, 300, 90, 48];

    [Fact]
    public async Task 그림_칸에_그림이_앉고_그_줄이_그림_높이로_커진다()
    {
        var (sheet, drawing) = await ExportAsync(image: new XlsxImage([1, 2, 3], 134, 75));

        var anchors = drawing!.Root!.Elements(Xdr + "oneCellAnchor").ToList();
        Assert.Equal(2, anchors.Count);
        Assert.All(anchors, a => Assert.Equal("0", a.Element(Xdr + "from")!.Element(Xdr + "col")!.Value));
        Assert.Equal(["1", "3"], anchors.Select(a => a.Element(Xdr + "from")!.Element(Xdr + "row")!.Value));

        var rows = sheet.Root!.Element(Main + "sheetData")!.Elements(Main + "row").ToList();
        Assert.Equal("62.25", (string?)rows[1].Attribute("ht"));       // (75 + 4×2)px × 0.75
        Assert.Null(rows[2].Attribute("ht"));                         // 그림 없는 줄은 그대로
        Assert.Equal("62.25", (string?)rows[3].Attribute("ht"));

        // 그림 칸에 글자(주소)가 따라 나가지 않는다.
        Assert.All(rows.Skip(1), r => Assert.Null(r.Elements(Main + "c").First().Element(Main + "v")));
        Assert.NotNull(sheet.Root!.Element(Main + "drawing"));
    }

    [Fact]
    public async Task 칸_너비가_화면에서_잰_너비를_따르고_관리_칸은_안_나간다()
    {
        var (sheet, _) = await ExportAsync(image: null);

        var widths = sheet.Root!.Element(Main + "cols")!.Elements(Main + "col")
            .Select(c => double.Parse((string)c.Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();

        // 그림 · 이름 · 번호 셋만 나간다 — 체크·관리 칸은 빠진다. 엑셀 너비는 글자 수(px ÷ 7)다.
        Assert.Equal(3, widths.Count);
        Assert.Equal(150 / 7.0, widths[0], 1);
        Assert.Equal(300 / 7.0, widths[1], 1);
        Assert.Equal(90 / 7.0, widths[2], 1);
    }

    [Theory]
    [InlineData("142", 142)]
    [InlineData("142px", 142)]
    [InlineData(" 80 ", 80)]
    [InlineData("20%", null)]
    [InlineData(null, null)]
    public void 칸에_적힌_너비는_px_만_읽는다(string? width, int? expected) =>
        Assert.Equal(expected, CommGrd<Row>.PixelsOf(width));

    [Theory]
    [InlineData("Shared/MediaSourceList.razor")]
    [InlineData("Pages/BuildingList.razor")]
    [InlineData("Pages/DeceasedList.razor")]
    [InlineData("Pages/DeceasedSearch.razor")]
    [InlineData("Pages/RoomHistoryList.razor")]
    [InlineData("Pages/FloorList.razor")]
    public void 썸네일_칸이_있는_표는_엑셀에_그림을_담는다(string file)
    {
        var razor = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", file));

        Assert.Contains("ExportImageUrl=", razor);

        // 그림 칸에 FieldName 이 없으면 DevExpress 가 그 칸을 시트에서 통째로 뺀다 — 그림이 앉을 칸이 없다.
        var column = ThumbColumn().Match(razor);
        Assert.True(column.Success, "Name 을 단 썸네일 칸이 없습니다.");
        Assert.Contains("FieldName=", column.Value);
        Assert.Contains("UnboundType=", column.Value);
    }

    [GeneratedRegex("<DxGridDataColumn Name=\"(?:thumb|@ThumbColumnName|deceased-thumb)\"[^>]*>")]
    private static partial Regex ThumbColumn();

    private static async Task<(XDocument Sheet, XDocument? Drawing)> ExportAsync(XlsxImage? image)
    {
        await using var provider = Services();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        CommGrd<Row>? grid = null;
        RenderFragment body = b =>
        {
            b.OpenComponent<CommGrd<Row>>(0);
            b.AddAttribute(1, nameof(CommGrd<Row>.Data), Rows);
            b.AddAttribute(2, nameof(CommGrd<Row>.ExportImageColumn), "thumb");
            b.AddAttribute(3, nameof(CommGrd<Row>.ExportImageUrl), (Func<Row, string?>)(r => r.Pic));
            b.AddAttribute(4, nameof(CommGrd<Row>.Columns), (RenderFragment)(c =>
            {
                c.OpenComponent<DxGridDataColumn>(0);
                c.AddAttribute(1, nameof(DxGridDataColumn.Name), "thumb");
                c.AddAttribute(2, nameof(DxGridDataColumn.FieldName), "thumb");
                c.AddAttribute(3, nameof(DxGridDataColumn.UnboundType), GridUnboundColumnType.String);
                c.AddAttribute(4, nameof(DxGridDataColumn.Caption), "그림");
                c.AddAttribute(5, nameof(DxGridDataColumn.Width), "142");
                c.CloseComponent();
                c.OpenComponent<DxGridDataColumn>(6);
                c.AddAttribute(7, nameof(DxGridDataColumn.FieldName), nameof(Row.Name));
                c.CloseComponent();
                c.OpenComponent<DxGridDataColumn>(8);
                c.AddAttribute(9, nameof(DxGridDataColumn.FieldName), nameof(Row.Id));
                c.CloseComponent();
            }));
            b.AddAttribute(5, nameof(CommGrd<Row>.RowActions), (RenderFragment<Row>)(_ => a =>
            {
                a.OpenComponent<DxButton>(0);
                a.AddAttribute(1, nameof(DxButton.Text), "처리");
                a.CloseComponent();
            }));
            b.AddComponentReferenceCapture(6, o => grid = (CommGrd<Row>)o);
            b.CloseComponent();
        };

        var bytes = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<Host>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Host.Body)] = body }));
            await root.QuiescenceTask;

            var columns = grid!.ExportColumns();
            var widths = CommGrd<Row>.ExportWidths(columns, Measured);
            var images = image is null
                ? new Dictionary<string, XlsxImage>()
                : new Dictionary<string, XlsxImage> { ["/p/1"] = image };
            return await grid.BuildXlsxAsync(columns, widths, images);
        });

        using var zip = new ZipArchive(new MemoryStream(bytes));
        var sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var drawingEntry = zip.GetEntry("xl/drawings/drawing1.xml");
        return (sheet, drawingEntry is null ? null : XDocument.Load(drawingEntry.Open()));
    }

    public sealed class Host : ComponentBase
    {
        [Parameter] public RenderFragment? Body { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Body);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext>(new AllowAll());
        services.AddSingleton<ThemeSize>();
        services.AddSingleton<ScreenState>();
        services.AddSingleton<PageTransition>();
        services.AddSingleton<Toasts>();
        services.AddSingleton<ImagePreview>();
        return services.BuildServiceProvider();
    }

    private sealed class AllowAll : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => true;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/building/background");
    }
}
