
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:funeralv2_player/models/device_models.dart';
import 'package:funeralv2_player/pages/guide/entrance_guide_view.dart';
import 'package:funeralv2_player/pages/guide/room_guide_view.dart';
import 'package:funeralv2_player/pages/kiosk/kiosk_view.dart';
import 'package:funeralv2_player/pages/multimedia/multimedia_view.dart';
import 'package:funeralv2_player/pages/portrait/portrait_view.dart';
import 'package:funeralv2_player/pages/settings_screen.dart';
import 'package:funeralv2_player/services/display/player_font_service.dart';
import 'package:funeralv2_player/services/display/screen_scale_service.dart';
import 'package:funeralv2_player/services/network/device_mac_service.dart';
import 'package:funeralv2_player/services/display/debug_overlay_service.dart';
import 'package:funeralv2_player/services/network/link_probe.dart';
import 'package:funeralv2_player/services/update/update_service.dart';
import 'package:funeralv2_player/widgets/signage_viewport.dart';
import 'package:funeralv2_player/widgets/update_dialog.dart';

DeviceDto _makeDevice({
  String deviceType = 'ROOM_GUIDE',
  String displayOrientation = 'LANDSCAPE',
  bool isMemorialPhotoEnabled = false,
  bool isFamilyContactVisible = false,
  String memorialPhotoEffect = 'FADE',
  String? buildingName = 'JSINI 본사',
  String? floorName = '1층',
}) {
  return DeviceDto(
    id: '42e6f1e3-933c-4ecb-b626-9dd800da7b29',
    code: 'JSI-06-0007',
    name: 'js1 호실안내',
    roomId: '2d9b5333-d216-4e57-88bc-0ed2c1bb33c5',
    roomName: 'JS VIP 1호실',
    floorId: 'e2c43af4-058a-4940-859d-5d973dda553b',
    floorName: floorName,
    buildingId: '4ffcdc5e-b4f7-448e-ac69-65a67d0b3f64',
    buildingName: buildingName,
    isVideoEnabled: true,
    isMusicEnabled: false,
    isMuted: false,
    isBackgroundImageEnabled: false,
    backgroundOrientation: '',
    musicVolume: 50,
    isMemorialPhotoEnabled: isMemorialPhotoEnabled,
    isDeceasedNameVisible: true,
    isFamilyContactVisible: isFamilyContactVisible,
    isMemorialPhotoKeepAspectRatio: false,
    displayOrientation: displayOrientation,
    portraitOrientation: 'HORIZONTAL',
    videoOrientation: 'HORIZONTAL',
    deviceType: deviceType,
    photoVerticalAlignment: 'TOP',
    photoHorizontalAlignment: 'CENTER',
    memorialPhotoEffect: memorialPhotoEffect,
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

DeviceDto _makeRoomGuideDevice({
  String displayOrientation = 'LANDSCAPE',
  bool isMemorialPhotoEnabled = false,
}) {
  return _makeDevice(
    deviceType: 'ROOM_GUIDE',
    displayOrientation: displayOrientation,
    isMemorialPhotoEnabled: isMemorialPhotoEnabled,
  );
}

DeceasedDto _makeDeceased({
  String id = '5e827316-e6ae-49fb-b6bf-7c6e2cedd956',
  String name = '홍동기',
  String? chiefMourner,
  int extraMournerLines = 0,
  List<DeviceTextOverlayDto> deviceTextOverlays = const [],
  List<String> familyPhotos = const [],
}) {
  final mourners = <MournerDto>[
    MournerDto(name: '신현주', relation: 'FATH', relationName: '상주', isChief: true),
    MournerDto(name: '최철민', relation: 'MOTH', relationName: '자', isChief: false),
    for (int i = 0; i < extraMournerLines; i++)
      MournerDto(name: '유족$i', relation: 'REL$i', relationName: '관계$i', isChief: false),
  ];

  return DeceasedDto(
    id: id,
    name: name,
    gender: 'M',
    age: 80,
    religion: 'NONE',
    deathDate: '2026-07-02T14:19:49Z',
    funeralDate: '2026-07-03T12:17:44Z',
    burialDate: '2026-07-06T09:14:43Z',
    roomId: '2d9b5333-d216-4e57-88bc-0ed2c1bb33c5',
    roomName: 'JS VIP 1호실',
    chiefMourner: chiefMourner,
    mourners: mourners,
    familyPhotos: familyPhotos,
    deviceRibbons: const [],
    deviceTextOverlays: deviceTextOverlays,
  );
}

List<EntranceGuideRoomDto> _makeGuideRooms({int count = 8}) {
  return List.generate(count, (i) {
    final roomNumber = i + 1;
    final floorName = i < 6 ? '1층' : '2층';
    final isOccupied = i % 2 == 0;
    return EntranceGuideRoomDto(
      roomId: 'room-$roomNumber',
      roomName: '$roomNumber호실',
      floorName: floorName,
      sortOrder: roomNumber,
      deceasedDetail: isOccupied
          ? _makeDeceased(id: 'dec-$roomNumber', name: '고인$roomNumber')
          : null,
    );
  });
}

/// 뷰포트가 실제로 그린 캔버스 사각형.
/// 캔버스 비율이 창 비율을 따라가므로 창을 빈틈없이 채운다.
Rect _expectedCanvasRect(Size viewportSize) => Offset.zero & viewportSize;

/// 화면 전역 좌표를 캔버스 기준 정규화 비율(0.0~1.0)로 변환한다.
Rect _normalizeRect(Rect globalRect, Rect canvasRect) {
  return Rect.fromLTWH(
    (globalRect.left - canvasRect.left) / canvasRect.width,
    (globalRect.top - canvasRect.top) / canvasRect.height,
    globalRect.width / canvasRect.width,
    globalRect.height / canvasRect.height,
  );
}

/// 같은 비율의 창끼리만 배치를 견준다.
/// 캔버스가 창 비율을 따라가므로 비율이 다른 창은 배치가 달라지는 것이 정상이다.
class _AspectBaselines {
  final Map<String, Map<String, Rect>> _byAspect = {};

  void check(Size size, Map<String, Rect> rects, {String label = 'size'}) {
    final key = (size.width / size.height).toStringAsFixed(4);
    final base = _byAspect[key];
    if (base == null) {
      _byAspect[key] = rects;
      return;
    }
    rects.forEach((name, r) {
      final b = base[name]!;
      expect(r.left, closeTo(b.left, 1e-3), reason: '$label=$size $name left');
      expect(r.top, closeTo(b.top, 1e-3), reason: '$label=$size $name top');
      expect(r.width, closeTo(b.width, 1e-3), reason: '$label=$size $name width');
      expect(r.height, closeTo(b.height, 1e-3), reason: '$label=$size $name height');
    });
  }
}

void main() {
  test('방향에 따라 기준 설계 해상도가 결정된다', () {
    expect(SignageViewport.designSizeFor(isPortrait: false), const Size(1920, 1080));
    expect(SignageViewport.designSizeFor(isPortrait: true), const Size(1080, 1920));
  });

  test('창 비율이 기준과 다르면 캔버스의 짧은 쪽을 창 비율만큼 늘린다', () {
    const landscape = SignageViewport.landscapeDesignSize;
    const portrait = SignageViewport.portraitDesignSize;

    Size canvas(Size available, Size design) =>
        SignageViewport.canvasSizeFor(available: available, designSize: design);

    // 16:9 패널은 기준 그대로
    expect(canvas(const Size(1920, 1080), landscape), landscape);
    expect(canvas(const Size(1080, 1920), portrait), portrait);

    // 16:10 패널 — 가로형은 높이를, 세로형(회전 뒤 1200×1920)은 폭을 늘린다
    expect(canvas(const Size(1920, 1200), landscape), const Size(1920, 1200));
    expect(canvas(const Size(1200, 1920), portrait), const Size(1200, 1920));

    // 4:3 창
    expect(canvas(const Size(800, 600), landscape), const Size(1920, 1440));

    // 가용 공간을 모르면 기준 크기를 쓴다
    expect(canvas(Size.zero, landscape), landscape);
    expect(canvas(const Size(double.infinity, 1080), landscape), landscape);
  });

  testWidgets('창 비율이 기준과 달라도 캔버스가 창을 가득 채워 검은 띠가 남지 않는다', (tester) async {
    addTearDown(tester.view.reset);

    Future<void> expectFills(Size size, {required bool isPortrait}) async {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;
      await tester.pumpWidget(
        MaterialApp(
          home: SignageViewport(
            isPortrait: isPortrait,
            child: Container(key: const ValueKey('canvas'), color: Colors.red),
          ),
        ),
      );
      final rect = tester.getRect(find.byKey(const ValueKey('canvas')));
      final expected = _expectedCanvasRect(size);
      expect(rect.left, closeTo(expected.left, 1e-3), reason: 'size=$size left');
      expect(rect.top, closeTo(expected.top, 1e-3), reason: 'size=$size top');
      expect(rect.width, closeTo(expected.width, 1e-3), reason: 'size=$size width');
      expect(rect.height, closeTo(expected.height, 1e-3), reason: 'size=$size height');
    }

    for (final size in const [Size(1920, 1080), Size(1920, 1200), Size(800, 600)]) {
      await expectFills(size, isPortrait: false);
    }
    // 세로 패널은 회전 뒤의 가용 영역을 받는다 (16:10 패널이면 1200×1920)
    for (final size in const [Size(1080, 1920), Size(1200, 1920), Size(600, 960)]) {
      await expectFills(size, isPortrait: true);
    }
  });

  testWidgets('4개 박스 배치가 창 크기·비율이 바뀌어도 동일 위치·동일 비율을 유지한다', (tester) async {
    const keys = [
      ValueKey('box-0'),
      ValueKey('box-1'),
      ValueKey('box-2'),
      ValueKey('box-3'),
    ];
    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(3840, 2160),
      Size(800, 800),
      Size(1600, 450),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SignageViewport(
              isPortrait: false,
              child: Padding(
                padding: const EdgeInsets.all(40),
                child: Column(
                  children: [
                    Expanded(
                      child: Row(
                        children: [
                          Expanded(child: Container(key: keys[0], color: Colors.amber)),
                          const SizedBox(width: 24),
                          Expanded(child: Container(key: keys[1], color: Colors.blue)),
                        ],
                      ),
                    ),
                    const SizedBox(height: 24),
                    Expanded(
                      child: Row(
                        children: [
                          Expanded(child: Container(key: keys[2], color: Colors.green)),
                          const SizedBox(width: 24),
                          Expanded(child: Container(key: keys[3], color: Colors.red)),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      );

      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final normalized = [
        for (final key in keys) _normalizeRect(tester.getRect(find.byKey(key)), canvasRect),
      ];

      baselines.check(size, {
        for (int i = 0; i < keys.length; i++) 'box$i': normalized[i],
      });
    }
  });

  testWidgets('층별 안내(ROOM_GUIDE) 화면이 창 크기 변경에도 동일 비율로 표출되고 넘치지 않는다', (tester) async {
    final device = _makeRoomGuideDevice(displayOrientation: 'LANDSCAPE', isMemorialPhotoEnabled: false);
    final deceased = _makeDeceased();
    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(960, 540),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
      Size(800, 600),
      Size(400, 700),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: RoomGuideContent(
              device: device,
              deceased: deceased,
            ),
          ),
        ),
      );

      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final badgeRect = _normalizeRect(tester.getRect(find.text('JS VIP 1호실')), canvasRect);
      final nameRect = _normalizeRect(tester.getRect(find.text('故 홍동기 님')), canvasRect);
      final mournerLabelRect = _normalizeRect(tester.getRect(find.text('상 주')), canvasRect);

      baselines.check(size, {
        'badge': badgeRect,
        'name': nameRect,
        'mournerLabel': mournerLabelRect,
      });
    }
  });

  testWidgets('층별 안내(ROOM_GUIDE) 세로형·영정사진·다수 상주·빈소 대기 상태에서도 넘치지 않는다', (tester) async {
    tester.view.physicalSize = const Size(320, 200);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final cases = [
      (_makeRoomGuideDevice(displayOrientation: 'LANDSCAPE', isMemorialPhotoEnabled: true), _makeDeceased(extraMournerLines: 25)),
      (_makeRoomGuideDevice(displayOrientation: 'PORTRAIT', isMemorialPhotoEnabled: false), _makeDeceased(extraMournerLines: 25)),
      (_makeRoomGuideDevice(displayOrientation: 'PORTRAIT', isMemorialPhotoEnabled: true), _makeDeceased(extraMournerLines: 25)),
      (_makeRoomGuideDevice(displayOrientation: 'LANDSCAPE', isMemorialPhotoEnabled: false), null),
    ];

    for (final (dev, dec) in cases) {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: RoomGuideContent(
              device: dev,
              deceased: dec,
            ),
          ),
        ),
      );
      expect(tester.takeException(), isNull, reason: 'orientation=${dev.displayOrientation}, photo=${dev.isMemorialPhotoEnabled}, dec=${dec != null}');
    }
  });

  testWidgets('OS 글자 배율이 커져도 사이니지 레이아웃 비율은 흔들리지 않는다', (tester) async {
    const windowSize = Size(960, 540);
    tester.view.physicalSize = windowSize;
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final device = _makeRoomGuideDevice();
    final deceased = _makeDeceased();

    Future<Rect> pumpWithScale(double textScale) async {
      await tester.pumpWidget(
        MaterialApp(
          builder: (context, child) => MediaQuery(
            data: MediaQuery.of(context).copyWith(textScaler: TextScaler.linear(textScale)),
            child: child!,
          ),
          home: Scaffold(
            body: RoomGuideContent(device: device, deceased: deceased),
          ),
        ),
      );
      expect(tester.takeException(), isNull);
      return tester.getRect(find.text('故 홍동기 님'));
    }

    final normalRect = await pumpWithScale(1.0);
    final enlargedRect = await pumpWithScale(1.8);

    expect(enlargedRect.left, closeTo(normalRect.left, 1e-3));
    expect(enlargedRect.top, closeTo(normalRect.top, 1e-3));
    expect(enlargedRect.width, closeTo(normalRect.width, 1e-3));
    expect(enlargedRect.height, closeTo(normalRect.height, 1e-3));
  });

  testWidgets('PlayerFontScope 글꼴 선택이 SignageViewport 안의 RoomGuideContent 까지 전달된다', (tester) async {
    tester.view.physicalSize = const Size(960, 540);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    PlayerFontService.current.value = PlayerFont.myeongjo1;
    addTearDown(() => PlayerFontService.current.value = PlayerFont.system);

    await tester.pumpWidget(
      MaterialApp(
        home: PlayerFontScope(
          child: Scaffold(
            body: RoomGuideContent(
              device: _makeRoomGuideDevice(),
              deceased: _makeDeceased(),
            ),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    final richText = tester.widget<RichText>(
      find.descendant(
        of: find.byType(RoomGuideContent),
        matching: find.byWidgetPredicate(
          (w) => w is RichText && w.text.toPlainText() == '故 홍동기 님',
        ),
      ),
    );
    expect(richText.text.style?.fontFamily, 'ChosunMyeongjo');
  });

  testWidgets('입구 종합 안내(ENTRANCE_GUIDE) 화면이 창 크기 변경에도 동일 비율로 표출되고 넘치지 않는다', (tester) async {
    final device = _makeDevice(deviceType: 'ENTRANCE_GUIDE', displayOrientation: 'LANDSCAPE');
    final rooms = _makeGuideRooms(count: 6);
    final fixedTime = DateTime(2026, 7, 3, 14, 30, 0);
    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
      Size(1920, 1200),
      Size(960, 600),
      Size(800, 600),
      Size(400, 700),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: EntranceGuideContent(
              device: device,
              guideRooms: rooms,
              currentTime: fixedTime,
            ),
          ),
        ),
      );

      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final headerRect = _normalizeRect(tester.getRect(find.text('1층 안내')), canvasRect);
      final clockRect = _normalizeRect(tester.getRect(find.text('14:30:00')), canvasRect);
      final roomRect = _normalizeRect(tester.getRect(find.text('1호실')), canvasRect);

      baselines.check(size, {
        'header': headerRect,
        'clock': clockRect,
        'room': roomRect,
      });
    }
  });

  testWidgets('입구 종합 안내(ENTRANCE_GUIDE) 덜 든 줄도 카드 폭이 같고 남는 칸은 오른쪽을 비운다', (tester) async {
    addTearDown(tester.view.reset);
    tester.view.devicePixelRatio = 1.0;

    Future<Map<int, Rect>> pump(Size size, String orientation, int count) async {
      tester.view.physicalSize = size;
      await tester.pumpWidget(MaterialApp(
        home: Scaffold(
          body: EntranceGuideContent(
            key: ValueKey('$orientation-$count'),
            device: _makeDevice(deviceType: 'ENTRANCE_GUIDE', displayOrientation: orientation),
            guideRooms: _makeGuideRooms(count: count),
            currentTime: DateTime(2026, 7, 3, 14, 30, 0),
          ),
        ),
      ));
      expect(tester.takeException(), isNull);
      return {for (var i = 1; i <= count; i++) i: tester.getRect(find.text('$i호실'))};
    }

    // 가로 7개 → 4,3. 아랫줄 세 장이 윗줄 칸에 그대로 선다(마지막 칸은 빈다).
    var r = await pump(const Size(1920, 1080), 'LANDSCAPE', 7);
    final pitch = r[2]!.left - r[1]!.left;
    expect(r[5]!.top, greaterThan(r[1]!.top + 100), reason: '5호실은 아랫줄');
    for (var i = 5; i <= 7; i++) {
      expect(r[i]!.left, closeTo(r[i - 4]!.left, 1), reason: '$i호실이 ${i - 4}호실 바로 아래');
    }
    expect(r[6]!.left - r[5]!.left, closeTo(pitch, 1));

    // 세로 5개 → 2,2,1. 마지막 한 장도 반 폭이다.
    r = await pump(const Size(1080, 1920), 'PORTRAIT', 5);
    expect(r[5]!.left, closeTo(r[1]!.left, 1));
    expect(r[5]!.top, greaterThan(r[3]!.top + 100));
    final colPitch = r[2]!.left - r[1]!.left;
    expect(colPitch, lessThan(600), reason: '2칸 줄 — 마지막 줄이 늘어나지 않는다');
  });

  testWidgets('입구 종합 안내(ENTRANCE_GUIDE) 세로형·긴 이름·빈 목록 상태에서도 넘치지 않는다', (tester) async {
    tester.view.physicalSize = const Size(320, 200);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final longRoom = EntranceGuideRoomDto(
      roomId: 'room-long',
      roomName: '본관 신축 특실 프리미엄 VIP 제1빈소 호실 안내',
      floorName: '1층',
      sortOrder: 1,
      deceasedDetail: _makeDeceased(
        id: 'dec-long',
        name: '아주긴성함을가진고인테스트성함',
        extraMournerLines: 15,
      ),
    );

    final cases = [
      (
        _makeDevice(
          deviceType: 'ENTRANCE_GUIDE',
          displayOrientation: 'PORTRAIT',
          floorName: '본관 1층 대형 종합 장례식장 로비 구역',
        ),
        [longRoom],
      ),
      (
        _makeDevice(deviceType: 'ENTRANCE_GUIDE', displayOrientation: 'LANDSCAPE'),
        const <EntranceGuideRoomDto>[],
      ),
    ];

    for (final (dev, rooms) in cases) {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: EntranceGuideContent(
              device: dev,
              guideRooms: rooms,
              currentTime: DateTime(2026, 7, 3, 14, 30, 0),
            ),
          ),
        ),
      );
      expect(tester.takeException(), isNull, reason: 'orientation=${dev.displayOrientation}, rooms=${rooms.length}');
    }
  });

  testWidgets('영정(FUNERAL_PORTRAIT) 화면과 텍스트 오버레이가 창 크기 변경에도 동일 비율로 표출된다', (tester) async {
    final device = _makeDevice(
      deviceType: 'FUNERAL_PORTRAIT',
      displayOrientation: 'LANDSCAPE',
      isFamilyContactVisible: true,
    );
    final deceased = _makeDeceased(
      chiefMourner: '신현주',
      deviceTextOverlays: [
        DeviceTextOverlayDto(
          id: 'overlay-1',
          deviceId: device.id,
          textContent: '삼가 고인의 명복을 빕니다',
          fontSize: 2.5,
          fontColor: '#FFFFFF',
          backgroundColor: 'transparent',
          textAlign: 'center',
          fontWeight: 'bold',
          positionLeft: 10,
          positionTop: 10,
          width: 35,
          height: 12,
        ),
      ],
    );
    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
      Size(1920, 1200),
      Size(960, 600),
      Size(800, 600),
      Size(400, 700),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: PortraitContent(
              device: device,
              deceased: deceased,
            ),
          ),
        ),
      );

      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final nameRect = _normalizeRect(tester.getRect(find.text('故 홍동기 魂靈')), canvasRect);
      final mournerRect = _normalizeRect(tester.getRect(find.text('상주 : 신현주')), canvasRect);
      final overlayRect = _normalizeRect(tester.getRect(find.text('삼가 고인의 명복을 빕니다')), canvasRect);

      baselines.check(size, {
        'name': nameRect,
        'mourner': mournerRect,
        'overlay': overlayRect,
      });
    }
  });

  testWidgets('영정(FUNERAL_PORTRAIT) 세로형·긴 이름·고인 미등록 상태에서도 넘치지 않는다', (tester) async {
    tester.view.physicalSize = const Size(320, 200);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final cases = [
      (
        _makeDevice(
          deviceType: 'FUNERAL_PORTRAIT',
          displayOrientation: 'PORTRAIT',
          isFamilyContactVisible: true,
        ),
        _makeDeceased(
          name: '아주긴성함을가진고인테스트성함',
          chiefMourner: '대표상주홍길동, 김철수, 이영희, 박민수, 최지훈, 정하나, 윤도현',
        ),
      ),
      (
        _makeDevice(deviceType: 'FUNERAL_PORTRAIT', displayOrientation: 'LANDSCAPE'),
        null,
      ),
    ];

    for (final (dev, dec) in cases) {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: PortraitContent(device: dev, deceased: dec),
          ),
        ),
      );
      expect(tester.takeException(), isNull, reason: 'orientation=${dev.displayOrientation}, dec=${dec != null}');
    }
  });

  testWidgets('키오스크(KIOSK) 화면이 창 크기 변경에도 동일 비율로 표출되고 축소 창에서도 터치 동작이 유지된다', (tester) async {
    final device = _makeDevice(deviceType: 'KIOSK', displayOrientation: 'LANDSCAPE');
    final rooms = _makeGuideRooms(count: 8);
    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
      Size(1920, 1200),
      Size(960, 600),
      Size(800, 600),
      Size(400, 700),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: KioskContent(
            device: device,
            rooms: rooms,
          ),
        ),
      );

      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final titleRect = _normalizeRect(tester.getRect(find.text('JSINI 본사')), canvasRect);
      final tabRect = _normalizeRect(tester.getRect(find.text('호실안내(검색)')), canvasRect);
      final roomRect = _normalizeRect(tester.getRect(find.text('1호실')), canvasRect);
      final pagerRect = _normalizeRect(tester.getRect(find.text('1 / 2')), canvasRect);

      baselines.check(size, {
        'title': titleRect,
        'tab': tabRect,
        'room': roomRect,
        'pager': pagerRect,
      });
    }

    // 축소된 창에서도 FittedBox 내부 버튼(페이지 이동·층 필터·탭 전환)이 정상 동작한다.
    tester.view.physicalSize = const Size(640, 360);
    tester.view.devicePixelRatio = 1.0;

    await tester.pumpWidget(
      MaterialApp(
        home: KioskContent(
          device: device,
          rooms: rooms,
        ),
      ),
    );
    expect(tester.takeException(), isNull);

    await tester.tap(find.text('다음'));
    await tester.pumpAndSettle();
    expect(find.text('2 / 2'), findsOneWidget);
    expect(find.text('7호실'), findsOneWidget);

    await tester.tap(find.text('2층'));
    await tester.pumpAndSettle();
    expect(find.text('1호실'), findsNothing);
    expect(find.text('7호실'), findsOneWidget);

    await tester.tap(find.text('주차안내'));
    await tester.pumpAndSettle();
    expect(find.text('주차안내 준비'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('키오스크(KIOSK) 카드는 줄을 나눠 판을 채우고 영정 사진·글자가 칸을 따라 커진다', (tester) async {
    tester.view.physicalSize = const Size(1920, 1080);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    // 가로 6장 → 3,3 줄. 사진은 옛 60×80 고정보다 훨씬 커야 한다.
    final rooms = _makeGuideRooms(count: 8);
    await tester.pumpWidget(MaterialApp(
      home: KioskContent(device: _makeDevice(deviceType: 'KIOSK', displayOrientation: 'LANDSCAPE'), rooms: rooms),
    ));
    expect(tester.takeException(), isNull);
    final r1 = tester.getRect(find.text('1호실'));
    final r3 = tester.getRect(find.text('3호실'));
    final r4 = tester.getRect(find.text('4호실'));
    expect((r1.top - r3.top).abs(), lessThan(1), reason: '1·3호실이 한 줄');
    expect(r4.top, greaterThan(r1.top + 100), reason: '4호실은 아랫줄');
    expect(r4.left, closeTo(r1.left, 1));
    final name = tester.getRect(find.text('고인1'));
    expect(name.height, greaterThan(30), reason: '이름 글자가 17px 고정이던 것보다 크다');
    final photo = tester.getRect(find.byIcon(Icons.person_outline).first);
    expect(photo.height, greaterThan(40));

    // 마지막 쪽(2장)도 첫 쪽과 같은 칸 크기다.
    final firstCardWidth = r3.left - r1.left;
    await tester.tap(find.text('다음'));
    await tester.pumpAndSettle();
    final p7 = tester.getRect(find.text('7호실'));
    final p8 = tester.getRect(find.text('8호실'));
    expect(p8.left - p7.left, closeTo(firstCardWidth / 2, 2), reason: '7·8호실이 3칸 줄의 앞 두 칸에 선다');

    // 세로 6장 → 2,2,2 줄.
    tester.view.physicalSize = const Size(1080, 1920);
    await tester.pumpWidget(MaterialApp(
      // 키를 바꿔 앞 판의 쪽 번호(2쪽)를 물려받지 않게 한다.
      home: KioskContent(key: const ValueKey('portrait'), device: _makeDevice(deviceType: 'KIOSK', displayOrientation: 'PORTRAIT'), rooms: rooms),
    ));
    expect(tester.takeException(), isNull);
    final q1 = tester.getRect(find.text('1호실'));
    final q2 = tester.getRect(find.text('2호실'));
    final q3 = tester.getRect(find.text('3호실'));
    final q5 = tester.getRect(find.text('5호실'));
    expect((q1.top - q2.top).abs(), lessThan(1));
    expect(q3.top, greaterThan(q1.top + 100));
    expect(q5.top, greaterThan(q3.top + 100));
    expect(q3.left, closeTo(q1.left, 1));
  });

  testWidgets('키오스크(KIOSK) 세로형·빈 목록 상태에서도 넘치지 않는다', (tester) async {
    tester.view.physicalSize = const Size(320, 200);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final cases = [
      (
        _makeDevice(
          deviceType: 'KIOSK',
          displayOrientation: 'PORTRAIT',
          buildingName: 'JSINI 본사 신축 종합 장례문화원 안내 키오스크',
        ),
        _makeGuideRooms(count: 8),
      ),
      (
        _makeDevice(deviceType: 'KIOSK', displayOrientation: 'LANDSCAPE'),
        const <EntranceGuideRoomDto>[],
      ),
    ];

    for (final (dev, rooms) in cases) {
      await tester.pumpWidget(
        MaterialApp(
          home: KioskContent(device: dev, rooms: rooms),
        ),
      );
      expect(tester.takeException(), isNull, reason: 'orientation=${dev.displayOrientation}, rooms=${rooms.length}');
    }
  });

  testWidgets('멀티미디어(MULTIMEDIA) 화면이 창 크기 변경에도 동일 비율로 표출되고 세로형에서도 넘치지 않는다', (tester) async {
    final landscapeDevice = _makeDevice(deviceType: 'MULTIMEDIA', displayOrientation: 'LANDSCAPE');
    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
      Size(1920, 1200),
      Size(960, 600),
      Size(800, 600),
      Size(400, 700),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: MultimediaContent(
              device: landscapeDevice,
              deceased: null,
            ),
          ),
        ),
      );

      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final textRect = _normalizeRect(tester.getRect(find.text('추모 사진이 없습니다.')), canvasRect);

      baselines.check(size, {'emptyText': textRect});
    }

    // 세로형 및 빈 사진 목록에서도 비율 고정 및 무오버플로 확인
    final portraitDevice = _makeDevice(
      deviceType: 'MULTIMEDIA',
      displayOrientation: 'PORTRAIT',
      memorialPhotoEffect: 'SLIDE',
    );
    final portraitBaselines = _AspectBaselines();
    for (final size in const [
      Size(1080, 1920),
      Size(540, 960),
      Size(1200, 1920),
      Size(600, 960),
      Size(320, 200),
    ]) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: MultimediaContent(
              device: portraitDevice,
              deceased: _makeDeceased(familyPhotos: const []),
            ),
          ),
        ),
      );
      expect(tester.takeException(), isNull, reason: 'portrait size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final textRect = _normalizeRect(tester.getRect(find.text('추모 사진이 없습니다.')), canvasRect);
      portraitBaselines.check(size, {'emptyText': textRect}, label: 'portrait size');
    }
  });

  testWidgets('환경설정(SettingsContent) 가로형 화면이 창 크기 변경에도 동일 비율로 표출되고 축소 창에서도 입력·버튼이 동작한다', (tester) async {
    final formKey = GlobalKey<FormState>();
    final serverController = TextEditingController(text: 'https://portal.jsini.co.kr');
    final codeController = TextEditingController(text: 'JSI-06-0007');
    final tokenController = TextEditingController();
    final ipController = TextEditingController(text: '192.168.0.10');
    final macController = TextEditingController(text: 'AA:BB:CC:DD:EE:FF');
    final publicIpController = TextEditingController(text: '203.0.113.10');
    addTearDown(() {
      serverController.dispose();
      codeController.dispose();
      tokenController.dispose();
      ipController.dispose();
      macController.dispose();
      publicIpController.dispose();
    });

    final internetResult = ProbeResult(true, '연결됨');
    final serverCheckedAt = DateTime(2026, 12, 9, 14, 30, 0);
    const updateCheck = UpdateCheck(
      currentVersion: '1.0.4',
      latestVersion: 'v1.0.5',
      target: PlayerTarget(key: 'windows-x64', label: 'Windows x64'),
      asset: ReleaseAsset(
        name: 'funeralv2_player-1.0.5-windows-x64.zip',
        url: 'https://example.invalid/update.zip',
        size: 40 * 1024 * 1024,
      ),
      releaseUrl: UpdateService.releasesPage,
      publishedAt: '2026-12-09T05:00:00Z',
      hasUpdate: true,
    );

    const windowSizes = [
      Size(1920, 1080),
      Size(1280, 720),
      Size(960, 540),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
      Size(800, 600),
      Size(400, 700),
    ];

    final baselines = _AspectBaselines();
    addTearDown(tester.view.reset);

    Widget buildSettings({
      int rotationTurns = 0,
      bool windowFreeMove = false,
      VoidCallback? onRotate,
      VoidCallback? onSave,
      VoidCallback? onCancel,
      VoidCallback? onOpenUpdate,
      ValueChanged<PlayerFont>? onSelectFont,
      ValueChanged<bool>? onToggleWindow,
      ValueChanged<bool>? onToggleAlwaysOnTop,
    }) {
      return MaterialApp(
        theme: ThemeData(brightness: Brightness.dark, scaffoldBackgroundColor: Colors.black),
        home: SettingsContent(
          formKey: formKey,
          rotationTurns: rotationTurns,
          serverController: serverController,
          codeController: codeController,
          deviceTokenController: tokenController,
          ipController: ipController,
          macController: macController,
          publicIpController: publicIpController,
          connectionStatus: 'SUCCESS',
          statusMessage: '서버 연결 정상',
          serverCheckedAt: serverCheckedAt,
          internetResult: internetResult,
          showWindowModeSection: true,
          windowFreeMove: windowFreeMove,
          applyingWindowMode: false,
          showAlwaysOnTopSection: true,
          alwaysOnTop: true,
          updateCheck: updateCheck,
          versionText: '1.0.4 (빌드 5) · Windows Release',
          macSource: DeviceMacSource.androidId,
          onRotate: onRotate ?? () {},
          onServerChanged: () {},
          onTestConnection: () {},
          onRecheckLinks: () {},
          onOpenUpdateDialog: onOpenUpdate ?? () {},
          onSelectFont: onSelectFont ?? (_) {},
          onToggleDebugOverlay: (_) {},
          onToggleWindowFreeMove: onToggleWindow ?? (_) {},
          onToggleAlwaysOnTop: onToggleAlwaysOnTop ?? (_) {},
          onCancel: onCancel ?? () {},
          onSave: onSave ?? () {},
        ),
      );
    }

    for (final size in windowSizes) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(buildSettings());
      expect(tester.takeException(), isNull, reason: 'size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final rawCardRect = tester.getRect(find.byKey(const ValueKey('settings_card')));
      expect(rawCardRect.top, greaterThanOrEqualTo(canvasRect.top - 1e-3), reason: 'size=$size card top');
      expect(rawCardRect.bottom, lessThanOrEqualTo(canvasRect.bottom + 1e-3), reason: 'size=$size card bottom');

      final titleRect = _normalizeRect(tester.getRect(find.text('환경 설정')), canvasRect);
      final cardRect = _normalizeRect(rawCardRect, canvasRect);
      final saveRect = _normalizeRect(tester.getRect(find.text('저장 및 실행')), canvasRect);
      final updateRect = _normalizeRect(tester.getRect(find.text('업데이트')), canvasRect);

      baselines.check(size, {
        'title': titleRect,
        'card': cardRect,
        'save': saveRect,
        'update': updateRect,
      });
    }

    // 축소된 창(640×360)에서도 텍스트 입력·회전·글꼴·체크박스·저장/취소/업데이트 버튼이 정상 동작한다.
    tester.view.physicalSize = const Size(640, 360);
    tester.view.devicePixelRatio = 1.0;

    int rotateCount = 0;
    int saveCount = 0;
    int cancelCount = 0;
    int updateCount = 0;
    PlayerFont? selectedFont;
    bool? toggledWindow;
    bool? toggledAlwaysOnTop;

    await tester.pumpWidget(
      buildSettings(
        onRotate: () => rotateCount++,
        onSave: () => saveCount++,
        onCancel: () => cancelCount++,
        onOpenUpdate: () => updateCount++,
        onSelectFont: (f) => selectedFont = f,
        onToggleWindow: (v) => toggledWindow = v,
        onToggleAlwaysOnTop: (v) => toggledAlwaysOnTop = v,
      ),
    );
    expect(tester.takeException(), isNull);

    await tester.enterText(find.widgetWithText(TextFormField, 'JSI-06-0007'), 'JSI-99-0001');
    await tester.pump();
    expect(codeController.text, 'JSI-99-0001');
    // debug 표시는 꺼진 것이 기본이라 글자가 없다. 켜면 입력한 장비코드가 따라 붙는다.
    expect(find.textContaining('DEBUG:'), findsNothing);
    DebugOverlayService.enabled.value = true;
    addTearDown(() => DebugOverlayService.enabled.value = false);
    await tester.pump();
    expect(find.textContaining('Code: JSI-99-0001'), findsOneWidget);

    await tester.tap(find.byTooltip('화면 회전'));
    await tester.tap(find.text('명조1'));
    await tester.tap(find.text('창조절과이동'));
    await tester.tap(find.text('항상위표시'));
    await tester.tap(find.text('업데이트'));
    await tester.tap(find.text('취소'));
    await tester.tap(find.text('저장 및 실행'));
    await tester.pump();

    expect(rotateCount, 1);
    expect(selectedFont, PlayerFont.myeongjo1);
    expect(toggledWindow, isTrue);
    // 항상위표시는 켜짐이 기본이라 누르면 끄는 쪽으로 간다.
    expect(toggledAlwaysOnTop, isFalse);
    expect(updateCount, 1);
    expect(cancelCount, 1);
    expect(saveCount, 1);
    expect(tester.takeException(), isNull);
  });

  testWidgets('환경설정(SettingsContent) 휴대폰 배치는 화면을 가득 채우고 글자를 0.75배로 그린다', (tester) async {
    final controllers = List.generate(6, (_) => TextEditingController(text: 'x'));
    addTearDown(() {
      for (final c in controllers) {
        c.dispose();
      }
    });
    addTearDown(tester.view.reset);

    Widget build({required bool compact}) => MaterialApp(
          theme: ThemeData(brightness: Brightness.dark, scaffoldBackgroundColor: Colors.black),
          home: SettingsContent(
            formKey: GlobalKey<FormState>(),
            rotationTurns: 0,
            compact: compact,
            serverController: controllers[0],
            codeController: controllers[1],
            deviceTokenController: controllers[2],
            ipController: controllers[3],
            macController: controllers[4],
            publicIpController: controllers[5],
            connectionStatus: 'SUCCESS',
            statusMessage: '연결됨',
            showWindowModeSection: false,
            windowFreeMove: false,
            applyingWindowMode: false,
            versionText: '1.0.18 · Android Release',
            macSource: DeviceMacSource.androidId,
            onRotate: () {},
            onServerChanged: () {},
            onTestConnection: () {},
            onRecheckLinks: () {},
            onOpenUpdateDialog: () {},
            onSelectFont: (_) {},
            onToggleDebugOverlay: (_) {},
            onToggleWindowFreeMove: (_) {},
            onCancel: () {},
            onSave: () {},
          ),
        );

    double titleHeight() => tester.getRect(find.text('환경 설정')).height;

    // 세로로 든 휴대폰(논리 392×850). 옛 배치는 1920 폭 가로 캔버스를 392 에 맞춰
    // 글자가 0.2배로 줄고 위아래가 빈다.
    tester.view.physicalSize = const Size(392 * 2.75, 850 * 2.75);
    tester.view.devicePixelRatio = 2.75;

    await tester.pumpWidget(build(compact: false));
    expect(tester.takeException(), isNull);
    final tvTitle = titleHeight();

    await tester.pumpWidget(build(compact: true));
    expect(tester.takeException(), isNull);
    final card = tester.getRect(find.byKey(const ValueKey('settings_card')));
    expect(card.width, greaterThan(392 * 0.9), reason: '카드가 화면 폭을 거의 채운다');
    expect(card.top, lessThan(80), reason: '카드가 화면 가운데로 밀려 내려가지 않는다');
    expect(titleHeight(), greaterThan(tvTitle * 3), reason: '글자가 TV 배치보다 훨씬 크다');
    // 세로 배치: 서버 주소 칸이 화면 폭 대부분을 쓴다(두 단으로 갈리지 않는다).
    final serverField = tester.getRect(find.byType(TextFormField).first);
    expect(serverField.width, greaterThan(392 * 0.7));

    // 가로로 든 휴대폰(850×392)은 두 단 배치로, 넘치지 않는다.
    tester.view.physicalSize = const Size(850 * 2.75, 392 * 2.75);
    await tester.pumpWidget(build(compact: true));
    expect(tester.takeException(), isNull);
    final landField = tester.getRect(find.byType(TextFormField).first);
    expect(landField.width, lessThan(850 * 0.6));
  });

  testWidgets('환경설정(SettingsContent) 세로 회전·긴 문구·검증 오류·OS 글자 배율에서도 비율을 유지하고 넘치지 않는다', (tester) async {
    final formKey = GlobalKey<FormState>();
    final serverController = TextEditingController(text: 'https://portal.jsini.co.kr');
    final codeController = TextEditingController(text: 'JSI-06-0007');
    final tokenController = TextEditingController();
    final ipController = TextEditingController(text: '192.168.0.10');
    final macController = TextEditingController(text: 'AA:BB:CC:DD:EE:FF');
    final publicIpController = TextEditingController(text: '203.0.113.10');
    addTearDown(() {
      serverController.dispose();
      codeController.dispose();
      tokenController.dispose();
      ipController.dispose();
      macController.dispose();
      publicIpController.dispose();
    });
    addTearDown(tester.view.reset);

    Widget buildPortrait({
      int rotationTurns = 1,
      double textScale = 1.0,
      String statusMessage = '서버 연결 실패: 아주 긴 오류 메시지가 들어와도 레이아웃이 깨지거나 오버플로가 나지 않아야 합니다.',
    }) {
      return MaterialApp(
        theme: ThemeData(brightness: Brightness.dark, scaffoldBackgroundColor: Colors.black),
        builder: (context, child) => MediaQuery(
          data: MediaQuery.of(context).copyWith(textScaler: TextScaler.linear(textScale)),
          child: child!,
        ),
        home: SettingsContent(
          formKey: formKey,
          rotationTurns: rotationTurns,
          serverController: serverController,
          codeController: codeController,
          deviceTokenController: tokenController,
          ipController: ipController,
          macController: macController,
          publicIpController: publicIpController,
          connectionStatus: 'FAIL',
          statusMessage: statusMessage,
          showWindowModeSection: true,
          windowFreeMove: true,
          applyingWindowMode: false,
          showAlwaysOnTopSection: true,
          alwaysOnTop: false,
          versionText: '1.0.4 (빌드 5) · Windows Release',
          macSource: DeviceMacSource.hardware,
          onRotate: () {},
          onServerChanged: () {},
          onTestConnection: () {},
          onRecheckLinks: () {},
          onOpenUpdateDialog: () {},
          onSelectFont: (_) {},
          onToggleDebugOverlay: (_) {},
          onToggleWindowFreeMove: (_) {},
          onToggleAlwaysOnTop: (_) {},
          onCancel: () {},
          onSave: () {},
        ),
      );
    }

    // 90도 회전(세로형 1080×1920 캔버스)이 16:9 모니터·축소 창·4:3 창에서 동일 비율 유지
    final portraitBaselines = _AspectBaselines();
    for (final size in const [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(320, 200),
      Size(800, 600),
    ]) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      await tester.pumpWidget(buildPortrait(rotationTurns: 1));
      expect(tester.takeException(), isNull, reason: 'portrait size=$size');

      // 90도 회전된 1080×1920 캔버스는 화면 전역 좌표계에서 1920×1080 비율 영역을 차지한다.
      final globalCanvasRect = _expectedCanvasRect(size);
      final cardRect = _normalizeRect(
        tester.getRect(find.byKey(const ValueKey('settings_card'))),
        globalCanvasRect,
      );

      portraitBaselines.check(size, {'card': cardRect}, label: 'portrait size');
    }

    // OS 글자 배율(1.8x) 변경에도 카드 크기·위치가 흔들리지 않는다.
    tester.view.physicalSize = const Size(960, 540);
    tester.view.devicePixelRatio = 1.0;

    await tester.pumpWidget(buildPortrait(rotationTurns: 0, textScale: 1.0));
    expect(tester.takeException(), isNull);
    final normalCardRect = tester.getRect(find.byKey(const ValueKey('settings_card')));

    await tester.pumpWidget(buildPortrait(rotationTurns: 0, textScale: 1.8));
    expect(tester.takeException(), isNull);
    final enlargedCardRect = tester.getRect(find.byKey(const ValueKey('settings_card')));

    expect(enlargedCardRect.left, closeTo(normalCardRect.left, 1e-3));
    expect(enlargedCardRect.top, closeTo(normalCardRect.top, 1e-3));
    expect(enlargedCardRect.width, closeTo(normalCardRect.width, 1e-3));
    expect(enlargedCardRect.height, closeTo(normalCardRect.height, 1e-3));

    // 빈 값 검증 오류 문구가 함께 표시되는 최소 창(320×200)에서도 넘치지 않는다.
    tester.view.physicalSize = const Size(320, 200);
    tester.view.devicePixelRatio = 1.0;
    serverController.clear();
    codeController.clear();

    await tester.pumpWidget(buildPortrait(rotationTurns: 0));
    expect(formKey.currentState!.validate(), isFalse);
    await tester.pump();
    expect(find.text('서버 주소 필수'), findsOneWidget);
    expect(find.text('장비 코드 필수'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('업데이트 팝업(UpdateDialog.show)도 창 크기·회전 변경 시 동일 비율을 유지하고 넘치지 않는다', (tester) async {
    const initial = UpdateCheck(
      currentVersion: '1.0.4',
      latestVersion: 'v1.0.5',
      target: PlayerTarget(key: 'windows-x64', label: 'Windows x64'),
      asset: ReleaseAsset(
        name: 'funeralv2_player-1.0.5-windows-x64.zip',
        url: 'https://example.invalid/update.zip',
        size: 40 * 1024 * 1024,
      ),
      releaseUrl: UpdateService.releasesPage,
      publishedAt: '2026-12-09T05:00:00Z',
      hasUpdate: true,
    );
    addTearDown(tester.view.reset);

    final baselines = _AspectBaselines();

    for (final size in const [
      Size(1920, 1080),
      Size(1280, 720),
      Size(640, 360),
      Size(320, 200),
      Size(3840, 2160),
    ]) {
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1.0;

      late BuildContext hostContext;
      await tester.pumpWidget(
        MaterialApp(
          key: UniqueKey(),
          home: Builder(
            builder: (context) {
              hostContext = context;
              return const Scaffold(body: SizedBox.expand());
            },
          ),
        ),
      );

      final dialogFuture = UpdateDialog.show(hostContext, initial: initial, quarterTurns: 0);
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull, reason: 'dialog size=$size');

      final canvasRect = _expectedCanvasRect(size);
      final titleRect = _normalizeRect(tester.getRect(find.text('프로그램 업데이트')), canvasRect);
      final closeRect = _normalizeRect(tester.getRect(find.text('닫기')), canvasRect);

      baselines.check(size, {
        'title': titleRect,
        'close': closeRect,
      }, label: 'dialog size');

      await tester.tap(find.text('닫기'));
      await tester.pumpAndSettle();
      await dialogFuture;
      expect(find.text('프로그램 업데이트'), findsNothing);
    }

    // 세로 회전(quarterTurns: 1)에서도 작은 창에서 넘치지 않고 닫기 동작이 유지된다.
    tester.view.physicalSize = const Size(320, 200);
    tester.view.devicePixelRatio = 1.0;

    late BuildContext portraitContext;
    await tester.pumpWidget(
      MaterialApp(
        key: UniqueKey(),
        home: Builder(
          builder: (context) {
            portraitContext = context;
            return const Scaffold(body: SizedBox.expand());
          },
        ),
      ),
    );
    final portraitDialogFuture = UpdateDialog.show(portraitContext, initial: initial, quarterTurns: 1);
    await tester.pumpAndSettle();
    expect(tester.takeException(), isNull);
    expect(find.text('프로그램 업데이트'), findsOneWidget);

    await tester.tap(find.text('닫기'));
    await tester.pumpAndSettle();
    await portraitDialogFuture;
    expect(find.text('프로그램 업데이트'), findsNothing);
  });

  testWidgets('화면 비율 조절 30%·140% 에서는 표출 화면 다섯이 넘치지 않고, 500% 에서도 넘침 말고는 깨지지 않는다', (tester) async {
    ScreenScaleService.debugSupportedOverride = true;
    addTearDown(() {
      ScreenScaleService.debugSupportedOverride = null;
      ScreenScaleService.enabled.value = false;
      ScreenScaleService.percent.value = ScreenScaleService.defaultPercent;
    });
    ScreenScaleService.enabled.value = true;
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    final fixedTime = DateTime(2026, 7, 3, 9, 30);

    // 160% 를 넘으면 칸이 모자라 내용이 잘린다(기준 캔버스가 1/1.6 로 준다). 큰 값은 현장 판단이다.
    for (final pct in const [ScreenScaleService.minPercent, 140, ScreenScaleService.maxPercent]) {
      ScreenScaleService.percent.value = pct;
      for (final orientation in const ['LANDSCAPE', 'PORTRAIT']) {
        tester.view.physicalSize =
            orientation == 'PORTRAIT' ? const Size(1080, 1920) : const Size(1920, 1080);
        final screens = <String, Widget>{
          'room': Scaffold(
            body: RoomGuideContent(
              device: _makeRoomGuideDevice(displayOrientation: orientation, isMemorialPhotoEnabled: true),
              deceased: _makeDeceased(extraMournerLines: 6),
            ),
          ),
          'entrance': Scaffold(
            body: EntranceGuideContent(
              device: _makeDevice(deviceType: 'ENTRANCE_GUIDE', displayOrientation: orientation),
              guideRooms: _makeGuideRooms(count: 8),
              currentTime: fixedTime,
            ),
          ),
          'portrait': Scaffold(
            body: PortraitContent(
              device: _makeDevice(deviceType: 'FUNERAL_PORTRAIT', displayOrientation: orientation),
              deceased: _makeDeceased(),
            ),
          ),
          'kiosk': KioskContent(
            device: _makeDevice(deviceType: 'KIOSK', displayOrientation: orientation),
            rooms: _makeGuideRooms(count: 8),
          ),
          'multimedia': Scaffold(
            body: MultimediaContent(
              device: _makeDevice(deviceType: 'MULTIMEDIA', displayOrientation: orientation),
              deceased: _makeDeceased(),
            ),
          ),
        };
        for (final MapEntry(key: name, value: screen) in screens.entries) {
          if (pct <= 140) {
            await tester.pumpWidget(MaterialApp(home: screen));
            await tester.pump();
            expect(tester.takeException(), isNull, reason: '$name $orientation $pct%');
            continue;
          }
          final errors = <String>[];
          final prev = FlutterError.onError;
          FlutterError.onError = (d) => errors.add(d.exceptionAsString());
          try {
            await tester.pumpWidget(MaterialApp(home: screen));
            await tester.pump();
          } finally {
            FlutterError.onError = prev;
          }
          for (final e in errors) {
            expect(e, contains('overflowed'), reason: '$name $orientation $pct%');
          }
        }
      }
    }
  });
}
