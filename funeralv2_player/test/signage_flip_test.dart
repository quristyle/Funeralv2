import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:funeralv2_player/models/device_models.dart';
import 'package:funeralv2_player/widgets/signage_flip.dart';

/// [회전·반전 합성 시험]
///
/// 합성 순서가 「회전 먼저, 뒤집기 나중」인지를 표식 위치로 가른다.
/// 순서가 뒤집히면 포털의 웹 미리보기와 현장 화면이 서로 다른 그림을 낸다.
const Key _markerKey = Key('marker');

Future<void> _pumpBox(
  WidgetTester tester, {
  required int quarterTurns,
  required bool flipHorizontal,
  required bool flipVertical,
}) {
  return tester.pumpWidget(
    Directionality(
      textDirection: TextDirection.ltr,
      child: Align(
        alignment: Alignment.topLeft,
        child: SizedBox(
          width: 200,
          height: 200,
          child: rotatedWithFlip(
            quarterTurns: quarterTurns,
            flipHorizontal: flipHorizontal,
            flipVertical: flipVertical,
            // 좌상단 모서리에만 표식을 두어 어느 모서리로 옮겨갔는지 본다.
            child: const Stack(
              children: [
                Positioned(
                  left: 0,
                  top: 0,
                  width: 20,
                  height: 20,
                  child: ColoredBox(key: _markerKey, color: Color(0xFFFF0000)),
                ),
              ],
            ),
          ),
        ),
      ),
    ),
  );
}

Map<String, dynamic> _deviceJson({Map<String, dynamic> extra = const {}}) => {
      'id': 'dev-1',
      'code': 'JSI-06-0007',
      'name': '영정 사이니지',
      'isVideoEnabled': true,
      'isMusicEnabled': false,
      'isMuted': false,
      'isBackgroundImageEnabled': true,
      'backgroundOrientation': 'VERTICAL',
      'portraitOrientation': 'VERTICAL',
      'videoOrientation': 'VERTICAL',
      'displayOrientation': 'LANDSCAPE',
      'deviceType': 'FUNERAL_PORTRAIT',
      ...extra,
    };

void main() {
  group('rotatedWithFlip', () {
    testWidgets('반전이 둘 다 꺼져 있으면 RotatedBox 하나뿐이다', (tester) async {
      await _pumpBox(tester, quarterTurns: 1, flipHorizontal: false, flipVertical: false);

      expect(find.byType(RotatedBox), findsOneWidget);
      expect(find.byType(Transform), findsNothing);
      // 90도 회전만 먹어 좌상단 표식이 우상단으로 간다.
      expect(tester.getCenter(find.byKey(_markerKey)), const Offset(190, 10));
    });

    testWidgets('좌우 반전은 세로축 거울이다', (tester) async {
      await _pumpBox(tester, quarterTurns: 0, flipHorizontal: true, flipVertical: false);

      expect(find.byType(Transform), findsOneWidget);
      expect(tester.getCenter(find.byKey(_markerKey)), const Offset(190, 10));
    });

    testWidgets('위아래 반전은 가로축 거울이다', (tester) async {
      await _pumpBox(tester, quarterTurns: 0, flipHorizontal: false, flipVertical: true);

      expect(tester.getCenter(find.byKey(_markerKey)), const Offset(10, 190));
    });

    testWidgets('회전을 먼저 하고 그 결과를 뒤집는다', (tester) async {
      // 90도 회전 → 좌상단이 우상단으로, 다시 좌우 반전 → 좌상단으로 돌아온다.
      // 순서가 반대였다면(뒤집고 회전) 우하단에 놓인다.
      await _pumpBox(tester, quarterTurns: 1, flipHorizontal: true, flipVertical: false);

      expect(tester.getCenter(find.byKey(_markerKey)), const Offset(10, 10));
    });

    testWidgets('반전 위에 회전이 얹힌 트리 순서', (tester) async {
      await _pumpBox(tester, quarterTurns: 1, flipHorizontal: true, flipVertical: true);

      // Transform 이 바깥, RotatedBox 가 안쪽이어야 「회전 먼저」가 된다.
      expect(
        find.ancestor(of: find.byType(RotatedBox), matching: find.byType(Transform)),
        findsOneWidget,
      );
      expect(tester.getCenter(find.byKey(_markerKey)), const Offset(10, 190));
    });
  });

  group('rotatedDegreesWithFlip', () {
    testWidgets('90도 배수는 기존 RotatedBox 경로를 그대로 탄다', (tester) async {
      await tester.pumpWidget(
        Directionality(
          textDirection: TextDirection.ltr,
          child: SizedBox(
            width: 200,
            height: 200,
            child: rotatedDegreesWithFlip(
              degrees: 90,
              flipHorizontal: false,
              flipVertical: false,
              child: const SizedBox(key: _markerKey),
            ),
          ),
        ),
      );

      expect(find.byType(RotatedBox), findsOneWidget);
      expect(find.byType(Transform), findsNothing);
    });

    testWidgets('45도 회전은 Transform.rotate 로 렌더링한다', (tester) async {
      await tester.pumpWidget(
        Directionality(
          textDirection: TextDirection.ltr,
          child: SizedBox(
            width: 200,
            height: 200,
            child: rotatedDegreesWithFlip(
              degrees: 45,
              flipHorizontal: false,
              flipVertical: false,
              child: const SizedBox(key: _markerKey),
            ),
          ),
        ),
      );

      expect(find.byType(Transform), findsOneWidget);
      expect(find.byType(RotatedBox), findsNothing);
    });
  });

  group('DeviceDto 반전 설정', () {
    test('키가 없으면 전부 false 다', () {
      final dev = DeviceDto.fromJson(_deviceJson());

      expect(dev.backgroundFlipHorizontal, isFalse);
      expect(dev.backgroundFlipVertical, isFalse);
      expect(dev.portraitFlipHorizontal, isFalse);
      expect(dev.portraitFlipVertical, isFalse);
      expect(dev.videoFlipHorizontal, isFalse);
      expect(dev.videoFlipVertical, isFalse);
    });

    test('bool 과 캐시의 정수 1 을 모두 받는다', () {
      final fromBool = DeviceDto.fromJson(_deviceJson(extra: {'portraitFlipHorizontal': true}));
      // 로컬 캐시(SQLite)는 같은 값을 1 로 돌려준다.
      final fromInt = DeviceDto.fromJson(_deviceJson(extra: {'portraitFlipHorizontal': 1}));

      expect(fromBool.portraitFlipHorizontal, isTrue);
      expect(fromInt.portraitFlipHorizontal, isTrue);
    });

    test('toMap 을 거쳐도 값이 살아남는다', () {
      final dev = DeviceDto.fromJson(_deviceJson(extra: {
        'backgroundFlipVertical': true,
        'videoFlipHorizontal': true,
      }));
      final restored = DeviceDto.fromJson(dev.toMap());

      expect(restored.backgroundFlipVertical, isTrue);
      expect(restored.videoFlipHorizontal, isTrue);
      expect(restored.backgroundFlipHorizontal, isFalse);
    });

    test('반전만 바뀌어도 signageEquals 가 「다르다」고 본다', () {
      final before = DeviceDto.fromJson(_deviceJson());
      final after = DeviceDto.fromJson(_deviceJson(extra: {'videoFlipVertical': true}));

      expect(before.signageEquals(before), isTrue);
      expect(before.signageEquals(after), isFalse);
    });
  });
}
