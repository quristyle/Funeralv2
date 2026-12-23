import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:funeralv2_player/models/device_models.dart';
import 'package:funeralv2_player/pages/guide/entrance_grid_layout.dart';
import 'package:funeralv2_player/pages/guide/entrance_guide_view.dart';

void main() {
  test('가로 판은 줄 수를 늘려 채우고 남는 자리는 아랫줄이 덜 갖는다', () {
    expect(entranceRowCounts(0, portrait: false), isEmpty);
    expect(entranceRowCounts(1, portrait: false), [1]);
    expect(entranceRowCounts(3, portrait: false), [3]);
    expect(entranceRowCounts(4, portrait: false), [2, 2]);
    expect(entranceRowCounts(5, portrait: false), [3, 2]);
    expect(entranceRowCounts(7, portrait: false), [4, 3]);
    expect(entranceRowCounts(8, portrait: false), [4, 4]);
    expect(entranceRowCounts(9, portrait: false), [3, 3, 3]);
    expect(entranceRowCounts(10, portrait: false), [4, 3, 3]);
  });

  test('세로 판은 열을 늘려 채운다 — 다섯이면 2,2,1', () {
    expect(entranceRowCounts(1, portrait: true), [1]);
    expect(entranceRowCounts(3, portrait: true), [1, 1, 1]);
    expect(entranceRowCounts(4, portrait: true), [2, 2]);
    expect(entranceRowCounts(5, portrait: true), [2, 2, 1]);
    expect(entranceRowCounts(7, portrait: true), [2, 2, 2, 1]);
    expect(entranceRowCounts(11, portrait: true), [3, 3, 3, 2]);
  });

  test('모든 경우에 호실 수가 빠짐없이 나뉜다', () {
    for (var n = 1; n <= 40; n++) {
      for (final p in [true, false]) {
        final rows = entranceRowCounts(n, portrait: p);
        expect(rows.fold<int>(0, (a, b) => a + b), n);
        expect(rows.first - rows.last, lessThanOrEqualTo(1));
      }
    }
  });

  for (final (orientation, size, expected) in [
    ('LANDSCAPE', const Size(1920, 1080), [3, 2]),
    ('PORTRAIT', const Size(1080, 1920), [2, 2, 1]),
  ]) {
    testWidgets('입구 안내 $orientation 다섯 호실이 화면을 채운다', (tester) async {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final rooms = List.generate(5, (i) => EntranceGuideRoomDto(
            roomId: 'r$i',
            roomName: '${i + 1}호실',
            floorName: '1층',
            sortOrder: i,
          ));
      final device = DeviceDto.fromJson({
        'id': 'd', 'code': 'c', 'name': '입구', 'deviceType': 'ENTRANCE_GUIDE',
        'displayOrientation': orientation, 'floorId': 'f', 'floorName': '1층',
      });

      await tester.pumpWidget(MaterialApp(
        home: Scaffold(body: EntranceGuideContent(device: device, guideRooms: rooms, currentTime: DateTime(2026, 1, 1))),
      ));
      expect(tester.takeException(), isNull);

      final tops = <double, int>{};
      double right = 0, bottom = 0;
      for (var i = 0; i < 5; i++) {
        final r = tester.getRect(find.text('${i + 1}호실'));
        tops.update(r.top.roundToDouble(), (v) => v + 1, ifAbsent: () => 1);
        bottom = bottom > r.bottom ? bottom : r.bottom;
        right = right > r.right ? right : r.right;
      }
      expect(tops.values.toList(), expected);
      // 마지막 줄 카드가 바닥 가까이까지 내려와 화면이 비지 않는다.
      expect(bottom, greaterThan(size.height * (1 - 1 / expected.length) - 40));
    });
  }
}
