using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Http;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class FacilityList
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    /// <summary>기본 자료의 분류. 편집 창에서는 목록에 없는 분류도 적을 수 있다.</summary>
    private static readonly string[] BaseCategories = ["안치", "염습", "의식", "접객", "편의", "기타"];

    private IReadOnlyList<Facility> _all = [];
    private string? _category;
    private bool _activeOnly;

    private IEnumerable<string> Categories =>
        BaseCategories.Concat(_all.Select(f => f.Category).OfType<string>()).Distinct(StringComparer.Ordinal);

    private IReadOnlyList<SchOption> CategoryOptions =>
        [.. Categories.Select(c => new SchOption(c, c))];

    private IReadOnlyList<Facility> Rows =>
        [.. _all.Where(f => (_category is null || f.Category == _category) && (!_activeOnly || f.IsActive))];

    private string ConditionSummary => SchSummary.Of(SchSummary.Or(_category), SchSummary.On(_activeOnly, "사용 중"));

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _all = await Api.GetFacilitiesAsync();
        return Rows.Count;
    }, "등록된 시설이 없습니다.", "시설 목록을 읽지 못했습니다");

    private void FillNew(Facility f)
    {
        f.Category = _category;
        f.ChargeUnit = "ONCE";
        f.IsActive = true;
        f.SortOrder = _all.Count == 0 ? 10 : _all.Max(x => x.SortOrder) + 10;
    }

    private Task SaveAsync((Facility Item, bool IsNew) e)
    {
        if (string.IsNullOrWhiteSpace(e.Item.Code)) throw new ApiException("코드를 넣으십시오.");
        if (string.IsNullOrWhiteSpace(e.Item.Name)) throw new ApiException("시설명을 넣으십시오.");

        return e.IsNew
            ? Api.CreateFacilityAsync(e.Item)
            : Api.UpdateFacilityAsync(e.Item.Id, e.Item);
    }

    private Task DeleteAsync(Facility f) => Api.DeleteFacilityAsync(f.Id);
}
