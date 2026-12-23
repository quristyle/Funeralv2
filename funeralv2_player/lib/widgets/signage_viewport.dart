import 'package:flutter/material.dart';
import '../services/display/screen_scale_service.dart';

/// 사이니지 콘텐츠를 기준 설계 크기(가로 1920×1080, 세로 1080×1920)로 배치한 뒤
/// 현재 창·모니터 크기에 맞춰 비율을 유지하며 확대·축소한다.
///
/// 창 비율이 기준과 다르면(16:10 패널 등) 캔버스의 짧은 쪽을 창 비율만큼 늘려 잡는다.
/// 요소는 한 배율로만 커지므로 찌그러지지 않고, 가장자리에 검은 띠도 남지 않는다.
/// 덕분에 같은 비율의 창끼리는 모든 요소의 상대 위치·크기·글자 크기가 그대로 유지된다.
///
/// 화면 비율 조절([ScreenScaleService])이 켜져 있으면 기준 캔버스를 배율로 나눠 잡는다 —
/// 화면은 그대로 가득 차고, 그 안의 글자·사진·칸만 배율만큼 커지거나 작아진다.
class SignageViewport extends StatelessWidget {
  /// 가로형 기준 설계 크기 (16:9 FHD).
  static const Size landscapeDesignSize = Size(1920, 1080);

  /// 세로형 기준 설계 크기 (9:16 FHD).
  static const Size portraitDesignSize = Size(1080, 1920);

  final bool isPortrait;
  final Size? designSize;
  final Widget child;

  /// 화면 비율 조절을 따를지. 환경설정·팝업은 끄고 쓴다 — 키운 값에 설정 화면이 넘쳐
  /// 되돌릴 단추를 못 누르게 되면 안 된다.
  final bool followScreenScale;

  const SignageViewport({
    super.key,
    required this.isPortrait,
    this.designSize,
    this.followScreenScale = true,
    required this.child,
  });

  /// 방향에 맞는 기준 캔버스 크기를 반환한다.
  static Size designSizeFor({required bool isPortrait}) =>
      isPortrait ? portraitDesignSize : landscapeDesignSize;

  /// 이 뷰포트가 사용하는 기준 캔버스 크기.
  Size get resolvedDesignSize =>
      designSize ?? designSizeFor(isPortrait: isPortrait);

  /// 요소를 [scale] 배로 그리기 위한 기준 캔버스. 캔버스가 작을수록 화면에 맞출 때 더 크게 늘어난다.
  static Size scaledDesignSize(Size designSize, double scale) {
    if (!scale.isFinite || scale <= 0 || scale == 1.0) return designSize;
    return Size(designSize.width / scale, designSize.height / scale);
  }

  /// 가용 공간 [available] 에 실제로 그릴 캔버스 크기.
  /// 기준 크기에서 한쪽 변만 늘려 창과 같은 비율로 만든다.
  static Size canvasSizeFor({
    required Size available,
    required Size designSize,
  }) {
    if (!available.width.isFinite ||
        !available.height.isFinite ||
        available.width <= 0 ||
        available.height <= 0) {
      return designSize;
    }

    final screenAspect = available.width / available.height;
    final designAspect = designSize.width / designSize.height;
    if ((screenAspect - designAspect).abs() < 1e-6) return designSize;

    return screenAspect > designAspect
        ? Size(designSize.height * screenAspect, designSize.height)
        : Size(designSize.width, designSize.width / screenAspect);
  }

  @override
  Widget build(BuildContext context) {
    if (!followScreenScale) return _buildCanvas(resolvedDesignSize);
    return ListenableBuilder(
      listenable: ScreenScaleService.changes,
      builder: (context, _) => _buildCanvas(
        scaledDesignSize(resolvedDesignSize, ScreenScaleService.effectiveScale),
      ),
    );
  }

  Widget _buildCanvas(Size designSize) {
    return LayoutBuilder(
      builder: (context, constraints) {
        final canvasSize = canvasSizeFor(
          available: constraints.biggest,
          designSize: designSize,
        );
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
      },
    );
  }
}
