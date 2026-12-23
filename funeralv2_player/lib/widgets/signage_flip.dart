import 'dart:math' as math;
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

/// 임의 각도(0~359°) 회전 후 좌우·위아래 반전을 적용한다.
///
/// 90° 배수(0·90·180·270°)는 기존 [rotatedWithFlip] ([RotatedBox])을 그대로 써서
/// 상자 치수 맞바꿈과 위젯 트리 호환성을 유지하고, 그 외 각도(예: 15°·45°·315°)는
/// 중심 기준 [Transform.rotate] 후 반전 [Transform] 을 덧입힌다.
/// 포털 웹 미리보기(`DeviceScreenView.RotatedBoxStyle`)와 같은 순서(회전 먼저, 뒤집기 나중)다.
Widget rotatedDegreesWithFlip({
  required int degrees,
  required bool flipHorizontal,
  required bool flipVertical,
  required Widget child,
}) {
  final int norm = ((degrees % 360) + 360) % 360;
  if (norm % 90 == 0) {
    return rotatedWithFlip(
      quarterTurns: norm ~/ 90,
      flipHorizontal: flipHorizontal,
      flipVertical: flipVertical,
      child: child,
    );
  }

  final Widget rotated = Transform.rotate(
    angle: norm * math.pi / 180.0,
    alignment: Alignment.center,
    child: child,
  );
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
