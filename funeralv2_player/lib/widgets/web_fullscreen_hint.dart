import 'dart:async';

import 'package:flutter/material.dart';

import '../services/platform/browser_host.dart';

/// [브라우저판 전체화면 안내]
///
/// 브라우저는 사람이 누르기 전에는 전체화면으로 바꿔 주지 않는다. 키오스크 실행(--kiosk)이나
/// F11 로 이미 화면을 채웠으면 띄우지 않고, 아니면 아래에 띠 하나를 잠깐 둔다.
/// 사이니지 화면을 가리지 않도록 [visibleFor] 가 지나면 스스로 접는다.
class WebFullscreenHint extends StatefulWidget {
  final Widget child;
  final Duration visibleFor;

  const WebFullscreenHint({
    super.key,
    required this.child,
    this.visibleFor = const Duration(seconds: 20),
  });

  @override
  State<WebFullscreenHint> createState() => _WebFullscreenHintState();
}

class _WebFullscreenHintState extends State<WebFullscreenHint> {
  bool _show = false;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    BrowserHost.keepScreenOn();
    _show = !BrowserHost.isFullscreen;
    if (_show) {
      _timer = Timer(widget.visibleFor, () {
        if (mounted) setState(() => _show = false);
      });
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _goFullscreen() async {
    _timer?.cancel();
    setState(() => _show = false);
    await BrowserHost.requestFullscreen();
  }

  @override
  Widget build(BuildContext context) {
    return Stack(
      textDirection: TextDirection.ltr,
      children: [
        Positioned.fill(child: widget.child),
        if (_show)
          Positioned(
            left: 0,
            right: 0,
            bottom: 24,
            child: Center(
              child: Material(
                color: Colors.black.withValues(alpha: 0.78),
                shape: const StadiumBorder(side: BorderSide(color: Color(0xFFC0A060))),
                child: InkWell(
                  customBorder: const StadiumBorder(),
                  onTap: _goFullscreen,
                  child: const Padding(
                    padding: EdgeInsets.symmetric(horizontal: 22, vertical: 12),
                    child: Text(
                      '여기를 누르면 전체화면으로 바뀝니다',
                      style: TextStyle(color: Color(0xFFC0A060), fontSize: 16),
                    ),
                  ),
                ),
              ),
            ),
          ),
      ],
    );
  }
}
