import 'package:flutter/material.dart';
import 'package:media_kit/media_kit.dart';

import 'app.dart';
import 'services/player/media_player_service.dart';
import 'services/player/media_player_service_mpv.dart';
import 'services/player/player_build.dart';

/// [앱의 시작점 — 정식 빌드]
/// 영상·추모곡 엔진(media_kit)을 꽂고 공통 기동 절차로 넘긴다.
///
/// `--dart-define=PLAYER_NO_VIDEO=1` 을 주면 엔진을 꽂지 않는다. 다만 그것만으로는
/// **바이너리에서 libmpv 가 빠지지 않는다** — 그러려면 `lib/main_novideo.dart` 로
/// 빌드해야 한다(docs/player-novideo-build.md 2절).
void main() async {
  WidgetsFlutterBinding.ensureInitialized();

  if (!PlayerBuild.noVideo) {
    MediaKit.ensureInitialized();
    MediaPlayerService.installEngine(MpvMediaPlayerService.new);
  }

  await runPlayerApp();
}
