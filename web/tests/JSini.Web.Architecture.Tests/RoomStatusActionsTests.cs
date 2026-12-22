using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
using JSini.Web.Funeral.Components.Shared;
using JSini.Web.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 빈소현황(<c>/funeral/room-status</c>) 카드의 고인추가 · 고인출상 · 고인변경 · 호실변경(같은 건물 빈 호실)
/// UI 렌더링, 고인 등록 화면 재사용, 그리고 백엔드 계약을 검증한다.
/// </summary>
public sealed class RoomStatusActionsTests
{
    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string RepoRoot() => Directory.GetParent(WebRoot())!.FullName;

    private static string FuneralRoot => Path.Combine(WebRoot(), "src", "Apps", "JSini.Web.Funeral");

    private static string ApiRoot => Path.Combine(RepoRoot(), "microservices", "funeralv2Api");

    [Fact]
    public async Task 사용중_호실_카드에는_고인출상_고인변경_호실변경_버튼이_표시되고_빈호실에는_고인추가_버튼이_표시된다()
    {
        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-1",
                    RoomName = "특1호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    FloorId = "flr-1",
                    FloorName = "2층",
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    DeceasedGender = "MALE",
                    DeceasedAge = 82,
                    UseDays = 2,
                },
                new FuneralStatus
                {
                    RoomId = "room-2",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    FloorId = "flr-1",
                    FloorName = "2층",
                    Status = "EMPTY",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 2,
                UsingRooms = 1,
                EmptyRooms = 1,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        var occupiedCardStart = html.IndexOf("fn-card--in-use", StringComparison.Ordinal);
        var emptyCardStart = html.IndexOf("fn-card--empty", StringComparison.Ordinal);
        Assert.True(occupiedCardStart >= 0 && emptyCardStart > occupiedCardStart);

        var occupiedChunk = html[occupiedCardStart..emptyCardStart];
        var emptyChunk = html[emptyCardStart..];

        Assert.Contains("故 홍길동", occupiedChunk);
        Assert.Contains("고인출상", occupiedChunk);
        Assert.Contains("고인변경", occupiedChunk);
        Assert.Contains("호실변경", occupiedChunk);
        Assert.DoesNotContain("고인추가", occupiedChunk);

        Assert.Contains("현재 비어 있습니다", emptyChunk);
        Assert.Contains("<footer class=\"fn-card__footer\"", emptyChunk);
        Assert.Contains("고인추가", emptyChunk);
        Assert.DoesNotContain("고인출상", emptyChunk);
        Assert.DoesNotContain("고인변경", emptyChunk);
        Assert.DoesNotContain("호실변경", emptyChunk);
    }

    [Fact]
    public async Task 호실별_카드와_그외_장비_카드는_본문_길이와_무관하게_하단_버튼을_푸터에_고정하고_하단_링크를_표시하지_않는다()
    {
        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-in-use",
                    RoomName = "특1호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    DeceasedGender = "MALE",
                    DeceasedAge = 82,
                    UseDays = 2,
                    DeviceCount = 1,
                    OnlineDeviceCount = 1,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-1",
                            Name = "특1 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-cancel-with-dev",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    LastDepartedDeceasedId = "dec-2",
                    LastDepartedDeceasedName = "김철수",
                    DeviceCount = 1,
                    OnlineDeviceCount = 1,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-2",
                            Name = "특2 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-cancel-no-dev",
                    RoomName = "특3호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    LastDepartedDeceasedId = "dec-3",
                    LastDepartedDeceasedName = "이영희",
                    DeviceCount = 0,
                    OnlineDeviceCount = 0,
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-dev-only",
                    RoomName = "특4호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    DeviceCount = 1,
                    OnlineDeviceCount = 1,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-4",
                            Name = "특4 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-plain",
                    RoomName = "특5호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    DeviceCount = 0,
                    OnlineDeviceCount = 0,
                },
            ],
            CommonDevices =
            [
                new Device
                {
                    Id = "common-1",
                    Name = "로비 입구 안내",
                    Code = "MAIN-01-0010",
                    DeviceType = "ENTRANCE_GUIDE",
                    Status = "ONLINE",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 5,
                UsingRooms = 1,
                EmptyRooms = 4,
                TotalDevices = 4,
                OnlineDevices = 4,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        var r1Start = html.IndexOf("특1호실", StringComparison.Ordinal);
        var r2Start = html.IndexOf("특2호실", StringComparison.Ordinal);
        var r3Start = html.IndexOf("특3호실", StringComparison.Ordinal);
        var r4Start = html.IndexOf("특4호실", StringComparison.Ordinal);
        var r5Start = html.IndexOf("특5호실", StringComparison.Ordinal);
        var otherStart = html.IndexOf("fn-other-device-card", StringComparison.Ordinal);
        Assert.True(r1Start >= 0 && r2Start > r1Start && r3Start > r2Start && r4Start > r3Start && r5Start > r4Start && otherStart > r5Start);

        // 1. 사용 중 호실 카드: 본문(fn-card__facts) 뒤에 fn-card__footer 가 있고 관리 버튼만 들어가며, 하단 고인/기기 링크는 제거된다.
        var r1Chunk = html[r1Start..r2Start];
        var r1FactsIdx = r1Chunk.IndexOf("fn-card__facts", StringComparison.Ordinal);
        var r1FooterStart = r1Chunk.IndexOf("<footer class=\"fn-card__footer\"", StringComparison.Ordinal);
        var r1FooterEnd = r1Chunk.IndexOf("</footer>", r1FooterStart, StringComparison.Ordinal);
        Assert.True(r1FactsIdx >= 0 && r1FooterStart > r1FactsIdx && r1FooterEnd > r1FooterStart);
        var r1Footer = r1Chunk[r1FooterStart..r1FooterEnd];
        Assert.Contains("fn-card__actions", r1Footer);
        Assert.Contains("고인출상", r1Footer);
        Assert.Contains("고인변경", r1Footer);
        Assert.Contains("호실변경", r1Footer);
        Assert.DoesNotContain("fn-card__links", r1Chunk);
        Assert.DoesNotContain("기기 1 대", r1Chunk);
        Assert.DoesNotContain("href=\"/funeral/building/device\"", r1Chunk);
        Assert.Contains("href=\"/funeral/deceased/dec-1\"", r1Chunk);
        Assert.Contains($"href=\"{RoomStatus.DeceasedLinkHref(board.Rooms[0])}\"", r1Chunk);
        Assert.Contains("href=\"/funeral/building/device/dev-1\"", r1Chunk);

        // 2. 기기 있는 빈 호실(출상 취소 가능): 출상 취소와 고인추가 버튼이 하단 푸터(fn-card__footer)에 배치되고 하단 기기대수 링크는 없다.
        var r2Chunk = html[r2Start..r3Start];
        var r2FooterStart = r2Chunk.IndexOf("<footer class=\"fn-card__footer\"", StringComparison.Ordinal);
        var r2FooterEnd = r2Chunk.IndexOf("</footer>", r2FooterStart, StringComparison.Ordinal);
        Assert.True(r2FooterStart >= 0 && r2FooterEnd > r2FooterStart);
        var r2BeforeFooter = r2Chunk[..r2FooterStart];
        var r2Footer = r2Chunk[r2FooterStart..r2FooterEnd];
        Assert.DoesNotContain("출상 취소", r2BeforeFooter);
        Assert.DoesNotContain("고인추가", r2BeforeFooter);
        // 단추에는 이름 없이 「출상취소」만 적고, 누구인지는 툴팁(title)이 말한다.
        Assert.Contains(">출상취소<", r2Footer);
        Assert.Contains("title=\"故 김철수 출상 취소\"", r2Footer);
        Assert.DoesNotContain(">故 김철수 출상 취소<", r2Footer);
        Assert.Contains("고인추가", r2Footer);
        // 출상 취소 가능 표시는 단추가 대신 말하므로 없고, 출상 취소는 고인추가와 같은 단추 줄에 선다.
        Assert.DoesNotContain("출상 취소 가능", r2Chunk);
        var r2ActionsStart = r2Footer.IndexOf("fn-card__actions", StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(r2Footer, "fn-card__actions"));
        var r2Actions = r2Footer[r2ActionsStart..];
        Assert.Contains("출상 취소", r2Actions);
        Assert.Contains("고인추가", r2Actions);
        Assert.DoesNotContain("fn-card__links", r2Chunk);
        Assert.DoesNotContain("기기 1 대", r2Chunk);
        Assert.Contains("href=\"/funeral/building/device/dev-2\"", r2BeforeFooter);

        // 3. 기기 없는 빈 호실(출상 취소 가능): 출상 취소와 고인추가 버튼이 하단 푸터(fn-card__footer)에 배치된다.
        var r3Chunk = html[r3Start..r4Start];
        var r3FooterStart = r3Chunk.IndexOf("<footer class=\"fn-card__footer\"", StringComparison.Ordinal);
        var r3FooterEnd = r3Chunk.IndexOf("</footer>", r3FooterStart, StringComparison.Ordinal);
        Assert.True(r3FooterStart >= 0 && r3FooterEnd > r3FooterStart);
        var r3Footer = r3Chunk[r3FooterStart..r3FooterEnd];
        Assert.Contains(">출상취소<", r3Footer);
        Assert.Contains("title=\"故 이영희 출상 취소\"", r3Footer);
        Assert.Contains("고인추가", r3Footer);
        Assert.DoesNotContain("fn-card__links", r3Chunk);

        // 4. 기기만 있고 출상 취소 없는 빈 호실: 하단 푸터에 고인추가 버튼을 제공하고, 기기대수 링크 없이 기기 카드 제목만 링크로 제공한다.
        var r4Chunk = html[r4Start..r5Start];
        var r4FooterStart = r4Chunk.IndexOf("<footer class=\"fn-card__footer\"", StringComparison.Ordinal);
        var r4FooterEnd = r4Chunk.IndexOf("</footer>", r4FooterStart, StringComparison.Ordinal);
        Assert.True(r4FooterStart >= 0 && r4FooterEnd > r4FooterStart);
        var r4BeforeFooter = r4Chunk[..r4FooterStart];
        var r4Footer = r4Chunk[r4FooterStart..r4FooterEnd];
        Assert.DoesNotContain("고인추가", r4BeforeFooter);
        Assert.Contains("fn-card__actions", r4Footer);
        Assert.Contains("고인추가", r4Footer);
        Assert.DoesNotContain("fn-card__links", r4Chunk);
        Assert.DoesNotContain("기기 1 대", r4Chunk);
        Assert.Contains("href=\"/funeral/building/device/dev-4\"", r4BeforeFooter);

        // 5. 출상 취소도 기기도 없는 빈 호실: 하단 푸터에 고인추가 버튼을 제공한다.
        var r5Chunk = html[r5Start..otherStart];
        var r5FooterStart = r5Chunk.IndexOf("<footer class=\"fn-card__footer\"", StringComparison.Ordinal);
        var r5FooterEnd = r5Chunk.IndexOf("</footer>", r5FooterStart, StringComparison.Ordinal);
        Assert.True(r5FooterStart >= 0 && r5FooterEnd > r5FooterStart);
        var r5Footer = r5Chunk[r5FooterStart..r5FooterEnd];
        Assert.Contains("fn-card__actions", r5Footer);
        Assert.Contains("고인추가", r5Footer);
        Assert.DoesNotContain("fn-card__links", r5Chunk);

        // 6. 그외 장비 카드: 미디어 버튼은 하단 푸터(fn-other-device-card__footer)에 고정되고 장비 상세 하단 링크는 제거된다.
        var otherChunk = html[otherStart..];
        var otherFooterStart = otherChunk.IndexOf("<footer class=\"fn-other-device-card__footer\"", StringComparison.Ordinal);
        var otherFooterEnd = otherChunk.IndexOf("</footer>", otherFooterStart, StringComparison.Ordinal);
        Assert.True(otherFooterStart >= 0 && otherFooterEnd > otherFooterStart);
        var otherHeader = otherChunk[..otherFooterStart];
        var otherFooter = otherChunk[otherFooterStart..otherFooterEnd];
        Assert.Contains("fn-other-device-card__name-link", otherHeader);
        Assert.Contains("href=\"/funeral/building/device/common-1\"", otherHeader);
        Assert.Contains("fn-device-card__media", otherFooter);
        Assert.DoesNotContain("fn-other-device-card__foot\"", otherChunk);
        Assert.DoesNotContain(">장비 상세<", otherChunk);

        // 7. CSS 규칙 검증: 카드 푸터가 margin-top: auto 로 본문 길이와 무관하게 아래쪽에 붙는다.
        var funeralCss = File.ReadAllText(Path.Combine(FuneralRoot, "wwwroot", "funeral.css"));
        Assert.Contains(".fn-card__footer {", funeralCss, StringComparison.Ordinal);
        Assert.Contains(".fn-other-device-card__footer {", funeralCss, StringComparison.Ordinal);

        var cardFooterRuleStart = funeralCss.IndexOf(".fn-card__footer {", StringComparison.Ordinal);
        var cardFooterRuleEnd = funeralCss.IndexOf('}', cardFooterRuleStart);
        var cardFooterRule = funeralCss[cardFooterRuleStart..cardFooterRuleEnd];
        Assert.Contains("margin-top: auto;", cardFooterRule, StringComparison.Ordinal);
        Assert.Contains("flex-direction: column;", cardFooterRule, StringComparison.Ordinal);

        var otherFooterRuleStart = funeralCss.IndexOf(".fn-other-device-card__footer {", StringComparison.Ordinal);
        var otherFooterRuleEnd = funeralCss.IndexOf('}', otherFooterRuleStart);
        var otherFooterRule = funeralCss[otherFooterRuleStart..otherFooterRuleEnd];
        Assert.Contains("margin-top: auto;", otherFooterRule, StringComparison.Ordinal);
        Assert.Contains("flex-direction: column;", otherFooterRule, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 호실카드_사용여부는_호실명_옆에_가로배치되어_세로공간을_줄인다()
    {
        var board = new RoomBoard
        {
            Summary = new StatusSummary { TotalRooms = 2, UsingRooms = 1, EmptyRooms = 1, TotalDevices = 1, OnlineDevices = 1 },
            Rooms =
            [
                new FuneralStatus
                {
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    RoomId = "room-1",
                    RoomName = "특1호실",
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    DeviceCount = 2,
                    OnlineDeviceCount = 2,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-1",
                            Name = "빈소 모니터",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                        new Device
                        {
                            Id = "dev-1b",
                            Name = "입구 모니터",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 2,
                        },
                    ],
                },
                new FuneralStatus
                {
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    RoomId = "room-2",
                    RoomName = "102호",
                    Status = "EMPTY",
                    DeviceCount = 0,
                    OnlineDeviceCount = 0,
                    Devices = [],
                },
                new FuneralStatus
                {
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    RoomId = "room-3",
                    RoomName = "103호",
                    Status = "EMPTY",
                    DeviceCount = 1,
                    OnlineDeviceCount = 0,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-3",
                            Name = "103 모니터",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "OFFLINE",
                            SortOrder = 1,
                        },
                    ],
                },
            ],
        };

        var html = await RenderRoomStatusAsync(board);

        // 1. 사용 중 호실(기기 있음): 호실명과 사용여부가 같은 fn-card__room-wrap 안에 순서대로 들어가고, 장비 배지가 함께 표시된다.
        var r1Start = html.IndexOf("aria-label=\"특1호실", StringComparison.Ordinal);
        var r2Start = html.IndexOf("aria-label=\"102호", StringComparison.Ordinal);
        Assert.True(r1Start >= 0 && r2Start > r1Start);

        var r1HeadStart = html.IndexOf("<header class=\"fn-card__head\"", r1Start, StringComparison.Ordinal);
        var r1HeadEnd = html.IndexOf("</header>", r1HeadStart, StringComparison.Ordinal);
        Assert.True(r1HeadStart >= 0 && r1HeadEnd > r1HeadStart);
        var r1Head = html[r1HeadStart..r1HeadEnd];

        var r1RoomIdx = r1Head.IndexOf("class=\"fn-card__room\"", StringComparison.Ordinal);
        var r1OccIdx = r1Head.IndexOf("fn-card__occupancy fn-card__occupancy--in-use", StringComparison.Ordinal);
        Assert.True(r1RoomIdx >= 0 && r1OccIdx > r1RoomIdx);
        Assert.Contains("title=\"특1호실\"", r1Head);
        Assert.Contains("fn-card__occupancy-text", r1Head);
        Assert.Contains("사용 중", r1Head);
        Assert.Contains("fn-card__badges", r1Head);

        // 2. 빈 호실(기기 없음): 빈 호실 상태가 호실명 옆에 표시되고 빈 fn-card__badges 영역은 렌더링하지 않는다.
        var r2HeadStart = html.IndexOf("<header class=\"fn-card__head\"", r2Start, StringComparison.Ordinal);
        var r2HeadEnd = html.IndexOf("</header>", r2HeadStart, StringComparison.Ordinal);
        Assert.True(r2HeadStart >= 0 && r2HeadEnd > r2HeadStart);
        var r2Head = html[r2HeadStart..r2HeadEnd];

        var r2RoomIdx = r2Head.IndexOf("class=\"fn-card__room\"", StringComparison.Ordinal);
        var r2OccIdx = r2Head.IndexOf("fn-card__occupancy fn-card__occupancy--empty", StringComparison.Ordinal);
        Assert.True(r2RoomIdx >= 0 && r2OccIdx > r2RoomIdx);
        Assert.Contains("title=\"102호\"", r2Head);
        Assert.Contains("빈 호실", r2Head);
        Assert.DoesNotContain("fn-card__badges", r2Head);

        // 3. 장비가 하나뿐인 호실: 꺼져 있어도 머리의 장비 이상 표시와 n/1 을 세우지 않는다.
        var r3Start = html.IndexOf("aria-label=\"103호", StringComparison.Ordinal);
        Assert.True(r3Start > r2Start);
        var r3HeadStart = html.IndexOf("<header class=\"fn-card__head\"", r3Start, StringComparison.Ordinal);
        var r3HeadEnd = html.IndexOf("</header>", r3HeadStart, StringComparison.Ordinal);
        Assert.True(r3HeadStart >= 0 && r3HeadEnd > r3HeadStart);
        var r3Head = html[r3HeadStart..r3HeadEnd];
        Assert.DoesNotContain("fn-card__badges", r3Head);
        Assert.DoesNotContain("장비 이상", r3Head);
        Assert.DoesNotContain("fn-equipment-status__count", r3Head);

        // 3. CSS 규칙 검증: 카드 너비가 좁아도 호실명 옆에 사용중/빈호실 표현이 항상 한 줄 가로로 유지된다.
        var funeralCss = File.ReadAllText(Path.Combine(FuneralRoot, "wwwroot", "funeral.css"));

        var headRuleStart = funeralCss.IndexOf(".fn-card__head {", StringComparison.Ordinal);
        var headRuleEnd = funeralCss.IndexOf('}', headRuleStart);
        var headRule = funeralCss[headRuleStart..headRuleEnd];
        Assert.Contains("flex-wrap: nowrap;", headRule, StringComparison.Ordinal);
        Assert.Contains("align-items: center;", headRule, StringComparison.Ordinal);
        Assert.Contains("min-width: 0;", headRule, StringComparison.Ordinal);
        Assert.DoesNotContain("min-height: 2.5rem;", headRule, StringComparison.Ordinal);

        var wrapRuleStart = funeralCss.IndexOf(".fn-card__room-wrap {", StringComparison.Ordinal);
        var wrapRuleEnd = funeralCss.IndexOf('}', wrapRuleStart);
        var wrapRule = funeralCss[wrapRuleStart..wrapRuleEnd];
        Assert.Contains("display: flex;", wrapRule, StringComparison.Ordinal);
        Assert.Contains("flex-direction: row;", wrapRule, StringComparison.Ordinal);
        // 한 줄을 지킨다 — 긴 호실명은 줄바꿈 대신 말줄임으로 줄어 사용 중 배지가 아래로 내려가지 않는다.
        Assert.Contains("flex-wrap: nowrap;", wrapRule, StringComparison.Ordinal);
        Assert.Contains("align-items: center;", wrapRule, StringComparison.Ordinal);
        Assert.Contains("min-width: 0;", wrapRule, StringComparison.Ordinal);
        Assert.DoesNotContain("display: grid;", wrapRule, StringComparison.Ordinal);

        var roomRuleStart = funeralCss.IndexOf(".fn-card__room {", StringComparison.Ordinal);
        var roomRuleEnd = funeralCss.IndexOf('}', roomRuleStart);
        var roomRule = funeralCss[roomRuleStart..roomRuleEnd];
        Assert.Contains("flex: 0 1 auto;", roomRule, StringComparison.Ordinal);
        Assert.Contains("min-width: 0;", roomRule, StringComparison.Ordinal);
        Assert.Contains("overflow: hidden;", roomRule, StringComparison.Ordinal);
        Assert.Contains("text-overflow: ellipsis;", roomRule, StringComparison.Ordinal);
        Assert.Contains("white-space: nowrap;", roomRule, StringComparison.Ordinal);

        var occRuleStart = funeralCss.IndexOf(".fn-card__occupancy {", StringComparison.Ordinal);
        var occRuleEnd = funeralCss.IndexOf('}', occRuleStart);
        var occRule = funeralCss[occRuleStart..occRuleEnd];
        Assert.Contains("white-space: nowrap;", occRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", occRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", occRule, StringComparison.Ordinal);
        Assert.Contains("flex: 0 0 auto;", occRule, StringComparison.Ordinal);
        Assert.Contains("flex-shrink: 0;", occRule, StringComparison.Ordinal);

        var occTextRuleStart = funeralCss.IndexOf(".fn-card__occupancy-text {", StringComparison.Ordinal);
        var occTextRuleEnd = funeralCss.IndexOf('}', occTextRuleStart);
        var occTextRule = funeralCss[occTextRuleStart..occTextRuleEnd];
        Assert.Contains("white-space: nowrap;", occTextRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", occTextRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", occTextRule, StringComparison.Ordinal);

        var badgeIconRuleStart = funeralCss.IndexOf(".fn-card__occupancy [class*='jsini-icon-'],", StringComparison.Ordinal);
        var badgeIconRuleEnd = funeralCss.IndexOf('}', badgeIconRuleStart);
        var badgeIconRule = funeralCss[badgeIconRuleStart..badgeIconRuleEnd];
        Assert.Contains("flex: 0 0 auto;", badgeIconRule, StringComparison.Ordinal);
    }

    [Fact]
    public void 호실변경_후보는_같은_건물의_현재호실을_제외한_빈호실만_반환한다()
    {
        var rooms = new List<Room>
        {
            new() { Id = "room-1", BuildingId = "bld-1", FloorName = "2층", Name = "201호" },
            new() { Id = "room-2", BuildingId = "bld-1", FloorName = "2층", Name = "202호" },
            new() { Id = "room-3", BuildingId = "bld-1", FloorName = null, Name = "301호" },
            new() { Id = "room-9", BuildingId = "bld-2", FloorName = "1층", Name = "신관 101호" },
        };

        var options = RoomStatus.BuildSameBuildingEmptyRoomOptions(rooms, "bld-1", "room-1");

        Assert.Equal(2, options.Count);
        Assert.Equal("room-2", options[0].Id);
        Assert.Equal("2층 · 202호", options[0].Label);
        Assert.Equal("room-3", options[1].Id);
        Assert.Equal("301호", options[1].Label);
    }

    [Fact]
    public async Task 수정권한이_없으면_빈호실_카드에_고인추가_버튼과_빈_푸터를_표시하지_않는다()
    {
        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-empty-plain",
                    RoomName = "특1호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-cancel",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    LastDepartedDeceasedId = "dec-2",
                    LastDepartedDeceasedName = "김철수",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 2,
                UsingRooms = 0,
                EmptyRooms = 2,
            },
        };

        var html = await RenderRoomStatusAsync(board, new ViewOnly());

        var r1Start = html.IndexOf("특1호실", StringComparison.Ordinal);
        var r2Start = html.IndexOf("특2호실", StringComparison.Ordinal);
        Assert.True(r1Start >= 0 && r2Start > r1Start);

        var r1Chunk = html[r1Start..r2Start];
        var r2Chunk = html[r2Start..];

        Assert.DoesNotContain("fn-card__footer", r1Chunk);
        Assert.DoesNotContain("고인추가", r1Chunk);

        Assert.DoesNotContain("fn-card__footer", r2Chunk);
        Assert.DoesNotContain("출상 취소 가능", r2Chunk);
        Assert.DoesNotContain("고인추가", r2Chunk);
        Assert.DoesNotContain("故 김철수 출상 취소", r2Chunk);
    }

    [Fact]
    public async Task 빈호실_고인추가_호출시_해당호실이_사전지정된_신규등록_모드로_DeceasedEditor를_연다()
    {
        var page = new RoomStatus();
        var emptyRoom = new FuneralStatus
        {
            RoomId = "room-2",
            RoomName = "특2호실",
            Status = "EMPTY",
        };
        var occupiedRoom = new FuneralStatus
        {
            RoomId = "room-1",
            RoomName = "특1호실",
            Status = "USING",
            DeceasedId = "dec-1",
            DeceasedName = "홍길동",
        };

        // 사용 중 호실에 대해서는 고인추가 팝업을 열지 않는다.
        page.OpenAddDeceased(occupiedRoom);
        Assert.False((bool)typeof(RoomStatus).GetField("_deceasedEditorOpen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!);

        // 빈 호실에 대해서는 해당 호실을 PresetRoomId 로 지정한 신규 등록 모드로 연다.
        page.OpenAddDeceased(emptyRoom);
        Assert.True((bool)typeof(RoomStatus).GetField("_deceasedEditorOpen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!);
        Assert.Equal("room-2", typeof(RoomStatus).GetField("_editorRoomId", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page));
        Assert.Null(typeof(RoomStatus).GetField("_replaceDeceasedId", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page));
        Assert.Null(typeof(RoomStatus).GetField("_replaceDeceasedName", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page));

        var addEditorHtml = await RenderDeceasedEditorAddAsync("room-2");
        Assert.DoesNotContain("fn-decedit-replace-notice", addEditorHtml);
        Assert.DoesNotContain("변경 저장", addEditorHtml);
        Assert.Contains("저장", addEditorHtml);
    }

    [Fact]
    public async Task 고인변경_모드의_DeceasedEditor는_안내배너와_고정호실_및_변경저장_버튼을_표시한다()
    {
        var html = await RenderDeceasedEditorReplaceAsync();

        Assert.Contains("fn-decedit-replace-notice", html);
        Assert.Contains("특1호실", html);
        Assert.Contains("故 홍길동", html);
        Assert.Contains("출상 처리되고, 새 고인이 등록됩니다.", html);
        Assert.Contains("고인 변경 시 기존 고인이 입실 중인 호실로 고정됩니다.", html);
        Assert.Contains("변경 저장", html);
    }

    [Fact]
    public void 프론트와_백엔드는_고인출상_고인변경_같은건물_호실변경_계약을_갖춘다()
    {
        var roomStatusRazor = RazorSource.Read(Path.Combine(FuneralRoot, "Components", "Pages", "RoomStatus.razor"));
        var roomStatusCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Pages", "RoomStatus.razor.cs"));
        var editorCs = File.ReadAllText(Path.Combine(FuneralRoot, "Components", "Shared", "DeceasedEditor.razor.cs"));
        var funeralApi = File.ReadAllText(Path.Combine(FuneralRoot, "Api", "FuneralApi.cs"));
        var endpoints = File.ReadAllText(Path.Combine(ApiRoot, "Endpoints", "DeceasedEndpoints.cs"));
        var service = File.ReadAllText(Path.Combine(ApiRoot, "Services", "DeceasedService.cs"));

        // 빈소현황 화면은 고인추가 화면(DeceasedEditor)을 재사용하고 같은 건물 빈 호실만 조회·변경한다.
        Assert.Contains("<DeceasedEditor", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("OpenAddDeceased(", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("ReplaceDeceasedId=", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("PresetRoomId=", roomStatusRazor, StringComparison.Ordinal);
        Assert.Contains("OpenAddDeceased(", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("Api.DepartDeceasedAsync(", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("Api.GetAvailableRoomsAsync(", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("buildingId: room.BuildingId", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("excludeRoomId: room.RoomId", roomStatusCs, StringComparison.Ordinal);
        Assert.Contains("sameBuildingOnly: true", roomStatusCs, StringComparison.Ordinal);

        // DeceasedEditor 는 고인 변경 시 ReplaceDeceasedAsync 를 호출한다.
        Assert.Contains("Api.ReplaceDeceasedAsync(", editorCs, StringComparison.Ordinal);
        Assert.Contains("ReplaceDeceasedAsync(", funeralApi, StringComparison.Ordinal);
        Assert.Contains("/replace", funeralApi, StringComparison.Ordinal);
        Assert.Contains("sameBuildingOnly", funeralApi, StringComparison.Ordinal);

        // 백엔드는 원자적 고인 교체(/replace)와 같은 건물 호실 변경(sameBuildingOnly)을 제공한다.
        Assert.Contains("group.MapPut(\"/{id}/replace\"", endpoints, StringComparison.Ordinal);
        Assert.Contains("sameBuildingOnly", endpoints, StringComparison.Ordinal);
        Assert.Contains("ReplaceDeceasedAsync(", service, StringComparison.Ordinal);
        Assert.Contains("existing.Status = DeceasedStatus.Departed;", service, StringComparison.Ordinal);
        Assert.Contains("같은 건물의 빈 호실로만 변경할 수 있습니다.", service, StringComparison.Ordinal);
    }

    private static ServiceProvider CreateServices(IPermissionContext? permissions = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDevExpressBlazor();
        services.AddSingleton<IJSRuntime, NoJs>();
        services.AddSingleton<NavigationManager, Nav>();
        services.AddSingleton<IPermissionContext>(permissions ?? new AllowAll());
        services.AddSingleton<ThemeSize>();
        services.AddSingleton<ScreenState>();
        services.AddSingleton<PageTransition>();
        services.AddSingleton<Toasts>();
        services.AddSingleton<ImagePreview>();
        services.AddSingleton(new GatewayClient(new HttpClient(new EmptyJsonHandler()) { BaseAddress = new Uri("http://localhost/") }));
        services.AddSingleton<FuneralApi>();
        services.AddSingleton(new FileUploadClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:59999/") }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<DeviceStatusRelay>();
        return services.BuildServiceProvider();
    }

    private static async Task<string> RenderRoomStatusAsync(RoomBoard board, IPermissionContext? permissions = null)
    {
        await using var provider = CreateServices(permissions);
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        StubRoomStatus.NextBoard = board;

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubRoomStatus>();
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static async Task<string> RenderDeceasedEditorAddAsync(string presetRoomId)
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubReplaceEditor>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedEditor.Inline)] = true,
                    [nameof(DeceasedEditor.PresetRoomId)] = presetRoomId,
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private static async Task<string> RenderDeceasedEditorReplaceAsync()
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubReplaceEditor>(ParameterView.FromDictionary(
                new Dictionary<string, object?>
                {
                    [nameof(DeceasedEditor.Inline)] = true,
                    [nameof(DeceasedEditor.PresetRoomId)] = "room-1",
                    [nameof(DeceasedEditor.ReplaceDeceasedId)] = "dec-1",
                    [nameof(DeceasedEditor.ReplaceDeceasedName)] = "홍길동",
                    [nameof(DeceasedEditor.ReplaceRoomName)] = "특1호실",
                }));
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class StubRoomStatus : RoomStatus
    {
        public static RoomBoard? NextBoard { get; set; }

        protected override Task OnInitializedAsync()
        {
            typeof(RoomStatus).GetField("_board", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, NextBoard);
            typeof(RoomStatus).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, (IReadOnlyList<FuneralStatus>)(NextBoard?.Rooms ?? []));
            return Task.CompletedTask;
        }
    }

    private sealed class StubReplaceEditor : DeceasedEditor
    {
        protected override Task OnParametersSetAsync()
        {
            typeof(DeceasedEditor).GetField("_form", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, new DeceasedDetail { Age = 70, RoomId = PresetRoomId });
            typeof(DeceasedEditor).GetField("_tab", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, 1); // 인적 사항 — 첫 탭은 영정사진이다
            typeof(DeceasedEditor).GetField("_roomDevicesLoading", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, false);
            return Task.CompletedTask;
        }
    }

    private sealed class AllowAll : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => true;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class ViewOnly : IPermissionContext
    {
        public bool IsLoaded => true;
        public bool CanView(string path) => true;
        public bool Can(string path, MenuAction action) => action == MenuAction.View;
        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class Nav : NavigationManager
    {
        public Nav() => Initialize("http://localhost/", "http://localhost/funeral/room-status");
    }

    private sealed class EmptyJsonHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"success\":true,\"data\":{\"result\":[]}}", Encoding.UTF8, "application/json"),
            });
    }
}
