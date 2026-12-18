import 'dart:io';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:funeralv2_player/services/display/window_mode_service.dart';

class _FakeWindowManager {
  static const MethodChannel _windowChannel = MethodChannel('window_manager');
  static const MethodChannel _screenChannel = MethodChannel('screen_retriever');

  final List<MethodCall> calls = [];
  bool fullScreen = false;
  bool maximized = false;
  bool minimized = false;
  bool resizable = true;
  bool alwaysOnTop = false;
  String titleBarStyle = 'normal';
  Rect bounds = const Rect.fromLTWH(0, 0, 1280, 720);

  void install() {
    final messenger = TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
    messenger.setMockMethodCallHandler(_windowChannel, (call) async {
      calls.add(call);
      final args = call.arguments as Map<dynamic, dynamic>?;
      switch (call.method) {
        case 'ensureInitialized':
        case 'waitUntilReadyToShow':
        case 'show':
        case 'focus':
        case 'setBackgroundColor':
        case 'setSkipTaskbar':
          return true;
        case 'isFullScreen':
          return fullScreen;
        case 'setFullScreen':
          fullScreen = args?['isFullScreen'] == true;
          // GTK 의 window-state-event 처럼 비동기로 완료 이벤트를 보낸다.
          Future.microtask(() {
            emitEvent(fullScreen ? 'enter-full-screen' : 'leave-full-screen');
          });
          return true;
        case 'isMaximized':
          return maximized;
        case 'unmaximize':
          maximized = false;
          return true;
        case 'isMinimized':
          return minimized;
        case 'restore':
          minimized = false;
          return true;
        case 'setTitleBarStyle':
          titleBarStyle = args?['titleBarStyle'] as String? ?? titleBarStyle;
          return true;
        case 'setResizable':
          resizable = args?['isResizable'] == true;
          return true;
        case 'setAlwaysOnTop':
          alwaysOnTop = args?['isAlwaysOnTop'] == true;
          return true;
        case 'getBounds':
          return {
            'x': bounds.left,
            'y': bounds.top,
            'width': bounds.width,
            'height': bounds.height,
          };
        case 'setBounds':
          bounds = Rect.fromLTWH(
            (args?['x'] as num?)?.toDouble() ?? bounds.left,
            (args?['y'] as num?)?.toDouble() ?? bounds.top,
            (args?['width'] as num?)?.toDouble() ?? bounds.width,
            (args?['height'] as num?)?.toDouble() ?? bounds.height,
          );
          return true;
        default:
          return true;
      }
    });

    messenger.setMockMethodCallHandler(_screenChannel, (call) async {
      final display = {
        'id': 0.0,
        'name': 'HDMI-1',
        'size': {'width': 1920.0, 'height': 1080.0},
        'visibleSize': {'width': 1920.0, 'height': 1080.0},
        'visiblePosition': {'x': 0.0, 'y': 0.0},
        'scaleFactor': 1.0,
      };
      switch (call.method) {
        case 'getPrimaryDisplay':
          return display;
        case 'getAllDisplays':
          return {'displays': [display]};
        case 'getCursorScreenPoint':
          return {'x': 100.0, 'y': 100.0};
        default:
          return null;
      }
    });
  }

  void uninstall() {
    final messenger = TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
    messenger.setMockMethodCallHandler(_windowChannel, null);
    messenger.setMockMethodCallHandler(_screenChannel, null);
  }

  void emitEvent(String eventName) {
    final messenger = TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
    final data = const StandardMethodCodec().encodeMethodCall(
      MethodCall('onEvent', {'eventName': eventName}),
    );
    messenger.handlePlatformMessage('window_manager', data, (_) {});
  }
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  late _FakeWindowManager fake;

  setUp(() {
    SharedPreferences.setMockInitialValues({});
    WindowModeService.instance.resetForTest();
    fake = _FakeWindowManager()..install();
  });

  tearDown(() {
    WindowModeService.instance.resetForTest();
    fake.uninstall();
  });

  test('Windows 와 Linux(Ubuntu) 에서 「창조절과이동」·「항상위표시」를 모두 지원한다', () {
    final expected = Platform.isWindows || Platform.isLinux;
    expect(WindowModeService.isSupported, expected);
    expect(WindowModeService.isAlwaysOnTopSupported, expected);
  });

  test('기동 시 창조절과이동이 켜져 있으면 일반 창으로 띄우고 저장된 위치·크기를 복원한다', () async {
    SharedPreferences.setMockInitialValues({
      WindowModeService.prefsKey: true,
      WindowModeService.alwaysOnTopKey: false,
      'windowFreeBounds': '120.0,80.0,960.0,540.0',
      'serverBaseUrl': 'https://portal.jsini.co.kr',
    });

    await WindowModeService.instance.applyOnStartup();
    await Future<void>.delayed(const Duration(milliseconds: 250));

    expect(fake.fullScreen, isFalse);
    expect(fake.titleBarStyle, 'normal');
    expect(fake.resizable, isTrue);
    expect(fake.alwaysOnTop, isFalse);
    expect(fake.bounds, const Rect.fromLTWH(120, 80, 960, 540));
  });

  test('기동 시 창조절과이동이 꺼져 있고 운영 서버면 제목줄을 숨기고 전체화면으로 띄운다', () async {
    SharedPreferences.setMockInitialValues({
      WindowModeService.prefsKey: false,
      WindowModeService.alwaysOnTopKey: true,
      'serverBaseUrl': 'https://portal.jsini.co.kr',
    });

    await WindowModeService.instance.applyOnStartup();
    await Future<void>.delayed(const Duration(milliseconds: 250));

    expect(fake.fullScreen, isTrue);
    expect(fake.titleBarStyle, 'hidden');
    expect(fake.alwaysOnTop, isTrue);
  });

  test('전체화면에서 창조절과이동을 켜면 전체화면을 풀고 제목줄·크기 조절·저장 위치를 적용한다', () async {
    SharedPreferences.setMockInitialValues({
      WindowModeService.prefsKey: false,
      WindowModeService.alwaysOnTopKey: true,
      'windowFreeBounds': '60.0,40.0,1024.0,600.0',
      'serverBaseUrl': 'https://portal.jsini.co.kr',
    });
    fake.fullScreen = true;
    fake.titleBarStyle = 'hidden';
    fake.resizable = false;

    await WindowModeService.instance.setFreeMove(true);

    expect(fake.fullScreen, isFalse);
    expect(fake.titleBarStyle, 'normal');
    expect(fake.resizable, isTrue);
    expect(fake.alwaysOnTop, isTrue);
    expect(fake.bounds, const Rect.fromLTWH(60, 40, 1024, 600));

    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getBool(WindowModeService.prefsKey), isTrue);
  });

  test('창조절과이동을 끄면 현재 창 위치·크기를 먼저 저장하고 전체화면 고정 창으로 전환한다', () async {
    SharedPreferences.setMockInitialValues({
      WindowModeService.prefsKey: true,
      WindowModeService.alwaysOnTopKey: true,
      'serverBaseUrl': 'https://portal.jsini.co.kr',
    });
    await WindowModeService.instance.applyOnStartup();
    fake.bounds = const Rect.fromLTWH(200, 150, 800, 450);

    await WindowModeService.instance.setFreeMove(false);

    expect(fake.fullScreen, isTrue);
    expect(fake.titleBarStyle, 'hidden');
    expect(fake.alwaysOnTop, isTrue);

    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getBool(WindowModeService.prefsKey), isFalse);
    expect(prefs.getString('windowFreeBounds'), '200.0,150.0,800.0,450.0');
  });

  test('Linux 의 연속 move·resize 이벤트는 디바운스 후 최종 위치·크기를 저장한다', () async {
    if (!Platform.isLinux) return;

    SharedPreferences.setMockInitialValues({
      WindowModeService.prefsKey: true,
      'serverBaseUrl': 'https://portal.jsini.co.kr',
    });
    await WindowModeService.instance.applyOnStartup();
    // 기동 안정화 유예가 끝난 뒤 사용자 조작이 들어온 상황을 재현한다.
    await Future<void>.delayed(const Duration(milliseconds: 450));

    fake.bounds = const Rect.fromLTWH(50, 50, 700, 400);
    fake.emitEvent('move');
    await Future<void>.delayed(const Duration(milliseconds: 100));

    fake.bounds = const Rect.fromLTWH(180, 90, 1100, 620);
    fake.emitEvent('resize');
    await Future<void>.delayed(const Duration(milliseconds: 450));

    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getString('windowFreeBounds'), '180.0,90.0,1100.0,620.0');
  });
}
