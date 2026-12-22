import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:funeralv2_player/services/display/player_font_service.dart';
import 'package:funeralv2_player/services/player/media_player_service.dart';
import 'package:funeralv2_player/services/player/player_build.dart';
import 'package:funeralv2_player/widgets/player_image_budget.dart';

/// 영상 없는 경량 빌드(docs/player-novideo-build.md)가 기대는 약속들.
///
/// 여기 걸린 것이 깨지면 릴리스 때 조용히 libmpv 가 딸려 들어가거나
/// 장비에서 글자가 두부(□)가 된다 — 그때는 이미 늦다.
void main() {
  group('pubspec 표식', () {
    final pubspec = File('pubspec.yaml').readAsStringSync();

    test('packaging/build_novideo.sh 가 지우는 구간 표식이 그대로 있다', () {
      for (final name in ['media-engine', 'chosun-fonts']) {
        expect(pubspec, contains('# >>> $name'), reason: name);
        expect(pubspec, contains('# <<< $name'), reason: name);
      }
    });

    test('media_kit 의존이 모두 media-engine 구간 안에 있다', () {
      // 밖으로 새어 나간 것이 하나라도 있으면 pubspec 을 지워도 libmpv 가 링크된다.
      final block = _block(pubspec, 'media-engine');
      for (final line in pubspec.split('\n')) {
        if (line.trimLeft().startsWith('media_kit')) {
          expect(block, contains(line.trim()), reason: line.trim());
        }
      }
      expect(block, contains('media_kit:'));
      expect(block, contains('media_kit_video:'));
      expect(block, contains('media_kit_libs_video:'));
    });

    test('조선 글꼴 셋이 모두 chosun-fonts 구간 안에 있고 나눔고딕은 밖에 있다', () {
      final block = _block(pubspec, 'chosun-fonts');
      for (final family in const [
        'ChosunMyeongjo',
        'ChosunShinMyeongjo',
        'ChosunGulgeunMyeongjo',
      ]) {
        expect(block, contains('family: $family'), reason: family);
      }
      // 나눔고딕이 함께 지워지면 경량 빌드에서 한글이 통째로 두부가 된다.
      expect(block, isNot(contains('NanumGothic')));
      expect(pubspec, contains('family: NanumGothic'));
    });
  });

  group('글꼴 선택지', () {
    test('family 가 없는 「시스템」은 어느 빌드에서나 고를 수 있다', () {
      expect(PlayerFont.system.available, isTrue);
      expect(PlayerFont.availableValues, contains(PlayerFont.system));
    });

    test('고를 수 없는 글꼴은 목록에도 없고 저장값도 「시스템」으로 돌아온다', () {
      for (final font in PlayerFont.values) {
        if (font.available) continue;
        expect(PlayerFont.availableValues, isNot(contains(font)));
        expect(PlayerFont.fromKey(font.key), PlayerFont.system);
      }
    });

    test('조선 글꼴은 경량 빌드에서만 빠진다', () {
      expect(PlayerFont.myeongjo1.available, !PlayerBuild.liteFonts);
    });
  });

  group('재생 엔진 파사드', () {
    test('엔진을 꽂지 않으면 영상·추모곡이 꺼진 것으로 본다', () {
      // 테스트에서는 아무도 installEngine 을 부르지 않는다 = 경량 빌드와 같은 상태.
      expect(MediaPlayerService.videoSupported, isFalse);
      expect(MediaPlayerService.audioSupported, isFalse);
    });

    testWidgets('엔진이 없어도 재생 호출과 영상 자리가 조용히 넘어간다', (tester) async {
      final service = MediaPlayerService();
      await service.playVideo('/없는/영상.mp4', () {});
      await service.playMusic('/없는/추모곡.mp3', 50);
      await service.updateMusicVolume(10);
      await service.stopVideo();
      await service.stopMusic();

      await tester.pumpWidget(
        MaterialApp(home: Scaffold(body: service.buildVideoSurface())),
      );
      expect(tester.takeException(), isNull);
      await service.dispose();
    });
  });

  group('이미지 디코드 상한', () {
    testWidgets('화면 긴 변을 쓰고 4K 위로는 자른다', (tester) async {
      // 세로 모니터로 90° 돌려 그리는 화면이 있어 짧은 변으로 잡으면 안 된다.
      await tester.pumpWidget(const SizedBox.shrink());
      expect(PlayerImageBudget.maxDecodeWidth, greaterThanOrEqualTo(640));
      expect(PlayerImageBudget.maxDecodeWidth, lessThanOrEqualTo(2560));
    });
  });
}

/// `# >>> 이름` 과 `# <<< 이름` 사이.
String _block(String text, String name) {
  final start = text.indexOf('# >>> $name');
  final end = text.indexOf('# <<< $name');
  expect(start, greaterThanOrEqualTo(0), reason: name);
  expect(end, greaterThan(start), reason: name);
  return text.substring(start, end);
}
