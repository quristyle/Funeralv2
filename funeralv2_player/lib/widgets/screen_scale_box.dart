import 'package:flutter/material.dart';
import '../services/display/screen_scale_service.dart';

/// 앱 전체를 [ScreenScaleService.effectiveScale] 배율의 상자에 가운데 맞춰 그린다.
///
/// 크기를 변환(Transform)으로 바꾸지 않고 **배치 공간 자체**를 줄이거나 키우므로
/// 안쪽의 [SignageViewport] 가 그 공간에 맞춰 다시 배치한다 — 글자가 흐려지지 않는다.
/// 배율이 1.0 이어도 같은 트리 모양을 유지한다. 켜고 끌 때 모양이 바뀌면
/// 재생 중인 영상·화면 상태가 통째로 다시 만들어진다.
class ScreenScaleBox extends StatelessWidget {
  final Widget child;

  const ScreenScaleBox({super.key, required this.child});

  /// [available] 를 [scale] 배율로 줄이거나 키운 크기. 무한·0 이면 그대로 돌려준다.
  static Size scaledSize(Size available, double scale) {
    if (!available.width.isFinite ||
        !available.height.isFinite ||
        available.isEmpty) {
      return available;
    }
    return Size(available.width * scale, available.height * scale);
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: ScreenScaleService.changes,
      builder: (context, _) {
        final scale = ScreenScaleService.effectiveScale;
        return ColoredBox(
          color: Colors.black,
          child: ClipRect(
            child: LayoutBuilder(
              builder: (context, constraints) {
                final size = scaledSize(constraints.biggest, scale);
                final bounded = constraints.hasBoundedWidth && constraints.hasBoundedHeight;
                final mediaQuery = MediaQuery.maybeOf(context);
                return OverflowBox(
                  alignment: Alignment.center,
                  minWidth: bounded ? size.width : null,
                  maxWidth: bounded ? size.width : null,
                  minHeight: bounded ? size.height : null,
                  maxHeight: bounded ? size.height : null,
                  child: mediaQuery == null
                      ? child
                      : MediaQuery(
                          data: bounded ? mediaQuery.copyWith(size: size) : mediaQuery,
                          child: child,
                        ),
                );
              },
            ),
          ),
        );
      },
    );
  }
}
