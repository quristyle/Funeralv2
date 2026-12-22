import 'dart:ui' as ui;

import 'package:flutter/widgets.dart';

/// [이미지 디코드 상한]
///
/// 사이니지가 받는 영정·배경 사진은 휴대폰으로 찍은 원본 그대로인 경우가 많다.
/// 4000×3000 JPEG 한 장이 RGBA 로 **약 48MB** 라서, 화면에 1920 폭으로 줄여 그릴
/// 것을 원본 해상도로 디코드해 메모리에 들고 있었다. 1GB 장비(X96 Mini)에서는
/// 이것이 제일 먼저 터진다.
///
/// `Image.file`/`Image.network` 의 `cacheWidth` 에 이 값을 건다 — 원본이 더 작으면
/// 확대하지 않으므로(`allowUpscaling: false`) 화질은 그대로다.
class PlayerImageBudget {
  const PlayerImageBudget._();

  /// 4K 패널까지는 원본 화질을 유지하되 그 위로는 자른다.
  static const int _hardCap = 2560;

  /// 화면을 읽기 전에 쓰는 값(첫 프레임·테스트).
  static const int _fallback = 1920;

  static int? _cached;

  /// 디코드 폭 상한(물리 픽셀). 화면 긴 변을 쓴다 — 세로 모니터로 90° 돌려
  /// 그리는 화면이 있어 짧은 변으로 잡으면 가로 영정이 흐려진다.
  static int get maxDecodeWidth {
    final cached = _cached;
    if (cached != null) return cached;
    try {
      final views = WidgetsBinding.instance.platformDispatcher.views;
      if (views.isEmpty) return _fallback;
      final ui.Size size = views.first.physicalSize;
      final longest = (size.width > size.height ? size.width : size.height).round();
      if (longest <= 0) return _fallback;
      return _cached = longest.clamp(640, _hardCap);
    } catch (_) {
      return _fallback;
    }
  }
}
