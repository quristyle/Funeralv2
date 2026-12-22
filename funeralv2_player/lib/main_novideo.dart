import 'package:flutter/material.dart';

import 'app.dart';

/// [앱의 시작점 — 영상 없는 경량 빌드]
///
/// X96 Mini(S905W · 1GB) 처럼 소프트웨어 디코딩으로 영상을 돌릴 수 없는 장비용이다.
/// **이 파일에서 `package:media_kit` 로 가는 길이 하나도 없어야 한다** —
/// 그래야 pubspec 에서 media_kit 를 걷어낸 채 빌드되고 libmpv 가 사라진다.
/// 재생 엔진을 꽂지 않으므로 영상·추모곡 호출은 전부 빈 동작이 된다.
///
///   bash packaging/build_novideo.sh <버전>
void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await runPlayerApp();
}
