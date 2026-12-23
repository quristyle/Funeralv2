import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:funeralv2_player/models/device_models.dart';
import 'package:funeralv2_player/pages/portrait/portrait_view.dart';

/// [문구 오버레이 글자 고르기·고정 레이어 시험]
///
/// 오버레이가 고인 성함·상주를 그릴 때 **고정 레이어와 한 글자도 다르면 안 된다** —
/// 다르면 같은 화면에 두 가지 표기가 섞인다.
/// 고정 레이어를 접는 규칙(TEXT 아닌 오버레이가 하나라도 있으면 접는다)도 함께 가른다 —
/// 잘못 접으면 자리를 잡지 않은 현장 기기에서 성함이 통째로 사라진다.
DeviceDto _device({
  String displayOrientation = 'LANDSCAPE',
  bool isDeceasedNameVisible = true,
  bool isFamilyContactVisible = true,
  List<DeviceTextOverlayDto> deviceTextOverlays = const [],
  List<DeviceRibbonDto> deviceRibbons = const [],
}) {
  return DeviceDto(
    id: 'dev-1',
    code: 'JSI-06-0007',
    name: '영정 사이니지',
    roomId: 'room-1',
    roomName: 'JS VIP 1호실',
    isVideoEnabled: false,
    isMusicEnabled: false,
    isMuted: true,
    isBackgroundImageEnabled: false,
    backgroundOrientation: 'HORIZONTAL',
    musicVolume: 50,
    isMemorialPhotoEnabled: false,
    isDeceasedNameVisible: isDeceasedNameVisible,
    isFamilyContactVisible: isFamilyContactVisible,
    isMemorialPhotoKeepAspectRatio: true,
    displayOrientation: displayOrientation,
    portraitOrientation: 'HORIZONTAL',
    videoOrientation: 'HORIZONTAL',
    deviceType: 'FUNERAL_PORTRAIT',
    photoVerticalAlignment: 'CENTER',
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
    deviceTextOverlays: deviceTextOverlays,
    deviceRibbons: deviceRibbons,
  );
}

DeceasedDto _deceased({
  String name = '홍동기',
  String? chiefMourner = '신현주',
  List<DeviceTextOverlayDto> deviceTextOverlays = const [],
  List<DeviceRibbonDto> deviceRibbons = const [],
}) {
  return DeceasedDto(
    id: 'dec-1',
    name: name,
    gender: 'M',
    age: 80,
    roomId: 'room-1',
    roomName: 'JS VIP 1호실',
    chiefMourner: chiefMourner,
    mourners: const [],
    deviceRibbons: deviceRibbons,
    deviceTextOverlays: deviceTextOverlays,
  );
}

DeviceTextOverlayDto _overlay({
  String id = 'ov-1',
  String sourceKind = 'TEXT',
  String textContent = '삼가 고인의 명복을 빕니다',
  double positionLeft = 10,
  double positionTop = 10,
  String? remark,
  bool flipHorizontal = false,
  bool flipVertical = false,
}) {
  return DeviceTextOverlayDto(
    id: id,
    deviceId: 'dev-1',
    textContent: textContent,
    sourceKind: sourceKind,
    fontSize: 3,
    fontColor: '#FFFFFF',
    backgroundColor: 'transparent',
    textAlign: 'center',
    fontWeight: 'bold',
    positionLeft: positionLeft,
    positionTop: positionTop,
    width: 40,
    height: 10,
    remark: remark,
    flipHorizontal: flipHorizontal,
    flipVertical: flipVertical,
  );
}

Future<void> _pump(WidgetTester tester, DeviceDto device, DeceasedDto? deceased) {
  return tester.pumpWidget(
    MaterialApp(
      home: Scaffold(
        body: PortraitContent(device: device, deceased: deceased),
      ),
    ),
  );
}

void main() {
  group('오버레이 글자 고르기', () {
    test('TEXT 는 적어 둔 문구 그대로', () {
      expect(PortraitContent.overlayText(_overlay(), _deceased()), '삼가 고인의 명복을 빕니다');
    });

    test('DECEASED_NAME 은 고정 레이어와 같은 글자', () {
      final text = PortraitContent.overlayText(_overlay(sourceKind: 'DECEASED_NAME'), _deceased(name: '홍동기'));
      expect(text, '故 홍동기 魂靈');
      expect(text, PortraitContent.deceasedNameText('홍동기'));
    });

    test('CHIEF_MOURNER 는 고정 레이어와 같은 글자', () {
      final text = PortraitContent.overlayText(_overlay(sourceKind: 'CHIEF_MOURNER'), _deceased(chiefMourner: '신현주'));
      expect(text, '상주 : 신현주');
      expect(text, PortraitContent.chiefMournerText('신현주'));
    });

    test('고인이 없으면 성함 오버레이는 그리지 않는다', () {
      expect(PortraitContent.overlayText(_overlay(sourceKind: 'DECEASED_NAME'), null), isNull);
    });

    test('상주가 없거나 비어 있으면 상주 오버레이는 그리지 않는다', () {
      expect(PortraitContent.overlayText(_overlay(sourceKind: 'CHIEF_MOURNER'), _deceased(chiefMourner: null)), isNull);
      expect(PortraitContent.overlayText(_overlay(sourceKind: 'CHIEF_MOURNER'), _deceased(chiefMourner: '')), isNull);
    });
  });

  group('고정 레이어를 그릴지', () {
    test('오버레이가 없으면 그린다', () {
      expect(PortraitContent.usesFixedInfoLayer(const []), isTrue);
    });

    test('TEXT 오버레이만 있으면 그린다', () {
      expect(PortraitContent.usesFixedInfoLayer([_overlay(), _overlay(id: 'ov-2')]), isTrue);
    });

    test('TEXT 가 아닌 오버레이가 하나라도 있으면 접는다', () {
      expect(
        PortraitContent.usesFixedInfoLayer([_overlay(), _overlay(id: 'ov-2', sourceKind: 'CHIEF_MOURNER')]),
        isFalse,
      );
    });
  });

  group('화면에 실제로 그려지는 글자', () {
    testWidgets('자리를 잡지 않은 기기는 예전과 같이 고정 레이어를 그린다', (tester) async {
      await _pump(tester, _device(), _deceased());

      expect(find.text('故 홍동기 魂靈'), findsOneWidget);
      expect(find.text('상주 : 신현주'), findsOneWidget);
    });

    testWidgets('TEXT 오버레이만 있어도 고정 레이어는 그대로 그린다', (tester) async {
      await _pump(tester, _device(), _deceased(deviceTextOverlays: [_overlay()]));

      expect(find.text('故 홍동기 魂靈'), findsOneWidget);
      expect(find.text('상주 : 신현주'), findsOneWidget);
      expect(find.text('삼가 고인의 명복을 빕니다'), findsOneWidget);
    });

    testWidgets('성함·상주 오버레이를 잡으면 고정 레이어가 사라지고 글자는 한 번만 나온다', (tester) async {
      final overlays = [
        _overlay(id: 'ov-name', sourceKind: 'DECEASED_NAME', positionTop: 10),
        _overlay(id: 'ov-mourner', sourceKind: 'CHIEF_MOURNER', positionTop: 30),
      ];
      await _pump(tester, _device(), _deceased(deviceTextOverlays: overlays));

      expect(find.text('故 홍동기 魂靈'), findsOneWidget);
      expect(find.text('상주 : 신현주'), findsOneWidget);
    });

    testWidgets('성함 오버레이만 옮겨도 상주 연락처가 켜져 있으면 상주는 고정 자리에 유지된다', (tester) async {
      await _pump(
        tester,
        _device(isDeceasedNameVisible: true, isFamilyContactVisible: true),
        _deceased(deviceTextOverlays: [_overlay(id: 'ov-name', sourceKind: 'DECEASED_NAME')]),
      );

      expect(find.text('故 홍동기 魂靈'), findsOneWidget);
      expect(find.text('상주 : 신현주'), findsOneWidget);
    });

    testWidgets('영정사진 탭에서 고인 이름·상주 연락처를 끄면 오버레이가 있어도 숨긴다', (tester) async {
      final overlays = [
        _overlay(id: 'ov-name', sourceKind: 'DECEASED_NAME', positionTop: 10),
        _overlay(id: 'ov-mourner', sourceKind: 'CHIEF_MOURNER', positionTop: 30),
        _overlay(id: 'ov-text', positionTop: 50),
      ];
      await _pump(
        tester,
        _device(isDeceasedNameVisible: false, isFamilyContactVisible: false, deviceTextOverlays: overlays),
        _deceased(),
      );

      expect(find.text('故 홍동기 魂靈'), findsNothing);
      expect(find.text('상주 : 신현주'), findsNothing);
      expect(find.text('삼가 고인의 명복을 빕니다'), findsOneWidget);
    });

    testWidgets('상주가 없으면 그 오버레이만 빠지고 나머지는 그대로', (tester) async {
      final overlays = [
        _overlay(id: 'ov-name', sourceKind: 'DECEASED_NAME', positionTop: 10),
        _overlay(id: 'ov-mourner', sourceKind: 'CHIEF_MOURNER', positionTop: 30),
        _overlay(id: 'ov-text', positionTop: 50),
      ];
      await _pump(tester, _device(), _deceased(chiefMourner: null, deviceTextOverlays: overlays));

      expect(tester.takeException(), isNull);
      expect(find.text('故 홍동기 魂靈'), findsOneWidget);
      expect(find.textContaining('상주'), findsNothing);
      expect(find.text('삼가 고인의 명복을 빕니다'), findsOneWidget);
    });

    testWidgets('고인이 배정되지 않은 기기는 성함 오버레이도 고정 레이어도 그리지 않는다', (tester) async {
      await _pump(
        tester,
        _device(deviceTextOverlays: [_overlay(id: 'ov-name', sourceKind: 'DECEASED_NAME')]),
        null,
      );

      expect(tester.takeException(), isNull);
      expect(find.textContaining('魂靈'), findsNothing);
    });
  });

  group('오버레이·리본 받는 길', () {
    test('기기 쪽에 있으면 기기 것을 쓴다', () {
      final fromDevice = _overlay(id: 'ov-device');
      final fromDeceased = _overlay(id: 'ov-deceased');
      final list = effectiveTextOverlays(
        _device(deviceTextOverlays: [fromDevice]),
        _deceased(deviceTextOverlays: [fromDeceased]),
      );
      expect(list.map((e) => e.id), ['ov-device']);
    });

    test('기기 쪽이 비어 있으면(구판 서버) 고인 것을 쓴다', () {
      final list = effectiveTextOverlays(_device(), _deceased(deviceTextOverlays: [_overlay(id: 'ov-deceased')]));
      expect(list.map((e) => e.id), ['ov-deceased']);
    });

    test('둘 다 없으면 빈 목록', () {
      expect(effectiveTextOverlays(_device(), _deceased()), isEmpty);
      expect(effectiveTextOverlays(null, null), isEmpty);
      expect(effectiveRibbons(null, null), isEmpty);
    });

    testWidgets('기기 쪽 오버레이만으로도 성함·상주 오버레이가 중복 없이 그려진다', (tester) async {
      await _pump(
        tester,
        _device(
          isDeceasedNameVisible: true,
          isFamilyContactVisible: false,
          deviceTextOverlays: [_overlay(id: 'ov-name', sourceKind: 'DECEASED_NAME')],
        ),
        _deceased(),
      );

      expect(find.text('故 홍동기 魂靈'), findsOneWidget);
      expect(find.text('상주 : 신현주'), findsNothing);
    });
  });

  group('오버레이 임의 각도 회전', () {
    test('remark 에서 임의 각도와 음수 각도를 0~359 로 정규화해 읽는다', () {
      expect(_overlay(remark: 'rotation:45').rotation, 45);
      expect(_overlay(remark: '메모 rotation:315').rotation, 315);
      expect(_overlay(remark: 'rotation:-90').rotation, 270);
      expect(_overlay(remark: 'rotation:360').rotation, 0);
    });

    testWidgets('90도 배수가 아닌 각도(45도)는 Transform.rotate 로 회전한다', (tester) async {
      await _pump(
        tester,
        _device(deviceTextOverlays: [_overlay(id: 'ov-rot', remark: 'rotation:45')]),
        _deceased(),
      );

      expect(tester.takeException(), isNull);
      expect(find.text('삼가 고인의 명복을 빕니다'), findsOneWidget);
      expect(
        find.ancestor(
          of: find.text('삼가 고인의 명복을 빕니다'),
          matching: find.byType(Transform),
        ),
        findsAtLeastNWidgets(1),
      );
    });
  });

  group('오버레이 반전', () {
    /// 반전이 꺼져 있으면 예전과 같은 트리여야 한다 — 뒤집기용 [Transform] 이 끼지 않는다.
    testWidgets('반전을 끄면 뒤집기 위젯이 끼지 않고, 켜면 하나 낀다', (tester) async {
      Future<int> countTransforms({required bool flip}) async {
        await _pump(
          tester,
          _device(),
          _deceased(deviceTextOverlays: [_overlay(flipHorizontal: flip, flipVertical: flip)]),
        );
        return tester
            .widgetList(find.ancestor(
              of: find.text('삼가 고인의 명복을 빕니다'),
              matching: find.byType(Transform),
            ))
            .length;
      }

      final plain = await countTransforms(flip: false);
      final flipped = await countTransforms(flip: true);
      expect(flipped, plain + 1);
    });
  });

  group('새 키의 기본값과 캐시 왕복', () {
    test('구판 서버 응답에는 키가 없어 기본값이 들어간다', () {
      final overlay = DeviceTextOverlayDto.fromJson(const {'id': 'ov-1', 'textContent': '문구'});
      expect(overlay.sourceKind, 'TEXT');
      expect(overlay.flipHorizontal, isFalse);
      expect(overlay.flipVertical, isFalse);

      final ribbon = DeviceRibbonDto.fromJson(const {'id': 'rb-1'});
      expect(ribbon.flipHorizontal, isFalse);
      expect(ribbon.flipVertical, isFalse);
    });

    test('sourceKind 가 빈 문자열이면 TEXT 로 본다', () {
      expect(DeviceTextOverlayDto.fromJson(const {'id': 'ov-1', 'sourceKind': ''}).sourceKind, 'TEXT');
    });

    test('로컬 캐시처럼 0/1 로 와도 읽는다', () {
      final overlay = DeviceTextOverlayDto.fromJson(const {'id': 'ov-1', 'flipHorizontal': 1, 'flipVertical': 0});
      expect(overlay.flipHorizontal, isTrue);
      expect(overlay.flipVertical, isFalse);
    });

    test('기기 캐시(toMap→fromJson)를 돌아도 오버레이·리본이 남는다', () {
      final device = _device(
        deviceTextOverlays: [_overlay(id: 'ov-1', sourceKind: 'CHIEF_MOURNER', flipHorizontal: true)],
        deviceRibbons: [
          DeviceRibbonDto(
            id: 'rb-1',
            deviceId: 'dev-1',
            mediaSourceId: 'ms-1',
            mediaSourceUrl: '/api/file/download/rb',
            positionLeft: 1,
            positionTop: 2,
            width: 3,
            height: 4,
            flipVertical: true,
          ),
        ],
      );

      final restored = DeviceDto.fromJson(device.toMap());
      expect(restored.deviceTextOverlays.single.sourceKind, 'CHIEF_MOURNER');
      expect(restored.deviceTextOverlays.single.flipHorizontal, isTrue);
      expect(restored.deviceRibbons.single.flipVertical, isTrue);
      expect(device.signageEquals(restored), isTrue);
    });

    test('오버레이가 바뀌면 기기 변경으로 잡힌다', () {
      final before = _device();
      final after = _device(deviceTextOverlays: [_overlay(sourceKind: 'DECEASED_NAME')]);
      expect(before.signageEquals(after), isFalse);
    });
  });
}
