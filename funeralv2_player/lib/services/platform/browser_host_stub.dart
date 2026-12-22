/// 브라우저가 아닌 빌드의 빈 구현. 호출부는 kIsWeb 으로 거르지만,
/// 걸러지지 않아도 아무 일도 하지 않게 둔다.
class BrowserHost {
  static String browserName() => '';
  static void reloadPage() {}
  static void keepScreenOn() {}
  static bool get isFullscreen => true;
  static Future<void> requestFullscreen() async {}
  static Future<bool> reachableNoCors(String url, Duration timeout) async => false;
}
