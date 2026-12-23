import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:funeralv2_player/pages/settings_screen.dart';
import 'package:funeralv2_player/services/display/screen_scale_service.dart';
import 'package:funeralv2_player/services/network/device_mac_service.dart';
import 'package:funeralv2_player/widgets/signage_viewport.dart';

const _probeKey = ValueKey('probe');
const _fillKey = ValueKey('fill');

Widget _settings({bool showScreenScaleSection = true, int rotationTurns = 0}) => MaterialApp(
      theme: ThemeData(brightness: Brightness.dark, scaffoldBackgroundColor: Colors.black),
      home: SettingsContent(
        formKey: GlobalKey<FormState>(),
        rotationTurns: rotationTurns,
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
        versionText: '1.0.15 (빌드 16) · Android Release',
        macSource: DeviceMacSource.androidId,
        onRotate: () {},
        onServerChanged: () {},
        onTestConnection: () {},
        onRecheckLinks: () {},
        onOpenUpdateDialog: () {},
        onSelectFont: (_) {},
        onToggleDebugOverlay: (_) {},
        onToggleWindowFreeMove: (_) {},
        showScreenScaleSection: showScreenScaleSection,
        onSave: () {},
      ),
    );

void main() {
  setUp(() {
    SharedPreferences.setMockInitialValues({});
    ScreenScaleService.enabled.value = false;
    ScreenScaleService.percent.value = ScreenScaleService.defaultPercent;
    ScreenScaleService.debugSupportedOverride = true;
  });
  tearDown(() => ScreenScaleService.debugSupportedOverride = null);

  test('저장값이 없으면 사용 안 함(자동 100%)으로 시작한다', () async {
    await ScreenScaleService.load();
    expect(ScreenScaleService.enabled.value, isFalse);
    expect(ScreenScaleService.percent.value, 100);
    expect(ScreenScaleService.effectiveScale, 1.0);
  });

  test('켜 둔 값은 다시 켜도 읽히고, 범위를 벗어난 값은 잘린다', () async {
    SharedPreferences.setMockInitialValues({
      ScreenScaleService.enabledKey: true,
      ScreenScaleService.percentKey: 900,
    });
    await ScreenScaleService.load();
    expect(ScreenScaleService.enabled.value, isTrue);
    expect(ScreenScaleService.percent.value, ScreenScaleService.maxPercent);
  });

  test('값을 바꾸면 곧바로 저장되고, 꺼 두면 값이 있어도 배율은 1.0 이다', () async {
    await ScreenScaleService.setPercent(90);
    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getInt(ScreenScaleService.percentKey), 90);
    expect(ScreenScaleService.effectiveScale, 1.0);

    await ScreenScaleService.setEnabled(true);
    expect(prefs.getBool(ScreenScaleService.enabledKey), isTrue);
    expect(ScreenScaleService.effectiveScale, closeTo(0.9, 1e-9));
  });

  test('안드로이드가 아니면 켜 두어도 배율을 걸지 않는다', () async {
    ScreenScaleService.debugSupportedOverride = false;
    await ScreenScaleService.setEnabled(true);
    await ScreenScaleService.setPercent(80);
    expect(ScreenScaleService.effectiveScale, 1.0);
  });

  testWidgets('켜고 값을 바꾸면 화면은 가득 찬 채 요소 크기만 바뀐다 — 상태는 그대로', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(const Directionality(
      textDirection: TextDirection.ltr,
      child: SignageViewport(
        isPortrait: false,
        child: Stack(children: [
          SizedBox.expand(key: _fillKey, child: _Counter()),
          Center(child: SizedBox(key: _probeKey, width: 200, height: 100)),
        ]),
      ),
    ));
    final state = tester.state(find.byType(_Counter));
    expect(tester.getRect(find.byKey(_probeKey)).size, const Size(200, 100));

    await ScreenScaleService.setPercent(80);
    await tester.pump();
    // 꺼져 있으면 값이 있어도 자동이다.
    expect(tester.getRect(find.byKey(_probeKey)).size, const Size(200, 100));

    await ScreenScaleService.setEnabled(true);
    await tester.pump();
    // 확대·축소가 아니다 — 화면은 끝까지 채우고(검은 테두리 없음) 요소만 작아진다.
    expect(tester.getRect(find.byKey(_fillKey)), const Rect.fromLTWH(0, 0, 1920, 1080));
    final small = tester.getRect(find.byKey(_probeKey));
    expect(small.width, closeTo(160, 0.01));
    expect(small.height, closeTo(80, 0.01));
    expect(small.center, const Offset(960, 540));

    await ScreenScaleService.setPercent(120);
    await tester.pump();
    expect(tester.getRect(find.byKey(_fillKey)), const Rect.fromLTWH(0, 0, 1920, 1080));
    final big = tester.getRect(find.byKey(_probeKey));
    expect(big.width, closeTo(240, 0.01));
    expect(big.height, closeTo(120, 0.01));

    // 켜고 끄는 동안 안쪽이 다시 만들어지면 재생 중 영상이 처음부터 다시 돈다.
    await ScreenScaleService.setEnabled(false);
    await tester.pump();
    expect(identical(tester.state(find.byType(_Counter)), state), isTrue);
    expect(tester.getRect(find.byKey(_probeKey)).size, const Size(200, 100));
  });

  testWidgets('환경설정 화면은 배율을 따르지 않는다 — 키운 값에 넘쳐 되돌릴 수 없게 되지 않는다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(_settings());
    final before = tester.getRect(find.text('화면 비율 조절'));
    await ScreenScaleService.setEnabled(true);
    await ScreenScaleService.setPercent(ScreenScaleService.maxPercent);
    await tester.pump();
    expect(tester.getRect(find.text('화면 비율 조절')).size, before.size);
    expect(tester.takeException(), isNull);
  });

  testWidgets('환경설정: 기본은 체크 해제이고 막대가 없다. 켜면 막대가 나와 값이 바뀐다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(_settings());
    expect(find.text('화면 비율 조절'), findsOneWidget);
    expect(find.byKey(const ValueKey('screen_scale_slider')), findsNothing);

    await tester.tap(find.text('화면 비율 조절'));
    await tester.pump();
    expect(ScreenScaleService.enabled.value, isTrue);
    expect(find.byKey(const ValueKey('screen_scale_slider')), findsOneWidget);

    await tester.tap(find.byTooltip('작게'));
    await tester.pump();
    expect(ScreenScaleService.percent.value, 99);

    await tester.tap(find.byTooltip('크게'));
    await tester.tap(find.byTooltip('크게'));
    await tester.pump();
    expect(ScreenScaleService.percent.value, 101);

    await tester.tap(find.text('100%').last);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 100);
  });

  testWidgets('범위는 30~500% 이고 끝값에서도 배율이 그대로 먹는다', (tester) async {
    expect(ScreenScaleService.minPercent, 30);
    expect(ScreenScaleService.maxPercent, 500);
    await ScreenScaleService.setEnabled(true);
    await ScreenScaleService.setPercent(500);
    expect(ScreenScaleService.effectiveScale, closeTo(5.0, 1e-9));
    await ScreenScaleService.setPercent(30);
    expect(ScreenScaleService.effectiveScale, closeTo(0.3, 1e-9));
    await ScreenScaleService.setPercent(10);
    expect(ScreenScaleService.percent.value, 30);
    await ScreenScaleService.setPercent(999);
    expect(ScreenScaleService.percent.value, 500);
  });

  testWidgets('환경설정: 막대 옆 입력칸으로 값을 치면 확인할 때 범위로 잘라 저장한다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    await ScreenScaleService.setEnabled(true);

    await tester.pumpWidget(_settings());
    final input = find.byKey(const ValueKey('screen_scale_input'));
    expect(input, findsOneWidget);
    expect(tester.widget<TextField>(input).controller!.text, '100');

    // 치는 동안에는 반영하지 않는다.
    await tester.enterText(input, '3');
    await tester.pump();
    expect(ScreenScaleService.percent.value, 100);

    await tester.enterText(input, '350');
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 350);
    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getInt(ScreenScaleService.percentKey), 350);

    await tester.enterText(input, '5');
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 30);
    expect(tester.widget<TextField>(input).controller!.text, '30');

    // 숫자가 아닌 글자는 들어가지 않고, 세 자리를 넘지 않는다.
    await tester.enterText(input, '9999');
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 500);

    // 막대·단추로 바꾼 값은 칸에도 옮겨진다.
    FocusManager.instance.primaryFocus?.unfocus();
    await tester.pump();
    await tester.tap(find.byTooltip('작게'));
    await tester.pump();
    expect(ScreenScaleService.percent.value, 499);
    expect(tester.widget<TextField>(input).controller!.text, '499');
  });

  testWidgets('리모컨: 막대에서 좌·우는 값을 바꾼다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    await ScreenScaleService.setEnabled(true);

    await tester.pumpWidget(_settings());
    final slider = find.byKey(const ValueKey('screen_scale_slider'));
    final sliderEl = slider.evaluate().single;
    final node = tester.binding.focusManager.rootScope.descendants.firstWhere((n) {
      var inside = false;
      n.context?.visitAncestorElements((e) => !(inside = identical(e, sliderEl)));
      return inside;
    });
    node.requestFocus();
    await tester.pump();

    await tester.sendKeyEvent(LogicalKeyboardKey.arrowLeft);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 99);

    await tester.sendKeyEvent(LogicalKeyboardKey.arrowRight);
    await tester.pump();
    await tester.sendKeyEvent(LogicalKeyboardKey.arrowRight);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 101);

    // 위·아래는 값을 건드리지 않는다(다음 칸으로 넘어가는 키).
    await tester.sendKeyEvent(LogicalKeyboardKey.arrowUp);
    await tester.pump();
    expect(ScreenScaleService.percent.value, 101);
  });

  testWidgets('세로 회전·작은 창에서도 막대를 편 칸이 넘치지 않는다', (tester) async {
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    await ScreenScaleService.setEnabled(true);
    for (final size in const [Size(1920, 1080), Size(1280, 720), Size(1024, 768)]) {
      tester.view.physicalSize = size;
      for (final turns in const [0, 1]) {
        await tester.pumpWidget(_settings(rotationTurns: turns));
        await tester.pump();
        expect(tester.takeException(), isNull, reason: '$size turns=$turns');
        expect(find.byKey(const ValueKey('screen_scale_slider')), findsOneWidget);
      }
    }
  });

  testWidgets('안드로이드가 아닌 곳의 환경설정에는 칸이 없다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    await tester.pumpWidget(_settings(showScreenScaleSection: false));
    expect(find.text('화면 비율 조절'), findsNothing);
  });
}

class _Counter extends StatefulWidget {
  const _Counter();
  @override
  State<_Counter> createState() => _CounterState();
}

class _CounterState extends State<_Counter> {
  @override
  Widget build(BuildContext context) => const SizedBox.expand();
}
