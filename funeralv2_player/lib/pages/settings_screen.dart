import 'dart:async';
import 'dart:io';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:http/http.dart' as http;
import 'package:package_info_plus/package_info_plus.dart';
import '../services/auth/device_auth.dart';
import '../services/device_temperature_service.dart';
import '../services/display/debug_overlay_service.dart';
import '../services/display/player_font_service.dart';
import '../services/display/screen_scale_service.dart';
import '../services/display/window_mode_service.dart';
import '../services/network/device_mac_service.dart';
import '../services/network/link_probe.dart';
import '../services/platform/browser_host.dart';
import '../services/platform/device_form.dart';
import '../services/player/player_build.dart';
import '../services/update/update_service.dart';
import '../widgets/signage_viewport.dart';
import '../widgets/update_dialog.dart';

/// [환경 설정 화면 위젯]
/// 사이니지 단말이 백엔드 통합 서버와 소통할 수 있도록
/// 서버 주소 및 기기 식별 코드를 입력받고, 서버 가동 여부 헬스체크를 수행한 뒤 설정을 저장합니다.
/// 단말의 식별 정보인 로컬 IP, 공인 IP, MAC 주소를 자동으로 조회하여 읽기 전용으로 화면에 노출합니다.
/// 모니터 물리적 회전율([initialRotationTurns]) 및 수동 회전 액션에 반응하여 전체 UI를 회전 렌더링합니다.
/// 우하단 영역에 플레이어 셸과 동일한 형태의 디버그 정보 텍스트 박스를 노출합니다.
/// 취소 콜백([onCancel])이 제공될 경우, 이전 화면으로 복귀 가능한 취소 버튼을 활성화합니다.
class SettingsScreen extends StatefulWidget {
  final String initialServer; // 로컬 저장소에서 읽어온 기존 서버 주소
  final String initialCode; // 로컬 저장소에서 읽어온 기존 장비 식별 코드
  final String initialIp; // 기존 IP 주소
  final String initialMac; // 기존 MAC 주소
  final String initialPublicIp; // 기존 공인 IP 주소
  final String initialOrientation; // 화면 가로/세로 방향 설정
  final int initialRotationTurns; // 기존 화면 회전 각도값 (0~3 범위)
  
  // 저장을 누를 때 로컬 저장소(SharedPreferences) 및 상태 변경을 위해 부모(MainRouter)가 전달해 준 콜백 함수
  final Function(String server, String code, String ip, String mac, String publicIp, int rotationTurns) onSave;
  // 설정 변경 작업을 취소하고 이전 구동 화면으로 회피하기 위한 콜백 함수
  final VoidCallback? onCancel;

  const SettingsScreen({
    super.key,
    required this.initialServer,
    required this.initialCode,
    required this.initialIp,
    required this.initialMac,
    required this.initialPublicIp,
    required this.initialOrientation,
    required this.initialRotationTurns,
    required this.onSave,
    this.onCancel,
  });

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  // 폼 유효성(Validation) 체크를 위한 전역 키
  final _formKey = GlobalKey<FormState>();
  
  // 입력 필드 제어용 컨트롤러들
  late TextEditingController _serverController;
  late TextEditingController _codeController;
  // 장비 인증 키 (선택). 서버의 장비 토큰 검증(D-M1, 기본 꺼짐)이 켜지면 필수가 된다.
  final TextEditingController _deviceTokenController = TextEditingController();
  late TextEditingController _ipController;
  late TextEditingController _macController;
  late TextEditingController _publicIpController;

  // 서버 연결 상태 필드 (IDLE: 대기, TESTING: 테스트 진행 중, SUCCESS: 성공, FAIL: 실패)
  String _connectionStatus = 'IDLE';
  // 상태 메시지 텍스트
  String _statusMessage = '서버 연결 상태를 확인해 주십시오.';
  // 서버를 마지막으로 재 본 시각 (아직 안 쟀으면 null)
  DateTime? _serverCheckedAt;

  // 인터넷 연결 결과 (아직 안 쟀으면 null)
  ProbeResult? _internet;
  bool _checkingInternet = false;
  // 설정 화면이 열려 있는 동안 연결을 다시 재는 주기
  static const Duration _linkCheckInterval = Duration(seconds: 10);
  Timer? _linkTimer;

  // 로컬 수동 화면 회전값 (0: 0도, 1: 90도, 2: 180도, 3: 270도)
  late int _screenRotationTurns;

  // 「창조절과이동」(Windows·Linux). 체크하는 즉시 저장하고 창에 적용한다.
  bool _windowFreeMove = false;
  bool _applyingWindowMode = false;

  // 「항상위표시」(Windows·Linux). 기본 켜짐. 체크하는 즉시 저장하고 창에 적용한다.
  bool _alwaysOnTop = true;
  bool _applyingAlwaysOnTop = false;

  // 새 버전 확인 결과. 화면을 열 때 조용히 한 번 확인해 두고,
  // 새 버전이 있으면 머리줄 아이콘에 점을 찍는다.
  UpdateCheck? _updateCheck;

  // 릴리스 빌드는 워크플로가 --build-name(태그)·--build-number(run_number)로 넣은 값이다.
  PackageInfo? _packageInfo;

  // MAC 주소 출처 (Android 11+ 가상 MAC 일 때 배지 표시용)
  DeviceMacSource _macSource = DeviceMacSource.unknown;

  // CPU 온도 텍스트 (예: 48.5°C, 조회 중..., 알 수 없음)
  String _cpuTempText = '조회 중...';

  /// [화면 방향성과 회전 각도 턴수 정합성 보정]
  /// displayOrientation 속성값에 맞추어 수동 회전 각도 상태(_screenRotationTurns)가 모순되지 않도록 맞춥니다.
  /// (LANDSCAPE 시에는 짝수 0 또는 2턴, PORTRAIT 시에는 홀수 1 또는 3턴으로 강제 유도)
  void _alignRotationTurnsWithOrientation() {
    final bool isPortrait = widget.initialOrientation == 'PORTRAIT';
    if (isPortrait) {
      if (_screenRotationTurns % 2 == 0) {
        _screenRotationTurns = 1; // 세로인데 가로 회전값으로 되어 있다면 기본 90도 회전 적용
      }
    } else {
      if (_screenRotationTurns % 2 == 1) {
        _screenRotationTurns = 0; // 가로인데 세로 회전값으로 되어 있다면 기본 0도 회전 적용
      }
    }
  }

  /// [초기 상태 설정]
  /// 부모로부터 전달받은 초기값을 각 텍스트 컨트롤러와 수동 회전 상태에 채우고, 헬스체크 및 네트워크 상태 감지를 기동합니다.
  @override
  void initState() {
    super.initState();
    _serverController = TextEditingController(text: widget.initialServer);
    _codeController = TextEditingController(text: widget.initialCode);
    _ipController = TextEditingController(text: widget.initialIp.isEmpty ? '조회 중...' : widget.initialIp);
    _macController = TextEditingController(text: widget.initialMac.isEmpty ? '조회 중...' : widget.initialMac);
    _publicIpController = TextEditingController(text: widget.initialPublicIp.isEmpty ? '조회 중...' : widget.initialPublicIp);
    
    // 수동 회전 초기값 설정 및 방향성 정합성 교정
    _screenRotationTurns = widget.initialRotationTurns;
    _alignRotationTurnsWithOrientation();

    debugPrint('[SettingsScreen] initState() 완료: '
          'initialOrientation=${widget.initialOrientation}, '
          'initialRotationTurns=${widget.initialRotationTurns} '
          '-> _screenRotationTurns=$_screenRotationTurns');
    
    if (WindowModeService.isSupported) {
      WindowModeService.loadSaved().then((v) {
        if (mounted) setState(() => _windowFreeMove = v);
      });
    }
    if (WindowModeService.isAlwaysOnTopSupported) {
      WindowModeService.loadAlwaysOnTop().then((v) {
        if (mounted) setState(() => _alwaysOnTop = v);
      });
    }

    PackageInfo.fromPlatform().then((info) {
      if (mounted) setState(() => _packageInfo = info);
    }).catchError((_) {});

    // 저장된 장비 인증 키를 불러옵니다 (없으면 빈 칸).
    DeviceAuth.load().then((token) {
      if (mounted) setState(() => _deviceTokenController.text = token);
    });

    // 첫 프레임이 다 그려진 후 자동으로 헬스체크 및 네트워크 정보 조회를 시도합니다.
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _testConnection();
      _checkInternet();
      _fetchNetworkDetails();
      _checkUpdateQuietly();
    });
    _linkTimer = Timer.periodic(_linkCheckInterval, (_) => _periodicLinkCheck());
  }

  @override
  void dispose() {
    _linkTimer?.cancel();
    _serverController.dispose();
    _codeController.dispose();
    _deviceTokenController.dispose();
    _ipController.dispose();
    _macController.dispose();
    _publicIpController.dispose();
    super.dispose();
  }

  /// [주기 확인]
  /// 서버 주소를 고치는 중(IDLE)이면 반쯤 친 주소로 재지 않는다 — 붉은 실패가
  /// 깜빡이면 주소가 틀린 것처럼 보인다. 그때는 새로고침 단추로만 잰다.
  void _periodicLinkCheck() {
    _checkInternet();
    if (_connectionStatus == 'SUCCESS' || _connectionStatus == 'FAIL') {
      _testConnection(quiet: true);
    }
  }

  /// [인터넷 연결 확인]
  Future<void> _checkInternet() async {
    if (_checkingInternet) return;
    _checkingInternet = true;
    final result = await LinkProbe.internet();
    _checkingInternet = false;
    if (!mounted) return;
    setState(() => _internet = result);
  }

  /// [연결 다시 확인] 인터넷과 서버를 함께 다시 잰다.
  void _recheckLinks() {
    _checkInternet();
    _testConnection();
  }

  /// [새 버전 조용히 확인]
  /// 설정 화면을 열 때 한 번만 확인한다. 실패하면 아무것도 알리지 않는다 —
  /// 인터넷이 닿지 않는 현장이 있고, 그때 붉은 문구가 뜨면 설정이 잘못된 것처럼 보인다.
  /// 결과는 업데이트 버튼 배지·앱 버전 행·머리줄 아이콘에 반영한다.
  Future<void> _checkUpdateQuietly() async {
    final result = await UpdateService.check();
    if (!mounted) return;
    setState(() => _updateCheck = result);
  }

  /// [업데이트 팝업 열기]
  /// 팝업 안에서 다시 확인한 결과를 설정 화면 상태에도 즉시 동기화한다.
  Future<void> _openUpdateDialog() async {
    if (kIsWeb) return _openWebUpdateDialog();
    final latest = await UpdateDialog.show(
      context,
      initial: _updateCheck,
      quarterTurns: _screenRotationTurns,
      onCheckUpdated: (result) {
        if (mounted) setState(() => _updateCheck = result);
      },
    );
    if (mounted && latest != null) {
      setState(() => _updateCheck = latest);
    }
  }

  /// 브라우저판은 받을 설치 파일이 없다 — 포털이 내주는 판을 새로고침으로 받는다.
  Future<void> _openWebUpdateDialog() async {
    final result = await UpdateService.check();
    if (!mounted) return;
    setState(() => _updateCheck = result);
    final String message;
    if (result.failed) {
      message = result.error!;
    } else if (result.hasUpdate) {
      message = '새 판 ${result.latestVersion} 이 올라와 있습니다.\n'
          '지금 띄운 판: ${result.currentVersion}\n\n새로고침하면 바로 바뀝니다.';
    } else {
      message = '최신 판입니다 (${result.currentVersion}).';
    }
    await showDialog<void>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('브라우저판 버전'),
        content: Text(message),
        actions: [
          TextButton(onPressed: () => Navigator.of(ctx).pop(), child: const Text('닫기')),
          TextButton(onPressed: BrowserHost.reloadPage, child: const Text('새로고침')),
        ],
      ),
    );
  }

  /// [프로그램 종료] 확인을 받고 프로세스를 내린다.
  /// 리눅스 키오스크(systemd, Restart=always)는 몇 초 뒤 되살리므로 그것도 알린다.
  Future<void> _confirmExit() async {
    final bool underSystemd =
        Platform.isLinux && (Platform.environment['INVOCATION_ID']?.isNotEmpty ?? false);
    final bool? ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => RotatedBox(
        quarterTurns: _screenRotationTurns,
        child: AlertDialog(
          title: const Text('프로그램 종료', style: TextStyle(fontSize: 26)),
          content: Text(
            underSystemd
                ? '플레이어를 종료할까요?\n\n키오스크 서비스로 실행 중이라 몇 초 뒤 다시 실행됩니다.'
                : '플레이어를 종료할까요?',
            style: const TextStyle(fontSize: 20),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.of(ctx).pop(false),
              child: const Text('취소', style: TextStyle(fontSize: 20)),
            ),
            TextButton(
              style: TextButton.styleFrom(foregroundColor: Colors.redAccent),
              onPressed: () => Navigator.of(ctx).pop(true),
              child: const Text('종료', style: TextStyle(fontSize: 20, fontWeight: FontWeight.bold)),
            ),
          ],
        ),
      ),
    );
    if (ok != true) return;
    debugPrint('[SettingsScreen] 사용자가 프로그램 종료를 눌렀다.');
    exit(0);
  }

  Future<void> _setWindowFreeMove(bool value) async {
    if (_applyingWindowMode) return;
    setState(() {
      _applyingWindowMode = true;
      _windowFreeMove = value;
    });
    await WindowModeService.instance.setFreeMove(value);
    if (mounted) setState(() => _applyingWindowMode = false);
  }

  Future<void> _setAlwaysOnTop(bool value) async {
    if (_applyingAlwaysOnTop) return;
    setState(() {
      _applyingAlwaysOnTop = true;
      _alwaysOnTop = value;
    });
    await WindowModeService.instance.setAlwaysOnTop(value);
    if (mounted) setState(() => _applyingAlwaysOnTop = false);
  }

  /// [위젯 설정값 변경 감지 수신]
  /// 부모 위젯이 리빌드되면서 새로운 회전 설정값(initialRotationTurns)이 도달하면
  /// 내부 상태값(_screenRotationTurns)을 동기화하여 화면 방향을 즉각 물리적으로 재정렬합니다.
  @override
  void didUpdateWidget(covariant SettingsScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    debugPrint('[SettingsScreen] didUpdateWidget() 감지: '
          'oldWidget.initialRotationTurns=${oldWidget.initialRotationTurns} '
          '-> widget.initialRotationTurns=${widget.initialRotationTurns}');
    if (oldWidget.initialRotationTurns != widget.initialRotationTurns ||
        oldWidget.initialOrientation != widget.initialOrientation) {
      setState(() {
        _screenRotationTurns = widget.initialRotationTurns;
        _alignRotationTurnsWithOrientation();
      });
      debugPrint('[SettingsScreen] didUpdateWidget() 회전값 동기화 완료: _screenRotationTurns=$_screenRotationTurns');
    }
  }

  /// [네트워크 상세 정보 조회]
  /// 다트 표준 라이브러리(`NetworkInterface`)로 로컬 IP 를, [DeviceMacService] 로 플랫폼별 MAC(Android 11+ 는 기기 ID 기반 가상 MAC)을,
  /// 외부 오픈 API 로 공인 IP 주소를 확보합니다.
  Future<void> _fetchNetworkDetails() async {
    String localIp = '알 수 없음';
    String mac = '알 수 없음';
    String publicIp = '알 수 없음';

    // 1. 로컬 IP 주소 조회 (IPv4 기준). 브라우저는 내 주소를 알려 주지 않는다.
    if (!kIsWeb) {
      try {
        final interfaces = await NetworkInterface.list();
        for (var interface in interfaces) {
          for (var addr in interface.addresses) {
            if (addr.type == InternetAddressType.IPv4 && !addr.isLoopback) {
              localIp = addr.address;
              break;
            }
          }
          if (localIp != '알 수 없음') break;
        }
      } catch (e) {
        debugPrint('[Network] 로컬 IP 획득 실패: $e');
      }
    }

    // 2. MAC 주소 조회 (Windows/Linux: NIC MAC, Android: NIC MAC → ANDROID_ID 파생 가상 MAC)
    final macResult = await DeviceMacService.resolve();
    if (macResult.isValid) {
      mac = macResult.value;
    } else if (DeviceMacService.isValidMac(widget.initialMac)) {
      mac = widget.initialMac;
    }

    // 3. 공인 IP 주소 조회 (인터넷 망 연결 필요)
    try {
      final response = await http.get(Uri.parse('https://api.ipify.org')).timeout(const Duration(seconds: 3));
      if (response.statusCode == 200) {
        publicIp = response.body.trim();
      }
    } catch (e) {
      debugPrint('[Network] 공인 IP 획득 실패: $e');
    }

    // 4. CPU 온도 조회
    final cpuCelsius = await DeviceTemperatureService.readCelsius();

    if (mounted) {
      setState(() {
        _ipController.text = localIp;
        _macController.text = mac;
        _macSource = macResult.source;
        _publicIpController.text = publicIp;
        _cpuTempText = DeviceTemperatureService.formatCelsius(cpuCelsius);
      });
    }
  }

  /// [서버 연결 테스트 (헬스체크)]
  /// 응답이 오기만 하면(5xx 제외) 닿은 것으로 본다 — 판정은 [LinkProbe.server].
  /// [quiet] 이면 「확인 중」으로 바꾸지 않는다(주기 확인 때 상태 바가 깜빡이지 않게).
  Future<void> _testConnection({bool quiet = false}) async {
    final url = _serverController.text.trim();
    if (url.isEmpty) return;
    if (_connectionStatus == 'TESTING') return;

    debugPrint('[Settings] 서버 연결 테스트 시도: $url');
    if (!quiet) {
      setState(() {
        _connectionStatus = 'TESTING';
        _statusMessage = '서버 연결 확인 중...';
      });
    }

    final result = await LinkProbe.server(url);
    debugPrint('[Settings] 서버 연결 결과: ${result.ok} ${result.detail}');
    if (!mounted) return;
    // 재는 사이에 주소를 고쳤으면 옛 주소의 결과로 덮지 않는다.
    if (_serverController.text.trim() != url) return;
    setState(() {
      _connectionStatus = result.ok ? 'SUCCESS' : 'FAIL';
      _statusMessage = result.detail;
      _serverCheckedAt = result.checkedAt;
    });
  }

  /// 예: `1.0.3 (빌드 12) · Windows Release`
  String _versionText() {
    final info = _packageInfo;
    final String version;
    if (info == null || info.version.trim().isEmpty) {
      version = UpdateService.unknownVersion;
    } else {
      final build = info.buildNumber.trim();
      version = build.isEmpty ? info.version : '${info.version} (빌드 $build)';
    }
    final variant = PlayerBuild.label;
    return '$version · ${_platformName()} ${_buildMode()}'
        '${variant == null ? '' : ' · $variant'}';
  }

  static String _platformName() {
    if (kIsWeb) return 'Web(${BrowserHost.browserName()})';
    if (Platform.isWindows) return 'Windows';
    if (Platform.isAndroid) return 'Android';
    if (Platform.isLinux) return 'Linux';
    if (Platform.isMacOS) return 'macOS';
    return Platform.operatingSystem;
  }

  static String _buildMode() =>
      kReleaseMode ? 'Release' : (kProfileMode ? 'Profile' : 'Debug');

  /// [화면 빌드]
  /// 비율 고정 뷰포트([SettingsContent])에 상태와 콜백을 주입해 창 크기·해상도·DPI 배율과 무관하게
  /// 동일한 비율과 배치로 환경설정 화면을 렌더링합니다.
  @override
  Widget build(BuildContext context) {
    debugPrint('[SettingsScreen] build() 진입 - 현재 적용할 _screenRotationTurns=$_screenRotationTurns');
    return SettingsContent(
      formKey: _formKey,
      rotationTurns: _screenRotationTurns,
      compact: DeviceForm.isHandheld,
      serverController: _serverController,
      codeController: _codeController,
      deviceTokenController: _deviceTokenController,
      ipController: _ipController,
      macController: _macController,
      publicIpController: _publicIpController,
      connectionStatus: _connectionStatus,
      statusMessage: _statusMessage,
      serverCheckedAt: _serverCheckedAt,
      internetResult: _internet,
      showWindowModeSection: WindowModeService.isSupported,
      windowFreeMove: _windowFreeMove,
      applyingWindowMode: _applyingWindowMode,
      showAlwaysOnTopSection: WindowModeService.isAlwaysOnTopSupported,
      alwaysOnTop: _alwaysOnTop,
      applyingAlwaysOnTop: _applyingAlwaysOnTop,
      updateCheck: _updateCheck,
      versionText: _versionText(),
      macSource: _macSource,
      cpuTempText: _cpuTempText,
      onRotate: () {
        setState(() {
          _screenRotationTurns = (_screenRotationTurns + 1) % 4;
        });
      },
      onServerChanged: () => setState(() => _connectionStatus = 'IDLE'),
      onTestConnection: _testConnection,
      onRecheckLinks: _recheckLinks,
      onOpenUpdateDialog: _openUpdateDialog,
      onSelectFont: PlayerFontService.save,
      onToggleDebugOverlay: DebugOverlayService.save,
      showScreenScaleSection: ScreenScaleService.isSupported,
      onToggleWindowFreeMove: _setWindowFreeMove,
      onToggleAlwaysOnTop: _setAlwaysOnTop,
      onCancel: widget.onCancel,
      onExit: kIsWeb ? null : _confirmExit,
      onSave: () async {
        if (_formKey.currentState!.validate()) {
          // 장비 인증 키는 onSave 시그니처를 바꾸지 않고 여기서 직접
          // 저장한다 — ApiService·SignalR 이 DeviceAuth 에서 읽는다.
          await DeviceAuth.save(_deviceTokenController.text);
          widget.onSave(
            _serverController.text.trim(),
            _codeController.text.trim(),
            _ipController.text.trim(),
            _macController.text.trim(),
            _publicIpController.text.trim(),
            _screenRotationTurns,
          );
        }
      },
    );
  }
}

/// 환경 설정 화면 콘텐츠 본문.
/// [SignageViewport] 안에서 기준 해상도(가로 1920×1080, 세로 1080×1920)로 그려져
/// 창 크기나 모니터 해상도·DPI 배율이 달라져도 동일한 비율과 배치로 표출된다.
class SettingsContent extends StatelessWidget {
  static const Color _gold = Color(0xFFC0A060);

  final GlobalKey<FormState> formKey;
  final int rotationTurns;

  /// 휴대폰·태블릿용 배치. 기준 캔버스를 실제 화면 크기에서 잡아(고정 1920×1080 이 아니라)
  /// 글자가 [compactScale] 배로 보이게 하고, 가로·세로 배치를 실제 화면 모양으로 고르며,
  /// TV 거리에 맞춘 넓은 여백을 줄인다.
  final bool compact;
  static const double compactScale = 0.75;

  final TextEditingController serverController;
  final TextEditingController codeController;
  final TextEditingController deviceTokenController;
  final TextEditingController ipController;
  final TextEditingController macController;
  final TextEditingController publicIpController;
  final String connectionStatus;
  final String statusMessage;
  final DateTime? serverCheckedAt;
  final ProbeResult? internetResult;
  final bool showWindowModeSection;
  final bool windowFreeMove;
  final bool applyingWindowMode;
  final bool showAlwaysOnTopSection;
  final bool alwaysOnTop;
  final bool applyingAlwaysOnTop;
  final UpdateCheck? updateCheck;
  final String versionText;
  final DeviceMacSource macSource;
  final String cpuTempText;
  final VoidCallback onRotate;
  final VoidCallback onServerChanged;
  final VoidCallback onTestConnection;
  final VoidCallback onRecheckLinks;
  final VoidCallback onOpenUpdateDialog;
  final ValueChanged<PlayerFont> onSelectFont;
  final ValueChanged<bool> onToggleDebugOverlay;
  final bool showScreenScaleSection;
  final ValueChanged<bool> onToggleWindowFreeMove;
  final ValueChanged<bool>? onToggleAlwaysOnTop;
  final VoidCallback? onCancel;

  /// 프로그램 종료. 브라우저판은 창을 닫을 수 없어 null 이고 단추도 안 그린다.
  final VoidCallback? onExit;
  final VoidCallback onSave;

  const SettingsContent({
    super.key,
    required this.formKey,
    required this.rotationTurns,
    this.compact = false,
    required this.serverController,
    required this.codeController,
    required this.deviceTokenController,
    required this.ipController,
    required this.macController,
    required this.publicIpController,
    required this.connectionStatus,
    required this.statusMessage,
    this.serverCheckedAt,
    this.internetResult,
    required this.showWindowModeSection,
    required this.windowFreeMove,
    required this.applyingWindowMode,
    this.showAlwaysOnTopSection = false,
    this.alwaysOnTop = true,
    this.applyingAlwaysOnTop = false,
    this.updateCheck,
    required this.versionText,
    required this.macSource,
    this.cpuTempText = DeviceTemperatureService.unknownValue,
    required this.onRotate,
    required this.onServerChanged,
    required this.onTestConnection,
    required this.onRecheckLinks,
    required this.onOpenUpdateDialog,
    required this.onSelectFont,
    required this.onToggleDebugOverlay,
    this.showScreenScaleSection = false,
    required this.onToggleWindowFreeMove,
    this.onToggleAlwaysOnTop,
    this.onCancel,
    this.onExit,
    required this.onSave,
  });

  static String _hms(DateTime t) =>
      '${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}:${t.second.toString().padLeft(2, '0')}';

  /// [연결 상태 표시 한 칸] 점 색과 글로 연결됨/끊김/확인 중을 보인다.
  Widget _buildLinkChip(
    String label,
    bool? ok,
    String? checkedAt, {
    required bool isPortrait,
    String pendingText = '확인 중',
  }) {
    final Color color = ok == null
        ? Colors.orangeAccent
        : (ok ? Colors.greenAccent : Colors.redAccent);
    final String text = ok == null ? pendingText : (ok ? '연결됨' : '끊김');
    final double fontSize = isPortrait ? 19 : 18;
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(
          ok == null ? Icons.sync : (ok ? Icons.check_circle : Icons.cancel),
          color: color,
          size: isPortrait ? 23 : 22,
        ),
        const SizedBox(width: 8),
        Text(label, style: TextStyle(color: Colors.white38, fontSize: fontSize)),
        const SizedBox(width: 8),
        Text(
          text,
          style: TextStyle(color: color, fontSize: fontSize, fontWeight: FontWeight.bold),
        ),
        if (checkedAt != null) ...[
          const SizedBox(width: 8),
          Text(
            checkedAt,
            style: TextStyle(
              color: Colors.white38,
              fontSize: isPortrait ? 17 : 16,
              fontFamily: 'Consolas',
              fontFamilyFallback: const [PlayerFontService.fallbackFamily],
            ),
          ),
        ],
      ],
    );
  }

  /// [연결 상태 영역] 인터넷과 서버를 나란히 보인다.
  /// 인터넷은 되는데 서버가 끊김이면 주소·서버 쪽, 둘 다 끊김이면 현장 망 쪽이다.
  Widget _buildLinkSection({required bool isPortrait}) {
    final bool? serverOk = switch (connectionStatus) {
      'SUCCESS' => true,
      'FAIL' => false,
      _ => null,
    };
    // 주소를 고친 뒤 아직 안 쟀으면(IDLE) 옛 시각을 보이지 않는다.
    final String? serverAt =
        (serverOk != null && serverCheckedAt != null) ? _hms(serverCheckedAt!) : null;

    return Container(
      padding: const EdgeInsets.symmetric(vertical: 8, horizontal: 18),
      decoration: BoxDecoration(
        color: Colors.white.withValues(alpha: 0.02),
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: Colors.white.withValues(alpha: 0.06)),
      ),
      child: Row(
        children: [
          Expanded(
            child: Wrap(
              spacing: 28,
              runSpacing: 6,
              children: [
                _buildLinkChip(
                  '인터넷',
                  internetResult?.ok,
                  internetResult == null ? null : _hms(internetResult!.checkedAt),
                  isPortrait: isPortrait,
                ),
                _buildLinkChip(
                  '서버',
                  serverOk,
                  serverAt,
                  isPortrait: isPortrait,
                  pendingText: connectionStatus == 'IDLE' ? '확인 전' : '확인 중',
                ),
              ],
            ),
          ),
          TextButton.icon(
            style: TextButton.styleFrom(
              foregroundColor: _gold,
              padding: const EdgeInsets.symmetric(horizontal: 12),
              minimumSize: Size(0, isPortrait ? 44 : 42),
            ),
            onPressed: onRecheckLinks,
            icon: Icon(Icons.refresh, size: isPortrait ? 23 : 22),
            label: Text(
              '다시 확인',
              style: TextStyle(
                fontSize: isPortrait ? 19 : 18,
                fontWeight: FontWeight.bold,
              ),
            ),
          ),
        ],
      ),
    );
  }

  /// [서버 주소 입력 필드 빌더]
  Widget _buildServerField({required bool isPortrait}) {
    final double fontSize = isPortrait ? 21 : 20;
    final double labelSize = isPortrait ? 19 : 18;
    return TextFormField(
      controller: serverController,
      style: TextStyle(fontSize: fontSize, color: Colors.white),
      decoration: InputDecoration(
        labelText: '통합 서버 주소',
        labelStyle: TextStyle(fontSize: labelSize),
        floatingLabelStyle: TextStyle(fontSize: labelSize),
        errorStyle: TextStyle(fontSize: isPortrait ? 16 : 15),
        border: const OutlineInputBorder(),
        contentPadding: EdgeInsets.symmetric(
          vertical: isPortrait ? 18 : 16,
          horizontal: 16,
        ),
      ),
      onChanged: (_) => onServerChanged(),
      validator: (v) => (v == null || v.isEmpty) ? '서버 주소 필수' : null,
    );
  }

  /// [장비 식별 코드 입력 필드 빌더]
  Widget _buildCodeField({required bool isPortrait}) {
    final double fontSize = isPortrait ? 21 : 20;
    final double labelSize = isPortrait ? 19 : 18;
    return TextFormField(
      controller: codeController,
      style: TextStyle(fontSize: fontSize, color: Colors.white),
      decoration: InputDecoration(
        labelText: '장비 코드',
        labelStyle: TextStyle(fontSize: labelSize),
        floatingLabelStyle: TextStyle(fontSize: labelSize),
        errorStyle: TextStyle(fontSize: isPortrait ? 16 : 15),
        border: const OutlineInputBorder(),
        contentPadding: EdgeInsets.symmetric(
          vertical: isPortrait ? 18 : 16,
          horizontal: 16,
        ),
      ),
      validator: (v) => (v == null || v.isEmpty) ? '장비 코드 필수' : null,
    );
  }

  /// [장비 인증 키 입력 필드 빌더 (선택)]
  /// 서버의 장비 토큰 검증(D-M1)이 켜진 환경에서만 필요하다. 비워 두면
  /// 아무것도 전송하지 않아 지금과 같게 동작하므로 필수 검증을 걸지 않는다.
  Widget _buildDeviceTokenField({required bool isPortrait}) {
    final double fontSize = isPortrait ? 21 : 20;
    final double labelSize = isPortrait ? 19 : 18;
    return TextFormField(
      controller: deviceTokenController,
      style: TextStyle(fontSize: fontSize, color: Colors.white),
      obscureText: true, // 비밀값이다 — 어깨 너머로 읽히지 않게 가린다
      decoration: InputDecoration(
        labelText: '장비 인증 키 (선택 — 서버가 요구할 때만)',
        labelStyle: TextStyle(fontSize: labelSize),
        floatingLabelStyle: TextStyle(fontSize: labelSize),
        border: const OutlineInputBorder(),
        isDense: true,
        contentPadding: EdgeInsets.symmetric(
          vertical: isPortrait ? 16 : 14,
          horizontal: 16,
        ),
      ),
    );
  }

  /// [글꼴 선택 단추 한 개] 단추 글자를 그 글꼴로 그려 미리보기를 겸한다.
  Widget _buildFontButton(
    PlayerFont font,
    PlayerFont current, {
    required bool isPortrait,
  }) {
    final bool selected = current == font;
    return Expanded(
      child: OutlinedButton(
        style: OutlinedButton.styleFrom(
          backgroundColor: selected ? _gold : Colors.transparent,
          foregroundColor: selected ? Colors.black : Colors.white70,
          side: BorderSide(color: selected ? _gold : Colors.white24),
          minimumSize: Size(0, isPortrait ? 62 : 58),
          padding: const EdgeInsets.symmetric(horizontal: 8),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
        ),
        onPressed: () => onSelectFont(font),
        child: FittedBox(
          fit: BoxFit.scaleDown,
          child: Text(
            font.label,
            maxLines: 1,
            style: TextStyle(
              fontWeight: FontWeight.bold,
              fontSize: isPortrait ? 21 : 20,
              fontFamily: font.family,
            ),
          ),
        ),
      ),
    );
  }

  /// [글꼴 설정 영역] 고르는 즉시 저장되고, 표출 화면으로 돌아가면 다시 시작 없이 적용된다.
  Widget _buildFontSection({required bool isPortrait}) {
    return ValueListenableBuilder<PlayerFont>(
      valueListenable: PlayerFontService.current,
      builder: (context, current, _) => Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            '글꼴',
            style: TextStyle(
              color: _gold,
              fontWeight: FontWeight.bold,
              fontSize: isPortrait ? 20 : 19,
            ),
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              for (final font in PlayerFont.availableValues) ...[
                if (font != PlayerFont.availableValues.first) const SizedBox(width: 12),
                _buildFontButton(font, current, isPortrait: isPortrait),
              ],
            ],
          ),
          const SizedBox(height: 10),
          Text(
            '영정·빈소 안내·입구 안내·키오스크 화면의 글꼴입니다. 고르면 바로 저장되고 다시 시작하지 않아도 적용됩니다.',
            maxLines: 2,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(color: Colors.white38, fontSize: isPortrait ? 17 : 16),
          ),
        ],
      ),
    );
  }

  /// [debug 표시 영역] 켜는 즉시 저장되고, 표출 화면으로 돌아가면 다시 시작 없이 적용된다.
  Widget _buildDebugSection({required bool isPortrait}) {
    return ValueListenableBuilder<bool>(
      valueListenable: DebugOverlayService.enabled,
      builder: (context, showDebug, _) => InkWell(
        onTap: () => onToggleDebugOverlay(!showDebug),
        borderRadius: BorderRadius.circular(10),
        child: Padding(
          padding: const EdgeInsets.symmetric(vertical: 6, horizontal: 4),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Transform.scale(
                scale: 1.25,
                child: Checkbox(
                  value: showDebug,
                  onChanged: (v) => onToggleDebugOverlay(v ?? false),
                  activeColor: _gold,
                  checkColor: Colors.black,
                  materialTapTargetSize: MaterialTapTargetSize.shrinkWrap,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'debug 표시',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: _gold,
                        fontWeight: FontWeight.bold,
                        fontSize: isPortrait ? 20 : 19,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      '표출 화면 우하단에 장비코드와 재생 상태를 띄웁니다. 현장 화면에 글자가 보이므로 평소에는 꺼 둡니다.',
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: Colors.white38,
                        fontSize: isPortrait ? 17 : 16,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  /// [화면 비율 조절 영역] 안드로이드에서만 그린다. 켜고 끄는 것·값 모두 즉시 저장되고 즉시 먹는다.
  Widget _buildScreenScaleSection({required bool isPortrait}) {
    return ListenableBuilder(
      listenable: ScreenScaleService.changes,
      builder: (context, _) {
        final on = ScreenScaleService.enabled.value;
        final pct = ScreenScaleService.percent.value;
        return Column(
          key: const ValueKey('screen_scale_section'),
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _buildCheckRow(
              isPortrait: isPortrait,
              value: on,
              busy: false,
              onChanged: ScreenScaleService.setEnabled,
              title: '화면 비율 조절',
              description: on
                  ? '화면은 그대로 가득 채우고 글자·사진·칸의 크기만 키우거나 줄입니다. 지금 $pct%. (설정을 닫으면 표출 화면에 보입니다)'
                  : '사용 안 함 — 해상도에 맞춘 자동 비율(100%)로 표시합니다. 체크하면 요소 크기를 직접 맞춥니다.',
            ),
            if (on) ...[
              const SizedBox(height: 6),
              _buildScreenScaleSlider(context, pct, isPortrait: isPortrait),
            ],
          ],
        );
      },
    );
  }

  Widget _buildScreenScaleSlider(BuildContext context, int pct, {required bool isPortrait}) {
    final double fontSize = isPortrait ? 19 : 18;
    Widget stepButton(IconData icon, String tooltip, int delta) => IconButton(
          tooltip: tooltip,
          iconSize: isPortrait ? 30 : 28,
          color: _gold,
          icon: Icon(icon),
          onPressed: () =>
              ScreenScaleService.setPercent(ScreenScaleService.percent.value + delta),
        );
    return Padding(
      padding: const EdgeInsets.only(left: 44),
      child: Row(
        children: [
          stepButton(Icons.remove_circle_outline, '작게', -1),
          Expanded(
            // 리모컨 위·아래 키가 막대 값을 바꾸지 않고 다음 칸으로 넘어가게 한다(좌·우만 값).
            child: MediaQuery(
              data: MediaQuery.of(context)
                  .copyWith(navigationMode: NavigationMode.directional),
              child: Slider(
                key: const ValueKey('screen_scale_slider'),
                value: pct.toDouble(),
                min: ScreenScaleService.minPercent.toDouble(),
                max: ScreenScaleService.maxPercent.toDouble(),
                divisions: ScreenScaleService.maxPercent - ScreenScaleService.minPercent,
                label: '$pct%',
                activeColor: _gold,
                inactiveColor: Colors.white24,
                onChanged: (v) => ScreenScaleService.setPercent(v.round()),
              ),
            ),
          ),
          stepButton(Icons.add_circle_outline, '크게', 1),
          SizedBox(
            width: 108,
            child: _ScreenScaleInput(percent: pct, fontSize: fontSize),
          ),
          const SizedBox(width: 8),
          TextButton(
            onPressed: pct == ScreenScaleService.defaultPercent
                ? null
                : () => ScreenScaleService.setPercent(ScreenScaleService.defaultPercent),
            child: Text('100%', style: TextStyle(fontSize: fontSize - 2)),
          ),
        ],
      ),
    );
  }

  /// [창조절과이동 영역] Windows·Linux 에서만 그린다.
  Widget _buildWindowModeSection({required bool isPortrait}) {
    return _buildCheckRow(
      isPortrait: isPortrait,
      value: windowFreeMove,
      busy: applyingWindowMode,
      onChanged: onToggleWindowFreeMove,
      title: '창조절과이동',
      description: windowFreeMove
          ? '제목줄을 끌어 창을 옮기고, 가장자리를 끌어 크기를 바꿀 수 있습니다. 위치와 크기는 기억합니다.'
          : '전체화면 고정 창입니다. 체크하면 즉시 일반 창으로 바뀝니다.',
    );
  }

  /// [항상위표시 영역] Windows·Linux 에서만 그린다.
  Widget _buildAlwaysOnTopSection({required bool isPortrait}) {
    return _buildCheckRow(
      isPortrait: isPortrait,
      value: alwaysOnTop,
      busy: applyingAlwaysOnTop || onToggleAlwaysOnTop == null,
      onChanged: (v) => onToggleAlwaysOnTop?.call(v),
      title: '항상위표시',
      description: alwaysOnTop
          ? '다른 프로그램 창보다 항상 위에 표시합니다.'
          : '다른 프로그램 창이 이 화면을 덮을 수 있습니다.',
    );
  }

  Widget _buildCheckRow({
    required bool isPortrait,
    required bool value,
    required bool busy,
    required ValueChanged<bool> onChanged,
    required String title,
    required String description,
  }) {
    return InkWell(
      onTap: busy ? null : () => onChanged(!value),
      borderRadius: BorderRadius.circular(10),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 6, horizontal: 4),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Transform.scale(
              scale: 1.25,
              child: Checkbox(
                value: value,
                onChanged: busy ? null : (v) => onChanged(v ?? false),
                activeColor: _gold,
                checkColor: Colors.black,
                materialTapTargetSize: MaterialTapTargetSize.shrinkWrap,
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      color: _gold,
                      fontWeight: FontWeight.bold,
                      fontSize: isPortrait ? 20 : 19,
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    description,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      color: Colors.white38,
                      fontSize: isPortrait ? 17 : 16,
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  /// 최신 여부 표시. 탭하면 업데이트 팝업을 연다. 확인에 실패하면 아무것도 붙이지 않는다.
  Widget? _versionStatus({required bool isPortrait}) {
    final check = updateCheck;
    final double fontSize = isPortrait ? 17 : 16;
    if (check == null) {
      return Text('확인 중', style: TextStyle(color: Colors.white38, fontSize: fontSize));
    }
    if (check.error != null || check.currentUnknown) return null;
    if (check.hasUpdate) {
      return InkWell(
        onTap: onOpenUpdateDialog,
        borderRadius: BorderRadius.circular(6),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
          child: Text(
            '새 버전 ${check.latestVersion}',
            style: TextStyle(
              color: Colors.orangeAccent,
              fontSize: fontSize,
              fontWeight: FontWeight.bold,
            ),
          ),
        ),
      );
    }
    return InkWell(
      onTap: onOpenUpdateDialog,
      borderRadius: BorderRadius.circular(6),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
        child: Text('최신', style: TextStyle(color: Colors.greenAccent, fontSize: fontSize)),
      ),
    );
  }

  /// 하단 버튼 영역의 [업데이트] 버튼. 새 버전이 감지되면 금색 테두리·배지로 강조한다.
  Widget _buildUpdateActionButton({required bool isPortrait}) {
    final hasUpdate = updateCheck?.hasUpdate == true;
    return OutlinedButton(
      style: OutlinedButton.styleFrom(
        backgroundColor: hasUpdate ? _gold.withValues(alpha: 0.14) : Colors.transparent,
        foregroundColor: hasUpdate ? _gold : Colors.white70,
        side: BorderSide(color: hasUpdate ? _gold : Colors.white24),
        minimumSize: Size(0, isPortrait ? 68 : 62),
        padding: const EdgeInsets.symmetric(horizontal: 12),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
      ),
      onPressed: onOpenUpdateDialog,
      child: FittedBox(
        fit: BoxFit.scaleDown,
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Stack(
              clipBehavior: Clip.none,
              children: [
                Icon(
                  Icons.system_update,
                  size: isPortrait ? 26 : 24,
                  color: hasUpdate ? _gold : Colors.white70,
                ),
                if (hasUpdate)
                  Positioned(
                    right: -2,
                    top: -2,
                    child: Container(
                      width: 9,
                      height: 9,
                      decoration: const BoxDecoration(
                        color: Colors.redAccent,
                        shape: BoxShape.circle,
                      ),
                    ),
                  ),
              ],
            ),
            const SizedBox(width: 8),
            Text(
              '업데이트',
              maxLines: 1,
              style: TextStyle(
                fontWeight: FontWeight.bold,
                fontSize: isPortrait ? 22 : 21,
              ),
            ),
          ],
        ),
      ),
    );
  }

  /// Android 11+ OS 제한으로 하드웨어 MAC 대신 기기 고유 ID 기반 가상 MAC 을 쓰는 경우에만 표시한다.
  Widget? _macStatus({required bool isPortrait}) {
    if (macSource == DeviceMacSource.androidId ||
        macSource == DeviceMacSource.generated) {
      return Text(
        '기기 ID',
        style: TextStyle(color: Colors.white38, fontSize: isPortrait ? 16 : 15),
      );
    }
    return null;
  }

  /// [네트워크 정보 표출 행 빌더]
  Widget _buildInfoRow(
    String label,
    String value, {
    required bool isPortrait,
    Widget? trailing,
  }) {
    final double fontSize = isPortrait ? 19 : 18;
    return Padding(
      padding: EdgeInsets.symmetric(vertical: isPortrait ? 7 : 6),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Text(
            label,
            maxLines: 1,
            style: TextStyle(color: Colors.white38, fontSize: fontSize),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                Flexible(
                  child: Text(
                    value,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    textAlign: TextAlign.right,
                    style: TextStyle(
                      color: Colors.white70,
                      fontSize: fontSize,
                      fontWeight: FontWeight.bold,
                      fontFamily: 'Consolas', // 고정폭 글꼴로 정밀 출력
                      // Consolas 는 윈도우에만 있다. 떨어질 곳을 적지 않으면
                      // 리눅스·안드로이드에서 **한글만 두부(□)가 된다**(「빌드」 등).
                      fontFamilyFallback: const [PlayerFontService.fallbackFamily],
                    ),
                  ),
                ),
                if (trailing != null) ...[
                  const SizedBox(width: 10),
                  trailing,
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildDeviceInfoSection({required bool isPortrait}) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          '기기 식별 정보 (수정 불가)',
          style: TextStyle(
            color: _gold,
            fontWeight: FontWeight.bold,
            fontSize: isPortrait ? 20 : 19,
          ),
        ),
        const SizedBox(height: 10),
        Container(
          padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 18),
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.02),
            borderRadius: BorderRadius.circular(10),
            border: Border.all(color: Colors.white.withValues(alpha: 0.06)),
          ),
          child: Column(
            children: [
              _buildInfoRow('로컬 IP 주소', ipController.text, isPortrait: isPortrait),
              _buildInfoRow('공인 IP 주소', publicIpController.text, isPortrait: isPortrait),
              _buildInfoRow(
                'MAC 주소',
                macController.text,
                isPortrait: isPortrait,
                trailing: _macStatus(isPortrait: isPortrait),
              ),
              _buildInfoRow('CPU 온도', cpuTempText, isPortrait: isPortrait),
              _buildInfoRow(
                '앱 버전',
                versionText,
                isPortrait: isPortrait,
                trailing: _versionStatus(isPortrait: isPortrait),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildStatusBar(Color statusColor, {required bool isPortrait}) {
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 11, horizontal: 18),
      decoration: BoxDecoration(
        color: statusColor.withValues(alpha: 0.08),
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: statusColor.withValues(alpha: 0.2)),
      ),
      child: Row(
        children: [
          Icon(
            connectionStatus == 'SUCCESS' ? Icons.check_circle : Icons.error,
            color: statusColor,
            size: isPortrait ? 25 : 24,
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Text(
              statusMessage,
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(
                color: statusColor,
                fontSize: isPortrait ? 20 : 19,
                fontWeight: FontWeight.bold,
              ),
            ),
          ),
          IconButton(
            icon: Icon(Icons.refresh, size: isPortrait ? 25 : 24),
            onPressed: onTestConnection,
            color: statusColor,
            padding: EdgeInsets.zero,
            constraints: const BoxConstraints(),
          ),
        ],
      ),
    );
  }

  Widget _buildActionButtons({required bool isPortrait}) {
    final double buttonHeight = isPortrait ? 68 : 62;
    final double buttonFontSize = isPortrait ? 22 : 21;
    return Row(
      children: [
        Expanded(child: _buildUpdateActionButton(isPortrait: isPortrait)),
        const SizedBox(width: 16),
        if (onCancel != null) ...[
          Expanded(
            child: OutlinedButton(
              style: OutlinedButton.styleFrom(
                foregroundColor: Colors.white70,
                side: const BorderSide(color: Colors.white24),
                minimumSize: Size(0, buttonHeight),
                padding: const EdgeInsets.symmetric(horizontal: 12),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
              ),
              onPressed: onCancel,
              child: FittedBox(
                fit: BoxFit.scaleDown,
                child: Text(
                  '취소',
                  maxLines: 1,
                  style: TextStyle(
                    fontWeight: FontWeight.bold,
                    fontSize: buttonFontSize,
                  ),
                ),
              ),
            ),
          ),
          const SizedBox(width: 16),
        ],
        Expanded(
          flex: onCancel != null ? 1 : 2,
          child: ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: _gold,
              foregroundColor: Colors.black,
              minimumSize: Size(double.infinity, buttonHeight),
              padding: const EdgeInsets.symmetric(horizontal: 12),
              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
            ),
            onPressed: onSave,
            child: FittedBox(
              fit: BoxFit.scaleDown,
              child: Text(
                '저장 및 실행',
                maxLines: 1,
                style: TextStyle(
                  fontWeight: FontWeight.bold,
                  fontSize: buttonFontSize,
                ),
              ),
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildLandscapeFormBody() {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        // 왼쪽 열: 서버·장비 접속 설정 및 기기 식별 정보
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              _buildServerField(isPortrait: false),
              const SizedBox(height: 16),
              _buildCodeField(isPortrait: false),
              const SizedBox(height: 16),
              _buildDeviceTokenField(isPortrait: false),
              const SizedBox(height: 20),
              const Divider(color: Colors.white12, height: 1),
              const SizedBox(height: 16),
              _buildDeviceInfoSection(isPortrait: false),
            ],
          ),
        ),
        SizedBox(width: compact ? 24 : 40),
        // 오른쪽 열: 글꼴·debug 표시·창 모드 설정
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              _buildFontSection(isPortrait: false),
              const SizedBox(height: 20),
              const Divider(color: Colors.white12, height: 1),
              const SizedBox(height: 14),
              _buildDebugSection(isPortrait: false),
              if (showScreenScaleSection) ...[
                const SizedBox(height: 20),
                const Divider(color: Colors.white12, height: 1),
                const SizedBox(height: 14),
                _buildScreenScaleSection(isPortrait: false),
              ],
              if (showWindowModeSection) ...[
                const SizedBox(height: 20),
                const Divider(color: Colors.white12, height: 1),
                const SizedBox(height: 14),
                _buildWindowModeSection(isPortrait: false),
              ],
              if (showAlwaysOnTopSection) ...[
                const SizedBox(height: 20),
                const Divider(color: Colors.white12, height: 1),
                const SizedBox(height: 14),
                _buildAlwaysOnTopSection(isPortrait: false),
              ],
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildPortraitFormBody() {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        _buildServerField(isPortrait: true),
        const SizedBox(height: 16),
        _buildCodeField(isPortrait: true),
        const SizedBox(height: 16),
        _buildDeviceTokenField(isPortrait: true),
        const SizedBox(height: 22),
        const Divider(color: Colors.white12, height: 1),
        const SizedBox(height: 20),
        _buildDeviceInfoSection(isPortrait: true),
        const SizedBox(height: 22),
        const Divider(color: Colors.white12, height: 1),
        const SizedBox(height: 20),
        _buildFontSection(isPortrait: true),
        const SizedBox(height: 18),
        _buildDebugSection(isPortrait: true),
        if (showScreenScaleSection) ...[
          const SizedBox(height: 18),
          _buildScreenScaleSection(isPortrait: true),
        ],
        if (showWindowModeSection) ...[
          const SizedBox(height: 18),
          _buildWindowModeSection(isPortrait: true),
        ],
        if (showAlwaysOnTopSection) ...[
          const SizedBox(height: 18),
          _buildAlwaysOnTopSection(isPortrait: true),
        ],
      ],
    );
  }

  /// 휴대폰용 기준 캔버스: 실제 화면을 [compactScale] 로 나눈 크기. 고정 1920×1080 을
  /// 손바닥만 한 화면에 맞추면 글자가 0.4배쯤으로 줄고, 세로로 든 휴대폰에 가로 캔버스를
  /// 맞추면 위아래가 통째로 빈다.
  static Size? _compactDesignSize(Size area) {
    if (!area.width.isFinite || !area.height.isFinite || area.width <= 0 || area.height <= 0) {
      return null;
    }
    return Size(area.width / compactScale, area.height / compactScale);
  }

  @override
  Widget build(BuildContext context) {
    final Color statusColor = connectionStatus == 'SUCCESS'
        ? Colors.greenAccent
        : (connectionStatus == 'FAIL' ? Colors.redAccent : Colors.orangeAccent);

    // 홀수 턴(90도, 270도)은 세로형 캔버스(1080×1920), 짝수 턴(0도, 180도)은 가로형 캔버스(1920×1080).
    // 휴대폰은 손에 든 방향이 곧 화면 모양이라 회전 뒤의 실제 크기로 고른다 — 키보드가 높이를
    // 먹어도 배치가 뒤집히지 않게 키보드를 뺀 창 크기(MediaQuery.size)로 본다.
    final Size screen = MediaQuery.sizeOf(context);
    final bool isPortrait = compact
        ? (rotationTurns.isOdd ? screen.width > screen.height : screen.height > screen.width)
        : rotationTurns % 2 == 1;

    return Scaffold(
      backgroundColor: Colors.black,
      body: RotatedBox(
        quarterTurns: rotationTurns,
        child: LayoutBuilder(
          builder: (context, area) => SignageViewport(
          isPortrait: isPortrait,
          designSize: compact ? _compactDesignSize(area.biggest) : null,
          followScreenScale: false,
          child: Scaffold(
            backgroundColor: Colors.black,
            resizeToAvoidBottomInset: false,
            appBar: AppBar(
              primary: false,
              automaticallyImplyLeading: false,
              title: Text(
                '환경 설정',
                style: TextStyle(
                  fontSize: compact ? 26 : (isPortrait ? 32 : 30),
                  fontWeight: FontWeight.bold,
                ),
              ),
              centerTitle: true,
              backgroundColor: Colors.black,
              elevation: 0,
              toolbarHeight: compact ? 64 : (isPortrait ? 88 : 76),
              actions: [
                // 새 버전 확인 버튼. 새 버전이 있으면 아이콘 오른쪽 위에 점이 찍힌다.
                IconButton(
                  iconSize: isPortrait ? 36 : 34,
                  icon: Stack(
                    clipBehavior: Clip.none,
                    children: [
                      Icon(
                        Icons.system_update,
                        color: _gold,
                        size: isPortrait ? 36 : 34,
                      ),
                      if (updateCheck?.hasUpdate == true)
                        Positioned(
                          right: -2,
                          top: -2,
                          child: Container(
                            width: 10,
                            height: 10,
                            decoration: const BoxDecoration(
                              color: Colors.redAccent,
                              shape: BoxShape.circle,
                            ),
                          ),
                        ),
                    ],
                  ),
                  tooltip: updateCheck?.hasUpdate == true
                      ? '새 버전 ${updateCheck!.latestVersion} 있음'
                      : '업데이트 확인',
                  onPressed: onOpenUpdateDialog,
                ),
                const SizedBox(width: 8),
                // 수동 화면 시계방향 회전 버튼
                IconButton(
                  iconSize: isPortrait ? 36 : 34,
                  icon: Icon(
                    Icons.rotate_right,
                    color: _gold,
                    size: isPortrait ? 36 : 34,
                  ),
                  tooltip: '화면 회전',
                  onPressed: onRotate,
                ),
                if (onExit != null) ...[
                  const SizedBox(width: 8),
                  IconButton(
                    key: const ValueKey('settings_exit'),
                    iconSize: isPortrait ? 36 : 34,
                    icon: Icon(
                      Icons.power_settings_new,
                      color: Colors.redAccent,
                      size: isPortrait ? 36 : 34,
                    ),
                    tooltip: '프로그램 종료',
                    onPressed: onExit,
                  ),
                ],
                SizedBox(width: compact ? 8 : (isPortrait ? 24 : 28)),
              ],
            ),
            body: Stack(
              fit: StackFit.expand,
              children: [
                LayoutBuilder(
                  builder: (context, constraints) {
                    return SingleChildScrollView(
                      child: ConstrainedBox(
                        constraints: BoxConstraints(minHeight: constraints.maxHeight),
                        child: Center(
                          child: Padding(
                            padding: compact
                                ? const EdgeInsets.fromLTRB(12, 4, 12, 16)
                                : const EdgeInsets.fromLTRB(40, 12, 40, 48),
                            child: Container(
                              key: const ValueKey('settings_card'),
                              constraints: BoxConstraints(
                                maxWidth: isPortrait ? 940 : 1580,
                              ),
                              padding: compact
                                  ? const EdgeInsets.symmetric(horizontal: 18, vertical: 16)
                                  : EdgeInsets.symmetric(
                                      horizontal: 36,
                                      vertical: isPortrait ? 32 : 28,
                                    ),
                              decoration: BoxDecoration(
                                border: Border.all(
                                  color: _gold.withValues(alpha: 0.25),
                                  width: 1.5,
                                ),
                                borderRadius: BorderRadius.circular(18),
                                color: Colors.white.withValues(alpha: 0.015),
                              ),
                              child: Form(
                                key: formKey,
                                child: Column(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    _buildStatusBar(statusColor, isPortrait: isPortrait),
                                    SizedBox(height: isPortrait ? 14 : 12),
                                    _buildLinkSection(isPortrait: isPortrait),
                                    SizedBox(height: compact ? 16 : 24),
                                    if (isPortrait)
                                      _buildPortraitFormBody()
                                    else
                                      _buildLandscapeFormBody(),
                                    SizedBox(height: compact ? 18 : 28),
                                    const Divider(color: Colors.white12, height: 1),
                                    SizedBox(height: compact ? 16 : 24),
                                    _buildActionButtons(isPortrait: isPortrait),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ),
                      ),
                    );
                  },
                ),

                // 우하단 레이어: 디버그 모니터링 텍스트 오버레이 박스(「debug 표시」를 켠 동안만)
                Positioned(
                  left: 16,
                  right: 16,
                  bottom: 12,
                  child: Align(
                    alignment: Alignment.bottomRight,
                    child: AnimatedBuilder(
                      animation: Listenable.merge(
                          [codeController, ipController, DebugOverlayService.enabled]),
                      builder: (context, _) {
                        if (!DebugOverlayService.enabled.value) {
                          return const SizedBox.shrink();
                        }
                        return Container(
                          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 6),
                          color: Colors.black54,
                          child: Text(
                            'DEBUG: settings_screen.dart'
                            ' | Code: ${codeController.text}'
                            ' | IP: ${ipController.text}',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              color: Colors.yellow,
                              fontSize: 22,
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                        );
                      },
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
        ),
      ),
    );
  }
}

/// 화면 비율 숫자 입력칸. 범위가 넓어(30~500) 막대·리모컨만으로는 멀리 옮기기 어렵다.
/// 치는 동안은 반영하지 않고 확인(엔터)·칸을 떠날 때 범위로 잘라 저장한다 — 「3」을 치는
/// 순간 30% 로 줄어 화면이 출렁이지 않게.
class _ScreenScaleInput extends StatefulWidget {
  const _ScreenScaleInput({required this.percent, required this.fontSize});

  final int percent;
  final double fontSize;

  @override
  State<_ScreenScaleInput> createState() => _ScreenScaleInputState();
}

class _ScreenScaleInputState extends State<_ScreenScaleInput> {
  late final TextEditingController _controller =
      TextEditingController(text: '${widget.percent}');
  final FocusNode _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    _focus.addListener(() {
      if (!_focus.hasFocus) _commit();
    });
  }

  @override
  void didUpdateWidget(covariant _ScreenScaleInput oldWidget) {
    super.didUpdateWidget(oldWidget);
    // 막대·단추로 바뀐 값은 치는 중이 아닐 때만 칸에 옮긴다.
    if (!_focus.hasFocus && _controller.text != '${widget.percent}') {
      _controller.text = '${widget.percent}';
    }
  }

  @override
  void dispose() {
    _focus.dispose();
    _controller.dispose();
    super.dispose();
  }

  void _commit() {
    final parsed = int.tryParse(_controller.text.trim());
    final v = parsed == null
        ? ScreenScaleService.percent.value
        : ScreenScaleService.clampPercent(parsed);
    _controller.text = '$v';
    if (v != ScreenScaleService.percent.value) ScreenScaleService.setPercent(v);
  }

  @override
  Widget build(BuildContext context) {
    return TextField(
      key: const ValueKey('screen_scale_input'),
      controller: _controller,
      focusNode: _focus,
      keyboardType: TextInputType.number,
      inputFormatters: [
        FilteringTextInputFormatter.digitsOnly,
        LengthLimitingTextInputFormatter(3),
      ],
      textAlign: TextAlign.right,
      textInputAction: TextInputAction.done,
      style: TextStyle(
        color: Colors.white,
        fontSize: widget.fontSize,
        fontWeight: FontWeight.bold,
      ),
      decoration: InputDecoration(
        isDense: true,
        suffixText: '%',
        suffixStyle: TextStyle(color: Colors.white70, fontSize: widget.fontSize),
        border: const OutlineInputBorder(),
        contentPadding: const EdgeInsets.symmetric(vertical: 10, horizontal: 10),
      ),
      onSubmitted: (_) => _commit(),
    );
  }
}
