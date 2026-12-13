import 'dart:io';
import 'package:flutter/foundation.dart';

/// [디스플레이 출력 제어 서비스]
///
/// 출력 해상도는 시스템(컴포지터·EDID 선호 모드)이 정한 것을 그대로 쓰고,
/// 여기서는 원격 지시로 모니터 전원만 끄고 켠다.
///
/// 라즈베리파이(Wayland/cage) 환경의 wlr-randr 에 기대므로
/// 다른 플랫폼에서는 [isSupported] 가 false 를 반환한다.
class DisplayModeService {
  /// 기본 출력 커넥터. 환경변수 PLAYER_OUTPUT 으로 덮어쓸 수 있다.
  static String get _defaultOutput =>
      Platform.environment['PLAYER_OUTPUT'] ?? 'HDMI-A-1';

  /// 이 플랫폼에서 출력 제어를 지원하는지 여부
  static bool get isSupported => !kIsWeb && Platform.isLinux;

  /// 실제 출력 커넥터 이름을 조회한다. 실패 시 기본값을 돌려준다.
  /// wlr-randr 의 첫 줄이 커넥터 이름으로 시작한다. (예: `HDMI-A-1 "..."`)
  static Future<String> detectOutput() async {
    if (!isSupported) return _defaultOutput;
    try {
      final result = await Process.run('wlr-randr', const []);
      if (result.exitCode == 0) {
        for (final line in (result.stdout as String).split('\n')) {
          if (line.isEmpty || line.startsWith(' ')) continue;
          final name = line.split(' ').first.trim();
          if (name.isNotEmpty) return name;
        }
      }
    } catch (e) {
      debugPrint('[DisplayMode] 커넥터 조회 실패: $e');
    }
    return _defaultOutput;
  }

  /// [모니터 전원 제어]
  ///
  /// 원격에서 화면을 완전히 끄고 켜기 위한 기능이다.
  /// `wlr-randr --off` 는 출력을 비활성화해 패널로 가는 신호를 끊으므로,
  /// 모니터가 실제로 대기 상태로 들어간다(백라이트 소등). 앱은 계속 살아 있다.
  static Future<bool> setScreenPower(bool on) async {
    if (!isSupported) {
      debugPrint('[DisplayMode] 이 플랫폼에서는 모니터 전원 제어를 지원하지 않는다.');
      return false;
    }

    final output = await detectOutput();
    try {
      final result = await Process.run(
        'wlr-randr',
        ['--output', output, on ? '--on' : '--off'],
      );

      if (result.exitCode != 0) {
        debugPrint('[DisplayMode] 모니터 전원 ${on ? "ON" : "OFF"} 실패: ${result.stderr}');
        return false;
      }

      debugPrint('[DisplayMode] 모니터 전원 ${on ? "ON" : "OFF"} 완료 ($output)');
      return true;
    } catch (e) {
      debugPrint('[DisplayMode] 모니터 전원 제어 오류: $e');
      return false;
    }
  }
}
