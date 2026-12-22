import 'dart:io' as io;

import 'package:path/path.dart' as path;
import 'package:path_provider/path_provider.dart';

/// [앱이 쓰는 로컬 저장 자리]
///
/// 캐시와 로컬 DB 를 **한 폴더 아래**에 모은다. 플랫폼 기본값에 기대면 안 되는
/// 까닭이 둘 있고, 둘 다 키오스크(최소 설치 + systemd)에서만 드러난다.
///
///  - `getApplicationDocumentsDirectory()` 는 리눅스에서 `xdg-user-dir` 명령을
///    부른다. 데스크톱 꾸러미가 없는 장비에는 그 명령이 없어 예외가 나고,
///    부르는 쪽이 try/catch 로 삼키면 **영정사진이 조용히 안 뜬다.**
///  - `getDatabasesPath()` 는 데스크톱 FFI 에서 **현재 폴더**를 돌려준다.
///    systemd 로 띄우면 그것이 `/` 라서 쓰기 권한이 없어 DB 가 아예 안 열린다.
///
/// `getApplicationSupportDirectory()` 는 순수 Dart 로 `~/.local/share/<앱>` 을
/// 돌려주므로 바깥 명령도 권한도 걸리지 않는다.
class AppPaths {
  const AppPaths._();

  /// 앱 전용 폴더. 없으면 만든다.
  static Future<io.Directory> dataDir() async {
    final dir = await getApplicationSupportDirectory();
    if (!await dir.exists()) await dir.create(recursive: true);
    return dir;
  }

  /// 내려받은 미디어를 두는 곳.
  static Future<io.Directory> mediaCacheDir() async {
    final root = await dataDir();
    final dir = io.Directory(path.join(root.path, 'media_cache'));
    if (!await dir.exists()) await dir.create(recursive: true);
    return dir;
  }

  /// 로컬 DB 파일의 전체 경로.
  static Future<String> databaseFile(String fileName) async {
    final root = await dataDir();
    return path.join(root.path, fileName);
  }
}
