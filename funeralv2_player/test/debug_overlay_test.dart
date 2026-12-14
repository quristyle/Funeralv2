import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:funeralv2_player/models/device_models.dart';
import 'package:funeralv2_player/pages/player_shell.dart';
import 'package:funeralv2_player/pages/settings_screen.dart';
import 'package:funeralv2_player/services/display/debug_overlay_service.dart';
import 'package:funeralv2_player/services/network/device_mac_service.dart';
import 'package:funeralv2_player/services/player/media_player_service.dart';

DeviceDto _makeDevice({String code = 'JSI-06-0006'}) {
  return DeviceDto(
    id: '42e6f1e3-933c-4ecb-b626-9dd800da7b29',
    code: code,
    name: 'js1 영정',
    isVideoEnabled: false,
    isMusicEnabled: false,
    isMuted: true,
    isBackgroundImageEnabled: false,
    backgroundOrientation: '',
    musicVolume: 0,
    isMemorialPhotoEnabled: false,
    isDeceasedNameVisible: true,
    isFamilyContactVisible: false,
    isMemorialPhotoKeepAspectRatio: true,
    displayOrientation: 'LANDSCAPE',
    portraitOrientation: 'HORIZONTAL',
    videoOrientation: 'HORIZONTAL',
    deviceType: 'FUNERAL_PORTRAIT',
    photoVerticalAlignment: 'TOP',
    photoHorizontalAlignment: 'CENTER',
    memorialPhotoEffect: 'FADE',
    contentIntervalSec: 10,
    displayPaddingTop: 0,
    displayPaddingLeft: 0,
    displayPaddingRight: 0,
    displayPaddingBottom: 0,
    memorialPaddingTop: 0,
    memorialPaddingLeft: 0,
    memorialPaddingRight: 0,
    memorialPaddingBottom: 0,
  );
}

Finder get _debugText => find.textContaining('DEBUG:');

void main() {
  setUp(() {
    SharedPreferences.setMockInitialValues({});
    DebugOverlayService.enabled.value = false;
  });

  test('저장값이 없으면 꺼진 상태로 시작한다', () async {
    await DebugOverlayService.load();
    expect(DebugOverlayService.enabled.value, isFalse);
  });

  test('켜 둔 기기는 다시 켜도 켜진 상태로 읽힌다', () async {
    SharedPreferences.setMockInitialValues({DebugOverlayService.prefsKey: true});
    await DebugOverlayService.load();
    expect(DebugOverlayService.enabled.value, isTrue);
  });

  test('바꾸면 곧바로 저장된다', () async {
    await DebugOverlayService.save(true);
    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getBool(DebugOverlayService.prefsKey), isTrue);

    await DebugOverlayService.save(false);
    expect(prefs.getBool(DebugOverlayService.prefsKey), isFalse);
  });

  testWidgets('꺼져 있으면 표출 화면에 debug 글자가 없고, 켜면 다시 띄우지 않아도 나타난다',
      (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(MaterialApp(
      home: PlayerShell(
        device: _makeDevice(),
        playerService: MediaPlayerService(),
        onOpenSettings: () {},
        child: const SizedBox.shrink(),
      ),
    ));

    expect(_debugText, findsNothing);

    await DebugOverlayService.save(true);
    await tester.pump();

    expect(_debugText, findsOneWidget);

    // 어느 장비의 화면인지 현장에서 바로 읽히도록 장비코드가 들어간다.
    final text = tester.widget<Text>(_debugText);
    expect(text.data, contains('JSI-06-0006'));
    expect(text.style?.fontSize, greaterThanOrEqualTo(20));

    await DebugOverlayService.save(false);
    await tester.pump();
    expect(_debugText, findsNothing);
  });

  testWidgets('표출 화면의 debug 글자도 창 크기를 따라 같은 비율로 커지고 작아진다',
      (tester) async {
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    await DebugOverlayService.save(true);

    Future<Size> debugSizeAt(Size window) async {
      tester.view.physicalSize = window;
      await tester.pumpWidget(MaterialApp(
        home: PlayerShell(
          device: _makeDevice(),
          playerService: MediaPlayerService(),
          onOpenSettings: () {},
          child: const SizedBox.shrink(),
        ),
      ));
      await tester.pump();
      // getSize 는 FittedBox 변환 전 크기라 화면에 실제로 그려진 크기를 잰다.
      return tester.getRect(_debugText).size;
    }

    final full = await debugSizeAt(const Size(1920, 1080));
    final half = await debugSizeAt(const Size(960, 540));
    final big = await debugSizeAt(const Size(3840, 2160));

    expect(half.height, moreOrLessEquals(full.height / 2, epsilon: 0.5));
    expect(half.width, moreOrLessEquals(full.width / 2, epsilon: 1));
    expect(big.height, moreOrLessEquals(full.height * 2, epsilon: 1));
  });

  testWidgets('환경설정의 체크 하나가 설정 화면의 debug 글자까지 가른다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    bool? toggled;
    await tester.pumpWidget(MaterialApp(
      theme: ThemeData(brightness: Brightness.dark, scaffoldBackgroundColor: Colors.black),
      home: SettingsContent(
        formKey: GlobalKey<FormState>(),
        rotationTurns: 0,
        serverController: TextEditingController(text: 'https://portal.jsini.co.kr'),
        codeController: TextEditingController(text: 'JSI-06-0006'),
        deviceTokenController: TextEditingController(),
        ipController: TextEditingController(text: '192.168.0.2'),
        macController: TextEditingController(text: 'AA:BB:CC:DD:EE:FF'),
        publicIpController: TextEditingController(text: '1.2.3.4'),
        connectionStatus: 'SUCCESS',
        statusMessage: '서버 연결 정상',
        showWindowModeSection: false,
        windowFreeMove: false,
        applyingWindowMode: false,
        versionText: '1.0.4 (빌드 5) · Linux Release',
        macSource: DeviceMacSource.androidId,
        onRotate: () {},
        onServerChanged: () {},
        onTestConnection: () {},
        onRecheckLinks: () {},
        onOpenUpdateDialog: () {},
        onSelectFont: (_) {},
        onToggleDebugOverlay: (v) => toggled = v,
        onToggleWindowFreeMove: (_) {},
        onSave: () {},
      ),
    ));

    expect(find.text('debug 표시'), findsOneWidget);
    expect(_debugText, findsNothing);

    await tester.tap(find.text('debug 표시'));
    expect(toggled, isTrue);

    await DebugOverlayService.save(true);
    await tester.pump();
    expect(_debugText, findsOneWidget);
  });
}
