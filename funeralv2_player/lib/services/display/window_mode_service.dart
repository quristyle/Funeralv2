import 'dart:io';
import 'dart:ui';

import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:window_manager/window_manager.dart';

/// [Windows 창 모드 — 「창조절과이동」]
///
/// 꺼짐(기본)은 사이니지 고정 창이다: 제목줄 숨김 + 전체화면.
/// 서버 주소가 localhost 이면 개발 장비로 보고 일반 창으로 둔다.
/// 켜짐은 제목줄이 있는 일반 창으로, 옮기고 크기를 바꿀 수 있다.
///
/// 「항상위표시」는 창 모드와 따로 간다 — 일반 창이든 고정 창이든 체크값 하나가 정한다.
///
/// 창 모드는 Windows 전용이다. Linux(라즈베리파이)는 main.dart 의 기존 길을 타고,
/// 항상위표시만 Windows·Linux 둘 다 받는다.
class WindowModeService with WindowListener {
  WindowModeService._();
  static final WindowModeService instance = WindowModeService._();

  static const String prefsKey = 'windowFreeMove';
  static const String _boundsKey = 'windowFreeBounds';
  static const String alwaysOnTopKey = 'windowAlwaysOnTop';

  static bool get isSupported => !kIsWeb && Platform.isWindows;
  static bool get isAlwaysOnTopSupported =>
      !kIsWeb && (Platform.isWindows || Platform.isLinux);

  bool _freeMove = false;
  bool _alwaysOnTop = true;
  bool _listening = false;

  static Future<bool> loadSaved() async {
    final prefs = await SharedPreferences.getInstance();
    return prefs.getBool(prefsKey) ?? false;
  }

  static Future<bool> loadAlwaysOnTop() async {
    final prefs = await SharedPreferences.getInstance();
    return prefs.getBool(alwaysOnTopKey) ?? true;
  }

  /// 설정 화면의 「항상위표시」 체크박스. 저장하고 곧바로 창에 적용한다.
  Future<void> setAlwaysOnTop(bool value) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setBool(alwaysOnTopKey, value);
    _alwaysOnTop = value;
    try {
      await windowManager.setAlwaysOnTop(value);
    } catch (e) {
      debugPrint('[WindowMode] 항상위표시 적용 실패: $e');
    }
  }

  static Future<bool> _isLocalServer() async {
    final prefs = await SharedPreferences.getInstance();
    final url = prefs.getString('serverBaseUrl') ?? '';
    return url.contains('localhost') || url.contains('127.0.0.1');
  }

  /// 앱 기동 시 저장된 값대로 창을 띄운다. windowManager.ensureInitialized() 뒤에 부른다.
  Future<void> applyOnStartup() async {
    _freeMove = await loadSaved();
    _alwaysOnTop = await loadAlwaysOnTop();
    final isLocal = await _isLocalServer();
    _ensureListening();

    final saved = _freeMove ? await _loadBounds() : null;
    final options = _freeMove
        ? WindowOptions(
            center: saved == null,
            backgroundColor: const Color(0xFF000000),
            titleBarStyle: TitleBarStyle.normal,
          )
        : isLocal
        ? const WindowOptions()
        : const WindowOptions(
            center: true,
            backgroundColor: Color(0xFF000000),
            skipTaskbar: false,
            titleBarStyle: TitleBarStyle.hidden,
          );

    await windowManager.waitUntilReadyToShow(options, () async {
      if (saved != null) await windowManager.setBounds(saved);
      await windowManager.show();
      await windowManager.focus();

      if (!_freeMove && !isLocal) {
        debugPrint('[WindowMode] 고정 창: 전체화면을 적용합니다. (항상위=$_alwaysOnTop)');
        // 창이 막 뜬 직후에 바로 전체화면을 걸면 크기가 반영되지 않는 일이 있어 잠깐 둔다.
        Future.delayed(const Duration(milliseconds: 200), () async {
          await windowManager.setFullScreen(true);
          await windowManager.setAlwaysOnTop(_alwaysOnTop);
        });
      } else {
        debugPrint('[WindowMode] 일반 창으로 띄웁니다. '
            '(창조절과이동=$_freeMove, 로컬=$isLocal, 항상위=$_alwaysOnTop)');
        await windowManager.setAlwaysOnTop(_alwaysOnTop);
      }
    });
  }

  /// 설정 화면의 체크박스. 저장하고 곧바로 창에 적용한다.
  Future<void> setFreeMove(bool value) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setBool(prefsKey, value);

    if (_freeMove && !value) await _saveBounds();
    _freeMove = value;

    try {
      if (value || await _isLocalServer()) {
        if (await windowManager.isFullScreen()) {
          await windowManager.setFullScreen(false);
        }
        await windowManager.setTitleBarStyle(TitleBarStyle.normal);
        await windowManager.setResizable(true);
        if (value) {
          final saved = await _loadBounds();
          if (saved != null) await windowManager.setBounds(saved);
        }
      } else {
        await windowManager.setTitleBarStyle(TitleBarStyle.hidden);
        await windowManager.setFullScreen(true);
      }
      // 전체화면을 오가면 창 관리자가 최상위 속성을 떨구는 일이 있어 체크값으로 다시 건다.
      await windowManager.setAlwaysOnTop(_alwaysOnTop);
    } catch (e) {
      debugPrint('[WindowMode] 창 모드 적용 실패: $e');
    }
  }

  void _ensureListening() {
    if (_listening) return;
    windowManager.addListener(this);
    _listening = true;
  }

  // Windows 에서는 끌기·크기 조절을 마칠 때(WM_EXITSIZEMOVE) 한 번씩만 온다.
  @override
  void onWindowMoved() => _saveBounds();

  @override
  void onWindowResized() => _saveBounds();

  Future<void> _saveBounds() async {
    if (!_freeMove) return;
    try {
      if (await windowManager.isFullScreen() ||
          await windowManager.isMaximized() ||
          await windowManager.isMinimized()) {
        return;
      }
      final b = await windowManager.getBounds();
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString(_boundsKey, '${b.left},${b.top},${b.width},${b.height}');
    } catch (e) {
      debugPrint('[WindowMode] 창 위치 저장 실패: $e');
    }
  }

  Future<Rect?> _loadBounds() async {
    final prefs = await SharedPreferences.getInstance();
    final parts = prefs.getString(_boundsKey)?.split(',');
    if (parts == null || parts.length != 4) return null;
    final v = parts.map(double.tryParse).toList();
    if (v.any((e) => e == null)) return null;
    // 너무 작게 저장된 값은 버린다 — 제목줄도 못 잡는 창이 된다.
    if (v[2]! < 320 || v[3]! < 200) return null;
    return Rect.fromLTWH(v[0]!, v[1]!, v[2]!, v[3]!);
  }
}
