import 'package:flutter/material.dart';

/// 회전시킨 결과를 좌우·위아래로 뒤집어 돌려준다.
///
/// 합성 순서는 **회전 먼저, 뒤집기 나중**이다 — 포털의 웹 미리보기가 같은 순서로
/// 그리므로 순서를 바꾸면 미리보기와 실제 화면이 달라진다.
/// [flipHorizontal] 은 세로축 거울(좌우 반전), [flipVertical] 은 위아래 반전이다.
///
/// 둘 다 꺼져 있으면 [RotatedBox] 하나만 돌려주어 반전을 쓰지 않는 기기의
/// 위젯 트리가 예전과 똑같이 유지된다.
Widget rotatedWithFlip({
  required int quarterTurns,
  required bool flipHorizontal,
  required bool flipVertical,
  required Widget child,
}) {
  final Widget rotated = RotatedBox(quarterTurns: quarterTurns, child: child);
  if (!flipHorizontal && !flipVertical) return rotated;

  return Transform(
    alignment: Alignment.center,
    transform: Matrix4.diagonal3Values(
      flipHorizontal ? -1.0 : 1.0,
      flipVertical ? -1.0 : 1.0,
      1.0,
    ),
    child: rotated,
  );
}
