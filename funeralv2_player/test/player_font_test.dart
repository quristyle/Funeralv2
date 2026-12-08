import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:funeralv2_player/services/display/player_font_service.dart';

void main() {
  test('저장값이 없거나 모르는 값이면 「시스템」이다', () {
    expect(PlayerFont.fromKey(null), PlayerFont.system);
    expect(PlayerFont.fromKey('unknown'), PlayerFont.system);
    expect(PlayerFont.fromKey('myeongjo2'), PlayerFont.myeongjo2);
  });

  test('이미 기기에 저장된 값은 명조3 이 더해진 뒤에도 그대로 읽힌다', () {
    expect(PlayerFont.fromKey('system'), PlayerFont.system);
    expect(PlayerFont.fromKey('myeongjo1'), PlayerFont.myeongjo1);
    expect(PlayerFont.fromKey('myeongjo2'), PlayerFont.myeongjo2);
    expect(PlayerFont.fromKey('myeongjo3'), PlayerFont.myeongjo3);
    expect(PlayerFont.myeongjo3.label, '명조3');
    expect(PlayerFont.myeongjo3.family, 'ChosunGulgeunMyeongjo');
  });

  test('pubspec 에 등록된 family 와 글꼴 파일이 선택지와 맞다', () {
    final pubspec = File('pubspec.yaml').readAsStringSync();
    const files = {
      'ChosunMyeongjo': 'assets/fonts/chosun_nm.ttf',
      'ChosunShinMyeongjo': 'assets/fonts/chosun_sm.ttf',
      'ChosunGulgeunMyeongjo': 'assets/fonts/chosun_km.ttf',
    };
    for (final font in PlayerFont.values.where((f) => f.family != null)) {
      expect(pubspec, contains('family: ${font.family}'), reason: font.label);
      final path = files[font.family];
      expect(path, isNotNull, reason: font.label);
      expect(pubspec, contains('asset: $path'), reason: font.label);
      expect(File(path!).existsSync(), isTrue, reason: path);
    }
  });

  testWidgets('글꼴 단추 넷이 좁은 화면에서도 한 줄에 넘치지 않는다', (tester) async {
    tester.view.physicalSize = const Size(360, 640);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    // 설정 카드의 여백(바깥 16 + 안쪽 20)을 뺀 폭에 같은 모양으로 세운다.
    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 36),
          child: Row(children: [
            for (final font in PlayerFont.values) ...[
              if (font != PlayerFont.values.first) const SizedBox(width: 8),
              Expanded(
                child: OutlinedButton(
                  style: OutlinedButton.styleFrom(
                    minimumSize: const Size(0, 44),
                    padding: const EdgeInsets.symmetric(horizontal: 4),
                  ),
                  onPressed: () {},
                  child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text(font.label, maxLines: 1),
                  ),
                ),
              ),
            ],
          ]),
        ),
      ),
    ));
    expect(tester.takeException(), isNull);
    for (final font in PlayerFont.values) {
      expect(find.text(font.label), findsOneWidget);
    }
  });

  testWidgets('글꼴을 바꾸면 표출 화면에 바로 걸리고 화면 상태는 유지된다', (tester) async {
    SharedPreferences.setMockInitialValues({});
    PlayerFontService.current.value = PlayerFont.system;

    await tester.pumpWidget(const MaterialApp(
      home: PlayerFontScope(child: Scaffold(body: _Counter())),
    ));
    await tester.tap(find.byType(_Counter));
    await tester.pump();
    expect(find.text('1'), findsOneWidget);

    await PlayerFontService.save(PlayerFont.myeongjo1);
    // Material 이 문체를 짧게 애니메이션으로 바꾸므로 끝날 때까지 돌린다.
    await tester.pumpAndSettle();

    // 상태가 새로 만들어졌다면 0 으로 돌아갔을 것이다.
    final text = tester.widget<RichText>(find.descendant(of: find.byType(_Counter), matching: find.byType(RichText)));
    expect(text.text.toPlainText(), '1');
    expect(text.text.style?.fontFamily, 'ChosunMyeongjo');
    expect(text.text.style?.fontFamilyFallback, [PlayerFontService.fallbackFamily]);

    final prefs = await SharedPreferences.getInstance();
    expect(prefs.getString(PlayerFontService.prefsKey), 'myeongjo1');
  });
}

class _Counter extends StatefulWidget {
  const _Counter();
  @override
  State<_Counter> createState() => _CounterState();
}

class _CounterState extends State<_Counter> {
  int n = 0;
  @override
  Widget build(BuildContext context) =>
      GestureDetector(onTap: () => setState(() => n++), child: Text('$n'));
}
