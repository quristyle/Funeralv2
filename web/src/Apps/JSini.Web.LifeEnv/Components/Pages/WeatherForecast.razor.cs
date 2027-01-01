using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Layout;
using JSini.Web.Components.Settings;
using JSini.Web.Http;
using JSini.Web.LifeEnv.Api;

namespace JSini.Web.LifeEnv.Components.Pages;

public partial class WeatherForecast
{
    [Inject] private LifeEnvClient Client { get; set; } = default!;

    /// <summary>브라우저에 현재 위치를 묻기만 한다. 저장은 알림 설정 화면의 몫이다(현황판과 같다).</summary>
    [Inject] private GeoLocator Geo { get; set; } = default!;

    /// <summary>지역 고르개에서 내 위치를 가리키는 값. 0 은 「아직 안 골랐다」, 양수는 지역 Id 다.</summary>
    private const int MyLocationId = -1;

    /// <summary>고르개에 얹는 <b>가짜 지역</b> 한 줄. 서버에는 이런 행이 없다.</summary>
    private static WeatherLocation MyPick => new() { Id = MyLocationId, Name = "📍 내 위치" };

    /// <summary>접힌 조회줄에 적을 지금 조건(<c>CommSch.MobileSummary</c>).</summary>
    private string ConditionSummary => MyOn
        ? (string.IsNullOrWhiteSpace(_myPlace) ? "내 위치" : $"내 위치 · {_myPlace}")
        : _locations.FirstOrDefault(l => l.Id == _selectedLocationId)?.Name ?? "지역을 고르세요";

    /// <summary>사용 중(IsActive)인 등록 지역. 관리 화면용 목록이라 꺼 둔 지역도 오므로 거른다.</summary>
    private List<WeatherLocation> _locations = [];

    /// <summary>고르개 목록 — 내 위치가 맨 앞, 뒤가 사용 중인 등록 지역.</summary>
    private List<WeatherLocation> _picks = [MyPick];

    private List<WeatherTimelinePoint> _timeline = [];

    /// <summary>주간(오늘~10일) 예보. 시간대별 표가 못 보여 주는 폭이다.</summary>
    private List<MidTermForecast> _weekly = [];

    /// <summary>처음 열 때는 내 위치를 본다. 못 받으면 첫 사용 지역으로 물러난다(StartMyLocationAsync).</summary>
    private int _selectedLocationId = MyLocationId;

    private bool MyOn => _selectedLocationId == MyLocationId;

    // ── 내 위치 ──────────────────────────────────────────────
    private double _myLat;
    private double _myLon;

    /// <summary>좌표를 한 번이라도 잡았나. 못 잡은 채 부르면 0,0 이라 서버가 400 을 준다.</summary>
    private bool HasMyCoords => _myLat != 0 || _myLon != 0;

    /// <summary>받은 좌표의 행정구역 이름.</summary>
    private string? _myPlace;

    /// <summary>위치를 묻는 중인가. 브라우저가 10초까지 붙들 수 있다.</summary>
    private bool _myBusy;

    /// <summary>내 위치를 못 잡았거나 예보를 못 읽은 까닭. 토스트는 읽기 전에 사라지므로 화면에 붙박는다.</summary>
    private string? _myError;

    /// <summary>지역 목록 조회. 첫 그림은 그것이 끝나기 전에 올 수 있어, 물러날 지역을 고르기 전에 기다린다.</summary>
    private Task _ready = Task.CompletedTask;

    protected override Task OnInitializedAsync() => _ready = LoadAsync(async () =>
    {
        var all = await Client.GetLocationsAsync();

        _locations = [.. all.Where(l => l.IsActive)];
        _picks = [MyPick, .. _locations];

        // 내 위치는 첫 그림 뒤에 잡는다(브라우저에 물어야 한다). 빈 화면으로 읽히지 않게 한 칸으로 센다.
        return 1;
    }, "등록된 관측 지역이 없습니다.", "관측 지역을 읽지 못했습니다");

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await StartMyLocationAsync();
        }
    }

    private async Task OnLocationChanged(int id)
    {
        if (id == 0 || id == _selectedLocationId)
        {
            return;
        }

        _selectedLocationId = id;
        _myError = null;

        if (id == MyLocationId)
        {
            // 잡아 둔 좌표가 있으면 다시 묻지 않는다 — 볼 때마다 물으면 GPS 가 켜져 기다리게 된다.
            if (HasMyCoords)
            {
                await LoadForecastAsync();
            }
            else
            {
                await UseMyLocationAsync();
            }

            return;
        }

        await LoadForecastAsync();
    }

    private Task LoadForecastAsync() => LoadAsync(async () =>
    {
        if (MyOn)
        {
            if (!HasMyCoords)
            {
                _timeline = [];
                _weekly = [];
                return -1;
            }

            await LoadMyPointAsync();
            return _timeline.Count;
        }

        if (_selectedLocationId <= 0)
        {
            _timeline = [];
            return -1;
        }

        await LoadPointAsync();
        return _timeline.Count;
    }, "그 지역의 예보가 아직 없습니다.", "예보를 읽지 못했습니다");

    /// <summary>
    /// 한 지역의 시간대별과 주간을 함께 읽는다. 주간이 실패해도 시간대별은 보여 준다 — 중기 자료가 늦게 들어와 화면 전체가 「예보가 없다」로 읽히면 안 된다.
    /// </summary>
    private async Task LoadPointAsync()
    {
        _timeline = [.. await Client.GetForecastAsync(_selectedLocationId)];

        try
        {
            _weekly = [.. await Client.GetMidTermForecastAsync(_selectedLocationId)];
        }
        catch (ApiException)
        {
            _weekly = [];
        }
    }

    /// <summary>잡아 둔 좌표의 시간대별·주간 예보. 기상청을 바로 묻는 길이라 등록 지역과 달리 지난 시각(실측)은 없다.</summary>
    private async Task LoadMyPointAsync()
    {
        var point = await Client.GetPointForecastAsync(_myLat, _myLon);

        _myPlace = point?.Place;
        _timeline = point?.Hourly ?? [];
        _weekly = point?.Weekly ?? [];
    }

    /// <summary>
    /// 화면을 열 때 내 위치를 잡는다. 허용해 둔 브라우저는 물음창 없이 재고, 아니면 한 번 묻는다.
    /// 끝내 못 받으면 첫 사용 지역으로 물러나고 까닭은 토스트로 알린다 — 사용 지역이 없으면 내 위치에 남아 까닭을 붙박는다.
    /// </summary>
    private async Task StartMyLocationAsync()
    {
        if (!MyOn || HasMyCoords)
        {
            return;
        }

        var quiet = await Geo.QuietAsync();

        if (quiet.Ok)
        {
            _myLat = quiet.Latitude;
            _myLon = quiet.Longitude;

            await LoadForecastAsync();
            return;
        }

        await UseMyLocationAsync();
        await _ready;

        // 기다리는 동안 사람이 다른 지역을 골랐으면 그대로 둔다.
        if (MyOn && !HasMyCoords && _locations.Count > 0)
        {
            var why = _myError ?? "내 위치를 받지 못했습니다.";

            _myError = null;
            _selectedLocationId = _locations[0].Id;
            await LoadForecastAsync();

            Say($"{why} {_locations[0].Name} 지역을 보여 줍니다.", NoticeTone.Warning);
        }

        StateHasChanged();
    }

    /// <summary>위치를 묻고 그 좌표의 예보를 받는다. 묻는 동안 앞 지역 예보를 비운다 — 남으면 고른 것과 보이는 것이 어긋난다.</summary>
    private async Task UseMyLocationAsync()
    {
        _selectedLocationId = MyLocationId;
        _myError = null;
        _timeline = [];
        _weekly = [];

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

            _myLat = geo.Latitude;
            _myLon = geo.Longitude;
        }
        finally
        {
            _myBusy = false;
        }

        await LoadForecastAsync();
    }
}
