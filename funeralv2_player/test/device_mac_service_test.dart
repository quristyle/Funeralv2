import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'package:funeralv2_player/services/network/device_mac_service.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  const channel = MethodChannel('com.quristyle.funeralv2_player/device_info');
  final messenger =
      TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;

  tearDown(() {
    messenger.setMockMethodCallHandler(channel, null);
  });

  group('isValidMac', () {
    test('표준 MAC 형식은 유효하다', () {
      expect(DeviceMacService.isValidMac('AA:BB:CC:DD:EE:FF'), isTrue);
      expect(DeviceMacService.isValidMac('9c-6b-00-11-22-33'), isTrue);
      expect(DeviceMacService.isValidMac('DA:4F:21:8B:93:0E'), isTrue);
    });

    test('무효·더미·안내 문구는 거절한다', () {
      expect(DeviceMacService.isValidMac(null), isFalse);
      expect(DeviceMacService.isValidMac(''), isFalse);
      expect(DeviceMacService.isValidMac('알 수 없음'), isFalse);
      expect(DeviceMacService.isValidMac('조회 중...'), isFalse);
      expect(DeviceMacService.isValidMac('00:00:00:00:00:00'), isFalse);
      expect(DeviceMacService.isValidMac('02:00:00:00:00:00'), isFalse);
      expect(DeviceMacService.isValidMac('FF:FF:FF:FF:FF:FF'), isFalse);
      expect(DeviceMacService.isValidMac('12:34:56'), isFalse);
    });
  });

  group('formatLocalAdminMac', () {
    test('IEEE 802 로컬 관리 유니캐스트 비트를 설정한다', () {
      final mac = DeviceMacService.formatLocalAdminMac([0x01, 0x23, 0x45, 0x67, 0x89, 0xAB]);
      // 0x01 -> (0x01 & 0xFE) | 0x02 = 0x02
      expect(mac, '02:23:45:67:89:AB');
      expect(DeviceMacService.isValidMac(mac), isTrue);
    });

    test('모두 0인 바이트도 02:00:00:00:00:00 을 피한다', () {
      final mac = DeviceMacService.formatLocalAdminMac([0, 0, 0, 0, 0, 0]);
      expect(mac, '02:00:00:00:00:01');
      expect(DeviceMacService.isValidMac(mac), isTrue);
    });
  });

  group('resolveAndroid', () {
    test('하드웨어 MAC 응답을 그대로 반환한다', () async {
      SharedPreferences.setMockInitialValues({});
      messenger.setMockMethodCallHandler(channel, (call) async {
        if (call.method == 'getDeviceIdentity') {
          return {'mac': 'aa:bb:cc:dd:ee:ff', 'source': 'hardware'};
        }
        return null;
      });

      final result = await DeviceMacService.resolveAndroid(channel: channel);
      expect(result.value, 'AA:BB:CC:DD:EE:FF');
      expect(result.source, DeviceMacSource.hardware);
      expect(result.isValid, isTrue);
      expect(result.isVirtual, isFalse);
    });

    test('Android 11+ ANDROID_ID 기반 가상 MAC 을 가상 출처로 반환한다', () async {
      SharedPreferences.setMockInitialValues({});
      messenger.setMockMethodCallHandler(channel, (call) async {
        if (call.method == 'getDeviceIdentity') {
          return {'mac': 'DA:4F:21:8B:93:0E', 'source': 'android_id'};
        }
        return null;
      });

      final result = await DeviceMacService.resolveAndroid(channel: channel);
      expect(result.value, 'DA:4F:21:8B:93:0E');
      expect(result.source, DeviceMacSource.androidId);
      expect(result.isValid, isTrue);
      expect(result.isVirtual, isTrue);
    });

    test('네이티브 채널이 실패하면 Flutter 저장소에 영구 가상 MAC 을 생성·유지한다', () async {
      SharedPreferences.setMockInitialValues({});
      messenger.setMockMethodCallHandler(channel, (call) async {
        throw PlatformException(code: 'UNAVAILABLE');
      });

      final first = await DeviceMacService.resolveAndroid(channel: channel);
      final second = await DeviceMacService.resolveAndroid(channel: channel);

      expect(first.isValid, isTrue);
      expect(first.source, DeviceMacSource.generated);
      expect(first.isVirtual, isTrue);
      expect(second.value, first.value);

      final firstByte = int.parse(first.value.substring(0, 2), radix: 16);
      expect(firstByte & 0x03, 0x02);
    });
  });
}
