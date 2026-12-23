import 'dart:io';
import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// 안드로이드 TV 의 화면 비율(표출 요소 크기) 조절.
///
/// 표출 화면은 해상도에 맞춰 자동 비율로 그려지는데, 같은 비율이라도 TV 크기·보는 거리에 따라
/// 글자·사진이 커 보이거나 작아 보인다. 화면을 확대하는 것이 아니라 `SignageViewport` 의 기준
/// 캔버스를 배율로 나눠 화면은 그대로 가득 채우고 요소 크기만 [percent] 배로 바꾼다.
/// 기본은 꺼짐(자동 — 100%)이고, 바꾸는 즉시 저장되고 다시 시작하지 않아도 먹는다.
class ScreenScaleService {
  ScreenScaleService._();

  /// SharedPreferences 열쇠. 이름을 바꾸면 기존 기기의 값이 풀린다.
  static const String enabledKey = 'screenScaleEnabled';
  static const String percentKey = 'screenScalePercent';

  static const int minPercent = 30;
  static const int maxPercent = 500;
  static const int defaultPercent = 100;

  static final ValueNotifier<bool> enabled = ValueNotifier(false);
  static final ValueNotifier<int> percent = ValueNotifier(defaultPercent);

  /// 화면 비율 조절을 다시 그리게 할 신호(켜기·값 둘 중 하나라도 바뀌면).
  static final Listenable changes = Listenable.merge([enabled, percent]);

  @visibleForTesting
  static bool? debugSupportedOverride;

  /// 안드로이드(TV 박스·태블릿)에서만 연다. 데스크톱은 창 크기, 브라우저는 확대로 맞춘다.
  static bool get isSupported =>
      debugSupportedOverride ?? (!kIsWeb && Platform.isAndroid);

  /// 지금 화면에 걸 배율. 꺼져 있거나 이 플랫폼이 아니면 1.0 이다.
  static double get effectiveScale =>
      isSupported && enabled.value ? percent.value / 100.0 : 1.0;

  static int clampPercent(int v) => v.clamp(minPercent, maxPercent);

  static Future<void> load() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      enabled.value = prefs.getBool(enabledKey) ?? false;
      percent.value = clampPercent(prefs.getInt(percentKey) ?? defaultPercent);
    } catch (e) {
      debugPrint('[ScreenScale] 불러오기 실패, 자동(100%)으로 시작: $e');
    }
  }

  static Future<void> setEnabled(bool value) async {
    enabled.value = value;
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setBool(enabledKey, value);
    } catch (e) {
      debugPrint('[ScreenScale] 저장 실패: $e');
    }
  }

  static Future<void> setPercent(int value) async {
    final v = clampPercent(value);
    percent.value = v;
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setInt(percentKey, v);
    } catch (e) {
      debugPrint('[ScreenScale] 저장 실패: $e');
    }
  }
}
