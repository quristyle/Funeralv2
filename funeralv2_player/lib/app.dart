import 'dart:async';
import 'dart:io' as io;
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:window_manager/window_manager.dart';
import 'pages/device_dispatcher.dart';
import 'pages/settings_screen.dart'; // 분리된 환경설정 화면 임포트
import 'services/auth/device_auth.dart';
import 'services/update/update_service.dart';
import 'services/cache/cache_manager.dart';
import 'widgets/auto_hide_cursor.dart';
import 'widgets/web_fullscreen_hint.dart';
import 'services/display/window_mode_service.dart';
import 'services/display/debug_overlay_service.dart';
import 'services/display/player_font_service.dart';
import 'services/network/device_mac_service.dart';
import 'services/player/media_player_service.dart';
import 'package:http/http.dart' as http;

/// 저장된 서버 주소가 없을 때 설정 화면에 미리 채우는 값.
/// 디버그 빌드는 로컬 게이트웨이를 둬서 개발 중 운영 서버에 붙는 일을 막는다.
/// 창 모드 판정은 저장된 값만 보므로 이 값은 첫 기동의 창 모양을 바꾸지 않는다.
///
/// 브라우저판은 자기를 내준 곳(포털 /player/)이 곧 서버다 — 다른 곳을 적으면
/// 브라우저의 교차 출처(CORS) 규칙에 막힌다.
final String defaultServerBaseUrl = kDebugMode
    ? 'http://localhost:5265'
    : (kIsWeb ? Uri.base.origin : 'https://portal.jsini.co.kr');

/// [앱 기동 공통 절차]
/// 엔트리포인트 둘(`main.dart` · `main_novideo.dart`)이 공유한다.
/// 재생 엔진은 부르는 쪽이 미리 꽂아 두고(`MediaPlayerService.installEngine`),
/// 꽂지 않으면 영상·추모곡 없는 갈래로 돈다.
Future<void> runPlayerApp() async {
  // Flutter 프레임워크가 위젯을 그릴 준비가 될 때까지 기다립니다.
  WidgetsFlutterBinding.ensureInitialized();

  _logToStderr();

  debugPrint('[Main] 프로그램 구동 시작'
      '${MediaPlayerService.videoSupported ? '' : ' (영상·추모곡 없는 경량 갈래)'}');

  // 장비 인증 키를 메모리에 올린다. 설정 화면을 열기 전의 첫 동기화(ApiService)도
  // 키를 실어야 하므로 여기서 한 번 읽는다. 키가 없으면 아무 영향이 없다.
  await DeviceAuth.load();
  await PlayerFontService.load();
  await DebugOverlayService.load();

  if (WindowModeService.isSupported) {
    try {
      await windowManager.ensureInitialized();
      // 설정 화면의 「창조절과이동」·「항상위표시」 값에 따라 고정 창 또는 일반 창으로 띄운다.
      await WindowModeService.instance.applyOnStartup();
    } catch (e) {
      debugPrint('[Main] 창 설정 실패: $e');
    }
  }

  // 브라우저판은 이 탭이 띄운 판을 지금 기억해 둔다(배포 뒤에 읽으면 새 판이 나온다).
  if (kIsWeb) await UpdateService.webBootStamp();

  // [미디어 캐시 정리 기동]
  // 장례 행사가 바뀔 때마다 새 영정/영상이 쌓이므로, TTL 과 용량 상한으로 주기 정리한다.
  CacheManager().startPeriodicGarbageCollection();

  // [새 버전 주기 확인 (D-P4 — 확인과 알림까지만)]
  // 6시간마다 GitHub 릴리스를 확인해 로그로 남긴다. **자동 설치는 하지 않는다** —
  // 장례가 진행 중인 화면을 마음대로 재시작할 수 없다. 실제 설치는
  // ① 현장의 환경 설정(버전 확인 팝업) ② 포털의 원격 지시(UpdateNow) 로만 한다.
  // 사이니지 화면에는 아무것도 띄우지 않는다.
  // 브라우저판은 GitHub 릴리스가 아니라 포털의 판을 따르므로 여기서 묻지 않는다.
  if (!kIsWeb) {
    Timer.periodic(const Duration(hours: 6), (_) async {
      final r = await UpdateService.check();
      if (!r.failed && r.hasUpdate) {
        debugPrint('[Update] 새 버전 있음: ${r.currentVersion} → ${r.latestVersion} '
            '(설치는 환경 설정 또는 포털 원격 지시로)');
      }
    });
  }

  // 실제 앱 위젯 트리를 실행합니다.
  runApp(const FuneralPlayerApp());
}

/// 로그를 stdout 이 아니라 stderr 로 내보낸다.
///
/// systemd 아래에서는 stdout 이 터미널이 아니라 버퍼에 갇혀 **journal 에 한 줄도
/// 안 남는다.** 현장에서 화면만 까맣고 로그가 없으면 짚을 자리가 없다.
/// 같은 자리에서 embedder 가 stderr 로 쓴 GL 오류는 그대로 남았다.
void _logToStderr() {
  if (kIsWeb) return;
  debugPrint = (String? message, {int? wrapWidth}) {
    if (message == null) return;
    try {
      io.stderr.writeln(message);
    } catch (_) {
      // 로그를 못 쓴다고 화면이 멈추면 안 된다.
    }
  };
}

/// [앱 루트 위젯]
/// 앱의 전체 테마와 제목, 그리고 첫 화면을 설정합니다.
class FuneralPlayerApp extends StatelessWidget {
  const FuneralPlayerApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'JSINI', // 안드로이드 '최근 앱' 목록에 뜨는 이름
      debugShowCheckedModeBanner: false, // 오른쪽 상단 디버그 띠를 숨깁니다.
      theme: ThemeData(
        fontFamily: 'NanumGothic', // 번들 한글 폰트 (Linux 두부 현상 방지)
        brightness: Brightness.dark, // 어두운 테마 사용
        scaffoldBackgroundColor: Colors.black, // 기본 배경색은 검정
        primaryColor: const Color(0xFFC0A060), // 금색 포인트 컬러
      ),
      // 마우스 포인터는 움직일 때만 보이고 멈추면 사라집니다. (사이니지 요건)
      builder: (context, child) {
        final content = AutoHideCursor(child: child ?? const SizedBox.shrink());
        return kIsWeb ? WebFullscreenHint(child: content) : content;
      },
      // 앱의 실제 관문 역할을 하는 MainRouter를 홈 화면으로 설정합니다.
      home: const MainRouter(),
    );
  }
}

/// [메인 라우터 위젯]
/// 저장된 설정값 유무에 따라 '설정 화면'을 보여줄지, '플레이어 화면'을 보여줄지 결정합니다.
class MainRouter extends StatefulWidget {
  const MainRouter({super.key});
  @override
  State<MainRouter> createState() => _MainRouterState();
}

class _MainRouterState extends State<MainRouter> {
  String? serverBaseUrl;
  String? deviceCode;
  String? ipAddress;
  String? macAddress;
  String? publicIpAddress;
  String? displayOrientation;
  int displayRotationTurns = 0; // [추가] 화면 회전 상태 수치 (0: 0도, 1: 90도, 2: 180도, 3: 270도)
  bool isConfigured = false; // 설정 완료 여부 플래그
  bool isLoading = true;     // 데이터 로딩 중 여부 플래그

  /// 위젯이 처음 생성될 때 실행되는 초기화 함수입니다.
  @override
  void initState() {
    super.initState();
    // 저장된 설정 정보를 불러옵니다.
    _loadConfiguration();
  }

  /// 기기 로컬 저장소(SharedPreferences)에서 설정 정보를 읽어오는 함수입니다.
  Future<void> _loadConfiguration() async {
    debugPrint('[MainRouter] _loadConfiguration() 호출됨 - 로컬 SharedPreferences 스캔 시작');
    final prefs = await SharedPreferences.getInstance();
    var savedMac = prefs.getString('macAddress') ?? '';
    if (!DeviceMacService.isValidMac(savedMac)) {
      final resolved = await DeviceMacService.resolve();
      if (resolved.isValid) {
        savedMac = resolved.value;
        await prefs.setString('macAddress', savedMac);
      }
    }
    // 브라우저판은 주소로 장비를 정할 수 있다 — 키오스크 바로가기에 `?device=코드` 를 박아 두면
    // 현장에서 설정 화면을 거치지 않는다. `&rotate=0~3` 은 화면 회전(90° 단위).
    if (kIsWeb) {
      final q = Uri.base.queryParameters;
      final code = (q['device'] ?? '').trim();
      if (code.isNotEmpty) {
        await prefs.setString('deviceCode', code);
        if ((prefs.getString('serverBaseUrl') ?? '').isEmpty) {
          await prefs.setString('serverBaseUrl', defaultServerBaseUrl);
        }
      }
      final rotate = int.tryParse(q['rotate'] ?? '');
      if (rotate != null && rotate >= 0 && rotate <= 3) {
        await prefs.setInt('displayRotationTurns', rotate);
        await prefs.setString('displayOrientation', rotate.isOdd ? 'PORTRAIT' : 'LANDSCAPE');
      }
    }
    if (!mounted) return;
    
    setState(() {
      // 저장된 값이 없으면 기본값을 사용하거나 빈 값을 할당합니다.
      serverBaseUrl = prefs.getString('serverBaseUrl') ?? defaultServerBaseUrl;
      deviceCode = prefs.getString('deviceCode');
      ipAddress = prefs.getString('ipAddress') ?? '';
      macAddress = savedMac;
      publicIpAddress = prefs.getString('publicIpAddress') ?? '';
      displayOrientation = prefs.getString('displayOrientation') ?? 'LANDSCAPE';
      
      // 로컬 회전 각도 로드 (없을 경우 displayOrientation이 PORTRAIT이면 1로 하위 호환 매핑)
      displayRotationTurns = prefs.getInt('displayRotationTurns') ?? (displayOrientation == 'PORTRAIT' ? 1 : 0);
      
      // 장비 코드가 로컬에 존재하면 이미 설정된 것으로 간주합니다.
      isConfigured = deviceCode != null && deviceCode!.isNotEmpty;
      isLoading = false; // 로딩 완료
    });
    debugPrint('[MainRouter] _loadConfiguration() 완료: isConfigured=$isConfigured, code=$deviceCode, displayOrientation=$displayOrientation, displayRotationTurns=$displayRotationTurns');
  }

  /// 사용자가 입력한 새로운 설정 정보를 로컬 저장소에 저장하는 함수입니다.
  Future<void> _saveConfiguration(String server, String code, String ip, String mac, String publicIp, int rotationTurns) async {
    debugPrint('[MainRouter] _saveConfiguration() 저장 진입: code=$code, rotationTurns=$rotationTurns');
    
    // 기존 장비코드가 존재하고, 새로 입력한 장비코드와 다를 경우 백엔드에 즉시 OFFLINE 처리 요청
    final oldCode = deviceCode;
    if (oldCode != null && oldCode.isNotEmpty && oldCode != code) {
      debugPrint('[MainRouter] 장비코드 변경 감지: $oldCode -> $code. 기존 장비 오프라인 전환 요청 전송.');
      try {
        final cleanServer = server.endsWith('/') ? server.substring(0, server.length - 1) : server;
        final url = Uri.parse('$cleanServer/api/funeral/building/device/status/$oldCode?status=OFFLINE');
        await http.put(url).timeout(const Duration(seconds: 3));
        debugPrint('[MainRouter] 기존 장비($oldCode) OFFLINE 처리 완료');
      } catch (e) {
        debugPrint('[MainRouter] 기존 장비 오프라인 처리 통신 실패: $e');
      }
    }

    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('serverBaseUrl', server);
    await prefs.setString('deviceCode', code);
    await prefs.setString('ipAddress', ip);
    await prefs.setString('macAddress', mac);
    await prefs.setString('publicIpAddress', publicIp);
    
    // 화면 회전 상태를 저장하고 이에 맞추어 displayOrientation 문자열 매핑 저장
    await prefs.setInt('displayRotationTurns', rotationTurns);
    final String mappedOrientation = (rotationTurns % 2 == 1) ? 'PORTRAIT' : 'LANDSCAPE';
    await prefs.setString('displayOrientation', mappedOrientation);
    debugPrint('[MainRouter] SharedPreferences 쓰기 완료: displayOrientation=$mappedOrientation, displayRotationTurns=$rotationTurns');

    setState(() {
      serverBaseUrl = server;
      deviceCode = code;
      ipAddress = ip;
      macAddress = mac;
      publicIpAddress = publicIp;
      displayRotationTurns = rotationTurns;
      displayOrientation = mappedOrientation;
      isConfigured = true; // 저장 완료 시 설정 상태를 true로 변경하여 화면을 전환시킵니다.
    });
  }

  /// 화면의 모습을 그리는 함수입니다. 상태가 바뀔 때마다 다시 호출됩니다.
  @override
  Widget build(BuildContext context) {
    debugPrint('[MainRouter] build() 진입: isLoading=$isLoading, isConfigured=$isConfigured, displayOrientation=$displayOrientation, displayRotationTurns=$displayRotationTurns');
    
    // 아직 로딩 중이라면 로딩 바만 중앙에 띄웁니다.
    if (isLoading) {
      return const Scaffold(body: Center(child: CircularProgressIndicator(color: Color(0xFFC0A060))));
    }

    // 설정이 안 되어 있다면 '환경 설정' 화면을 반환합니다.
    if (!isConfigured) {
      debugPrint('[MainRouter] SettingsScreen 생성 및 전달: '
            'initialOrientation=${displayOrientation ?? 'LANDSCAPE'}, '
            'initialRotationTurns=$displayRotationTurns');
      return SettingsScreen(
        initialServer: serverBaseUrl ?? defaultServerBaseUrl,
        initialCode: deviceCode ?? '',
        initialIp: ipAddress ?? '',
        initialMac: macAddress ?? '',
        initialPublicIp: publicIpAddress ?? '',
        initialOrientation: displayOrientation ?? 'LANDSCAPE',
        initialRotationTurns: displayRotationTurns, // 회전 초기값 제공
        onSave: _saveConfiguration, // 저장을 누르면 실행될 동작을 전달합니다.
        onCancel: (deviceCode != null && deviceCode!.isNotEmpty) 
            ? () => setState(() => isConfigured = true) 
            : null, // 이전에 설정된 이력이 있는 경우에만 취소 버튼 활성화
      );
    }

    // 설정이 완료되었다면 '장비 디스패처'를 반환하여 실제 콘텐츠 화면을 띄웁니다.
    debugPrint('[MainRouter] DeviceDispatcher로 분기합니다. (코드: $deviceCode)');
    return PlayerFontScope(
      child: DeviceDispatcher(
      serverBaseUrl: serverBaseUrl!,
      deviceCode: deviceCode!,
      ipAddress: ipAddress ?? '',
      macAddress: macAddress ?? '',
      publicIpAddress: publicIpAddress ?? '',
      onOpenSettings: () async {
        // 플레이어 구동 중에 설정을 다시 열고 싶을 때 이 함수가 실행됩니다.
        debugPrint('[MainRouter] 설정 변경 요청 수신 -> 로컬 영속 캐시 동기화 리로드');
        final prefs = await SharedPreferences.getInstance();
        final server = prefs.getString('serverBaseUrl');
        final code = prefs.getString('deviceCode');
        final ip = prefs.getString('ipAddress');
        final mac = prefs.getString('macAddress');
        final publicIp = prefs.getString('publicIpAddress');
        final orientation = prefs.getString('displayOrientation') ?? 'LANDSCAPE';
        final rotation = prefs.getInt('displayRotationTurns') ?? (orientation == 'PORTRAIT' ? 1 : 0);

        debugPrint('[MainRouter] 동기화 완료 후 설정 화면 오픈: '
              'orientation=$orientation, rotation=$rotation');

        setState(() {
          serverBaseUrl = server;
          deviceCode = code;
          ipAddress = ip;
          macAddress = mac;
          publicIpAddress = publicIp;
          displayOrientation = orientation;
          displayRotationTurns = rotation;
          isConfigured = false;
        });
      },
      ),
    );
  }
}
