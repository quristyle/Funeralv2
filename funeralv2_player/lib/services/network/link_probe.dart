import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;

import '../platform/browser_host.dart';

/// 한 번 재 본 결과.
class ProbeResult {
  final bool ok;
  final String detail;
  final DateTime checkedAt;

  ProbeResult(this.ok, this.detail) : checkedAt = DateTime.now();
}

/// [연결 확인]
///
/// 망 인터페이스가 살아 있는지가 아니라 **실제 요청이 오가는지**를 본다 —
/// 공유기에는 붙었는데 바깥이 막힌 현장에서도 플레이어는 캐시로 계속 재생해서,
/// 인터페이스만 보면 「연결됨」으로 보인다.
class LinkProbe {
  static const Duration _timeout = Duration(seconds: 4);

  /// 내용 없이 204 만 주는 공개 주소들. 하나라도 닿으면 인터넷이 된다고 본다.
  /// 둘을 두는 것은 한 회사가 막히거나 느린 망이 있어서다.
  static const List<String> internetTargets = [
    'https://www.gstatic.com/generate_204',
    'https://cp.cloudflare.com/generate_204',
  ];

  /// 서버가 장비 없는 코드에 404 를 주는 경로. 응답이 오기만 하면 닿은 것이다.
  static const String serverHealthPath = '/api/funeral/building/device/code/HEALTH_CHECK';

  static Future<ProbeResult> internet({http.Client? client}) async {
    if (kIsWeb && client == null) {
      // 브라우저판은 응답 코드를 못 읽는다(204 판정 불가) — 닿는지까지만 본다.
      for (final target in internetTargets) {
        if (await BrowserHost.reachableNoCors(target, _timeout)) return ProbeResult(true, '연결됨');
      }
      return ProbeResult(false, '끊김');
    }
    final c = client ?? http.Client();
    try {
      for (final target in internetTargets) {
        try {
          final res = await c.get(Uri.parse(target)).timeout(_timeout);
          // 공유기 로그인 화면 같은 가로채기는 204 가 아닌 200·302 를 준다.
          if (res.statusCode == 204) return ProbeResult(true, '연결됨');
        } catch (_) {
          // 다음 주소로 넘어간다.
        }
      }
      return ProbeResult(false, '끊김');
    } finally {
      if (client == null) c.close();
    }
  }

  /// [baseUrl] 의 서버에 닿는지 본다.
  /// 500 미만은 서버(게이트웨이)가 받아서 답한 것이므로 닿은 것이다.
  /// 5xx 는 nginx 가 뒷단을 못 찾았거나(502) 서버가 앓는 것이라 실패로 본다.
  static Future<ProbeResult> server(String baseUrl, {http.Client? client}) async {
    var base = baseUrl.trim();
    if (base.isEmpty) return ProbeResult(false, '서버 주소 없음');
    if (base.endsWith('/')) base = base.substring(0, base.length - 1);

    final c = client ?? http.Client();
    try {
      final res = await c.get(Uri.parse('$base$serverHealthPath')).timeout(_timeout);
      if (res.statusCode < 500) return ProbeResult(true, '서버 통신 가능 (정상)');
      return ProbeResult(false, '서버 응답 오류 (HTTP ${res.statusCode})');
    } catch (_) {
      return ProbeResult(false, '접속 실패: 서버가 꺼져있거나 주소가 잘못되었습니다.');
    } finally {
      if (client == null) c.close();
    }
  }
}
