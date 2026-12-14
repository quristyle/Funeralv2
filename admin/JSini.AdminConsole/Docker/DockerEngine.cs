using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JSini.AdminConsole.Docker;

/// <summary>도커 엔진 API 를 유닉스 소켓으로 직접 부른다.</summary>
/// <remarks>
/// Docker.DotNet 같은 꾸러미를 쓰지 않는 까닭은 이 앱이 참조를 하나도 두지 않기로 한 것과 같다
/// (<c>JSini.AdminConsole.csproj</c> 머리말). 쓰는 길이 다섯뿐이라 직접 부르는 편이 짧다 —
/// 목록 · 켜기 · 끄기 · 다시 시작 · 로그.
///
/// AuthServer 의 <c>DeployStatusEndpoints</c> 도 같은 방식으로 소켓을 읽지만 **거기는 읽기 전용**이다
/// (<c>docker.sock:ro</c>). 이 앱만 쓰기로 마운트하고, 그래서 여기에 닿는 것은 곧 호스트의 도커를
/// 쥐는 것이다 — 문지기(<c>SessionAuth</c>)가 이 클래스의 유일한 보호막이다.
/// </remarks>
public sealed class DockerEngine(IConfiguration config, ILogger<DockerEngine> log) : IDisposable
{
    /// <summary>도커 소켓 자리. 운영에서는 compose 가 같은 자리에 마운트한다.</summary>
    private readonly string _socketPath =
        config["Docker:SocketPath"] ?? "/var/run/docker.sock";

    /// <summary>이 제어판이 다루는 compose 프로젝트. 라벨이 이 값인 컨테이너만 보이고 만질 수 있다.</summary>
    public string Project { get; } = config["Docker:Project"] ?? "jsini";

    private HttpClient? _http;
    private readonly Lock _gate = new();

    /// <summary>소켓이 아예 없는 환경(개발 장비 · 윈도)인가. 화면이 「왜 비었는지」를 말해야 해서 예외로 두지 않는다.</summary>
    public bool Available => File.Exists(_socketPath);

    public string SocketPath => _socketPath;

    private HttpClient Http
    {
        get
        {
            // 한 번만 만든다. 소켓 연결은 요청마다 새로 맺어지므로 클라이언트를 돌려 써도 상태가 섞이지 않는다.
            if (_http is not null) return _http;
            lock (_gate)
            {
                if (_http is not null) return _http;

                var path = _socketPath;
                var handler = new SocketsHttpHandler
                {
                    ConnectCallback = async (_, ct) =>
                    {
                        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                        await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), ct);
                        return new NetworkStream(socket, ownsSocket: true);
                    },
                };

                // 호스트 이름은 소켓이라 뜻이 없다. 그래도 절대 주소가 있어야 HttpClient 가 받는다.
                _http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
                return _http;
            }
        }
    }

    // ── 목록 ────────────────────────────────────────────────

    /// <summary>이 compose 프로젝트의 컨테이너 전부(멈춘 것 포함).</summary>
    /// <remarks>
    /// <c>all=true</c> 가 핵심이다. 기본값은 **도는 것만** 주는데, 이 화면이 가장 쓸모 있는 때가
    /// 바로 무언가 멈춰 있을 때다 — 그때 목록에서 사라지면 켤 단추를 놓을 자리가 없다.
    /// </remarks>
    public async Task<IReadOnlyList<DockerContainer>> ListAsync(CancellationToken ct)
    {
        var filters = JsonSerializer.Serialize(new Dictionary<string, string[]>
        {
            ["label"] = [$"com.docker.compose.project={Project}"],
        });

        var url = $"/containers/json?all=true&filters={Uri.EscapeDataString(filters)}";
        var rows = await Http.GetFromJsonAsync<List<DockerContainer>>(url, ct) ?? [];

        // compose 서비스 이름으로 세운다. 도커가 주는 차례는 만든 때라 배포할 때마다 줄이 바뀐다.
        return [.. rows.OrderBy(r => r.Service, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>compose 서비스 이름으로 컨테이너 하나를 찾는다. 없으면 <c>null</c>.</summary>
    public async Task<DockerContainer?> FindAsync(string service, CancellationToken ct)
    {
        var rows = await ListAsync(ct);
        return rows.FirstOrDefault(r =>
            string.Equals(r.Service, service, StringComparison.OrdinalIgnoreCase));
    }

    // ── 제어 ────────────────────────────────────────────────

    /// <summary>컨테이너를 켠다.</summary>
    public Task<DockerResult> StartAsync(string id, CancellationToken ct)
        => PostAsync($"/containers/{id}/start", ct);

    /// <summary>컨테이너를 끈다. <paramref name="seconds"/> 만큼 곱게 끝나기를 기다린 뒤 죽인다.</summary>
    public Task<DockerResult> StopAsync(string id, int seconds, CancellationToken ct)
        => PostAsync($"/containers/{id}/stop?t={seconds}", ct);

    /// <summary>컨테이너를 다시 시작한다.</summary>
    public Task<DockerResult> RestartAsync(string id, int seconds, CancellationToken ct)
        => PostAsync($"/containers/{id}/restart?t={seconds}", ct);

    private async Task<DockerResult> PostAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await Http.PostAsync(url, content: null, ct);

            // 304 는 「이미 그 상태다」(켜진 것을 또 켰다). 오류가 아니라 **할 일이 없었다**는 뜻이라
            // 실패로 올리면 화면이 멀쩡한 동작을 빨갛게 말한다.
            if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
                return DockerResult.NoChange;

            if (response.IsSuccessStatusCode) return DockerResult.Done;

            var body = await response.Content.ReadAsStringAsync(ct);
            log.LogWarning("도커 호출 실패 {Url} → {Status} {Body}", url, (int)response.StatusCode, body);
            return DockerResult.Failed(Message(body) ?? $"도커가 {(int)response.StatusCode} 를 돌려주었습니다.");
        }
        catch (Exception ex)
        {
            log.LogError(ex, "도커 소켓을 부르지 못했습니다 {Url}", url);
            return DockerResult.Failed(ex.Message);
        }
    }

    /// <summary>도커의 오류 본문(<c>{"message":"…"}</c>)에서 한 줄만 꺼낸다. 아니면 <c>null</c>.</summary>
    private static string? Message(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    // ── 로그 ────────────────────────────────────────────────

    /// <summary>컨테이너 로그 끝부분.</summary>
    /// <remarks>
    /// TTY 가 아닌 컨테이너의 로그는 **8바이트 머리가 붙은 토막들**로 온다(스트림 종류 1 + 예비 3 + 길이 4).
    /// 그대로 글자로 바꾸면 줄마다 앞에 깨진 글자가 끼므로 풀어서 잇는다.
    /// </remarks>
    public async Task<string> LogsAsync(string id, int tail, CancellationToken ct)
    {
        var url = $"/containers/{id}/logs?stdout=true&stderr=true&timestamps=true&tail={tail}";
        var raw = await Http.GetByteArrayAsync(url, ct);
        return Demux(raw);
    }

    internal static string Demux(byte[] raw)
    {
        var text = new StringBuilder();
        var i = 0;
        while (i + 8 <= raw.Length)
        {
            // 머리 모양이 아니면(스트림 종류가 0~2 가 아니거나 예비 칸이 0 이 아니면) 머리가 없는 것으로 본다.
            var kind = raw[i];
            var framed = kind <= 2 && raw[i + 1] == 0 && raw[i + 2] == 0 && raw[i + 3] == 0;
            if (!framed) return Encoding.UTF8.GetString(raw);

            var length = (raw[i + 4] << 24) | (raw[i + 5] << 16) | (raw[i + 6] << 8) | raw[i + 7];
            i += 8;
            if (length < 0 || i + length > raw.Length) length = raw.Length - i;

            text.Append(Encoding.UTF8.GetString(raw, i, length));
            i += length;
        }

        return text.ToString();
    }

    public void Dispose() => _http?.Dispose();
}

/// <summary>도커 호출의 결말 셋. 「이미 그 상태였다」를 실패와 가르려고 참·거짓이 아니다.</summary>
public readonly record struct DockerResult(bool Ok, bool Changed, string? Error)
{
    public static DockerResult Done => new(true, true, null);
    public static DockerResult NoChange => new(true, false, null);
    public static DockerResult Failed(string error) => new(false, false, error);
}

/// <summary>도커가 주는 컨테이너 한 줄. 쓰는 칸만 적는다.</summary>
public sealed class DockerContainer
{
    [JsonPropertyName("Id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("Names")] public List<string> Names { get; set; } = [];
    [JsonPropertyName("Image")] public string Image { get; set; } = string.Empty;

    /// <summary><c>running</c> · <c>exited</c> · <c>created</c> · <c>restarting</c> · <c>paused</c> · <c>dead</c>.</summary>
    [JsonPropertyName("State")] public string State { get; set; } = string.Empty;

    /// <summary>사람이 읽는 한 줄 (<c>Up 11 minutes</c> · <c>Exited (0) 3 hours ago</c>).</summary>
    [JsonPropertyName("Status")] public string Status { get; set; } = string.Empty;

    [JsonPropertyName("Created")] public long CreatedUnix { get; set; }
    [JsonPropertyName("Labels")] public Dictionary<string, string> Labels { get; set; } = [];

    /// <summary>compose 서비스 이름(<c>gateway</c> · <c>auth</c>). 제어판이 쓰는 열쇠다.</summary>
    [JsonIgnore]
    public string Service => Labels.GetValueOrDefault("com.docker.compose.service") ?? Name;

    /// <summary>컨테이너 이름. 도커는 앞에 <c>/</c> 를 붙여 준다.</summary>
    [JsonIgnore]
    public string Name => Names.FirstOrDefault()?.TrimStart('/') ?? Id[..Math.Min(12, Id.Length)];

    /// <summary>이미지 태그만. 운영에서는 커밋 SHA 라 「어느 판이 떠 있나」가 곧 이 값이다.</summary>
    [JsonIgnore]
    public string Tag
    {
        get
        {
            var at = Image.LastIndexOf(':');
            // `ghcr.io:5000/foo` 처럼 포트가 섞인 주소에서 포트를 태그로 읽지 않게 슬래시 뒤인지 본다.
            return at > 0 && at > Image.LastIndexOf('/') ? Image[(at + 1)..] : "latest";
        }
    }

    [JsonIgnore]
    public DateTimeOffset CreatedAt => DateTimeOffset.FromUnixTimeSeconds(CreatedUnix);

    [JsonIgnore]
    public bool IsUp => string.Equals(State, "running", StringComparison.OrdinalIgnoreCase);
}
