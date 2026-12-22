import 'dart:async';
import 'dart:io';
import 'dart:math';
import '../auth/device_auth.dart';
import '../device_temperature_service.dart';
import '../display/display_mode_service.dart';
import '../platform/browser_host.dart';
import '../update/update_service.dart';
import 'package:signalr_netcore/signalr_client.dart';
import 'package:flutter/foundation.dart';

/// [실시간 푸시 통신 서비스]
/// 백엔드의 SignalR 허브와 소켓을 연결하여 장비 설정 변경 등의 실시간 업데이트 메시지를 수신합니다.
/// 지수 백오프(Exponential Backoff) 수동 재연결 로직 및 변경 이벤트 수신 시 1초 디바운스를 적용합니다.
class SignalRService {
  // 싱글톤 인스턴스
  static final SignalRService _instance = SignalRService._internal();
  factory SignalRService() => _instance;
  SignalRService._internal();

  HubConnection? _hubConnection; // SignalR 연결 세션 객체
  bool _isConnecting = false; // 연결 진행 중 플래그
  Timer? _reconnectTimer; // 수동 재연결 예약을 위한 타이머
  Timer? _debounceTimer; // DeviceChanged 푸시 폭주 방지용 디바운스 타이머
  int _reconnectAttempt = 0; // 재연결 시도 횟수
  static const int _maxReconnectDelaySec = 60; // 최대 재연결 대기 시간 (60초)
  String? _currentDeviceCode; // 현재 연결된 장비 코드 추적용 변수
  bool _intentionalClose = false; // 의도적 종료 여부 플래그 (onclose에서 불필요한 자동 재연결 방지용)

  // ---------------------------------------------------------------------------
  // 좀비(half-open) 연결 대응
  //
  // Wi-Fi 단절, NAT 세션 만료, 서버 재기동 시 TCP 가 조용히 죽으면 onclose 가 뜨지 않아
  // 클라이언트는 "연결됨"으로 착각한 채 변경 푸시를 계속 놓친다.
  // 24시간 돌아가는 사이니지에서는 이 상태가 가장 치명적이므로,
  // 라이브러리 수준의 서버 타임아웃과 앱 수준의 워치독을 함께 건다.
  // ---------------------------------------------------------------------------

  /// 서버로부터 이 시간 동안 아무 메시지(핑 포함)도 못 받으면 연결이 끊긴 것으로 판정한다.
  static const int _serverTimeoutMs = 60 * 1000;

  /// 클라이언트가 서버로 핑을 보내는 주기.
  static const int _keepAliveIntervalMs = 15 * 1000;

  /// 워치독 점검 주기.
  static const Duration _watchdogInterval = Duration(seconds: 60);

  /// 연결됐다고 보고되지만 이 시간 동안 아무 수신이 없으면 능동 탐침을 보낸다.
  static const Duration _idleProbeThreshold = Duration(minutes: 5);

  /// 등록 하트비트 주기. 그룹 참여 누락을 이 주기 안에 스스로 복구한다.
  static const Duration _heartbeatInterval = Duration(seconds: 60);

  Timer? _heartbeatTimer; // 등록 하트비트 타이머
  Timer? _watchdogTimer; // 좀비 연결 감시 타이머
  DateTime? _lastActivityAt; // 마지막으로 서버와 실제 주고받은 시각

  // 워치독이 스스로 재연결할 수 있도록 마지막 접속 파라미터를 보관한다.
  String? _lastServerUrl;
  String? _lastIpAddress;
  String? _lastMacAddress;
  String? _lastPublicIpAddress;

  // 업데이트가 필요한 경우 화면 컴포넌트(Controller)에서 주입받아 호출할 콜백 함수
  Function()? _onDeviceChanged;

  /// [소켓 연결 여부 확인]
  bool get isConnected => _hubConnection?.state == HubConnectionState.Connected;

  /// [허브 소켓 연결 기동]
  /// 서버 Base URL과 식별자([deviceCode]), 하드웨어 정보(IP/MAC)를 받아
  /// 웹소켓 허브 주소([_buildHubUrl])로 세션을 생성하고 실시간 업데이트 수신 대기를 시작합니다.
  Future<void> connect({
    required String serverUrl,
    required String deviceCode,
    String? ipAddress,
    String? macAddress,
    String? publicIpAddress,
    required Function() onDeviceChanged,
  }) async {
    // 실시간 이벤트 수신 시 실행할 리프레시 콜백을 최신화합니다.
    _onDeviceChanged = onDeviceChanged;

    // 장비코드가 변경된 경우 기존 소켓 및 타이머를 먼저 강제 정리하고 새롭게 재연결합니다.
    if (_currentDeviceCode != null && _currentDeviceCode != deviceCode) {
      debugPrint('[SignalR] 장비코드 변경 감지: $_currentDeviceCode -> $deviceCode. 기존 세션 정리 후 재시도.');
      await disconnect(_currentDeviceCode!);
    }

    // 이미 접속 중이거나 시도 중이면 중복 요청을 무시합니다.
    if (_isConnecting || isConnected) {
      debugPrint('[SignalR] 이미 연결 진행 중이거나 연결된 상태입니다. 연결 요청 스킵.');
      return;
    }

    _isConnecting = true;
    _currentDeviceCode = deviceCode; // 현재 접속 코드 등록
    debugPrint('[SignalR] 연결 프로세스 시작...');

    // 기존의 접속 정보가 있다면 안전하게 먼저 종료 처리합니다.
    // 이 종료로 인해 옛 커넥션의 onclose가 발동하더라도 자동 재연결이 걸리지 않도록 의도적 종료로 표시합니다.
    _intentionalClose = true;
    await _disposeConnection();

    final hubUrl = _buildHubUrl(serverUrl);
    // [단일 재연결 정책] 라이브러리 자동 재연결(withAutomaticReconnect)을 제거하고,
    // 지수 백오프 기반 수동 재연결(_scheduleManualReconnect)만 사용하여 이중 재연결로 인한 중복 발화를 방지합니다.
    _hubConnection = HubConnectionBuilder()
        .withUrl(
          hubUrl,
          // [중요] negotiate 요청 타임아웃.
          // 라이브러리 기본값이 2초인데, 라즈베리파이가 소프트웨어 영상 렌더링으로
          // CPU 를 300% 쓰는 상태에서 Wi-Fi -> 게이트웨이 -> API 를 거치면 2초를 쉽게 넘긴다.
          // 그러면 연결 자체가 성립하지 못하고 백오프만 반복하며 명령을 통째로 놓친다.
          // ("명령을 종종 못 받는" 증상의 실제 원인)
          options: HttpConnectionOptions(requestTimeout: 30 * 1000),
        )
        .build();

    // 서버 침묵 감지용 타임아웃/핑 주기를 명시한다.
    // 기본값에 의존하면 죽은 소켓을 몇 분씩 붙들고 있을 수 있다.
    _hubConnection!.serverTimeoutInMilliseconds = _serverTimeoutMs;
    _hubConnection!.keepAliveIntervalInMilliseconds = _keepAliveIntervalMs;

    // 워치독이 사용할 접속 파라미터를 보관한다.
    _lastServerUrl = serverUrl;
    _lastIpAddress = ipAddress;
    _lastMacAddress = macAddress;
    _lastPublicIpAddress = publicIpAddress;

    // 연결 세션이 끊어졌을 때의 콜백 등록
    _hubConnection!.onclose(({error}) {
      debugPrint('[SignalR] 연결 완전 종료. error: ${error?.toString()}');
      _isConnecting = false;

      // [의도적 종료 가드] disconnect()나 재연결 준비 과정에서 의도적으로 끊은 경우에는
      // 재연결을 예약하지 않습니다. (좀비 재연결 타이머 생성으로 인한 무한 핑퐁 방지)
      if (_intentionalClose) {
        debugPrint('[SignalR] 의도적 종료로 확인됨 -> 자동 재연결 예약을 건너뜁니다.');
        return;
      }

      // 예기치 못한 물리적 유실인 경우에만 수동 재연결 예약을 가동합니다.
      _scheduleManualReconnect(
        serverUrl: serverUrl,
        deviceCode: deviceCode,
        ipAddress: ipAddress,
        macAddress: macAddress,
        publicIpAddress: publicIpAddress,
      );
    });

    // 2-1) 'ScreenPower' 원격 모니터 전원 제어 이벤트 구독
    // 관리자가 웹에서 특정 장비의 화면을 끄거나 켤 때 서버가 이 이벤트를 밀어준다.
    // 저장되는 설정이 아니라 즉시 실행 명령이다. (재기동하면 화면은 다시 켜진 상태로 뜬다)
    _hubConnection!.on('ScreenPower', (arguments) {
      _lastActivityAt = DateTime.now();
      final raw = (arguments != null && arguments.isNotEmpty) ? arguments.first?.toString() : null;
      final on = !(raw?.toUpperCase() == 'OFF' || raw?.toLowerCase() == 'false');
      debugPrint('[SignalR] << ScreenPower 수신: $raw -> ${on ? "켜기" : "끄기"}');
      DisplayModeService.setScreenPower(on);
    });

    // 2-2) 'AppRestart' 원격 앱 재시작 이벤트 구독 (47번 문서 D-RS3)
    // 관리자가 웹 빈소현황에서 특정 장비의 앱을 다시 띄울 때 서버가 밀어준다.
    // OS 재부팅이 아니라 프로세스 종료다 — 리눅스 장비는 systemd(Restart=always,
    // RestartSec=3)가 되살리고, 안드로이드는 키오스크 런처가 되살릴 때만 유효하다.
    // 서버에 UnregisterDevice 를 먼저 보내 관리 화면이 즉시 OFFLINE 을 보게 한다.
    _hubConnection!.on('AppRestart', (arguments) async {
      _lastActivityAt = DateTime.now();
      debugPrint('[SignalR] << AppRestart 수신 -> 앱을 종료하고 감독자에게 재기동을 맡긴다.');
      final code = _currentDeviceCode;
      if (code != null) {
        try {
          await disconnect(code);
        } catch (e) {
          debugPrint('[SignalR] AppRestart 정리 중 에러(무시): $e');
        }
      }
      exit(0);
    });

    // 2-3) 'UpdateNow' 원격 업그레이드 지시 구독 (결정 D-P3)
    // 관리자가 포털에서 "이 장비를 새 버전으로" 를 누르면 서버가 밀어준다.
    // 사이니지 화면에는 아무것도 띄우지 않는다 — 진행·실패는 로그로만 남긴다.
    // 데스크톱은 끝까지(교체·재기동) 가고, 안드로이드는 내려받기까지다
    // (시스템 설치 확인을 원격에서 대신 눌러 줄 수 없다).
    _hubConnection!.on('UpdateNow', (arguments) {
      _lastActivityAt = DateTime.now();
      debugPrint('[SignalR] << UpdateNow 수신 -> 새 버전 확인·설치 시작');
      unawaited(UpdateService.runRemoteUpdate());
    });

    // 3) 'DeviceChanged' 서버 전송 푸시 이벤트 구독 설정
    // 데이터 변경 사항이 밀려올 때 1초 디바운스를 주어 화면 깜빡임과 잦은 API 조회를 방지합니다.
    _hubConnection!.on('DeviceChanged', (arguments) {
      debugPrint('[SignalR] << DeviceChanged 이벤트 수신');
      _lastActivityAt = DateTime.now(); // 워치독용 최근 수신 시각 갱신
      _debounceTimer?.cancel();
      _debounceTimer = Timer(const Duration(milliseconds: 1000), () {
        if (_onDeviceChanged != null) {
          debugPrint('[SignalR] DeviceChanged 콜백 실행 (Debounced 1s)');
          _onDeviceChanged!();
        }
      });
    });

    try {
      // 새 커넥션을 실제로 기동하기 직전에 의도적 종료 플래그를 해제합니다.
      // 이 시점 이후의 onclose는 '예기치 못한 유실'로 간주되어 정상적으로 수동 재연결이 동작합니다.
      _intentionalClose = false;
      // 소켓 통신을 기동합니다.
      await _hubConnection!.start();
      debugPrint('[SignalR] 연결 성공!');
      _reconnectAttempt = 0;
      _lastActivityAt = DateTime.now();
      _startWatchdog();
      _startRegistrationHeartbeat();

      // 기동 후 즉시 허브에 현재 장비를 등록(그룹 바인딩)합니다.
      // 여기서 실패하면 소켓만 살아있고 명령은 못 받는 상태가 되므로 재연결로 되돌린다.
      final registered =
          await _registerDevice(deviceCode, ipAddress, macAddress, publicIpAddress);
      if (!registered) {
        _isConnecting = false;
        _intentionalClose = true;
        await _disposeConnection();
        _intentionalClose = false;
        _scheduleManualReconnect(
          serverUrl: serverUrl,
          deviceCode: deviceCode,
          ipAddress: ipAddress,
          macAddress: macAddress,
          publicIpAddress: publicIpAddress,
        );
        return;
      }

      // 소켓 연결 및 수동 재연결 성공 시 즉각 서버로부터 설정을 동기화하도록 유도합니다.
      if (_onDeviceChanged != null) {
        debugPrint('[SignalR] 최초/수동 연결 성공에 따른 화면 데이터 갱신 트리거 호출');
        _onDeviceChanged!();
      }
    } catch (e) {
      debugPrint('[SignalR] 연결 시작 중 에러: $e');
      _isConnecting = false;
      _scheduleManualReconnect(
        serverUrl: serverUrl,
        deviceCode: deviceCode,
        ipAddress: ipAddress,
        macAddress: macAddress,
        publicIpAddress: publicIpAddress,
      );
    } finally {
      _isConnecting = false;
    }
  }

  /// [허브에 장치 세션 등록]
  /// 서버 허브의 `RegisterDevice` RPC 메서드를 원격 호출하여,
  /// 백엔드가 소켓 연결 세션에 해당하는 기기의 물리 상태(IP/MAC) 및 장비 코드를 추적하도록 만듭니다.
  /// SignalR 그룹은 커넥션에 종속되므로, 등록에 실패하면 "연결은 됐는데 명령은 못 받는" 상태가 된다.
  /// 이 경우가 가장 치명적이라 실패 시 짧게 재시도한다.
  Future<bool> _registerDevice(String deviceCode, String? ip, String? mac, String? pip) async {
    if (!isConnected) {
      debugPrint('[SignalR] !! 서버에 연결되지 않은 상태라 RegisterDevice를 보낼 수 없습니다.');
      return false;
    }

    for (var attempt = 1; attempt <= 3; attempt++) {
      try {
        await _hubConnection!
            .invoke('RegisterDevice', args: [deviceCode, ip ?? "", mac ?? "", pip ?? ""])
            .timeout(const Duration(seconds: 10));
        _lastActivityAt = DateTime.now();
        debugPrint('[SignalR] >> RegisterDevice 완료 (그룹 참여됨): $deviceCode');
        // 앱 버전 보고 (D-P4). 포털이 장비별 현재 버전을 볼 수 있게 한다.
        // 옛 서버(이 메서드가 없는)에서는 실패하는데, 등록과 무관하므로 조용히 넘어간다.
        unawaited(_reportRuntime(deviceCode));
        unawaited(_reportCpuTemperature(deviceCode));
        return true;
      } catch (e) {
        debugPrint('[SignalR] !! RegisterDevice 실패 ($attempt/3): $e');
        if (attempt < 3 && isConnected) {
          await Future.delayed(Duration(seconds: attempt * 2));
        }
      }
    }

    // 3회 모두 실패했다면 커넥션이 살아있다는 보고 자체를 믿을 수 없다.
    debugPrint('[SignalR] !! RegisterDevice 최종 실패 -> 커넥션을 버리고 재연결한다.');
    return false;
  }

  /// [앱 버전 보고 (D-P4)]
  /// 등록 직후 한 번, 지금 도는 앱의 버전을 서버에 알린다. 서버는 메모리에만 두고
  /// 포털 장비 화면이 조회한다 — DB 스키마를 건드리지 않는 이유다.
  /// 서버가 이 메서드를 모르는 옛 버전이면 실패하는데, 표출과 무관하므로 무시한다.
  Future<void> _reportVersion(String deviceCode) async {
    try {
      final version = await UpdateService.currentVersion();
      await _hubConnection
          ?.invoke('ReportVersion', args: [deviceCode, version])
          .timeout(const Duration(seconds: 10));
      debugPrint('[SignalR] >> ReportVersion: $version');
    } catch (e) {
      debugPrint('[SignalR] ReportVersion 실패(무시 — 옛 서버일 수 있음): $e');
    }
  }

  /// [실행 환경 보고]
  /// 어떤 판(Windows · Android · Linux · 브라우저)의 몇 버전이 이 장비에서 도는지 알린다.
  /// 서버는 장비 줄에 남겨 포털 기기 상세가 보여 준다. 이 메서드를 모르는 옛 서버에는
  /// 버전만이라도 남도록 [ReportVersion] 으로 돌아간다.
  Future<void> _reportRuntime(String deviceCode) async {
    try {
      final info = await runtimeInfo();
      await _hubConnection
          ?.invoke('ReportRuntime', args: [deviceCode, info.platform, info.version, info.detail])
          .timeout(const Duration(seconds: 10));
      debugPrint('[SignalR] >> ReportRuntime: ${info.platform} ${info.version} (${info.detail})');
    } catch (e) {
      debugPrint('[SignalR] ReportRuntime 실패 — ReportVersion 으로 돌아간다: $e');
      await _reportVersion(deviceCode);
    }
  }

  /// 서버에 보낼 실행 환경. platform 은 windows · android · linux · macos · web 중 하나다.
  static Future<({String platform, String version, String detail})> runtimeInfo() async {
    final version = await UpdateService.currentVersion();
    if (kIsWeb) {
      return (platform: 'web', version: version, detail: BrowserHost.browserName());
    }
    final platform = Platform.isWindows
        ? 'windows'
        : Platform.isAndroid
            ? 'android'
            : Platform.isLinux
                ? 'linux'
                : Platform.isMacOS
                    ? 'macos'
                    : Platform.operatingSystem;
    var detail = Platform.isLinux
        ? (await UpdateService.target()).label
        : Platform.operatingSystemVersion.replaceAll('"', '').trim();
    if (detail.length > 200) detail = detail.substring(0, 200);
    return (platform: platform, version: version, detail: detail);
  }

  /// [CPU 온도 보고]
  /// 접속 및 60초 하트비트마다 현재 기기의 CPU 온도(°C)를 읽어 서버에 전달한다.
  /// 센서가 없거나 옛 서버(메서드 없음)라도 표출·등록 흐름에 영향을 주지 않는다.
  Future<void> _reportCpuTemperature(String deviceCode) async {
    try {
      final celsius = await DeviceTemperatureService.readCelsius();
      if (celsius == null || !isConnected) return;
      await _hubConnection
          ?.invoke('ReportCpuTemperature', args: [deviceCode, celsius])
          .timeout(const Duration(seconds: 10));
      debugPrint('[SignalR] >> ReportCpuTemperature: ${celsius.toStringAsFixed(1)}°C');
    } catch (e) {
      debugPrint('[SignalR] ReportCpuTemperature 실패(무시 — 옛 서버일 수 있음): $e');
    }
  }

  /// [등록 하트비트]
  ///
  /// SignalR 그룹 참여는 커넥션 단위라서, 어떤 이유로든 등록이 누락되면
  /// 소켓은 멀쩡한데 명령만 조용히 못 받는 상태가 된다. (관리 화면에서는 ONLINE 으로 보인다)
  /// 주기적으로 RegisterDevice 를 다시 호출해 그룹 참여를 스스로 복구하고,
  /// 호출이 실패하면 그것을 커넥션 사망 신호로 삼아 즉시 재연결한다.
  ///
  /// RegisterDevice 는 멱등이라 반복 호출해도 안전하다.
  void _startRegistrationHeartbeat() {
    _heartbeatTimer?.cancel();
    _heartbeatTimer = Timer.periodic(_heartbeatInterval, (_) => _sendHeartbeat());
  }

  Future<void> _sendHeartbeat() async {
    if (_intentionalClose || _isConnecting) return;

    final deviceCode = _currentDeviceCode;
    final serverUrl = _lastServerUrl;
    if (deviceCode == null || serverUrl == null) return;

    if (!isConnected) {
      // 연결이 끊긴 상태는 워치독/onclose 가 담당한다. 여기서는 관여하지 않는다.
      return;
    }

    final ok = await _registerDevice(
        deviceCode, _lastIpAddress, _lastMacAddress, _lastPublicIpAddress);

    if (!ok) {
      debugPrint('[SignalR][하트비트] 등록 실패 -> 좀비 연결로 판단, 강제 재연결');
      _intentionalClose = true;
      await _disposeConnection();
      _intentionalClose = false;
      _reconnectAttempt = 0;
      _scheduleManualReconnect(
        serverUrl: serverUrl,
        deviceCode: deviceCode,
        ipAddress: _lastIpAddress,
        macAddress: _lastMacAddress,
        publicIpAddress: _lastPublicIpAddress,
      );
    }
  }

  /// [수동 재연결 스케줄러]
  /// 지수 백오프 알고리즘($5 * 2^{attempt}$초, 최대 60초)을 활용해 네트워크 장애 발생 시
  /// 순차적으로 연결 재시도 간격을 늘리며 서버에 접속을 시도합니다.
  void _scheduleManualReconnect({
    required String serverUrl,
    required String deviceCode,
    String? ipAddress,
    String? macAddress,
    String? publicIpAddress,
  }) {
    // [코드 일치 가드] 이미 다른 장비 코드로 재구성되었거나 완전히 종료(_currentDeviceCode == null)된 경우,
    // 예약 대상이 된 옛 장비 코드로는 재연결을 시도하지 않습니다. (옛 코드 부활로 인한 왕복 방지)
    if (deviceCode != _currentDeviceCode) {
      debugPrint('[SignalR] 재연결 예약 취소: 대상 코드($deviceCode)가 현재 코드($_currentDeviceCode)와 불일치.');
      return;
    }

    _reconnectTimer?.cancel();
    final baseSec = min(_maxReconnectDelaySec, 5 * pow(2, _reconnectAttempt).toInt());
    // [지터] 서버 재기동 시 현장 장비 수십 대가 같은 초에 일제히 재접속하면
    // 서버가 다시 밀려 넘어진다(thundering herd). 대기 시간의 ±30% 를 무작위로 흔든다.
    final jitterMs = (baseSec * 1000 * 0.3 * (Random().nextDouble() * 2 - 1)).round();
    final delayMs = max(1000, baseSec * 1000 + jitterMs);
    _reconnectAttempt++;
    debugPrint('[SignalR] 재연결 예약: ${(delayMs / 1000).toStringAsFixed(1)}초 후 (기본 $baseSec초 + 지터)');

    _reconnectTimer = Timer(Duration(milliseconds: delayMs), () {
      // 타이머 발동 시점에도 코드가 여전히 유효한지 재확인합니다.
      if (deviceCode != _currentDeviceCode) {
        debugPrint('[SignalR] 재연결 실행 취소: 대상 코드($deviceCode)가 현재 코드($_currentDeviceCode)와 불일치.');
        return;
      }
      connect(
        serverUrl: serverUrl,
        deviceCode: deviceCode,
        ipAddress: ipAddress,
        macAddress: macAddress,
        publicIpAddress: publicIpAddress,
        onDeviceChanged: _onDeviceChanged ?? () {},
      );
    });
  }

  /// [좀비 연결 감시 워치독 기동]
  /// 주기적으로 두 가지를 본다.
  ///  1) 연결이 끊겼는데 재연결 예약도 없는 상태(타이머 유실) → 즉시 재연결
  ///  2) 연결됐다고 보고되지만 오랫동안 아무 수신이 없는 상태 → 능동 탐침 후 실패 시 강제 재연결
  void _startWatchdog() {
    _watchdogTimer?.cancel();
    _watchdogTimer = Timer.periodic(_watchdogInterval, (_) => _checkConnectionHealth());
  }

  /// [연결 건강도 점검]
  Future<void> _checkConnectionHealth() async {
    // 의도적으로 끊어둔 상태(설정 화면 진입 등)에서는 개입하지 않는다.
    if (_intentionalClose || _currentDeviceCode == null) return;
    if (_isConnecting) return;

    final deviceCode = _currentDeviceCode!;
    final serverUrl = _lastServerUrl;
    if (serverUrl == null) return;

    // 1) 끊겼는데 재연결 예약이 없는 경우
    if (!isConnected) {
      if (_reconnectTimer == null || !_reconnectTimer!.isActive) {
        debugPrint('[SignalR][워치독] 연결이 끊겼는데 재연결 예약이 없다 -> 재연결 시작');
        _scheduleManualReconnect(
          serverUrl: serverUrl,
          deviceCode: deviceCode,
          ipAddress: _lastIpAddress,
          macAddress: _lastMacAddress,
          publicIpAddress: _lastPublicIpAddress,
        );
      }
      return;
    }

    // 2) 연결됐다고 하는데 장시간 조용한 경우 -> 능동 탐침
    final last = _lastActivityAt;
    if (last == null || DateTime.now().difference(last) < _idleProbeThreshold) return;

    debugPrint('[SignalR][워치독] ${_idleProbeThreshold.inMinutes}분간 수신 없음 -> 탐침 전송');
    try {
      // RegisterDevice 는 멱등하므로 살아있는지 확인하는 용도로 안전하게 재호출할 수 있다.
      await _hubConnection!
          .invoke('RegisterDevice',
              args: [deviceCode, _lastIpAddress ?? '', _lastMacAddress ?? '', _lastPublicIpAddress ?? ''])
          .timeout(const Duration(seconds: 10));
      _lastActivityAt = DateTime.now();
      unawaited(_reportCpuTemperature(deviceCode));
      debugPrint('[SignalR][워치독] 탐침 성공. 연결 정상.');
    } catch (e) {
      debugPrint('[SignalR][워치독] 탐침 실패 -> 좀비 연결로 판단, 강제 재연결: $e');
      _intentionalClose = true;
      await _disposeConnection();
      _intentionalClose = false;
      _reconnectAttempt = 0; // 즉시 재시도할 수 있도록 백오프를 초기화한다.
      _scheduleManualReconnect(
        serverUrl: serverUrl,
        deviceCode: deviceCode,
        ipAddress: _lastIpAddress,
        macAddress: _lastMacAddress,
        publicIpAddress: _lastPublicIpAddress,
      );
    }
  }

  /// [소켓 연결 완전 해제 및 구독 해제]
  /// 사이니지 설정 모드 진입 등으로 소켓 연결을 의도적으로 끊을 때 호출하며,
  /// 서버에 UnregisterDevice 메서드를 날리고 모든 백그라운드 재연결 타이머를 정지합니다.
  Future<void> disconnect(String deviceCode) async {
    debugPrint('[SignalR] !!! 장치 구독 해제 및 모든 타이머 중단: $deviceCode');
    // 의도적 종료로 표시하여, 이어지는 stop()이 트리거하는 onclose가 재연결을 예약하지 못하도록 합니다.
    _intentionalClose = true;
    _currentDeviceCode = null; // 현재 매핑 코드 제거

    // 1. 모든 타이머 및 상태 초기화 (재연결 방지)
    _reconnectTimer?.cancel();
    _reconnectTimer = null;
    _debounceTimer?.cancel();
    _debounceTimer = null;
    _watchdogTimer?.cancel();
    _watchdogTimer = null;
    _heartbeatTimer?.cancel();
    _heartbeatTimer = null;
    _lastActivityAt = null;
    _onDeviceChanged = null;
    _isConnecting = false;
    _reconnectAttempt = 0;

    if (_hubConnection != null) {
      if (isConnected) {
        try {
          await _hubConnection!.invoke('UnregisterDevice', args: [deviceCode]);
          debugPrint('[SignalR] >> UnregisterDevice 서버 전송 완료');
        } catch (e) {
          debugPrint('[SignalR] 구독 해제 호출 에러: $e');
        }
      }
      
      // 2. 소켓 연결 해제
      await _disposeConnection();
      debugPrint('[SignalR] 소켓 물리적 연결 종료됨.');
    }
  }

  /// [허브 커넥션 파괴 및 소거]
  Future<void> _disposeConnection() async {
    if (_hubConnection != null) {
      try {
        await _hubConnection!.stop();
      } catch (_) {}
      _hubConnection = null;
    }
  }

  /// [서버 SignalR 엔드포인트 빌더]
  /// 장비 인증 키가 설정돼 있으면 쿼리로 붙는다 — 웹소켓 업그레이드는
  /// 커스텀 헤더를 싣기 어려워 게이트웨이가 `?deviceToken=` 도 받는다(D-M1 기반).
  /// 키가 없으면 주소가 지금과 같다.
  String _buildHubUrl(String baseUrl) {
    final cleanBaseUrl = baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl;
    return DeviceAuth.appendToUrl('$cleanBaseUrl/api/funeral/hubs/device');
  }
}
