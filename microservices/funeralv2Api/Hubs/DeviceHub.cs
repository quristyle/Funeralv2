using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using funeralv2Api.Services;
using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace funeralv2Api.Hubs;

/// <summary>
/// 디지털 사이니지 플레이어용 실시간 통신 SignalR Hub
/// </summary>
public class DeviceHub : Hub
{
    private readonly ILogger<DeviceHub> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    // ConnectionId와 DeviceCode 간의 매핑을 저장하는 ConcurrentDictionary
    private static readonly ConcurrentDictionary<string, string> _connectionDeviceMap = new();
    
    // DeviceCode와 오프라인 대기 스케줄러(Cancellation Token) 간의 매핑
    private static readonly ConcurrentDictionary<string, CancellationTokenSource> _disconnectTimeouts = new();

    /// <summary>
    /// 장비코드로 실제 연결(그룹 참여)된 커넥션이 있는지 본다. DB 의 status 는 half-open 연결에서 어긋나므로 실시간 연결 정보로 판단한다.
    /// </summary>
    public static bool IsDeviceConnected(string deviceCode)
    {
        if (string.IsNullOrEmpty(deviceCode)) return false;
        return _connectionDeviceMap.Values.Contains(deviceCode);
    }

    /// <summary>
    /// 현재 연결되어 있는 장비코드 전체 목록.
    /// </summary>
    public static IReadOnlyCollection<string> ConnectedDeviceCodes()
        => _connectionDeviceMap.Values.Distinct().ToList();

    // ── 앱 버전 보고 (결정 D-P4) ──────────────────────────────────────────
    // 플레이어가 등록 직후 보고하는 앱 버전. 메모리에만 둔다 — 재기동으로 비어도 장비들이 재접속하며 다시 채운다.
    // 포털 장비 화면이 /building/device/player-versions 로 조회한다.

    /// <summary>장비코드 → (앱 버전, 보고 시각). 메모리 보관.</summary>
    private static readonly ConcurrentDictionary<string, (string Version, DateTime ReportedAt)>
        _deviceVersions = new();

    /// <summary>보고된 버전 전체(포털 조회용). 스냅샷 복사본을 돌려준다.</summary>
    public static IReadOnlyDictionary<string, (string Version, DateTime ReportedAt)> DeviceVersions()
        => new Dictionary<string, (string, DateTime)>(_deviceVersions);

    /// <summary>
    /// 플레이어가 자기 앱 버전을 보고한다 (v1.0.2+ 만 부른다 — 없다고 오류가 아니다).
    /// </summary>
    public Task ReportVersion(string deviceCode, string version)
        => SaveRuntimeAsync(deviceCode, null, version, null);

    /// <summary>
    /// 플레이어가 실행 환경(windows · android · linux · macos · web)과 버전, 상세(브라우저 이름 · OS 판)를 보고한다.
    /// 오프라인이 된 뒤에도 「마지막으로 무엇으로 돌았나」를 보이도록 장비 줄에 남긴다.
    /// </summary>
    public Task ReportRuntime(string deviceCode, string platform, string version, string? runtime)
        => SaveRuntimeAsync(deviceCode, string.IsNullOrWhiteSpace(platform) ? null : platform, version, runtime);

    private async Task SaveRuntimeAsync(string deviceCode, string? platform, string? version, string? runtime)
    {
        if (string.IsNullOrEmpty(deviceCode)) return;

        if (!string.IsNullOrEmpty(version))
        {
            _deviceVersions[deviceCode] = (version, DateTime.UtcNow);
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var deviceService = scope.ServiceProvider.GetRequiredService<IDeviceService>();
            await deviceService.UpdatePlayerRuntimeAsync(deviceCode, platform, version, runtime, ConnectionUserAgent());
            _logger.LogDebug("장비 실행 환경 보고: {DeviceCode} = {Platform} {Version} ({Runtime})", deviceCode, platform, version, runtime);
        }
        catch (Exception ex)
        {
            // 표출과 무관한 기록이라 플레이어 쪽 호출을 실패시키지 않는다.
            _logger.LogWarning(ex, "장비 실행 환경 저장 실패: {DeviceCode}", deviceCode);
        }
    }

    /// <summary>허브 연결을 연 요청의 User-Agent — 브라우저판인지 설치본인지를 플레이어 판과 무관하게 가른다.</summary>
    private string? ConnectionUserAgent()
    {
        var ua = Context.GetHttpContext()?.Request.Headers.UserAgent.ToString();
        return string.IsNullOrWhiteSpace(ua) ? null : ua;
    }

    // ── CPU 온도 보고 ─────────────────────────────────────────────────────
    // 플레이어가 접속 및 60초 하트비트마다 보고하는 CPU 온도(°C).
    // 실시간 상태 값이라 DB 스키마를 건드리지 않고 메모리에 보관하며, 연결 해제·만료 시 비운다.

    /// <summary>CPU 온도 캐시 유효 시간. 60초 하트비트 기준 5분 이상 갱신이 없으면 만료로 본다.</summary>
    public static readonly TimeSpan CpuTemperatureStaleThreshold = TimeSpan.FromMinutes(5);

    /// <summary>장비코드 → (CPU 온도 °C, 보고 시각 UTC). 메모리 보관.</summary>
    private static readonly ConcurrentDictionary<string, (double TemperatureCelsius, DateTime ReportedAt)>
        _deviceCpuTemperatures = new();

    /// <summary>장비코드로 유효한 최신 CPU 온도(°C)를 조회한다. 없거나 만료됐으면 null.</summary>
    public static (double TemperatureCelsius, DateTime ReportedAt)? GetCpuTemperature(string? deviceCode)
    {
        if (string.IsNullOrEmpty(deviceCode)) return null;
        if (!_deviceCpuTemperatures.TryGetValue(deviceCode, out var entry)) return null;
        if (DateTime.UtcNow - entry.ReportedAt > CpuTemperatureStaleThreshold) return null;
        return entry;
    }

    /// <summary>보고된 CPU 온도 전체 스냅샷 복사본.</summary>
    public static IReadOnlyDictionary<string, (double TemperatureCelsius, DateTime ReportedAt)> DeviceCpuTemperatures()
        => new Dictionary<string, (double, DateTime)>(_deviceCpuTemperatures);

    /// <summary>오프라인·장비코드 교체 시 이전 CPU 온도 캐시를 제거한다.</summary>
    public static void ClearCpuTemperature(string? deviceCode)
    {
        if (!string.IsNullOrEmpty(deviceCode))
        {
            _deviceCpuTemperatures.TryRemove(deviceCode, out _);
        }
    }

    /// <summary>
    /// 플레이어가 현재 장비의 CPU 온도(°C)를 보고한다.
    /// </summary>
    public Task ReportCpuTemperature(string deviceCode, double temperatureCelsius)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return Task.CompletedTask;
        if (double.IsNaN(temperatureCelsius) || double.IsInfinity(temperatureCelsius)) return Task.CompletedTask;
        if (temperatureCelsius <= 0 || temperatureCelsius > 150) return Task.CompletedTask;

        var rounded = Math.Round(temperatureCelsius, 1, MidpointRounding.AwayFromZero);
        _deviceCpuTemperatures[deviceCode] = (rounded, DateTime.UtcNow);
        _logger.LogDebug("장비 CPU 온도 보고: {DeviceCode} = {Temperature:F1}°C", deviceCode, rounded);
        return Task.CompletedTask;
    }

    public DeviceHub(ILogger<DeviceHub> logger, IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    /// <summary>
    /// 장비가 특정 장비코드를 식별자로 그룹에 참여하고 온라인 상태로 갱신합니다.
    /// </summary>
    public async Task RegisterDevice(string deviceCode, string? ipAddress = null, string? macAddress = null, string? publicIpAddress = null)
    {
        if (string.IsNullOrEmpty(deviceCode))
        {
            _logger.LogWarning("빈 장비코드 수신. ConnectionId: {ConnectionId}", Context.ConnectionId);
            return;
        }

        // publicIpAddress가 명시되지 않았거나 루프백인 경우, 소켓 연결 HttpContext 정보로부터 클라이언트 공인 IP 추출 시도
        var clientPublicIp = publicIpAddress;
        if (string.IsNullOrEmpty(clientPublicIp) || clientPublicIp == "::1" || clientPublicIp == "127.0.0.1")
        {
            clientPublicIp = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString();
        }

        // 동일 연결(ConnectionId)에서 장비코드가 교체된 경우 (예: JS-06-0001 -> JS-06-0005)
        if (_connectionDeviceMap.TryGetValue(Context.ConnectionId, out var oldDeviceCode))
        {
            if (oldDeviceCode != deviceCode)
            {
                _logger.LogInformation("동일 연결에서 장비코드 변경 감지. Old: {OldCode} -> New: {NewCode}", oldDeviceCode, deviceCode);

                // 1. 기존 장비코드 그룹 퇴장
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, oldDeviceCode);

                // 2. 기존 장비코드의 대기 중인 오프라인 타이머 해제
                if (_disconnectTimeouts.TryRemove(oldDeviceCode, out var oldCts))
                {
                    oldCts.Cancel();
                    oldCts.Dispose();
                }

                // 3. 기존 장비는 즉시 OFFLINE으로 상태 갱신
                ClearCpuTemperature(oldDeviceCode);
                using (var scope = _scopeFactory.CreateScope())
                {
                    var deviceService = scope.ServiceProvider.GetRequiredService<IDeviceService>();
                    await deviceService.UpdateStatusAsync(oldDeviceCode, "OFFLINE");
                }
            }
        }

        // 1. ConnectionId와 DeviceCode 연결 등록
        _connectionDeviceMap[Context.ConnectionId] = deviceCode;

        // 2. 만약 이 장비에 대해 대기 중인 오프라인 타이머가 있으면 취소 (재접속 감지)
        if (_disconnectTimeouts.TryRemove(deviceCode, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
            _logger.LogInformation("장비 재접속 감지: 오프라인 타이머 취소됨. Code: {DeviceCode}", deviceCode);
        }

        // 3. SignalR 그룹 등록
        await Groups.AddToGroupAsync(Context.ConnectionId, deviceCode);

        // 4. DB 상태 업데이트 (Scoped Service 사용, IP/MAC/PublicIP 주소 포함)
        using (var scope = _scopeFactory.CreateScope())
        {
            var deviceService = scope.ServiceProvider.GetRequiredService<IDeviceService>();
            await deviceService.UpdateStatusAsync(deviceCode, "ONLINE", ipAddress, macAddress, clientPublicIp);
        }

        // 실행 환경을 보고하지 않는 옛 플레이어도 무엇으로 붙었는지는 남긴다.
        await SaveRuntimeAsync(deviceCode, null, null, null);

        _logger.LogInformation("장비 등록 성공 (ONLINE): {DeviceCode} (ConnectionId: {ConnectionId}, LocalIP: {IP}, MAC: {MAC}, PublicIP: {PublicIP})", deviceCode, Context.ConnectionId, ipAddress, macAddress, clientPublicIp);
        await Clients.Caller.SendAsync("ReceiveSystemMessage", $"Welcome! Registered as {deviceCode} (ONLINE)");
    }

    /// <summary>
    /// 장비가 그룹에서 퇴장하고 즉시 오프라인 처리합니다.
    /// </summary>
    public async Task UnregisterDevice(string deviceCode)
    {
        if (string.IsNullOrEmpty(deviceCode)) return;

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, deviceCode);
        _connectionDeviceMap.TryRemove(Context.ConnectionId, out _);
        ClearCpuTemperature(deviceCode);

        // 사용자가 명시적으로 퇴장할 때(Unregister)는 즉시 OFFLINE 처리
        if (_disconnectTimeouts.TryRemove(deviceCode, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }

        using (var scope = _scopeFactory.CreateScope())
        {
            var deviceService = scope.ServiceProvider.GetRequiredService<IDeviceService>();
            await deviceService.UpdateStatusAsync(deviceCode, "OFFLINE");
        }

        _logger.LogInformation("장비 명시적 등록 해제 (OFFLINE): {DeviceCode}", deviceCode);
    }

    /// <summary>
    /// 연결 유실 시 유예시간 대기 후 오프라인 상태로 갱신
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (_connectionDeviceMap.TryRemove(Context.ConnectionId, out var deviceCode))
        {
            _logger.LogInformation("장비 연결 단절 감지. 유예 타이머 기동 (30초). Code: {DeviceCode}", deviceCode);

            var cts = new CancellationTokenSource();
            _disconnectTimeouts[deviceCode] = cts;

            // 백그라운드 유예시간 타이머 기동
            _ = Task.Run(async () =>
            {
                try
                {
                    // 30초 대기 (유예 기간)
                    await Task.Delay(TimeSpan.FromSeconds(30), cts.Token);

                    // 30초 경과 시점에도 딕셔너리에 대기 중인 항목이 있다면 (중간에 Cancel되지 않았다면)
                    if (_disconnectTimeouts.TryRemove(deviceCode, out _))
                    {
                        ClearCpuTemperature(deviceCode);
                        using (var scope = _scopeFactory.CreateScope())
                        {
                            var deviceService = scope.ServiceProvider.GetRequiredService<IDeviceService>();
                            await deviceService.UpdateStatusAsync(deviceCode, "OFFLINE");
                        }
                        _logger.LogWarning("장비 오프라인 최종 판정: {DeviceCode}", deviceCode);
                    }
                }
                catch (TaskCanceledException)
                {
                    _logger.LogInformation("장비 오프라인 타이머 취소됨. Code: {DeviceCode}", deviceCode);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "장비 오프라인 처리 중 에러 발생. Code: {DeviceCode}", deviceCode);
                }
                finally
                {
                    cts.Dispose();
                }
            });
        }

        await base.OnDisconnectedAsync(exception);
    }
}
