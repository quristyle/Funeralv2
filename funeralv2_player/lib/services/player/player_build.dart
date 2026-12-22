/// [빌드 갈래 플래그]
///
/// `--dart-define` 으로 켠다. 왜 런타임 플래그만으로는 모자라고 엔트리포인트·pubspec 까지
/// 갈라야 하는지는 docs/player-novideo-build.md 2절에 있다.
///
///   flutter build linux --release -t lib/main_novideo.dart \
///     --dart-define=PLAYER_NO_VIDEO=1 --dart-define=PLAYER_LITE_FONTS=1
class PlayerBuild {
  const PlayerBuild._();

  /// `1` 과 `true` 를 모두 받는다. `bool.fromEnvironment` 는 `true` 만 받아서
  /// 현장에서 `=1` 로 적은 것이 조용히 꺼지는 일이 있었다.
  static const bool noVideo = bool.fromEnvironment('PLAYER_NO_VIDEO') ||
      String.fromEnvironment('PLAYER_NO_VIDEO') == '1';

  /// 조선일보 글꼴 3종(36MB)을 자산에서 뺀 빌드인가.
  static const bool liteFonts = bool.fromEnvironment('PLAYER_LITE_FONTS') ||
      String.fromEnvironment('PLAYER_LITE_FONTS') == '1';

  /// 릴리스 자산 이름에 들어가는 갈래 표식. 정식 빌드는 빈 문자열.
  static String get assetVariant => noVideo ? 'novideo' : '';

  /// 환경설정 「앱 버전」 줄에 덧붙이는 설명. 정식 빌드는 null.
  static String? get label => noVideo ? '경량(영상·추모곡 없음)' : null;
}
