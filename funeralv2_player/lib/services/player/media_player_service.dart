import 'package:flutter/material.dart';

import '../../models/device_models.dart';
import 'player_build.dart';

/// [미디어 재생 서비스 — 얇은 파사드]
///
/// 영상·추모곡을 실제로 돌리는 구현은 `media_player_service_mpv.dart`(media_kit)에 있고,
/// 이 파일은 **`package:media_kit` 를 한 줄도 import 하지 않는다.**
/// 경량 빌드(`lib/main_novideo.dart`)는 구현을 꽂지 않아 [_NoMediaEngine] 이 남는다 —
/// 그러면 Dart 코드가 media_kit 에 닿지 않아 pubspec 에서 걷어낼 수 있다.
/// 까닭은 docs/player-novideo-build.md 2절.
abstract class MediaPlayerService {
  /// 지금 꽂혀 있는 엔진을 하나 만든다. 쓰는 쪽은 구현을 모른다.
  factory MediaPlayerService() => _factory();

  /// 구현이 상속할 때 쓰는 생성자.
  MediaPlayerService.base();

  static MediaPlayerService Function() _factory = _NoMediaEngine.new;
  static bool _engineInstalled = false;

  /// 엔트리포인트가 기동 때 한 번 부른다. 부르지 않으면 재생이 없는 갈래가 된다.
  static void installEngine(MediaPlayerService Function() factory) {
    _factory = factory;
    _engineInstalled = true;
  }

  /// 이 빌드가 영상을 돌릴 수 있는가. 설정 화면·자산 고르기·내려받기 판단에 쓴다.
  static bool get videoSupported => _engineInstalled && !PlayerBuild.noVideo;

  /// 이 빌드가 소리를 낼 수 있는가. 리눅스에서는 영상과 같은 libmpv 라 둘이 함께 간다.
  static bool get audioSupported => videoSupported;

  /// 배경 영상을 얹는 위젯. 영상이 없는 갈래는 아무것도 그리지 않는다.
  Widget buildVideoSurface({BoxFit fit = BoxFit.fill});

  Future<void> playVideo(String path, Function() onInitialized);
  Future<void> stopVideo();

  Future<void> playMusic(String path, double volume, {bool isMuted = false});
  Future<void> updateMusicVolume(double volume, {bool isMuted = false});
  Future<void> stopMusic();

  Future<void> dispose();
}

/// 재생 엔진이 없는 갈래. 부르면 조용히 아무것도 하지 않는다 —
/// 서버가 영상·추모곡을 켜 두어도 화면이 깨지지 않아야 한다.
class _NoMediaEngine extends MediaPlayerService {
  _NoMediaEngine() : super.base();

  @override
  Widget buildVideoSurface({BoxFit fit = BoxFit.fill}) => const SizedBox.shrink();

  @override
  Future<void> playVideo(String path, Function() onInitialized) async {}

  @override
  Future<void> stopVideo() async {}

  @override
  Future<void> playMusic(String path, double volume, {bool isMuted = false}) async {}

  @override
  Future<void> updateMusicVolume(double volume, {bool isMuted = false}) async {}

  @override
  Future<void> stopMusic() async {}

  @override
  Future<void> dispose() async {}
}

/// 서버가 켜 둔 설정과 **이 빌드가 실제로 할 수 있는 것**을 한자리에서 겹친다.
/// 내려받기까지 막아야 해서(8GB eMMC) 재생 직전이 아니라 판단 지점마다 이것을 본다.
extension DeviceMediaSupport on DeviceDto {
  bool get playsVideo => isVideoEnabled && MediaPlayerService.videoSupported;
  bool get playsMusic => isMusicEnabled && MediaPlayerService.audioSupported;
}
