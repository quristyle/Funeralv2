using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JSini.Web.Abstractions;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;
using JSini.Web.Funeral.Components.Pages;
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
/// 빈소현황(<c>/funeral/room-status</c>) 카드의 고인사진 아래 성명·나이 배치,
/// 오른쪽 기기별 카드(다중 기기 포함), 그리고 영상·음원 약어 표시 및 변경 동작을 검증한다.
/// </summary>
public sealed class RoomStatusDeviceCardsTests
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

    private static string ApiRoot => Path.Combine(RepoRoot(), "microservices", "funeralv2Api");

    [Fact]
    public async Task 사용중_호실_카드는_고인사진_아래에_성명과_나이를_표시하고_오른쪽에_기기_수만큼_카드를_보여준다()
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
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "홍길동",
                    DeceasedGender = "MALE",
                    DeceasedAge = 82,
                    PhotoUrl = "/api/file/download/photo-1",
                    UseDays = 2,
                    DeviceCount = 3,
                    OnlineDeviceCount = 2,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-2",
                            Name = "멀티미디어 1",
                            Code = "MAIN-01-0002",
                            DeviceType = "MULTIMEDIA",
                            Status = "ONLINE",
                            SortOrder = 2,
                            VideoId = "vid-2",
                            IsVideoEnabled = true,
                            VideoName = "산수",
                            MusicId = "mus-2",
                            IsMusicEnabled = false,
                            MusicName = "꺼진음원",
                        },
                        new Device
                        {
                            Id = "dev-1",
                            Name = "영정 1",
                            Code = "MAIN-01-0001",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                            VideoId = "vid-1",
                            IsVideoEnabled = true,
                            VideoName = "국화",
                            MusicId = "mus-1",
                            IsMusicEnabled = true,
                            MusicName = "추모1",
                        },
                        new Device
                        {
                            Id = "dev-3",
                            Name = "입구 안내",
                            Code = "MAIN-01-0003",
                            DeviceType = "ROOM_GUIDE",
                            Status = "OFFLINE",
                            SortOrder = 3,
                            VideoId = null,
                            IsVideoEnabled = false,
                            MusicId = null,
                            IsMusicEnabled = false,
                        },
                    ],
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 1,
                UsingRooms = 1,
                EmptyRooms = 0,
                TotalDevices = 3,
                OnlineDevices = 2,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        // 1. 왼쪽 고인 영역(사진 아래 성명·나이) → 오른쪽 기기 영역 순서
        var mainIdx = html.IndexOf("fn-card__main", StringComparison.Ordinal);
        var deceasedIdx = html.IndexOf("fn-card__deceased", StringComparison.Ordinal);
        var portraitIdx = html.IndexOf("fn-card__portrait", StringComparison.Ordinal);
        var photoIdx = html.IndexOf("fn-card__photo", StringComparison.Ordinal);
        var personInfoIdx = html.IndexOf("fn-card__person-info", StringComparison.Ordinal);
        var nameIdx = html.IndexOf("故 홍길동", personInfoIdx, StringComparison.Ordinal);
        var ageIdx = html.IndexOf("82세", nameIdx, StringComparison.Ordinal);
        var devicesIdx = html.IndexOf("fn-card__devices", personInfoIdx, StringComparison.Ordinal);

        Assert.True(mainIdx >= 0);
        Assert.True(deceasedIdx > mainIdx);
        Assert.True(portraitIdx > deceasedIdx);
        Assert.True(photoIdx > portraitIdx);
        Assert.True(personInfoIdx > photoIdx);
        Assert.True(nameIdx > personInfoIdx);
        Assert.True(ageIdx > nameIdx);
        Assert.True(devicesIdx > ageIdx);

        // 2. 기기 3대 → 기기 카드 3개 (SortOrder 순: 영정 1 → 멀티미디어 1 → 입구 안내)
        var deviceCardMatches = Regex.Matches(html, @"<section class=""fn-device-card[ ""]");
        Assert.Equal(3, deviceCardMatches.Count);

        // 꺼진 장비(입구 안내)만 꺼짐 표시가 붙어 이름이 흐린 회색으로 그려진다.
        Assert.Single(Regex.Matches(html, @"<section class=""fn-device-card fn-device-card--offline""[^>]*aria-label=""입구 안내 기기 카드"""));
        Assert.Equal(2, Regex.Matches(html, @"<section class=""fn-device-card""").Count);

        var dev1Idx = html.IndexOf("영정 1 기기 카드", StringComparison.Ordinal);
        var dev2Idx = html.IndexOf("멀티미디어 1 기기 카드", StringComparison.Ordinal);
        var dev3Idx = html.IndexOf("입구 안내 기기 카드", StringComparison.Ordinal);
        Assert.True(dev1Idx > devicesIdx && dev2Idx > dev1Idx && dev3Idx > dev2Idx);

        var dev1Chunk = html[dev1Idx..dev2Idx];
        var dev2Chunk = html[dev2Idx..dev3Idx];
        var dev3Chunk = html[dev3Idx..];

        // 기기 1: 영상 약어 '국화', 음원 약어 '추모1'
        Assert.Contains("fn-device-media-btn--video is-active", dev1Chunk);
        Assert.Contains("국화", dev1Chunk);
        Assert.Contains("fn-device-media-btn--audio is-active", dev1Chunk);
        Assert.Contains("추모1", dev1Chunk);

        // 기기 2: 영상 약어 '산수', 음원은 IsMusicEnabled=false 이므로 '미사용' (꺼진음원 미표시)
        Assert.Contains("fn-device-media-btn--video is-active", dev2Chunk);
        Assert.Contains("산수", dev2Chunk);
        Assert.Contains("fn-device-media-btn--audio is-empty", dev2Chunk);
        Assert.DoesNotContain("꺼진음원", dev2Chunk);

        // 기기 3: 영상·음원 모두 미사용
        Assert.Contains("fn-device-media-btn--video is-empty", dev3Chunk);
        Assert.Contains("fn-device-media-btn--audio is-empty", dev3Chunk);
        // 미사용 단추에는 값 글자를 그리지 않는다 (낭독기용 aria-label 에만 남는다).
        Assert.DoesNotContain("fn-device-media-btn__value", dev3Chunk);
        Assert.DoesNotContain(">미사용<", html);

        // 상주 · 입실은 카드 바닥이 아니라 사진 옆 성명·나이 아래(기기 줄 앞)에 선다 — 카드 키를 낮춰 1920 화면에 두 줄(10실)이 든다.
        var factsIdx = html.IndexOf("fn-card__facts", personInfoIdx, StringComparison.Ordinal);
        Assert.True(factsIdx > ageIdx && factsIdx < devicesIdx);

        var css = File.ReadAllText(Path.Combine(WebRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css"));
        Assert.Contains("calc((100% - 3rem) / 5)", css, StringComparison.Ordinal);
        var deviceRowStart = css.IndexOf(".fn-card .fn-device-card {", StringComparison.Ordinal);
        Assert.True(deviceRowStart >= 0);
        var deviceRow = css[deviceRowStart..css.IndexOf('}', deviceRowStart)];
        Assert.Contains("flex-direction: row", deviceRow, StringComparison.Ordinal);

        // 카드 하단 정보는 상주 · 입실 둘만 남는다.
        Assert.Contains("<dt>상주</dt>", html);
        Assert.Contains("<dt>입실</dt>", html);
        Assert.DoesNotContain("<dt>입관</dt>", html);
        Assert.DoesNotContain("<dt>발인</dt>", html);
        Assert.DoesNotContain("<dt>장지</dt>", html);
        Assert.DoesNotContain("<dt>사용</dt>", html);
    }

    [Fact]
    public async Task 빈_호실도_연결된_기기가_있으면_오른쪽에_기기_카드를_표시한다()
    {
        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-empty",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    DeviceCount = 2,
                    OnlineDeviceCount = 2,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-a",
                            Name = "대기 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                            VideoId = "vid-1",
                            IsVideoEnabled = true,
                            VideoName = "연꽃",
                        },
                        new Device
                        {
                            Id = "dev-b",
                            Name = "대기 미디어",
                            DeviceType = "MULTIMEDIA",
                            Status = "ONLINE",
                            SortOrder = 2,
                            MusicId = "mus-1",
                            IsMusicEnabled = true,
                            MusicName = "찬송",
                        },
                    ],
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 1,
                UsingRooms = 0,
                EmptyRooms = 1,
                TotalDevices = 2,
                OnlineDevices = 2,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        Assert.Contains("현재 비어 있습니다", html);
        // 빈 호실도 사진 자리에 점선 상자를 두어 고인 있는 호실과 같은 짜임으로 선다.
        Assert.Contains("fn-card__portrait fn-card__portrait--empty", html);
        Assert.Equal(2, Regex.Matches(html, @"<section class=""fn-device-card""").Count);
        Assert.Contains("연꽃", html);
        Assert.Contains("찬송", html);
        Assert.Contains("href=\"/funeral/building/device/dev-a\"", html);
        Assert.Contains("href=\"/funeral/building/device/dev-b\"", html);
        Assert.DoesNotContain("fn-card__links", html);
        Assert.DoesNotContain("href=\"/funeral/building/device\"", html);
        Assert.DoesNotContain("기기 2 대", html);
    }

    [Fact]
    public async Task 고인사진과_이름_및_기기카드_제목이_링크로_동작하고_하단_고인_및_기기_링크는_표시하지_않는다()
    {
        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-vip1",
                    RoomName = "vip1호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "USING",
                    DeceasedId = "dec-1",
                    DeceasedName = "김철수",
                    PhotoUrl = "/api/file/download/photo-kim",
                    UseDays = 1,
                    DeviceCount = 2,
                    OnlineDeviceCount = 2,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-vip1-1",
                            Name = "vip1 영정",
                            Code = "MAIN-01-0101",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                        new Device
                        {
                            Id = "dev-vip1-2",
                            Name = "vip1 미디어",
                            Code = "MAIN-01-0102",
                            DeviceType = "MULTIMEDIA",
                            Status = "ONLINE",
                            SortOrder = 2,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-vip2",
                    RoomName = "vip2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "USING",
                    DeceasedId = "dec-2",
                    DeceasedName = "이영희",
                    PhotoUrl = null,
                    UseDays = 1,
                    DeviceCount = 1,
                    OnlineDeviceCount = 1,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-vip2-1",
                            Name = "vip2 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-js201",
                    RoomName = "js201호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    DeviceCount = 1,
                    OnlineDeviceCount = 1,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-js201",
                            Name = "js201 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-fallback",
                    RoomName = "js202호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    DeviceCount = 0,
                    OnlineDeviceCount = 0,
                    Devices =
                    [
                        new Device
                        {
                            Id = "dev-js202",
                            Name = "js202 영정",
                            DeviceType = "FUNERAL_PORTRAIT",
                            Status = "ONLINE",
                            SortOrder = 1,
                        },
                    ],
                },
                new FuneralStatus
                {
                    RoomId = "room-no-dev",
                    RoomName = "js203호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "EMPTY",
                    DeviceCount = 0,
                    OnlineDeviceCount = 0,
                    Devices = [],
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 5,
                UsingRooms = 2,
                EmptyRooms = 3,
                TotalDevices = 5,
                OnlineDevices = 5,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        var vip1Start = html.IndexOf("vip1호실", StringComparison.Ordinal);
        var vip2Start = html.IndexOf("vip2호실", StringComparison.Ordinal);
        var js201Start = html.IndexOf("js201호실", StringComparison.Ordinal);
        var js202Start = html.IndexOf("js202호실", StringComparison.Ordinal);
        var js203Start = html.IndexOf("js203호실", StringComparison.Ordinal);
        Assert.True(vip1Start >= 0 && vip2Start > vip1Start && js201Start > vip2Start && js202Start > js201Start && js203Start > js202Start);

        var vip1Card = html[vip1Start..vip2Start];
        var vip2Card = html[vip2Start..js201Start];
        var js201Card = html[js201Start..js202Start];
        var js202Card = html[js202Start..js203Start];
        var js203Card = html[js203Start..];

        // 1. 사진이 있는 사용 중 호실(vip1호실): 사진과 이름 모두 고인 상세(/funeral/deceased/{id})로 이동하고 하단 고인/기기 링크는 없다.
        var vip1Href = RoomStatus.DeceasedLinkHref(board.Rooms[0]);
        Assert.Equal("/funeral/deceased/dec-1", vip1Href);
        Assert.Matches($@"<a class=""fn-card__portrait fn-card__portrait-link""[^>]*href=""{Regex.Escape(vip1Href)}""", vip1Card);
        Assert.Matches($@"<a class=""fn-card__name fn-card__name-link""[^>]*href=""{Regex.Escape(vip1Href)}""[^>]*>\s*故 김철수\s*</a>", vip1Card);
        Assert.Matches(@"<a class=""fn-device-card__name fn-device-card__name-link""[^>]*href=""/funeral/building/device/dev-vip1-1""[^>]*>\s*vip1 영정\s*</a>", vip1Card);
        Assert.Matches(@"<a class=""fn-device-card__name fn-device-card__name-link""[^>]*href=""/funeral/building/device/dev-vip1-2""[^>]*>\s*vip1 미디어\s*</a>", vip1Card);
        Assert.DoesNotContain("fn-card__links", vip1Card);
        Assert.DoesNotContain("href=\"/funeral/building/device\"", vip1Card);
        Assert.DoesNotContain("기기 2 대", vip1Card);

        // 2. 사진이 없는 사용 중 호실(vip2호실): 기본 사진 영역과 이름 모두 고인 상세(/funeral/deceased/{id})로 이동한다.
        var vip2Href = RoomStatus.DeceasedLinkHref(board.Rooms[1]);
        Assert.Equal("/funeral/deceased/dec-2", vip2Href);
        Assert.Matches($@"<a class=""fn-card__portrait fn-card__portrait-link""[^>]*href=""{Regex.Escape(vip2Href)}""", vip2Card);
        Assert.Contains("fn-card__photo-placeholder", vip2Card);
        Assert.Matches($@"<a class=""fn-card__name fn-card__name-link""[^>]*href=""{Regex.Escape(vip2Href)}""[^>]*>\s*故 이영희\s*</a>", vip2Card);
        Assert.Matches(@"<a class=""fn-device-card__name fn-device-card__name-link""[^>]*href=""/funeral/building/device/dev-vip2-1""[^>]*>\s*vip2 영정\s*</a>", vip2Card);
        Assert.DoesNotContain("fn-card__links", vip2Card);
        Assert.DoesNotContain("href=\"/funeral/building/device\"", vip2Card);

        // 3. 빈 호실(js201호실, js202호실): 하단 기기대수 링크 없이 기기 카드 제목만 링크로 제공한다.
        Assert.DoesNotContain("fn-card__links", js201Card);
        Assert.DoesNotContain("href=\"/funeral/building/device\"", js201Card);
        Assert.DoesNotContain("기기 1 대", js201Card);
        Assert.Matches(@"<a class=""fn-device-card__name fn-device-card__name-link""[^>]*href=""/funeral/building/device/dev-js201""[^>]*>\s*js201 영정\s*</a>", js201Card);

        Assert.DoesNotContain("fn-card__links", js202Card);
        Assert.DoesNotContain("기기 1 대", js202Card);
        Assert.Matches(@"<a class=""fn-device-card__name fn-device-card__name-link""[^>]*href=""/funeral/building/device/dev-js202""[^>]*>\s*js202 영정\s*</a>", js202Card);

        // 4. 연결 장비가 없는 빈 호실에는 하단 링크 영역을 그리지 않는다.
        Assert.DoesNotContain("fn-card__links", js203Card);
        Assert.DoesNotContain("href=\"/funeral/building/device\"", js203Card);

        // 5. 헬퍼 URL 계약 검증
        Assert.Equal(
            "/funeral/deceased/5e827316-e6ae-49fb-b6bf-7c6e2cedd956",
            RoomStatus.DeceasedLinkHref(new FuneralStatus { DeceasedId = "5e827316-e6ae-49fb-b6bf-7c6e2cedd956", DeceasedName = "김철수" }));
        Assert.Equal(
            "/funeral/deceased/dec%201",
            RoomStatus.DeceasedLinkHref(new FuneralStatus { DeceasedId = " dec 1 ", DeceasedName = "김철수" }));
        Assert.Equal(
            $"/funeral/deceased?keyword={Uri.EscapeDataString("김철수")}",
            RoomStatus.DeceasedLinkHref(new FuneralStatus { DeceasedId = "   ", DeceasedName = "김철수" }));
        Assert.Equal("/funeral/building/device/dev%201", RoomStatus.DeviceDetailHref(new Device { Id = " dev 1 " }));
        Assert.Null(RoomStatus.DeviceDetailHref(new Device { Id = "   " }));
        Assert.Equal("영정 1 장비 상세 (MAIN-01)", RoomStatus.DeviceDetailTitle(new Device { Code = "MAIN-01" }, "영정 1"));
        Assert.Equal("영정 1 장비 상세", RoomStatus.DeviceDetailTitle(new Device { Code = string.Empty }, "영정 1"));

        // 백엔드 StatusService 도 호실(d.Room) 경유로 연결된 장비를 범위 조회에서 누락하지 않는다.
        var statusService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "StatusService.cs"));
        Assert.Contains("d.Room != null && !d.Room.IsDeleted && allowedBuildingIds.Contains(d.Room.BuildingId)", statusService, StringComparison.Ordinal);
        Assert.Contains("d.Room != null && !d.Room.IsDeleted && d.Room.BuildingId == query.BuildingId", statusService, StringComparison.Ordinal);
        Assert.Contains("d.Room != null && !d.Room.IsDeleted && d.Room.FloorId == query.FloorId", statusService, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 기기_영상과_음원을_선택하거나_해제하면_기존_속성을_보존해_저장하고_약어를_즉시_갱신한다()
    {
        var handler = new RecordingMediaHandler();
        await using var provider = CreateServices(handler);

        var page = new RoomStatus();
        InjectServices(page, provider);

        var device = new Device
        {
            Id = "dev-1",
            Name = "영정 1",
            Code = "MAIN-01-0001",
            DeviceType = "FUNERAL_PORTRAIT",
            Status = "ONLINE",
            VideoId = "vid-1",
            IsVideoEnabled = true,
            VideoName = "국화",
            MusicId = "mus-1",
            IsMusicEnabled = true,
            MusicName = "추모1",
        };
        var room = new FuneralStatus
        {
            RoomId = "room-1",
            RoomName = "특1호실",
            Status = "USING",
            DeceasedId = "dec-1",
            DeceasedName = "홍길동",
            Devices = [device],
        };

        typeof(RoomStatus).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(page, (IReadOnlyList<FuneralStatus>)[room]);

        // 1. 영상 버튼 클릭 → 다른 영상(산수) 선택
        await page.OpenMediaPickerAsync(room, device, RoomStatus.MediaKind.Video);
        Assert.Contains(handler.Requests, r => r.Contains("funeral/building/source/list?type=VIDEO", StringComparison.Ordinal));

        var nextVideo = new MediaSource { Id = "vid-2", Name = "산수 배경 영상", ShortName = "산수", SourceType = "VIDEO" };
        await page.SelectMediaAsync(nextVideo);

        Assert.NotNull(handler.LastPutAttribute);
        Assert.Equal("vid-2", handler.LastPutAttribute!.VideoId);
        Assert.True(handler.LastPutAttribute.IsVideoEnabled);
        // 기존 속성(볼륨·방향·음원)은 그대로 보존돼야 한다.
        Assert.Equal(72, handler.LastPutAttribute.MusicVolume);
        Assert.Equal("PORTRAIT", handler.LastPutAttribute.DisplayOrientation);
        Assert.Equal("mus-1", handler.LastPutAttribute.MusicId);
        Assert.True(handler.LastPutAttribute.IsMusicEnabled);

        Assert.Equal("vid-2", device.VideoId);
        Assert.True(device.IsVideoEnabled);
        Assert.Equal("산수", page.ResolveActiveVideoAbbreviation(device));

        // 2. 음원 버튼 클릭 → 다른 음원(성가) 선택
        await page.OpenMediaPickerAsync(room, device, RoomStatus.MediaKind.Audio);
        Assert.Contains(handler.Requests, r => r.Contains("funeral/building/source/list?type=AUDIO", StringComparison.Ordinal));

        var nextAudio = new MediaSource { Id = "mus-2", Name = "고요한 성가", ShortName = "성가", SourceType = "AUDIO" };
        await page.SelectMediaAsync(nextAudio);

        Assert.Equal("mus-2", handler.LastPutAttribute!.MusicId);
        Assert.True(handler.LastPutAttribute.IsMusicEnabled);
        Assert.Equal("vid-2", handler.LastPutAttribute.VideoId);
        Assert.Equal("성가", page.ResolveActiveMusicAbbreviation(device));

        // 3. 음원 해제(미사용) 선택
        await page.OpenMediaPickerAsync(room, device, RoomStatus.MediaKind.Audio);
        await page.SelectMediaAsync(null);

        Assert.Null(handler.LastPutAttribute!.MusicId);
        Assert.False(handler.LastPutAttribute.IsMusicEnabled);
        Assert.Null(page.ResolveActiveMusicAbbreviation(device));
    }

    [Fact]
    public void 약어가_비어있거나_공백이면_미디어_이름으로_대체하고_백엔드도_동일_규칙을_쓴다()
    {
        var withShort = new MediaSource { Id = "m1", Name = "국화 배경 영상", ShortName = "  국화  " };
        var blankShort = new MediaSource { Id = "m2", Name = "연꽃 영상", ShortName = "   " };
        var nullShort = new MediaSource { Id = "m3", Name = "추모곡", ShortName = null };

        Assert.Equal("국화", RoomStatus.MediaAbbreviationOf(withShort));
        Assert.Equal("연꽃 영상", RoomStatus.MediaAbbreviationOf(blankShort));
        Assert.Equal("추모곡", RoomStatus.MediaAbbreviationOf(nullShort));
        Assert.Null(RoomStatus.ResolveActiveMediaAbbreviation(false, "m1", "국화", [withShort]));

        var deviceService = File.ReadAllText(Path.Combine(ApiRoot, "Services", "DeviceService.cs"));
        Assert.Contains("MediaDisplayName(", deviceService, StringComparison.Ordinal);
        Assert.DoesNotContain("m.ShortName ?? m.Name", deviceService, StringComparison.Ordinal);
    }

    [Fact]
    public void 호실카드_장비의_영상과_음원_버튼은_상태와_무관하게_동일한_크기이며_모바일에서_터치하기_쉬운_크기로_배치된다()
    {
        var css = File.ReadAllText(Path.Combine(WebRoot(), "src", "Apps", "JSini.Web.Funeral", "wwwroot", "funeral.css"));

        static string ExtractRule(string source, string selector, int startAt = 0)
        {
            var start = source.IndexOf(selector, startAt, StringComparison.Ordinal);
            Assert.True(start >= 0, $"CSS selector not found: {selector}");
            var open = source.IndexOf('{', start);
            Assert.True(open >= 0);
            var depth = 0;
            for (var i = open; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source[start..(i + 1)];
                    }
                }
            }

            throw new Xunit.Sdk.XunitException($"Unclosed CSS block for: {selector}");
        }

        // 1. 공통 버튼(그외 장비 포함): 사용·미사용과 무관하게 최소 44px(2.75rem) 동일 높이 + 터치 반응 최적화 + 가로 텍스트 유지
        var baseBtnRule = ExtractRule(css, ".fn-device-media-btn {");
        Assert.Contains("box-sizing: border-box;", baseBtnRule, StringComparison.Ordinal);
        Assert.Contains("min-height: max(2.75rem,", baseBtnRule, StringComparison.Ordinal);
        Assert.Contains("touch-action: manipulation;", baseBtnRule, StringComparison.Ordinal);
        Assert.Contains("white-space: nowrap;", baseBtnRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", baseBtnRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", baseBtnRule, StringComparison.Ordinal);

        var labelRule = ExtractRule(css, ".fn-device-media-btn__label {");
        Assert.Contains("flex-wrap: nowrap;", labelRule, StringComparison.Ordinal);
        Assert.Contains("white-space: nowrap;", labelRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", labelRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", labelRule, StringComparison.Ordinal);

        var textRule = ExtractRule(css, ".fn-device-media-btn__text {");
        Assert.Contains("white-space: nowrap;", textRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", textRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", textRule, StringComparison.Ordinal);

        var valueRule = ExtractRule(css, ".fn-device-media-btn__value {");
        Assert.Contains("white-space: nowrap;", valueRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", valueRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", valueRule, StringComparison.Ordinal);

        // 2. 데스크톱 호실 카드 안 장비 버튼: 2열 고정 동일 너비(grid) + 동일 높이(width: auto 금지) + 가로 한 줄 유지
        var cardMediaRule = ExtractRule(css, ".fn-card .fn-device-card__media {");
        Assert.Contains("display: grid;", cardMediaRule, StringComparison.Ordinal);
        Assert.Contains("grid-template-columns: repeat(2, 4rem);", cardMediaRule, StringComparison.Ordinal);
        Assert.Contains("flex: 0 0 auto;", cardMediaRule, StringComparison.Ordinal);

        var cardBtnRule = ExtractRule(css, ".fn-card .fn-device-media-btn {");
        Assert.Contains("flex-wrap: nowrap;", cardBtnRule, StringComparison.Ordinal);
        Assert.Contains("width: 100%;", cardBtnRule, StringComparison.Ordinal);
        Assert.Contains("height: max(1.75rem,", cardBtnRule, StringComparison.Ordinal);
        Assert.Contains("justify-content: center;", cardBtnRule, StringComparison.Ordinal);
        Assert.Contains("white-space: nowrap;", cardBtnRule, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", cardBtnRule, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", cardBtnRule, StringComparison.Ordinal);
        Assert.DoesNotContain("width: auto;", cardBtnRule, StringComparison.Ordinal);
        Assert.DoesNotContain("min-width: 1.6rem;", cardBtnRule, StringComparison.Ordinal);

        // 3. 모바일·터치 환경: 2단 배치 + 1:1 동일 너비 + 최소 44px(2.75rem) 높이 + '영상'/'음원' 라벨 가로 표시
        var mobileBlock = ExtractRule(css, "@media (max-width: 767px), (hover: none) and (pointer: coarse) {");
        var mobileDeviceCard = ExtractRule(mobileBlock, ".fn-card .fn-device-card {");
        Assert.Contains("flex-direction: column;", mobileDeviceCard, StringComparison.Ordinal);

        var mobileMedia = ExtractRule(mobileBlock, ".fn-card .fn-device-card__media {");
        Assert.Contains("grid-template-columns: repeat(2, minmax(0, 1fr));", mobileMedia, StringComparison.Ordinal);
        Assert.Contains("width: 100%;", mobileMedia, StringComparison.Ordinal);

        var mobileBtn = ExtractRule(mobileBlock, ".fn-card .fn-device-media-btn {");
        Assert.Contains("flex-wrap: nowrap;", mobileBtn, StringComparison.Ordinal);
        Assert.Contains("min-height: 2.75rem;", mobileBtn, StringComparison.Ordinal);
        Assert.Contains("height: max(2.75rem,", mobileBtn, StringComparison.Ordinal);
        Assert.Contains("white-space: nowrap;", mobileBtn, StringComparison.Ordinal);
        Assert.Contains("word-break: keep-all;", mobileBtn, StringComparison.Ordinal);
        Assert.Contains("writing-mode: horizontal-tb;", mobileBtn, StringComparison.Ordinal);

        var mobileLabelText = ExtractRule(mobileBlock, ".fn-card .fn-device-media-btn__text {");
        Assert.Contains("display: inline;", mobileLabelText, StringComparison.Ordinal);
        Assert.Contains("white-space: nowrap;", mobileLabelText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task 종교는_나이_아래줄에_표시하고_종교가_없거나_NONE이면_표시하지_않는다()
    {
        Assert.Null(RoomStatus.ReligionLabel(null));
        Assert.Null(RoomStatus.ReligionLabel(""));
        Assert.Null(RoomStatus.ReligionLabel("   "));
        Assert.Null(RoomStatus.ReligionLabel("NONE"));
        Assert.Null(RoomStatus.ReligionLabel("none"));
        Assert.Null(RoomStatus.ReligionLabel(" None "));
        Assert.Equal("기독교", RoomStatus.ReligionLabel("  기독교  "));

        var board = new RoomBoard
        {
            Rooms =
            [
                new FuneralStatus
                {
                    RoomId = "room-rel",
                    RoomName = "특1호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "USING",
                    DeceasedId = "dec-rel",
                    DeceasedName = "김기독",
                    DeceasedGender = "MALE",
                    DeceasedAge = 78,
                    Religion = "기독교",
                },
                new FuneralStatus
                {
                    RoomId = "room-none",
                    RoomName = "특2호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "USING",
                    DeceasedId = "dec-2",
                    DeceasedName = "이무교",
                    DeceasedGender = "FEMALE",
                    DeceasedAge = 84,
                    Religion = "NONE",
                },
                new FuneralStatus
                {
                    RoomId = "room-empty-rel",
                    RoomName = "특3호실",
                    BuildingId = "bld-1",
                    BuildingName = "본관",
                    Status = "USING",
                    DeceasedId = "dec-empty",
                    DeceasedName = "박공백",
                    DeceasedGender = "MALE",
                    DeceasedAge = 70,
                    Religion = "   ",
                },
            ],
            Summary = new StatusSummary
            {
                TotalRooms = 3,
                UsingRooms = 3,
                EmptyRooms = 0,
            },
        };

        var html = await RenderRoomStatusAsync(board);

        var card1Start = html.IndexOf("특1호실", StringComparison.Ordinal);
        var card2Start = html.IndexOf("특2호실", StringComparison.Ordinal);
        var card3Start = html.IndexOf("특3호실", StringComparison.Ordinal);
        Assert.True(card1Start >= 0 && card2Start > card1Start && card3Start > card2Start);

        var card1 = html[card1Start..card2Start];
        var card2 = html[card2Start..card3Start];
        var card3 = html[card3Start..];

        // 1. 종교가 있는 호실: 나이 줄(.fn-card__age-line)이 끝난 뒤 별도의 아래 줄(.fn-card__religion-line)에 표시된다.
        var ageLineStart = card1.IndexOf("fn-card__age-line", StringComparison.Ordinal);
        var ageLineEnd = card1.IndexOf("</div>", ageLineStart, StringComparison.Ordinal);
        var religionLineStart = card1.IndexOf("fn-card__religion-line", StringComparison.Ordinal);
        var religionTextIdx = card1.IndexOf("기독교", religionLineStart, StringComparison.Ordinal);
        var factsIdx = card1.IndexOf("fn-card__facts", religionLineStart, StringComparison.Ordinal);

        Assert.True(ageLineStart >= 0);
        Assert.True(ageLineEnd > ageLineStart);
        Assert.DoesNotContain("기독교", card1[ageLineStart..ageLineEnd]);
        Assert.True(religionLineStart > ageLineEnd);
        Assert.True(religionTextIdx > religionLineStart);
        Assert.True(factsIdx > religionTextIdx);

        // 2. 종교가 NONE 인 호실: NONE 글자와 종교 줄 모두 표시하지 않는다.
        Assert.DoesNotContain("NONE", card2, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fn-card__religion-line", card2, StringComparison.Ordinal);
        Assert.Contains("84세", card2);

        // 3. 종교가 공백인 호실: 종교 줄을 표시하지 않는다.
        Assert.DoesNotContain("fn-card__religion-line", card3, StringComparison.Ordinal);
        Assert.Contains("70세", card3);
    }

    private static void InjectServices(RoomStatus page, IServiceProvider provider)
    {
        void SetProp(Type owner, string name, object value)
        {
            var prop = owner.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(prop);
            prop!.SetValue(page, value);
        }

        SetProp(typeof(RoomStatus), "Api", provider.GetRequiredService<FuneralApi>());
        SetProp(typeof(RoomStatus), "Status", provider.GetRequiredService<DeviceStatusRelay>());
        SetProp(typeof(BasePage), "Permissions", provider.GetRequiredService<IPermissionContext>());
        SetProp(typeof(BasePage), "Navigation", provider.GetRequiredService<NavigationManager>());
        SetProp(typeof(DataPage), "Toasts", provider.GetRequiredService<Toasts>());
    }

    private static ServiceProvider CreateServices(HttpMessageHandler? handler = null)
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
        services.AddSingleton(new GatewayClient(new HttpClient(handler ?? new EmptyJsonHandler()) { BaseAddress = new Uri("http://localhost/") }));
        services.AddSingleton<FuneralApi>();
        services.AddSingleton(new FileUploadClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:59999/") }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<DeviceStatusRelay>();
        return services.BuildServiceProvider();
    }

    private static async Task<string> RenderRoomStatusAsync(RoomBoard board)
    {
        await using var provider = CreateServices();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        StubRoomStatus.NextBoard = board;

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<StubRoomStatus>();
            await root.QuiescenceTask;
            return WebUtility.HtmlDecode(root.ToHtmlString());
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

    private sealed class RecordingMediaHandler : HttpMessageHandler
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public List<string> Requests { get; } = [];
        public DeviceAttribute? LastPutAttribute { get; private set; }

        private DeviceAttribute _stored = new()
        {
            Id = "attr-1",
            DeviceId = "dev-1",
            DisplayOrientation = "PORTRAIT",
            MusicVolume = 72,
            VideoId = "vid-1",
            IsVideoEnabled = true,
            MusicId = "mus-1",
            IsMusicEnabled = true,
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.PathAndQuery.TrimStart('/') ?? string.Empty;
            Requests.Add(path);

            if (request.Method == HttpMethod.Get && path.StartsWith("funeral/building/source/list?type=VIDEO", StringComparison.Ordinal))
            {
                var videos = new[]
                {
                    new MediaSource { Id = "vid-1", Name = "국화 배경 영상", ShortName = "국화", SourceType = "VIDEO" },
                    new MediaSource { Id = "vid-2", Name = "산수 배경 영상", ShortName = "산수", SourceType = "VIDEO" },
                };
                return OkJson(new { success = true, data = new { result = videos } });
            }

            if (request.Method == HttpMethod.Get && path.StartsWith("funeral/building/source/list?type=AUDIO", StringComparison.Ordinal))
            {
                var audios = new[]
                {
                    new MediaSource { Id = "mus-1", Name = "추모 1번 곡", ShortName = "추모1", SourceType = "AUDIO" },
                    new MediaSource { Id = "mus-2", Name = "고요한 성가", ShortName = "성가", SourceType = "AUDIO" },
                };
                return OkJson(new { success = true, data = new { result = audios } });
            }

            if (request.Method == HttpMethod.Get && path.StartsWith("funeral/building/device-attribute/", StringComparison.Ordinal))
            {
                return OkJson(new { success = true, data = new { result = new[] { _stored } } });
            }

            if (request.Method == HttpMethod.Put && path.StartsWith("funeral/building/device-attribute", StringComparison.Ordinal))
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                var updated = JsonSerializer.Deserialize<DeviceAttribute>(body, JsonOptions);
                Assert.NotNull(updated);
                LastPutAttribute = updated;
                _stored = updated!;
                return OkJson(new { success = true, data = new { result = new[] { _stored } } });
            }

            return OkJson(new { success = true, data = new { result = Array.Empty<object>() } });
        }

        private static HttpResponseMessage OkJson(object payload) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json"),
            };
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
