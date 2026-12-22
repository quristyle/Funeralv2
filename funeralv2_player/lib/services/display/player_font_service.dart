import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../player/player_build.dart';

/// 설정 화면 「글꼴」의 선택지.
///
/// 「시스템」은 OS 글꼴이 아니라 지금까지 쓰던 앱 기본 글꼴(번들 NanumGothic)이다 —
/// Linux 에서 OS 기본 글꼴로 돌리면 한글이 두부(□)로 나온다.
enum PlayerFont {
  system('system', '시스템', null),
  myeongjo1('myeongjo1', '명조1', 'ChosunMyeongjo'),
  myeongjo2('myeongjo2', '명조2', 'ChosunShinMyeongjo'),
  myeongjo3('myeongjo3', '명조3', 'ChosunGulgeunMyeongjo');

  const PlayerFont(this.key, this.label, this.family);

  /// SharedPreferences 에 들어가는 값. 이름을 바꾸면 기존 기기 선택이 풀린다.
  final String key;
  final String label;

  /// pubspec 의 family 이름. null 이면 테마 기본 글꼴을 그대로 쓴다.
  final String? family;

  /// 이 빌드에 글꼴 파일이 실려 있는가. 경량 빌드는 조선 글꼴 3종(36MB)을 빼므로
  /// 「시스템」만 남는다 — 없는 글꼴을 고르면 글자가 두부(□)가 된다.
  bool get available => family == null || !PlayerBuild.liteFonts;

  /// 이 빌드에서 고를 수 있는 것만.
  static List<PlayerFont> get availableValues =>
      PlayerFont.values.where((f) => f.available).toList();

  /// 저장된 값이 이 빌드에 없는 글꼴이면 「시스템」으로 돌린다 —
  /// 정식 빌드에서 명조를 골라 둔 기기를 경량 빌드로 갈아끼운 경우가 여기다.
  static PlayerFont fromKey(String? key) => PlayerFont.values
      .firstWhere((f) => f.key == key && f.available, orElse: () => PlayerFont.system);
}

/// 표출 화면 글꼴 선택. 저장하는 즉시 [current] 를 듣는 화면이 다시 그려진다.
class PlayerFontService {
  PlayerFontService._();

  static const String prefsKey = 'playerFont';

  /// 명조에 없는 글자(드문 한자·기호)는 기본 글꼴로 그린다.
  static const String fallbackFamily = 'NanumGothic';

  static final ValueNotifier<PlayerFont> current = ValueNotifier(PlayerFont.system);

  static Future<void> load() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      current.value = PlayerFont.fromKey(prefs.getString(prefsKey));
    } catch (e) {
      debugPrint('[PlayerFont] 불러오기 실패, 기본 글꼴 사용: $e');
    }
  }

  static Future<void> save(PlayerFont font) async {
    current.value = font;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(prefsKey, font.key);
  }
}

/// 아래 표출 화면 전체에 고른 글꼴을 건다.
///
/// 설정 화면은 이 바깥이라 늘 기본 글꼴이다. TextStyle 에 fontFamily 를 직접 적은 곳은
/// 이 선택을 덮으므로, 표출 화면에서는 fontFamily 를 적지 않는다.
class PlayerFontScope extends StatelessWidget {
  const PlayerFontScope({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) {
    return ValueListenableBuilder<PlayerFont>(
      valueListenable: PlayerFontService.current,
      child: child,
      builder: (context, font, child) {
        // 「시스템」이어도 같은 모양의 트리를 돌려준다. 모양이 바뀌면 아래 화면의 상태
        // (SignalR 연결·재생 위치)가 통째로 새로 만들어진다.
        final family = font.family;
        final theme = Theme.of(context);
        final fallback = family == null ? null : const [PlayerFontService.fallbackFamily];
        return Theme(
          data: theme.copyWith(
            textTheme: theme.textTheme.apply(fontFamily: family, fontFamilyFallback: fallback),
            primaryTextTheme:
                theme.primaryTextTheme.apply(fontFamily: family, fontFamilyFallback: fallback),
          ),
          // Material 바깥에서 그려지는 Text 도 같은 글꼴을 받도록 기본 문체에도 건다.
          child: DefaultTextStyle.merge(
            style: TextStyle(fontFamily: family, fontFamilyFallback: fallback),
            child: child!,
          ),
        );
      },
    );
  }
}
