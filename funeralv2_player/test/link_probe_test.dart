import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:funeralv2_player/services/network/link_probe.dart';

/// [연결 판정 시험]
///
/// 운영 서버는 HEALTH_CHECK 코드에 404 를 준다(그런 장비가 없다).
/// 404 를 실패로 읽으면 맞는 주소를 넣어도 설정 화면이 늘 「끊김」이 된다.
void main() {
  group('서버', () {
    test('404 도 닿은 것이다', () async {
      final r = await LinkProbe.server('https://portal.jsini.co.kr/',
          client: MockClient((req) async {
        expect(req.url.toString(),
            'https://portal.jsini.co.kr/api/funeral/building/device/code/HEALTH_CHECK');
        return http.Response('', 404);
      }));
      expect(r.ok, isTrue);
    });

    test('401 도 닿은 것이다 (장비 인증이 켜진 서버)', () async {
      final r = await LinkProbe.server('https://x',
          client: MockClient((_) async => http.Response('', 401)));
      expect(r.ok, isTrue);
    });

    test('502 는 실패다 (nginx 가 뒷단을 못 찾음)', () async {
      final r = await LinkProbe.server('https://x',
          client: MockClient((_) async => http.Response('{}', 502)));
      expect(r.ok, isFalse);
    });

    test('예외는 실패다', () async {
      final r = await LinkProbe.server('https://x',
          client: MockClient((_) async => throw http.ClientException('끊김')));
      expect(r.ok, isFalse);
    });

    test('빈 주소·틀린 형식은 실패다', () async {
      expect((await LinkProbe.server('  ')).ok, isFalse);
      expect((await LinkProbe.server('http://[bad',
              client: MockClient((_) async => http.Response('', 200))))
          .ok, isFalse);
    });
  });

  group('인터넷', () {
    test('204 면 연결됨', () async {
      final r = await LinkProbe.internet(
          client: MockClient((_) async => http.Response('', 204)));
      expect(r.ok, isTrue);
    });

    test('첫 주소가 막혀도 둘째가 되면 연결됨', () async {
      final r = await LinkProbe.internet(client: MockClient((req) async {
        if (req.url.host == 'www.gstatic.com') throw http.ClientException('막힘');
        return http.Response('', 204);
      }));
      expect(r.ok, isTrue);
    });

    test('가로채기(200 로그인 화면)는 끊김', () async {
      final r = await LinkProbe.internet(
          client: MockClient((_) async => http.Response('<html>', 200)));
      expect(r.ok, isFalse);
    });
  });
}
