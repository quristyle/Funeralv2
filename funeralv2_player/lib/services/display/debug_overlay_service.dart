import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// 표출 화면·환경설정 우하단의 debug 표시를 켜고 끈다.
///
/// 현장 화면에 글자가 뜨는 것이라 기본은 꺼짐이고, 바꾸는 즉시 [enabled] 를 듣는
/// 화면이 다시 그려져 설정을 빠져나가지 않아도 반영된다.
class DebugOverlayService {
  DebugOverlayService._();

  /// SharedPreferences 에 들어가는 값. 이름을 바꾸면 기존 기기 선택이 풀린다.
  static const String prefsKey = 'showDebugOverlay';

  static final ValueNotifier<bool> enabled = ValueNotifier(false);

  static Future<void> load() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      enabled.value = prefs.getBool(prefsKey) ?? false;
    } catch (e) {
      debugPrint('[DebugOverlay] 불러오기 실패, 꺼진 상태로 시작: $e');
    }
  }

  static Future<void> save(bool value) async {
    enabled.value = value;
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setBool(prefsKey, value);
    } catch (e) {
      debugPrint('[DebugOverlay] 저장 실패: $e');
    }
  }
}
