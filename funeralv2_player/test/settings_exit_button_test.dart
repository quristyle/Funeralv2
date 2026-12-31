import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:funeralv2_player/pages/settings_screen.dart';
import 'package:funeralv2_player/services/network/device_mac_service.dart';

const _exitKey = ValueKey('settings_exit');

Widget _settings({VoidCallback? onExit, int rotationTurns = 0}) => MaterialApp(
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
        versionText: '1.0.15 (빌드 16) · Linux Release',
        macSource: DeviceMacSource.androidId,
        onRotate: () {},
        onServerChanged: () {},
        onTestConnection: () {},
        onRecheckLinks: () {},
        onOpenUpdateDialog: () {},
        onSelectFont: (_) {},
        onToggleDebugOverlay: (_) {},
        onToggleWindowFreeMove: (_) {},
        onExit: onExit,
        onSave: () {},
      ),
    );

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  for (final turns in [0, 1]) {
    testWidgets('종료 단추가 상단에 서고 누르면 onExit 를 부른다 (회전 $turns)', (tester) async {
      var pressed = 0;
      await tester.pumpWidget(_settings(onExit: () => pressed++, rotationTurns: turns));
      await tester.pump();
      expect(find.byKey(_exitKey), findsOneWidget);
      expect(find.byTooltip('프로그램 종료'), findsOneWidget);
      await tester.tap(find.byKey(_exitKey));
      expect(pressed, 1);
    });
  }

  testWidgets('onExit 가 없으면(브라우저판) 종료 단추를 그리지 않는다', (tester) async {
    await tester.pumpWidget(_settings());
    await tester.pump();
    expect(find.byKey(_exitKey), findsNothing);
  });
}
