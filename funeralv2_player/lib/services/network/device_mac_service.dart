import 'dart:io';
import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// MAC 주소(또는 대체 기기 식별자)의 출처.
enum DeviceMacSource {
  /// 네트워크 인터페이스에서 읽은 실제 하드웨어 MAC.
  hardware,

  /// Android 11+ OS 제한으로 ANDROID_ID 에서 결정적으로 파생한 로컬 관리 MAC.
  androidId,

  /// 하드웨어 MAC 과 ANDROID_ID 모두 없을 때 로컬에 영구 저장한 가상 MAC.
  generated,

  /// 조회 실패.
  unknown,
}

/// MAC 조회 결과.
class DeviceMacResult {
  final String value;
  final DeviceMacSource source;

  const DeviceMacResult(this.value, this.source);

  bool get isValid => DeviceMacService.isValidMac(value);

  /// OS 제한으로 실제 NIC MAC 대신 기기 고유 ID 기반 가상 MAC 을 쓰는지 여부.
  bool get isVirtual =>
      source == DeviceMacSource.androidId || source == DeviceMacSource.generated;
}

/// [기기 MAC 주소 조회 서비스]
///
/// Windows/Linux 는 실제 네트워크 인터페이스의 MAC 을 읽고,
/// Android 는 네이티브 채널(`MainActivity`)을 통해
/// ① 실제 하드웨어 MAC → ② ANDROID_ID 파생 로컬 관리 MAC → ③ 영구 저장 가상 MAC
/// 순으로 조회한다. Android 11+ 에서 OS 가 하드웨어 MAC 을 막아도
/// 서버의 12자리 HEX 정규화(`DeviceService.NormalizeMac`)와 호환되는 고정 식별값을 채운다.
class DeviceMacService {
  static const String unknownValue = '알 수 없음';
  static const String fallbackPrefsKey = 'androidVirtualMac';

  static const MethodChannel _defaultChannel =
      MethodChannel('com.quristyle.funeralv2_player/device_info');

  static final RegExp _macPattern =
      RegExp(r'([0-9A-Fa-f]{2}[:-]){5}([0-9A-Fa-f]{2})');
  static final RegExp _hex12Pattern = RegExp(r'^[0-9A-F]{12}$');

  /// 서버(`DeviceService.NormalizeMac`)가 유효 기기 식별자로 인정하는 48비트 MAC 형식인지 검사한다.
  /// Android 의 더미 MAC(`02:00:00:00:00:00`)과 브로드캐스트/제로 주소는 제외한다.
  static bool isValidMac(String? raw) {
    if (raw == null) return false;
    final hex = raw.replaceAll(RegExp(r'[-:.\s]'), '').toUpperCase();
    if (hex.length != 12 || !_hex12Pattern.hasMatch(hex)) {
      return false;
    }
    if (hex == '000000000000' ||
        hex == '020000000000' ||
        hex == 'FFFFFFFFFFFF') {
      return false;
    }
    return true;
  }

  /// 6바이트를 IEEE 802 로컬 관리 유니캐스트 MAC(bit 1 = 1, bit 0 = 0) 문자열로 변환한다.
  static String formatLocalAdminMac(List<int> sixBytes) {
    final bytes = List<int>.generate(
      6,
      (i) => i < sixBytes.length ? (sixBytes[i] & 0xFF) : 0,
    );
    bytes[0] = (bytes[0] & 0xFE) | 0x02;

    String format(List<int> b) =>
        b.map((v) => v.toRadixString(16).padLeft(2, '0').toUpperCase()).join(':');

    var mac = format(bytes);
    if (!isValidMac(mac)) {
      bytes[5] = 0x01;
      mac = format(bytes);
    }
    return mac;
  }

  /// 현재 플랫폼에 맞는 방식으로 MAC 주소를 조회한다.
  static Future<DeviceMacResult> resolve({MethodChannel? androidChannel}) async {
    // 브라우저는 랜카드를 보여 주지 않는다. 안드로이드의 마지막 대안과 같은 영구 가상 MAC 을
    // 이 브라우저 저장소(localStorage)에 만들어 둔다 — 저장소를 지우면 새 값이 된다.
    if (kIsWeb) return _getOrCreateFlutterFallbackMac();
    try {
      if (Platform.isAndroid) {
        return await resolveAndroid(channel: androidChannel);
      }
      if (Platform.isWindows) {
        return await _resolveWindows();
      }
      if (Platform.isLinux) {
        return await _resolveLinux();
      }
    } catch (e) {
      debugPrint('[Network] MAC 주소 획득 실패: $e');
    }
    return const DeviceMacResult(unknownValue, DeviceMacSource.unknown);
  }

  /// Android 네이티브 채널을 호출해 기기 MAC(또는 ANDROID_ID 기반 가상 MAC)을 얻는다.
  /// 네이티브 호출이 실패해도 Flutter 저장소의 영구 가상 MAC 으로 최종 폴백한다.
  static Future<DeviceMacResult> resolveAndroid({MethodChannel? channel}) async {
    final ch = channel ?? _defaultChannel;

    try {
      final raw = await ch.invokeMapMethod<String, dynamic>('getDeviceIdentity');
      final mac = (raw?['mac'] as String?)?.trim().toUpperCase();
      if (isValidMac(mac)) {
        final source = switch ((raw?['source'] as String?)?.trim()) {
          'hardware' => DeviceMacSource.hardware,
          'android_id' => DeviceMacSource.androidId,
          'generated' => DeviceMacSource.generated,
          _ => DeviceMacSource.hardware,
        };
        return DeviceMacResult(mac!, source);
      }
    } catch (e) {
      debugPrint('[Network] Android getDeviceIdentity 호출 실패: $e');
    }

    try {
      final legacyMac = (await ch.invokeMethod<String>('getMacAddress'))?.trim().toUpperCase();
      if (isValidMac(legacyMac)) {
        return DeviceMacResult(legacyMac!, DeviceMacSource.hardware);
      }
    } catch (e) {
      debugPrint('[Network] Android getMacAddress 호출 실패: $e');
    }

    return _getOrCreateFlutterFallbackMac();
  }

  static Future<DeviceMacResult> _resolveWindows() async {
    final result = await Process.run('getmac', []);
    if (result.exitCode == 0) {
      final output = result.stdout.toString();
      for (final match in _macPattern.allMatches(output)) {
        final candidate = match.group(0);
        if (isValidMac(candidate)) {
          return DeviceMacResult(candidate!, DeviceMacSource.hardware);
        }
      }
    }
    return const DeviceMacResult(unknownValue, DeviceMacSource.unknown);
  }

  static Future<DeviceMacResult> _resolveLinux() async {
    final eth0 = await _readLinuxSysfsMac('/sys/class/net/eth0/address');
    if (eth0 != null) {
      return DeviceMacResult(eth0, DeviceMacSource.hardware);
    }

    final netDir = Directory('/sys/class/net');
    if (await netDir.exists()) {
      final names = <String>[];
      await for (final entity in netDir.list(followLinks: false)) {
        final name = entity.path.split('/').last;
        if (name != 'lo') names.add(name);
      }
      names.sort((a, b) => _linuxIfacePriority(a).compareTo(_linuxIfacePriority(b)));
      for (final name in names) {
        final mac = await _readLinuxSysfsMac('/sys/class/net/$name/address');
        if (mac != null) {
          return DeviceMacResult(mac, DeviceMacSource.hardware);
        }
      }
    }
    return const DeviceMacResult(unknownValue, DeviceMacSource.unknown);
  }

  static int _linuxIfacePriority(String name) {
    if (name.startsWith('eth') || name.startsWith('en')) return 0;
    if (name.startsWith('wl')) return 1;
    return 2;
  }

  static Future<String?> _readLinuxSysfsMac(String path) async {
    try {
      final file = File(path);
      if (!await file.exists()) return null;
      final mac = (await file.readAsString()).trim().toUpperCase();
      return isValidMac(mac) ? mac : null;
    } catch (_) {
      return null;
    }
  }

  static Future<DeviceMacResult> _getOrCreateFlutterFallbackMac() async {
    final prefs = await SharedPreferences.getInstance();
    final saved = prefs.getString(fallbackPrefsKey)?.trim().toUpperCase();
    if (isValidMac(saved)) {
      return DeviceMacResult(saved!, DeviceMacSource.generated);
    }

    Random rng;
    try {
      rng = Random.secure();
    } catch (_) {
      rng = Random();
    }
    final bytes = List<int>.generate(6, (_) => rng.nextInt(256));
    final generated = formatLocalAdminMac(bytes);
    await prefs.setString(fallbackPrefsKey, generated);
    return DeviceMacResult(generated, DeviceMacSource.generated);
  }
}
