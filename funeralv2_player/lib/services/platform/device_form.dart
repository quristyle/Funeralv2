import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

/// 이 장비가 손에 드는 안드로이드(휴대폰·태블릿)인지.
///
/// TV 용 판을 휴대폰에 깔면 상태바가 화면 위에 얹히고, 1920×1080 기준으로 그린
/// 설정 화면이 손바닥만 한 화면에 통째로 줄어 글자가 읽히지 않는다. 그 둘을 가른다.
/// 판정은 네이티브(UiModeManager · leanback · 터치스크린)가 한다 — 논리 해상도로는
/// 960×540 으로 잡히는 TV 박스(Fire TV 등)와 휴대폰이 안 갈린다.
class DeviceForm {
  static const MethodChannel _channel = MethodChannel(
    'com.quristyle.funeralv2_player/device_info',
  );

  static bool _handheld = false;
  static bool get isHandheld => _handheld;

  @visibleForTesting
  static set debugHandheld(bool v) => _handheld = v;

  static Future<void> load() async {
    if (kIsWeb || defaultTargetPlatform != TargetPlatform.android) return;
    try {
      final tv = await _channel.invokeMethod<bool>('isTelevision');
      _handheld = tv == false;
    } catch (e) {
      debugPrint('[DeviceForm] 장비 종류 판정 실패(TV 로 본다): $e');
    }
  }

  /// 상태바·내비게이션 바를 숨긴다(쓸어내리면 잠깐 나왔다 다시 숨는다).
  /// 네이티브도 숨기지만, Flutter 는 화면이 다시 앞으로 올 때마다 자기가 마지막으로
  /// 받은 모드를 되돌려 놓으므로 여기서도 같은 모드를 알려 둔다.
  static Future<void> enterImmersive() async {
    if (kIsWeb || defaultTargetPlatform != TargetPlatform.android) return;
    try {
      await SystemChrome.setEnabledSystemUIMode(SystemUiMode.immersiveSticky);
    } catch (e) {
      debugPrint('[DeviceForm] 몰입 모드 실패: $e');
    }
  }
}
