import 'dart:async';
import 'dart:js_interop';
import 'dart:js_interop_unsafe';

import 'package:flutter/foundation.dart';
import 'package:web/web.dart' as web;

/// 브라우저판 구현.
class BrowserHost {
  /// 설정 화면의 판 표시와 장비 기록에 쓰는 브라우저 이름.
  ///
  /// UA 는 서로를 흉내 내므로 **고유 표식부터** 본다 — Edge·웨일·삼성 인터넷·
  /// 오페라는 모두 「Chrome」 을, 크롬은 「Safari」 를 함께 적는다.
  static String browserName() {
    final ua = web.window.navigator.userAgent;
    if (ua.contains('Edg/') || ua.contains('EdgA/') || ua.contains('EdgiOS/')) return 'Edge';
    if (ua.contains('Whale/')) return 'Whale';
    if (ua.contains('SamsungBrowser/')) return 'Samsung Internet';
    if (ua.contains('OPR/') || ua.contains('Opera')) return 'Opera';
    if (ua.contains('Firefox/') || ua.contains('FxiOS/')) return 'Firefox';
    if (ua.contains('Chrome/') || ua.contains('CriOS/')) return 'Chrome';
    if (ua.contains('Safari/')) return 'Safari';
    return 'Browser';
  }

  static void reloadPage() => web.window.location.reload();

  static bool _keepOnStarted = false;
  static web.WakeLockSentinel? _sentinel;

  /// 화면이 꺼지지 않게 한다(Screen Wake Lock).
  ///
  /// 화면이 꺼지거나 탭이 가려지면 브라우저가 타이머를 늦추고 허브 연결이
  /// 끊겨 서버가 30초 뒤 OFFLINE 으로 본다 — 안드로이드판의 FLAG_KEEP_SCREEN_ON 과
  /// 같은 까닭이다. 잠금은 탭이 가려지면 브라우저가 풀어 버리므로 다시 보일 때 또 건다.
  /// 지원하지 않는 브라우저(옛 Firefox 등)에서는 조용히 넘어간다.
  static void keepScreenOn() {
    if (_keepOnStarted) return;
    _keepOnStarted = true;
    _acquire();
    web.document.addEventListener(
      'visibilitychange',
      ((web.Event _) {
        if (web.document.visibilityState == 'visible') _acquire();
      }).toJS,
    );
  }

  static Future<void> _acquire() async {
    try {
      final nav = web.window.navigator;
      if (!nav.has('wakeLock')) {
        debugPrint('[Browser] Screen Wake Lock 미지원 브라우저');
        return;
      }
      if (_sentinel != null && !_sentinel!.released) return;
      _sentinel = await nav.wakeLock.request('screen').toDart;
      debugPrint('[Browser] 화면 켜 두기 잠금 획득');
    } catch (e) {
      // 사용자 동작 전이거나 절전 정책에 막힌 경우. 다음 visibilitychange 때 다시 건다.
      debugPrint('[Browser] 화면 켜 두기 잠금 실패: $e');
    }
  }

  /// 키오스크(--kiosk)나 F11 로 이미 화면을 채운 경우도 전체화면으로 본다 —
  /// 그때는 fullscreenElement 가 비어 있다.
  static bool get isFullscreen {
    if (web.document.fullscreenElement != null) return true;
    final screen = web.window.screen;
    return web.window.innerHeight >= screen.height - 1 &&
        web.window.innerWidth >= screen.width - 1;
  }

  /// 남의 주소에 닿는지만 본다. 보통 요청은 CORS 머리가 없는 곳(generate_204 등)에서
  /// 늘 실패하므로 `no-cors` 로 보낸다 — 본문·코드는 못 읽고, 닿으면 풀리고 끊기면 거부된다.
  static Future<bool> reachableNoCors(String url, Duration timeout) async {
    try {
      await web.window
          .fetch(url.toJS, web.RequestInit(mode: 'no-cors', cache: 'no-store'))
          .toDart
          .timeout(timeout);
      return true;
    } catch (_) {
      return false;
    }
  }

  /// 사용자 누름 안에서만 먹는다(브라우저 규칙).
  static Future<void> requestFullscreen() async {
    try {
      await web.document.documentElement?.requestFullscreen().toDart;
    } catch (e) {
      debugPrint('[Browser] 전체화면 전환 실패: $e');
    }
    _acquire();
  }
}
