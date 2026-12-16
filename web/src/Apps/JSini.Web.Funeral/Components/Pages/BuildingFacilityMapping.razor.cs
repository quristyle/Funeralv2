using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class BuildingFacilityMapping
{
    [Inject] private FuneralApi Api { get; set; } = default!;

    private string ConditionSummary =>
        SchSummary.NameOf(_buildings, b => b.Id, b => b.Name, _buildingId, "건물을 고르세요");

    private IReadOnlyList<Building> _buildings = [];
    private string? _buildingId;
    private IReadOnlyList<BuildingFacility> _rows = [];

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync(async () =>
        {
            _buildings = await Api.GetMyBuildingsAsync();
            _buildingId ??= _buildings.FirstOrDefault()?.Id;
            return _buildings.Count;
        }, "할당된 건물이 없습니다.", "건물 목록을 읽지 못했습니다");

        if (_buildingId is not null)
        {
            await LoadMappingAsync();
        }
    }

    private void ToggleAll(bool on)
    {
        foreach (var row in _rows)
        {
            row.Assigned = on;
        }
    }

    private Task LoadMappingAsync()
    {
        if (_buildingId is null)
        {
            Say("건물을 먼저 고르십시오.", NoticeTone.Warning);
            return Task.CompletedTask;
        }

        return LoadAsync(async () =>
        {
            _rows = await Api.GetBuildingFacilitiesAsync(_buildingId);
            return _rows.Count;
        }, "등록된 시설이 없습니다. 「시설」 화면에서 먼저 등록하십시오.", "시설 지정을 읽지 못했습니다");
    }

    private async Task SaveAsync()
    {
        if (_buildingId is null) return;

        var chosen = _rows.Where(r => r.Assigned).ToList();

        if (await RunAsync(() => Api.SaveBuildingFacilitiesAsync(_buildingId, chosen),
                $"시설 {chosen.Count}개를 지정했습니다.", "시설 지정을 저장하지 못했습니다"))
        {
            await LoadMappingAsync();
        }
    }
}
