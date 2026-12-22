using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Http;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class BuildingList
{
    [Inject] private FuneralApi Api { get; set; } = default!;
    [Inject] private FileGroupClient Files { get; set; } = default!;
    [Inject] private ImagePreview ImgPreview { get; set; } = default!;

    private IReadOnlyList<Building> _all = [];

    /// <summary>건물별 층 수. 지우기 전에 「비어 있는 건물인가」를 보여 준다.</summary>
    private Dictionary<string, int> _floorCount = [];

    private string? _keyword;

    private IReadOnlyList<Building> Shown
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_keyword))
            {
                return _all;
            }

            var k = _keyword.Trim();
            return [.. _all.Where(b =>
                b.Name.Contains(k, StringComparison.OrdinalIgnoreCase)
                || (b.Address?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false)
                || (b.LinkTitle?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false)
                || (b.LinkUrl?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false))];
        }
    }

    /// <summary>접힌 조회줄에 적을 지금 조건(<c>CommSch.MobileSummary</c>).</summary>
    private string ConditionSummary => SchSummary.Of(SchSummary.Or(_keyword));

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        // 층은 건물 전체를 한 번에 받아 센다(건물마다 물으면 왕복이 건물 수만큼 생긴다). 건물과 나란히 부른다.
        var buildings = Api.GetBuildingsAsync();
        var floorsTask = Api.GetFloorsAsync();

        await Task.WhenAll(buildings, floorsTask);

        _all = buildings.Result;
        await PopulateMissingPhotoUrlsAsync(_all);

        var floors = floorsTask.Result;
        _floorCount = floors
            .GroupBy(f => f.BuildingId)
            .ToDictionary(g => g.Key, g => g.Count());

        return _all.Count;
    }, "등록된 건물이 없습니다.", "건물 목록을 읽지 못했습니다");

    private Task ResetAsync()
    {
        _keyword = null;

        return ReloadAsync();
    }

    /// <summary>사진 칸에 적을 글자. 없으면 「미등록」이라고 말한다.</summary>
    private static string PhotoText(List<string>? photos) =>
        photos is { Count: > 0 } ? $"{photos.Count}장" : "미등록";

    /// <summary>서버 목록 응답에 사진 URL 이 비어 있더라도 그룹 아이디가 있으면 파일 그룹 API 로 보완한다.</summary>
    private async Task PopulateMissingPhotoUrlsAsync(IReadOnlyList<Building> buildings)
    {
        var groupIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in buildings)
        {
            if (b.BuildingPhotos is not { Count: > 0 } && !string.IsNullOrWhiteSpace(b.BuildingPhotoGroupId))
            {
                groupIds.Add(b.BuildingPhotoGroupId.Trim());
            }

            if (b.ParkingPhotos is not { Count: > 0 } && !string.IsNullOrWhiteSpace(b.ParkingPhotoGroupId))
            {
                groupIds.Add(b.ParkingPhotoGroupId.Trim());
            }
        }

        if (groupIds.Count == 0)
        {
            return;
        }

        var fetched = await Task.WhenAll(groupIds.Select(async groupId =>
        {
            try
            {
                var files = await Files.ListAsync(groupId);
                return (GroupId: groupId, Urls: GroupFilesToThumbnailUrls(files));
            }
            catch (ApiException)
            {
                return (GroupId: groupId, Urls: new List<string>());
            }
        }));

        var byGroup = fetched.ToDictionary(x => x.GroupId, x => x.Urls, StringComparer.Ordinal);

        foreach (var b in buildings)
        {
            if (b.BuildingPhotos is not { Count: > 0 }
                && !string.IsNullOrWhiteSpace(b.BuildingPhotoGroupId)
                && byGroup.TryGetValue(b.BuildingPhotoGroupId.Trim(), out var buildingUrls)
                && buildingUrls.Count > 0)
            {
                b.BuildingPhotos = [.. buildingUrls];
            }

            if (b.ParkingPhotos is not { Count: > 0 }
                && !string.IsNullOrWhiteSpace(b.ParkingPhotoGroupId)
                && byGroup.TryGetValue(b.ParkingPhotoGroupId.Trim(), out var parkingUrls)
                && parkingUrls.Count > 0)
            {
                b.ParkingPhotos = [.. parkingUrls];
            }
        }
    }

    /// <summary>파일 그룹 목록을 썸네일 API 경로 목록으로 바꾼다. 대표 사진을 맨 앞에 둔다.</summary>
    internal static List<string> GroupFilesToThumbnailUrls(IReadOnlyList<GroupFile>? files)
    {
        if (files is not { Count: > 0 })
        {
            return [];
        }

        return files
            .Where(f => !string.IsNullOrWhiteSpace(f.Id))
            .OrderByDescending(f => f.IsRepresentative)
            .ThenBy(f => f.SortOrder)
            .Select(f => $"/api/file/thumbnail/{f.Id.Trim()}")
            .ToList();
    }

    /// <summary>그리드 건물사진 썸네일 주소. 첫 번째 전경 사진을 150x150 썸네일 중계 경로로 돌려준다.</summary>
    internal static string? ThumbnailUrlOf(Building b)
    {
        if (b.BuildingPhotos is not { Count: > 0 })
        {
            return null;
        }

        foreach (var raw in b.BuildingPhotos)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var trimmed = raw.Trim();
            return FileDownload.FileIdOf(trimmed) is { Length: > 0 } id
                ? FileDownload.ThumbnailUrlFor(id)
                : FileDownload.RelayUrl(trimmed);
        }

        return null;
    }

    /// <summary>원본 건물사진 주소. 썸네일을 눌러 크게 볼 때 쓴다.</summary>
    internal static string? OriginalUrlOf(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        var trimmed = rawUrl.Trim();
        return FileDownload.FileIdOf(trimmed) is { Length: > 0 } id
            ? FileDownload.UrlFor(id)
            : FileDownload.RelayUrl(trimmed);
    }

    /// <summary>건물 전경 사진을 공통 미리보기 창으로 연다. 여러 장이면 이어서 넘겨 본다.</summary>
    private void OpenBuildingPhotos(Building b)
    {
        if (b.BuildingPhotos is not { Count: > 0 })
        {
            return;
        }

        var urls = b.BuildingPhotos
            .Select(OriginalUrlOf)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Cast<string>()
            .ToList();

        if (urls.Count == 0)
        {
            return;
        }

        var items = urls
            .Select((url, idx) => new ImagePreviewItem(
                url,
                urls.Count > 1 ? $"{b.Name} 건물 사진 ({idx + 1}/{urls.Count})" : $"{b.Name} 건물 사진"))
            .ToList();

        ImgPreview.OpenAll(items, 0);
    }

    internal static string? SafeLinkHrefOf(string? rawUrl)
        => RoomStatus.NormalizeSafeUrl(rawUrl);

    internal static bool IsExternalUrl(string? href)
        => !string.IsNullOrWhiteSpace(href)
           && (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
               || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    private void FillNew(Building b)
    {
        // 회사 식별자는 서버가 토큰에서 정한다. 화면이 넣으면 남의 회사에 건물을 만들 수 있다.
        b.CompanyId = string.Empty;

        // 건물은 수가 적고 사이에 끼워 넣을 일이 잦아 10 단위로 띄운다(시설 목록과 같다).
        b.SortOrder = _all.Count == 0 ? 10 : _all.Max(x => x.SortOrder) + 10;
    }

    /// <summary>약어는 기기 코드의 머리라 영문 세 자리로, 다른 건물과 겹치지 않아야 한다. 서버도 같은 것을 막는다(이 목록에 없는 건물까지).</summary>
    private string CheckAbbreviation(Building b)
    {
        var raw = b.Abbreviation;
        if (string.IsNullOrEmpty(raw))
        {
            throw new ApiException("건물약어는 필수입니다. 영문자 3자로 입력해 주십시오.");
        }

        if (raw.Any(char.IsWhiteSpace))
        {
            throw new ApiException("건물약어에는 공백을 넣을 수 없습니다.");
        }

        if (raw.Length != 3 || !raw.All(char.IsAsciiLetter))
        {
            throw new ApiException("건물약어는 영문자 3자로 입력해 주십시오.");
        }

        var abbreviation = raw.ToUpperInvariant();
        var owner = _all.FirstOrDefault(x => x.Id != b.Id
            && string.Equals(x.Abbreviation, abbreviation, StringComparison.OrdinalIgnoreCase));
        if (owner is not null)
        {
            throw new ApiException($"건물약어 {abbreviation} 은(는) 다른 건물({owner.Name})이 쓰고 있습니다.");
        }

        return abbreviation;
    }

    private Task SaveAsync((Building Item, bool IsNew) e)
    {
        e.Item.Abbreviation = CheckAbbreviation(e.Item);
        e.Item.LinkTitle = string.IsNullOrWhiteSpace(e.Item.LinkTitle) ? null : e.Item.LinkTitle.Trim();
        e.Item.LinkUrl = string.IsNullOrWhiteSpace(e.Item.LinkUrl) ? null : e.Item.LinkUrl.Trim();

        if (e.Item.LinkUrl is not null && SafeLinkHrefOf(e.Item.LinkUrl) is null)
        {
            throw new ApiException("링크URL은 http://, https:// 또는 / 로 시작하는 주소여야 합니다.");
        }

        return e.IsNew
            ? Api.CreateBuildingAsync(e.Item)
            : Api.UpdateBuildingAsync(e.Item.Id, e.Item);
    }

    private async Task DeleteAsync(Building b)
    {
        // 층이 남아 있으면 지우지 않는다(서버도 막지만 「삭제하지 못했습니다」만으로는 이유를 모른다).
        // 예외로 알린다. CommGrd 가 받아 안내로 바꾸고 목록은 그대로 둔다.
        if (_floorCount.GetValueOrDefault(b.Id) is > 0 and var floors)
        {
            throw new ApiException($"이 건물에 층이 {floors}개 있습니다. 층을 먼저 정리하십시오.");
        }

        await Api.DeleteBuildingAsync(b.Id);
    }
}
