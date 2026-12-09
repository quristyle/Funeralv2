import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:funeralv2_player/models/device_models.dart';
import 'package:funeralv2_player/pages/guide/entrance_guide_view.dart';
import 'package:funeralv2_player/pages/guide/room_guide_view.dart';
import 'package:funeralv2_player/pages/kiosk/kiosk_view.dart';
import 'package:funeralv2_player/pages/multimedia/multimedia_view.dart';
import 'package:funeralv2_player/pages/portrait/portrait_view.dart';
import 'package:funeralv2_player/services/display/player_font_service.dart';
import 'package:funeralv2_player/widgets/signage_viewport.dart';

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

/// FittedBox(BoxFit.contain) 가 뷰포트 안에 실제로 그린 캔버스 사각형을 계산한다.
Rect _expectedCanvasRect(Size viewportSize, Size designSize) {
  final scale = math.min(
    viewportSize.width / designSize.width,
    viewportSize.height / designSize.height,
  );
  final width = designSize.width * scale;
  final height = designSize.height * scale;
  final left = (viewportSize.width - width) / 2;
  final top = (viewportSize.height - height) / 2;
  return Rect.fromLTWH(left, top, width, height);
}

/// 화면 전역 좌표를 캔버스 기준 정규화 비율(0.0~1.0)로 변환한다.
Rect _normalizeRect(Rect globalRect, Rect canvasRect) {
  return Rect.fromLTWH(
    (globalRect.left - canvasRect.left) / canvasRect.width,
    (globalRect.top - canvasRect.top) / canvasRect.height,
    globalRect.width / canvasRect.width,
    globalRect.height / canvasRect.height,
  );
}

void main() {
  test('방향에 따라 기준 설계 해상도가 결정된다', () {
    expect(SignageViewport.designSizeFor(isPortrait: false), const Size(1920, 1080));
    expect(SignageViewport.designSizeFor(isPortrait: true), const Size(1080, 1920));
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

    List<Rect>? baseline;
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.landscapeDesignSize);
      final normalized = [
        for (final key in keys) _normalizeRect(tester.getRect(find.byKey(key)), canvasRect),
      ];

      if (baseline == null) {
        baseline = normalized;
      } else {
        for (int i = 0; i < keys.length; i++) {
          expect(normalized[i].left, closeTo(baseline[i].left, 1e-3), reason: 'size=$size box=$i left');
          expect(normalized[i].top, closeTo(baseline[i].top, 1e-3), reason: 'size=$size box=$i top');
          expect(normalized[i].width, closeTo(baseline[i].width, 1e-3), reason: 'size=$size box=$i width');
          expect(normalized[i].height, closeTo(baseline[i].height, 1e-3), reason: 'size=$size box=$i height');
        }
      }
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

    Rect? baselineBadge;
    Rect? baselineName;
    Rect? baselineMournerLabel;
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.landscapeDesignSize);
      final badgeRect = _normalizeRect(tester.getRect(find.text('JS VIP 1호실')), canvasRect);
      final nameRect = _normalizeRect(tester.getRect(find.text('故 홍동기 님')), canvasRect);
      final mournerLabelRect = _normalizeRect(tester.getRect(find.text('상 주')), canvasRect);

      if (baselineBadge == null) {
        baselineBadge = badgeRect;
        baselineName = nameRect;
        baselineMournerLabel = mournerLabelRect;
      } else {
        for (final pair in [
          ('badge', badgeRect, baselineBadge),
          ('name', nameRect, baselineName!),
          ('mournerLabel', mournerLabelRect, baselineMournerLabel!),
        ]) {
          expect(pair.$2.left, closeTo(pair.$3.left, 1e-3), reason: 'size=$size ${pair.$1} left');
          expect(pair.$2.top, closeTo(pair.$3.top, 1e-3), reason: 'size=$size ${pair.$1} top');
          expect(pair.$2.width, closeTo(pair.$3.width, 1e-3), reason: 'size=$size ${pair.$1} width');
          expect(pair.$2.height, closeTo(pair.$3.height, 1e-3), reason: 'size=$size ${pair.$1} height');
        }
      }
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
      Size(800, 600),
      Size(400, 700),
    ];

    Rect? baselineHeader;
    Rect? baselineClock;
    Rect? baselineRoom;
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.landscapeDesignSize);
      final headerRect = _normalizeRect(tester.getRect(find.text('1층 안내')), canvasRect);
      final clockRect = _normalizeRect(tester.getRect(find.text('14:30:00')), canvasRect);
      final roomRect = _normalizeRect(tester.getRect(find.text('1호실')), canvasRect);

      if (baselineHeader == null) {
        baselineHeader = headerRect;
        baselineClock = clockRect;
        baselineRoom = roomRect;
      } else {
        for (final pair in [
          ('header', headerRect, baselineHeader),
          ('clock', clockRect, baselineClock!),
          ('room', roomRect, baselineRoom!),
        ]) {
          expect(pair.$2.left, closeTo(pair.$3.left, 1e-3), reason: 'size=$size ${pair.$1} left');
          expect(pair.$2.top, closeTo(pair.$3.top, 1e-3), reason: 'size=$size ${pair.$1} top');
          expect(pair.$2.width, closeTo(pair.$3.width, 1e-3), reason: 'size=$size ${pair.$1} width');
          expect(pair.$2.height, closeTo(pair.$3.height, 1e-3), reason: 'size=$size ${pair.$1} height');
        }
      }
    }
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
      Size(800, 600),
      Size(400, 700),
    ];

    Rect? baselineName;
    Rect? baselineMourner;
    Rect? baselineOverlay;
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.landscapeDesignSize);
      final nameRect = _normalizeRect(tester.getRect(find.text('故 홍동기 魂靈')), canvasRect);
      final mournerRect = _normalizeRect(tester.getRect(find.text('상주 : 신현주')), canvasRect);
      final overlayRect = _normalizeRect(tester.getRect(find.text('삼가 고인의 명복을 빕니다')), canvasRect);

      if (baselineName == null) {
        baselineName = nameRect;
        baselineMourner = mournerRect;
        baselineOverlay = overlayRect;
      } else {
        for (final pair in [
          ('name', nameRect, baselineName),
          ('mourner', mournerRect, baselineMourner!),
          ('overlay', overlayRect, baselineOverlay!),
        ]) {
          expect(pair.$2.left, closeTo(pair.$3.left, 1e-3), reason: 'size=$size ${pair.$1} left');
          expect(pair.$2.top, closeTo(pair.$3.top, 1e-3), reason: 'size=$size ${pair.$1} top');
          expect(pair.$2.width, closeTo(pair.$3.width, 1e-3), reason: 'size=$size ${pair.$1} width');
          expect(pair.$2.height, closeTo(pair.$3.height, 1e-3), reason: 'size=$size ${pair.$1} height');
        }
      }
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
      Size(800, 600),
      Size(400, 700),
    ];

    Rect? baselineTitle;
    Rect? baselineTab;
    Rect? baselineRoom;
    Rect? baselinePager;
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.landscapeDesignSize);
      final titleRect = _normalizeRect(tester.getRect(find.text('JSINI 본사')), canvasRect);
      final tabRect = _normalizeRect(tester.getRect(find.text('호실안내(검색)')), canvasRect);
      final roomRect = _normalizeRect(tester.getRect(find.text('1호실')), canvasRect);
      final pagerRect = _normalizeRect(tester.getRect(find.text('1 / 2')), canvasRect);

      if (baselineTitle == null) {
        baselineTitle = titleRect;
        baselineTab = tabRect;
        baselineRoom = roomRect;
        baselinePager = pagerRect;
      } else {
        for (final pair in [
          ('title', titleRect, baselineTitle),
          ('tab', tabRect, baselineTab!),
          ('room', roomRect, baselineRoom!),
          ('pager', pagerRect, baselinePager!),
        ]) {
          expect(pair.$2.left, closeTo(pair.$3.left, 1e-3), reason: 'size=$size ${pair.$1} left');
          expect(pair.$2.top, closeTo(pair.$3.top, 1e-3), reason: 'size=$size ${pair.$1} top');
          expect(pair.$2.width, closeTo(pair.$3.width, 1e-3), reason: 'size=$size ${pair.$1} width');
          expect(pair.$2.height, closeTo(pair.$3.height, 1e-3), reason: 'size=$size ${pair.$1} height');
        }
      }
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
      Size(800, 600),
      Size(400, 700),
    ];

    Rect? baselineEmptyText;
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.landscapeDesignSize);
      final textRect = _normalizeRect(tester.getRect(find.text('추모 사진이 없습니다.')), canvasRect);

      if (baselineEmptyText == null) {
        baselineEmptyText = textRect;
      } else {
        expect(textRect.left, closeTo(baselineEmptyText.left, 1e-3), reason: 'size=$size left');
        expect(textRect.top, closeTo(baselineEmptyText.top, 1e-3), reason: 'size=$size top');
        expect(textRect.width, closeTo(baselineEmptyText.width, 1e-3), reason: 'size=$size width');
        expect(textRect.height, closeTo(baselineEmptyText.height, 1e-3), reason: 'size=$size height');
      }
    }

    // 세로형 및 빈 사진 목록에서도 비율 고정 및 무오버플로 확인
    final portraitDevice = _makeDevice(
      deviceType: 'MULTIMEDIA',
      displayOrientation: 'PORTRAIT',
      memorialPhotoEffect: 'SLIDE',
    );
    Rect? portraitBaseline;
    for (final size in const [Size(1080, 1920), Size(540, 960), Size(320, 200)]) {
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

      final canvasRect = _expectedCanvasRect(size, SignageViewport.portraitDesignSize);
      final textRect = _normalizeRect(tester.getRect(find.text('추모 사진이 없습니다.')), canvasRect);
      if (portraitBaseline == null) {
        portraitBaseline = textRect;
      } else {
        expect(textRect.left, closeTo(portraitBaseline.left, 1e-3), reason: 'portrait size=$size left');
        expect(textRect.top, closeTo(portraitBaseline.top, 1e-3), reason: 'portrait size=$size top');
        expect(textRect.width, closeTo(portraitBaseline.width, 1e-3), reason: 'portrait size=$size width');
        expect(textRect.height, closeTo(portraitBaseline.height, 1e-3), reason: 'portrait size=$size height');
      }
    }
  });
}
