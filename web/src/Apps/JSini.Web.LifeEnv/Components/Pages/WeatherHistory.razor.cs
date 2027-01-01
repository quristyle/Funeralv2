using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Components.Settings;
using JSini.Web.LifeEnv.Api;

namespace JSini.Web.LifeEnv.Components.Pages;

public partial class WeatherHistory
{
    [Inject] private LifeEnvClient Client { get; set; } = default!;

    /// <summary>브라우저에 현재 위치를 묻기만 한다. 저장은 알림 설정 화면의 몫이다.</summary>
    [Inject] private GeoLocator Geo { get; set; } = default!;

    /// <summary>고르개에서 내 위치를 가리키는 값. 서버에는 이런 지역이 없다.</summary>
    private const int MyLocationId = -1;

    private static WeatherLocation MyPick => new() { Id = MyLocationId, Name = "📍 내 위치" };

    /// <summary>접힌 조회줄에 적을 지금 조건(<c>CommSch.MobileSummary</c>).</summary>
    private string ConditionSummary => SchSummary.Of(
        MyOn
            ? (MyNearest is { } near ? $"내 위치 · {near.Name}" : "내 위치")
            : _locations.FirstOrDefault(l => l.Id == _locationId)?.Name ?? SchSummary.Any,
        $"최근 {_days}일",
        _byHour ? $"{_hour} 시 비교" : null);

    /// <summary>사용 중(IsActive)인 등록 지역. 관리 화면용 목록이라 꺼 둔 지역도 오므로 거른다.</summary>
    private IReadOnlyList<WeatherLocation> _locations = [];

    /// <summary>고르개 목록 — 내 위치가 맨 앞, 뒤가 사용 중인 등록 지역.</summary>
    private IReadOnlyList<WeatherLocation> _picks = [MyPick];

    private IReadOnlyList<WeatherInfo> _history = [];
    private IReadOnlyList<HourlyTemp> _hourly = [];

    /// <summary>처음에는 내 위치를 본다. 못 받으면 첫 사용 지역으로 물러난다.</summary>
    private int? _locationId = MyLocationId;

    private bool MyOn => _locationId == MyLocationId;

    /// <summary>내 위치에서 격자로 가장 가까운 사용 지역. 실측은 등록 지역에만 쌓이므로 이것의 이력을 보인다.</summary>
    private WeatherLocation? MyNearest { get; set; }

    /// <summary>내 위치와 <see cref="MyNearest"/> 사이의 대략 거리(km, 격자 5km 칸 기준).</summary>
    private double _myKm;

    private bool _myBusy;

    /// <summary>위치를 못 받은 까닭. 토스트는 읽기 전에 사라지므로 화면에 붙박는다.</summary>
    private string? _myError;

    /// <summary>실제로 조회할 지역 Id — 내 위치면 가장 가까운 사용 지역이다.</summary>
    private int? QueryId => MyOn ? MyNearest?.Id : _locationId;
    private int _days = 7;

    private bool _byHour;
    private int _hour = 14;

    private static readonly object[] DayOptions =
    [
        new { Value = 3, Text = "최근 3일" },
        new { Value = 7, Text = "최근 7일" },
        new { Value = 14, Text = "최근 14일" },
        new { Value = 30, Text = "최근 30일" },
        new { Value = 90, Text = "최근 90일" },
    ];

    private static readonly int[] Hours = [.. Enumerable.Range(0, 24)];

    /// <summary>지역 목록 조회. 위치를 먼저 받아도 가까운 지역을 고르려면 이것이 끝나야 한다.</summary>
    private Task _ready = Task.CompletedTask;

    protected override Task OnInitializedAsync() => _ready = LoadAsync(async () =>
    {
        var all = await Client.GetLocationsAsync();

        _locations = [.. all.Where(l => l.IsActive)];
        _picks = [MyPick, .. _locations];

        return _locations.Count;
    }, "사용 중인 관측 지역이 없습니다.", "관측 지역을 읽지 못했습니다");

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await StartMyLocationAsync();
        }
    }

    private async Task OnLocationChanged(int? id)
    {
        if (id is null or 0 || id == _locationId)
        {
            return;
        }

        _locationId = id;
        _myError = null;

        if (id == MyLocationId && MyNearest is null)
        {
            await UseMyLocationAsync();
            return;
        }

        await ReloadAsync();
    }

    /// <summary>
    /// 화면을 열 때 내 위치를 잡는다. 허용해 둔 브라우저는 물음창 없이 재고, 아니면 한 번 묻는다.
    /// 끝내 못 받으면 첫 사용 지역으로 물러나고 까닭은 토스트로 알린다.
    /// </summary>
    private async Task StartMyLocationAsync()
    {
        if (!MyOn || MyNearest is not null)
        {
            return;
        }

        var quiet = await Geo.QuietAsync();

        if (quiet.Ok)
        {
            await _ready;
            PickNearest(quiet.Latitude, quiet.Longitude);
            await ReloadAsync();
            StateHasChanged();
            return;
        }

        await UseMyLocationAsync();

        // 기다리는 동안 사람이 다른 지역을 골랐으면 그대로 둔다.
        if (MyOn && MyNearest is null && _locations.Count > 0)
        {
            var why = _myError ?? "내 위치를 받지 못했습니다.";

            _myError = null;
            _locationId = _locations[0].Id;
            await ReloadAsync();

            Say($"{why} {_locations[0].Name} 지역을 보여 줍니다.", NoticeTone.Warning);
        }

        StateHasChanged();
    }

    /// <summary>위치를 묻고 가장 가까운 사용 지역의 실측을 읽는다. 묻는 동안 앞 지역 표를 비운다.</summary>
    private async Task UseMyLocationAsync()
    {
        _locationId = MyLocationId;
        _myError = null;
        _history = [];
        _hourly = [];

        _myBusy = true;
        StateHasChanged();

        try
        {
            var geo = await Geo.LocateAsync();

            if (!geo.Ok)
            {
                _myError = string.IsNullOrWhiteSpace(geo.Error) ? "위치를 받지 못했습니다." : geo.Error!;
                return;
            }

            await _ready;
            PickNearest(geo.Latitude, geo.Longitude);

            if (MyNearest is null)
            {
                _myError = "사용 중인 관측 지역이 없어 내 위치의 실측을 보일 수 없습니다.";
                return;
            }
        }
        finally
        {
            _myBusy = false;
        }

        await ReloadAsync();
    }

    /// <summary>좌표를 기상청 격자로 바꿔 격자 거리가 가장 짧은 사용 지역을 고른다.</summary>
    private void PickNearest(double lat, double lon)
    {
        var (nx, ny) = KmaGrid.ToGrid(lat, lon);

        var best = _locations
            .Select(l => (Loc: l, Cells: Math.Sqrt(Math.Pow(l.Nx - nx, 2) + Math.Pow(l.Ny - ny, 2))))
            .OrderBy(x => x.Cells)
            .FirstOrDefault();

        MyNearest = best.Loc;
        _myKm = best.Loc is null ? 0 : best.Cells * KmaGrid.CellKm;
    }

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (QueryId is not { } id)
        {
            // 내 위치를 아직 못 잡았으면 「기록 없음」이 아니다 — 까닭은 화면의 안내 줄이 말한다.
            _history = [];
            _hourly = [];
            return -1;
        }

        if (_byHour)
        {
            _hourly = await Client.GetHourlyHistoryAsync(id, _hour, _days);
            return _hourly.Count;
        }

        // 실측 조회는 지역 **이름**으로 받는다. 식별자가 아니다.
        var name = _locations.FirstOrDefault(l => l.Id == id)?.Name;
        _history = name is null ? [] : await Client.GetHistoryAsync(name, _days);

        return _history.Count;
    }, "그 기간에 기록이 없습니다.", "실측 이력을 읽지 못했습니다");

    /// <summary>
    /// 전날 같은 시각과의 차이. 목록은 최근이 위라 「전날」은 다음 줄이다 — 순서를 잘못 보면 부호가 뒤집힌다.
    /// </summary>
    private double? DiffFromPreviousDay(HourlyTemp row)
    {
        var index = _hourly.ToList().FindIndex(x => x.Date == row.Date);

        return index >= 0 && index + 1 < _hourly.Count
            ? Math.Round(row.Temp - _hourly[index + 1].Temp, 1)
            : null;
    }
}
