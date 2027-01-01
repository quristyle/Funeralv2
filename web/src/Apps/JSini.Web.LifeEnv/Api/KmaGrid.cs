namespace JSini.Web.LifeEnv.Api;

/// <summary>
/// 위경도 → 기상청 격자(nx·ny). 서버 LifeEnvServer.Utilities.GridConverter 와 같은 Lambert 식이다 —
/// 가장 가까운 등록 지역을 고르는 데만 쓰므로 기상청을 한 번도 부르지 않으려고 화면 쪽에 둔다.
/// </summary>
public static class KmaGrid
{
    private const double Re = 6371.00877;
    private const double Grid = 5.0;
    private const double Slat1 = 30.0;
    private const double Slat2 = 60.0;
    private const double Olon = 126.0;
    private const double Olat = 38.0;
    private const double Xo = 43.0;
    private const double Yo = 136.0;

    private const double DegRad = Math.PI / 180.0;

    /// <summary>격자 한 칸의 길이(km).</summary>
    public const double CellKm = Grid;

    private static readonly double Sn;
    private static readonly double Sf;
    private static readonly double Ro;

    static KmaGrid()
    {
        var re = Re / Grid;
        var slat1 = Slat1 * DegRad;
        var slat2 = Slat2 * DegRad;
        var olat = Olat * DegRad;

        var sn = Math.Tan(Math.PI * 0.25 + slat2 * 0.5) / Math.Tan(Math.PI * 0.25 + slat1 * 0.5);
        Sn = Math.Log(Math.Cos(slat1) / Math.Cos(slat2)) / Math.Log(sn);

        var sf = Math.Tan(Math.PI * 0.25 + slat1 * 0.5);
        Sf = Math.Pow(sf, Sn) * Math.Cos(slat1) / Sn;

        var ro = Math.Tan(Math.PI * 0.25 + olat * 0.5);
        Ro = re * Sf / Math.Pow(ro, Sn);
    }

    public static (int Nx, int Ny) ToGrid(double latitude, double longitude)
    {
        var re = Re / Grid;

        var ra = Math.Tan(Math.PI * 0.25 + latitude * DegRad * 0.5);
        ra = re * Sf / Math.Pow(ra, Sn);

        var theta = longitude * DegRad - Olon * DegRad;
        if (theta > Math.PI) theta -= 2.0 * Math.PI;
        if (theta < -Math.PI) theta += 2.0 * Math.PI;
        theta *= Sn;

        var nx = (int)Math.Floor(ra * Math.Sin(theta) + Xo + 0.5);
        var ny = (int)Math.Floor(Ro - ra * Math.Cos(theta) + Yo + 0.5);

        return (nx, ny);
    }
}
