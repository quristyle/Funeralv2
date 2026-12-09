import 'package:flutter/material.dart';

/// 사이니지 콘텐츠를 고정 기준 해상도(가로 1920×1080, 세로 1080×1920)로 배치한 뒤
/// 현재 창·모니터 크기에 맞춰 비율을 유지하며 확대·축소한다.
///
/// 모니터 해상도·배율(DPI)이나 Windows 창 크기가 바뀌어도 모든 요소의
/// 상대 위치·크기·글자 크기·줄바꿈이 동일하게 유지된다.
class SignageViewport extends StatelessWidget {
  /// 가로형 기준 설계 해상도 (16:9 FHD).
  static const Size landscapeDesignSize = Size(1920, 1080);

  /// 세로형 기준 설계 해상도 (9:16 FHD).
  static const Size portraitDesignSize = Size(1080, 1920);

  final bool isPortrait;
  final Size? designSize;
  final Widget child;

  const SignageViewport({
    super.key,
    required this.isPortrait,
    this.designSize,
    required this.child,
  });

  /// 방향에 맞는 기준 캔버스 크기를 반환한다.
  static Size designSizeFor({required bool isPortrait}) =>
      isPortrait ? portraitDesignSize : landscapeDesignSize;

  /// 이 뷰포트가 사용하는 실제 기준 캔버스 크기.
  Size get resolvedDesignSize =>
      designSize ?? designSizeFor(isPortrait: isPortrait);

  @override
  Widget build(BuildContext context) {
    final canvasSize = resolvedDesignSize;
    final mediaQuery = MediaQuery.maybeOf(context);

    final content = SizedBox(
      width: canvasSize.width,
      height: canvasSize.height,
      child: child,
    );

    // 캔버스 자체가 창 크기에 비례해 스케일되므로 OS 글자 배율의 이중 적용을 막는다.
    final scaledChild = mediaQuery == null
        ? content
        : MediaQuery(
            data: mediaQuery.copyWith(
              size: canvasSize,
              textScaler: TextScaler.noScaling,
            ),
            child: content,
          );

    return SizedBox.expand(
      child: FittedBox(
        fit: BoxFit.contain,
        alignment: Alignment.center,
        clipBehavior: Clip.hardEdge,
        child: scaledChild,
      ),
    );
  }
}
