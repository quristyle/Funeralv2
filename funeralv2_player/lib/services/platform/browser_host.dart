/// 브라우저판에서만 뜻이 있는 일(브라우저 이름 · 화면 켜 두기 · 전체화면 · 새로고침).
///
/// 데스크톱·안드로이드 빌드에는 빈 구현이 실린다 — `package:web` 을 그쪽에서
/// 가져오면 컴파일이 깨진다.
library;

export 'browser_host_stub.dart'
    if (dart.library.js_interop) 'browser_host_web.dart';
