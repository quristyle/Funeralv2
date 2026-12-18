import 'dart:async';
import 'dart:io';
import 'dart:ui';

import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:window_manager/window_manager.dart';

/// [데스크톱 창 모드 — 「창조절과이동」]
///
/// 꺼짐(기본)은 사이니지 고정 창이다: 제목줄 숨김 + 전체화면.
/// 서버 주소가 localhost 이면 개발 장비로 보고 일반 창으로 둔다.
/// 켜짐은 제목줄이 있는 일반 창으로, 옮기고 크기를 바꿀 수 있다.
///
/// 「항상위표시」는 창 모드와 따로 간다 — 일반 창이든 고정 창이든 체크값 하나가 정한다.
/// Windows·Linux(Ubuntu 등) 데스크톱에서 모두 지원한다.
class WindowModeService with WindowListener {
  WindowModeService._();
  static final WindowModeService instance = WindowModeService._();

  static const String prefsKey = 'windowFreeMove';
  static const String _boundsKey = 'windowFreeBounds';
  static const String alwaysOnTopKey = 'windowAlwaysOnTop';

  static const Duration _linuxFullScreenTimeout = Duration(milliseconds: 300);
  static const Duration _linuxSaveDebounce = Duration(milliseconds: 350);
  static const Duration _linuxSettleDelay = Duration(milliseconds: 400);

  static bool get isSupported =>
      !kIsWeb && (Platform.isWindows || Platform.isLinux);
  static bool get isAlwaysOnTopSupported => isSupported;

  bool _freeMove = false;
  bool _alwaysOnTop = true;
  bool _listening = false;
  bool _suppressBoundsSave = false;
  Timer? _saveBoundsTimer;
  Timer? _settleTimer;
  Completer<void>? _enterFullScreenCompleter;
  Completer<void>? _leaveFullScreenCompleter;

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

    _beginBoundsSuppress();
    var callbackStarted = false;
    try {
      await windowManager.waitUntilReadyToShow(options, () async {
        callbackStarted = true;
        try {
          if (saved != null) await windowManager.setBounds(saved);
          await windowManager.show();
          await windowManager.focus();

          if (!_freeMove && !isLocal) {
            debugPrint('[WindowMode] 고정 창: 전체화면을 적용합니다. (항상위=$_alwaysOnTop)');
            // 창이 막 뜬 직후에 바로 전체화면을 걸면 크기가 반영되지 않는 일이 있어 잠깐 둔다.
            Future.delayed(const Duration(milliseconds: 200), () async {
              if (_freeMove) return;
              await windowManager.setFullScreen(true);
              await windowManager.setAlwaysOnTop(_alwaysOnTop);
            });
          } else {
            debugPrint('[WindowMode] 일반 창으로 띄웁니다. '
                '(창조절과이동=$_freeMove, 로컬=$isLocal, 항상위=$_alwaysOnTop)');
            if (_freeMove) {
              await windowManager.setResizable(true);
            }
            await windowManager.setAlwaysOnTop(_alwaysOnTop);
          }
        } finally {
          _endBoundsSuppress();
        }
      });
    } finally {
      if (!callbackStarted) _endBoundsSuppress();
    }
  }

  /// 설정 화면의 체크박스. 저장하고 곧바로 창에 적용한다.
  Future<void> setFreeMove(bool value) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setBool(prefsKey, value);
    _ensureListening();

    _saveBoundsTimer?.cancel();
    if (_freeMove && !value) await _saveBounds();
    _freeMove = value;

    _beginBoundsSuppress();
    try {
      if (value || await _isLocalServer()) {
        if (await windowManager.isFullScreen()) {
          await _setFullScreenAndWait(false);
        }
        await windowManager.setTitleBarStyle(TitleBarStyle.normal);
        await windowManager.setResizable(true);
        if (value) {
          final saved = await _loadBounds();
          if (saved != null) {
            if (await windowManager.isMaximized()) {
              await windowManager.unmaximize();
            }
            await windowManager.setBounds(saved);
          }
        }
      } else {
        await windowManager.setTitleBarStyle(TitleBarStyle.hidden);
        if (!await windowManager.isFullScreen()) {
          await _setFullScreenAndWait(true);
        }
      }
      // 전체화면을 오가면 창 관리자가 최상위 속성을 떨구는 일이 있어 체크값으로 다시 건다.
      await windowManager.setAlwaysOnTop(_alwaysOnTop);
    } catch (e) {
      debugPrint('[WindowMode] 창 모드 적용 실패: $e');
    } finally {
      _endBoundsSuppress();
    }
  }

  /// Linux(GTK) 의 fullscreen 전환은 비동기라 완료 이벤트까지 잠깐 기다린다.
  /// 기다리지 않고 곧바로 setBounds·setAlwaysOnTop 을 부르면 창 관리자가 덮어쓸 수 있다.
  Future<void> _setFullScreenAndWait(bool fullScreen) async {
    if (!Platform.isLinux) {
      await windowManager.setFullScreen(fullScreen);
      return;
    }

    final completer = Completer<void>();
    if (fullScreen) {
      _enterFullScreenCompleter = completer;
    } else {
      _leaveFullScreenCompleter = completer;
    }

    await windowManager.setFullScreen(fullScreen);
    await completer.future.timeout(
      _linuxFullScreenTimeout,
      onTimeout: () {},
    );

    if (fullScreen && identical(_enterFullScreenCompleter, completer)) {
      _enterFullScreenCompleter = null;
    } else if (!fullScreen && identical(_leaveFullScreenCompleter, completer)) {
      _leaveFullScreenCompleter = null;
    }
  }

  void _ensureListening() {
    if (_listening) return;
    windowManager.addListener(this);
    _listening = true;
  }

  void _beginBoundsSuppress() {
    _saveBoundsTimer?.cancel();
    _settleTimer?.cancel();
    _suppressBoundsSave = true;
  }

  void _endBoundsSuppress() {
    if (Platform.isLinux) {
      _settleTimer?.cancel();
      _settleTimer = Timer(_linuxSettleDelay, () {
        _suppressBoundsSave = false;
      });
    } else {
      _suppressBoundsSave = false;
    }
  }

  void _scheduleSaveBounds() {
    if (!_freeMove || _suppressBoundsSave) return;
    _saveBoundsTimer?.cancel();
    _saveBoundsTimer = Timer(_linuxSaveDebounce, _saveBounds);
  }

  // Windows 는 끌기·크기 조절을 마칠 때(WM_EXITSIZEMOVE) moved·resized 를 한 번씩 보낸다.
  // Linux(GTK) 는 moved·resized 가 없고 move·resize 만 연속으로 오므로 디바운스해 저장한다.
  @override
  void onWindowMoved() {
    if (!_suppressBoundsSave) _saveBounds();
  }

  @override
  void onWindowResized() {
    if (!_suppressBoundsSave) _saveBounds();
  }

  @override
  void onWindowMove() {
    if (Platform.isLinux) _scheduleSaveBounds();
  }

  @override
  void onWindowResize() {
    if (Platform.isLinux) _scheduleSaveBounds();
  }

  @override
  void onWindowEnterFullScreen() {
    final c = _enterFullScreenCompleter;
    if (c != null && !c.isCompleted) c.complete();
  }

  @override
  void onWindowLeaveFullScreen() {
    final c = _leaveFullScreenCompleter;
    if (c != null && !c.isCompleted) c.complete();
  }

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

  @visibleForTesting
  void resetForTest() {
    _saveBoundsTimer?.cancel();
    _saveBoundsTimer = null;
    _settleTimer?.cancel();
    _settleTimer = null;
    _enterFullScreenCompleter = null;
    _leaveFullScreenCompleter = null;
    _freeMove = false;
    _alwaysOnTop = true;
    _suppressBoundsSave = false;
    if (_listening) {
      windowManager.removeListener(this);
      _listening = false;
    }
  }
}
