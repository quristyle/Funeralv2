using System.Text.RegularExpressions;
using DevExpress.Blazor;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// /funeral/building/floor 화면 오른쪽 소속 호실 그리드에서
/// 1) 호실 칸 마우스 호버 시 건물·층·연결 장비 목록 툴팁이 표시되는지,
/// 2) 고인 영정사진 썸네일 컬럼이 배치되고 중계 경로·미리보기 규칙을 지키는지 검증한다.
/// </summary>
public sealed class FloorListRoomTooltipAndThumbnailTests
{
    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string FloorListRazorPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "FloorList.razor");

    private static string FloorListCodeBehindPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "Components", "Pages", "FloorList.razor.cs");

    private static string FuneralCssPath => Path.Combine(
        SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css");

    [Fact]
    public void 소속호실_그리드에_고인_썸네일_컬럼과_호실_호버_툴팁이_연결되어_있다()
    {
        var razor = RazorSource.Read(FloorListRazorPath);

        var panes = Regex.Matches(razor, @"<DxSplitterPane\b[\s\S]*?</DxSplitterPane>");
        Assert.Equal(2, panes.Count);

        var rightPane = panes[1].Value;
        Assert.Matches(@"<CommGrd\b[^>]*CssClass=""fn-thumb-grid""", rightPane);

        var columnsMatch = Regex.Match(rightPane, @"<Columns>([\s\S]*?)</Columns>");
        Assert.True(columnsMatch.Success, "FloorList.razor 오른쪽 소속 호실 그리드에 Columns 블록이 없습니다.");

        var columns = Regex.Matches(
            columnsMatch.Groups[1].Value,
            @"<DxGridDataColumn\b[^>]*/>|<DxGridDataColumn\b[^>]*>[\s\S]*?</DxGridDataColumn>");
        Assert.True(columns.Count >= 2, "소속 호실 그리드 컬럼이 충분하지 않습니다.");

        // 첫 번째 컬럼은 고인 컬럼(고인 영정사진 썸네일 + 성함)
        var thumbColumn = columns[0].Value;
        Assert.Contains("Caption=\"고인\"", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("Name=\"deceased-thumb\"", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("ThumbnailUrlOf(status)", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("DeceasedNameOf(status)", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("fn-thumb--portrait", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("fn-thumb-name", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("OpenPortraitPreview(room)", thumbColumn, StringComparison.Ordinal);
        Assert.Contains("fn-thumb--none", thumbColumn, StringComparison.Ordinal);

        // 두 번째 컬럼은 호실명 + 마우스 호버 툴팁 트리거
        var roomColumn = columns[1].Value;
        Assert.Contains("nameof(Room.Name)", roomColumn, StringComparison.Ordinal);
        Assert.Contains("class=\"fn-dev-room\"", roomColumn, StringComparison.Ordinal);
        Assert.Contains("@onmouseenter", roomColumn, StringComparison.Ordinal);
        Assert.Contains("@onmouseleave", roomColumn, StringComparison.Ordinal);
        Assert.Contains("@room.Name", roomColumn, StringComparison.Ordinal);

        // 그리드 밖 툴팁 플라이아웃 검증
        var flyout = Regex.Match(razor, @"<DxFlyout\b[\s\S]*?</DxFlyout>");
        Assert.True(flyout.Success, "FloorList.razor 에 호실 툴팁용 DxFlyout 이 없습니다.");
        Assert.Contains("CssClass=\"fn-room-tip\"", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("PositionTarget=\"@_roomTipTarget\"", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("<dt>건물</dt>", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("<dt>층</dt>", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("연결된 장비", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("tip.BuildingName", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("tip.FloorName", flyout.Value, StringComparison.Ordinal);
        Assert.Contains("tip.Devices", flyout.Value, StringComparison.Ordinal);

        var splitterEnd = razor.LastIndexOf("</DxSplitter>", StringComparison.Ordinal);
        var flyoutStart = razor.IndexOf("<DxFlyout", StringComparison.Ordinal);
        Assert.True(splitterEnd >= 0 && flyoutStart > splitterEnd, "DxFlyout 은 분할판/그리드 굴림 상자 밖에 위치해야 합니다.");

        var cs = File.ReadAllText(FloorListCodeBehindPath);
        Assert.Contains("Api.GetDevicesAsync(", cs, StringComparison.Ordinal);
        Assert.Contains("Api.GetFuneralStatusesAsync(", cs, StringComparison.Ordinal);

        var css = File.ReadAllText(FuneralCssPath);
        Assert.Contains(".fn-dev-room", css, StringComparison.Ordinal);
        Assert.Contains(".fn-room-tip", css, StringComparison.Ordinal);
        Assert.Contains(".fn-thumb-name", css, StringComparison.Ordinal);
        Assert.Contains(".fn-thumb--text", css, StringComparison.Ordinal);
    }

    [Fact]
    public void 호실_툴팁_데이터는_건물_층과_해당_호실의_연결_장비만_정렬해_담는다()
    {
        var building = new Building { Id = "b-1", Name = "본관", ShortName = "본관" };
        var floor = new Floor { Id = "f-2", BuildingId = "b-1", BuildingName = "본관", Name = "2층" };
        var room = new Room { Id = "r-101", BuildingId = "b-1", FloorId = "f-2", FloorName = "2층", Name = "특실 1호" };

        var d1 = new Device
        {
            Id = "dev-1",
            Code = "BG-01-02",
            Name = "빈소 입구 2",
            DeviceType = "ROOM_GUIDE",
            Status = "OFFLINE",
            SortOrder = 2,
            RoomId = "r-101",
        };
        var d2 = new Device
        {
            Id = "dev-2",
            Code = "BG-01-01",
            Name = "빈소 영정 1",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            SortOrder = 1,
            RoomId = "r-101",
        };
        var otherRoom = new Device
        {
            Id = "dev-3",
            Code = "BG-01-03",
            Name = "2호 영정",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            SortOrder = 1,
            RoomId = "r-102",
        };

        var tip = FloorList.BuildRoomTooltip(room, floor, [building], [d1, d2, otherRoom]);

        Assert.NotNull(tip);
        Assert.Equal("특실 1호", tip!.RoomName);
        Assert.Equal("본관", tip.BuildingName);
        Assert.Equal("2층", tip.FloorName);
        Assert.Equal(["dev-2", "dev-1"], tip.Devices.Select(x => x.Id).ToArray());
    }

    [Fact]
    public void 호실_툴팁은_연결_장비가_없어도_건물과_층을_보여주고_호실명이_비면_null을_반환한다()
    {
        var blankRoom = new Room { Id = "r-0", Name = "   " };
        Assert.Null(FloorList.BuildRoomTooltip(blankRoom, null, [], []));

        var building = new Building { Id = "b-2", Name = "", ShortName = "신관" };
        var roomNoDevices = new Room { Id = "r-201", BuildingId = "b-2", FloorId = "f-2", FloorName = "2층", Name = "201호" };

        var tip = FloorList.BuildRoomTooltip(roomNoDevices, null, [building], []);

        Assert.NotNull(tip);
        Assert.Equal("201호", tip!.RoomName);
        Assert.Equal("신관", tip.BuildingName);
        Assert.Equal("2층", tip.FloorName);
        Assert.Empty(tip.Devices);

        var roomFallback = new Room { Id = "r-301", Name = "301호" };
        var dev = new Device
        {
            Id = "dev-301",
            Code = "BG-03-01",
            Name = "301호 영정",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            RoomId = "r-301",
            BuildingName = "별관",
            FloorName = null,
        };

        var fallbackTip = FloorList.BuildRoomTooltip(roomFallback, null, [], [dev]);
        Assert.NotNull(fallbackTip);
        Assert.Equal("별관", fallbackTip!.BuildingName);
        Assert.Equal("-", fallbackTip.FloorName);
        Assert.Single(fallbackTip.Devices);
    }

    [Fact]
    public void 고인_썸네일과_원본_주소는_점유중인_호실의_파일아이디와_URL로_중계경로를_만든다()
    {
        const string fileId = "11111111-1111-1111-1111-111111111111";
        const string urlFileId = "22222222-2222-2222-2222-222222222222";

        var withFileId = new FuneralStatus
        {
            RoomId = "r-1",
            DeceasedId = "d-1",
            DeceasedName = "홍길동",
            PhotoFileId = fileId,
            PhotoUrl = $"/api/file/download/{urlFileId}",
        };
        Assert.Equal($"/files/thumbnail/{fileId}", FloorList.ThumbnailUrlOf(withFileId));
        Assert.Equal($"/files/{fileId}", FloorList.PortraitUrlOf(withFileId));

        var withApiUrl = new FuneralStatus
        {
            RoomId = "r-2",
            DeceasedId = "d-2",
            DeceasedName = "김철수",
            PhotoUrl = $"/api/file/download/{urlFileId}",
        };
        Assert.Equal($"/files/thumbnail/{urlFileId}", FloorList.ThumbnailUrlOf(withApiUrl));
        Assert.Equal($"/files/{urlFileId}", FloorList.PortraitUrlOf(withApiUrl));

        var absoluteApiUrl = new FuneralStatus
        {
            RoomId = "r-2b",
            DeceasedId = "d-2b",
            DeceasedName = "  이영희  ",
            PhotoUrl = $"https://portal.jsini.co.kr/api/file/download/{urlFileId}",
        };
        Assert.Equal($"/files/thumbnail/{urlFileId}", FloorList.ThumbnailUrlOf(absoluteApiUrl));
        Assert.Equal($"/files/{urlFileId}", FloorList.PortraitUrlOf(absoluteApiUrl));
        Assert.Equal("이영희", FloorList.DeceasedNameOf(absoluteApiUrl));

        var external = new FuneralStatus
        {
            RoomId = "r-3",
            DeceasedId = "d-3",
            PhotoUrl = "https://cdn.example.com/portrait.jpg",
        };
        Assert.Equal("https://cdn.example.com/portrait.jpg", FloorList.ThumbnailUrlOf(external));
        Assert.Equal("https://cdn.example.com/portrait.jpg", FloorList.PortraitUrlOf(external));

        // 빈 호실(고인 미배정)은 사진이 남아 있더라도 썸네일과 고인명을 표시하지 않는다.
        var emptyRoom = new FuneralStatus
        {
            RoomId = "r-4",
            DeceasedId = null,
            DeceasedName = "이전고인",
            PhotoFileId = fileId,
        };
        Assert.Null(FloorList.ThumbnailUrlOf(emptyRoom));
        Assert.Null(FloorList.PortraitUrlOf(emptyRoom));
        Assert.Null(FloorList.DeceasedNameOf(emptyRoom));
        Assert.Null(FloorList.ThumbnailUrlOf(null));
    }

    [Fact]
    public async Task 실제_DxGrid에서_고인_컬럼과_고인_썸네일이_정상_렌더링된다()
    {
        const string fileId = "11111111-1111-1111-1111-111111111111";

        var rooms = new[]
        {
            new Room { Id = "r-1", Name = "특실 1호", Status = "ACTIVE" },
            new Room { Id = "r-2", Name = "일반 2호", Status = "ACTIVE" },
            new Room { Id = "r-3", Name = "일반 3호", Status = "ACTIVE" },
        };
        var statuses = new Dictionary<string, FuneralStatus>(StringComparer.OrdinalIgnoreCase)
        {
            ["r-1"] = new FuneralStatus
            {
                RoomId = "r-1",
                DeceasedId = "d-1",
                DeceasedName = "홍길동",
                PhotoFileId = fileId,
            },
            ["r-2"] = new FuneralStatus
            {
                RoomId = "r-2",
                DeceasedId = "d-2",
                DeceasedName = "김철수",
            },
        };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();

        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DeceasedColumnGridHost>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedColumnGridHost.Rooms)] = rooms,
                    [nameof(DeceasedColumnGridHost.Statuses)] = statuses,
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains(">고인<", html);
        Assert.Contains($"/files/thumbnail/{fileId}", html);
        Assert.Contains("fn-thumb fn-thumb--portrait", html);
        Assert.Contains("홍길동", html);
        Assert.Contains("김철수", html);
        Assert.Contains("없음", html);
        Assert.Contains("특실 1호", html);
    }

    private sealed class DeceasedColumnGridHost : ComponentBase
    {
        [Parameter] public IReadOnlyList<Room> Rooms { get; set; } = [];
        [Parameter] public Dictionary<string, FuneralStatus> Statuses { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<DxGrid>(0);
            builder.AddAttribute(1, nameof(DxGrid.Data), Rooms);
            builder.AddAttribute(2, nameof(DxGrid.KeyFieldName), nameof(Room.Id));
            builder.AddAttribute(3, nameof(DxGrid.CssClass), "fn-thumb-grid");
            builder.AddAttribute(4, nameof(DxGrid.Columns), (RenderFragment)(cols =>
            {
                cols.OpenComponent<DxGridDataColumn>(0);
                cols.AddAttribute(1, nameof(DxGridDataColumn.Name), "deceased-thumb");
                cols.AddAttribute(2, nameof(DxGridDataColumn.Caption), "고인");
                cols.AddAttribute(3, nameof(DxGridDataColumn.Width), "84");
                cols.AddAttribute(4, nameof(DxGridDataColumn.MinWidth), 68);
                cols.AddAttribute(5, nameof(DxGridDataColumn.AllowSort), false);
                cols.AddAttribute(6, nameof(DxGridDataColumn.AllowGroup), false);
                cols.AddAttribute(7, nameof(DxGridDataColumn.FilterRowEditorVisible), false);
                cols.AddAttribute(8, nameof(DxGridDataColumn.TextAlignment), GridTextAlignment.Center);
                cols.AddAttribute(9, nameof(DxGridDataColumn.CellDisplayTemplate),
                    (RenderFragment<GridDataColumnCellDisplayTemplateContext>)(cell => b =>
                    {
                        var room = (Room)cell.DataItem;
                        Statuses.TryGetValue(room.Id, out var status);
                        var thumb = FloorList.ThumbnailUrlOf(status);
                        var name = FloorList.DeceasedNameOf(status);
                        if (!string.IsNullOrWhiteSpace(thumb))
                        {
                            b.OpenElement(0, "button");
                            b.AddAttribute(1, "class", "fn-thumb-btn");
                            b.OpenElement(2, "img");
                            b.AddAttribute(3, "class", "fn-thumb fn-thumb--portrait");
                            b.AddAttribute(4, "src", thumb);
                            b.CloseElement();
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                b.OpenElement(5, "span");
                                b.AddAttribute(6, "class", "fn-thumb-name");
                                b.AddContent(7, name);
                                b.CloseElement();
                            }
                            b.CloseElement();
                        }
                        else if (!string.IsNullOrWhiteSpace(name))
                        {
                            b.OpenElement(8, "span");
                            b.AddAttribute(9, "class", "fn-thumb fn-thumb--portrait fn-thumb--none fn-thumb--text");
                            b.AddContent(10, name);
                            b.CloseElement();
                        }
                        else
                        {
                            b.OpenElement(11, "span");
                            b.AddAttribute(12, "class", "fn-thumb fn-thumb--portrait fn-thumb--none");
                            b.AddContent(13, "없음");
                            b.CloseElement();
                        }
                    }));
                cols.CloseComponent();

                cols.OpenComponent<DxGridDataColumn>(10);
                cols.AddAttribute(11, nameof(DxGridDataColumn.FieldName), nameof(Room.Name));
                cols.AddAttribute(12, nameof(DxGridDataColumn.Caption), "호실");
                cols.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken ct, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("https://test/", "https://test/funeral/building/floor");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }
}
