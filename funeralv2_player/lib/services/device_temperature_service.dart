import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

/// [기기 CPU 온도 조회 서비스]
///
/// Linux(라즈베리파이·미니PC)는 sysfs(`/sys/class/thermal`, `/sys/class/hwmon`) 및
/// `vcgencmd` 로, Android 는 네이티브 채널(`MainActivity`)과 thermal sysfs 로,
/// Windows 는 CIM/WMI 열 센서(`MSAcpi_ThermalZoneTemperature` →
/// `Win32_PerfFormattedData_Counters_ThermalZoneInformation`)로 CPU 온도(°C)를 읽는다.
/// 센서가 없거나 권한이 막혀 있으면 예외를 던지지 않고 `null` 을 돌려준다.
class DeviceTemperatureService {
  static const String unknownValue = '알 수 없음';

  static const MethodChannel _defaultChannel =
      MethodChannel('com.quristyle.funeralv2_player/device_info');

  static final RegExp _vcgencmdPattern =
      RegExp(r'temp\s*=\s*(-?[0-9]+(?:\.[0-9]+)?)', caseSensitive: false);

  static const List<String> _ignoredSensorTokens = [
    'iwlwifi',
    'nvme',
    'battery',
    'charger',
    'wifi',
    'wlan',
    'usb',
    'backlight',
    'ambient',
    'skin',
  ];

  /// 현재 플랫폼에 맞는 방식으로 CPU 온도(°C, 소수 첫째 자리)를 읽는다.
  static Future<double?> readCelsius({MethodChannel? androidChannel}) async {
    if (kIsWeb) return null; // 브라우저는 센서를 열어 주지 않는다.
    try {
      if (Platform.isAndroid) {
        return await readAndroid(channel: androidChannel);
      }
      if (Platform.isLinux) {
        return await readLinux();
      }
      if (Platform.isWindows) {
        return await readWindows();
      }
    } catch (e) {
      debugPrint('[Hardware] CPU 온도 조회 실패: $e');
    }
    return null;
  }

  /// 화면 표시용 문자열로 변환한다 (예: `48.5°C`, 없으면 `알 수 없음`).
  static String formatCelsius(double? celsius) {
    final normalized = normalizeCelsius(celsius);
    if (normalized == null) return unknownValue;
    return '${normalized.toStringAsFixed(1)}°C';
  }

  /// 센서 원시 온도 값을 유효 범위(0 초과 ~ 150 이하 °C)로 검증하고 소수 첫째 자리로 반올림한다.
  static double? normalizeCelsius(double? celsius) {
    if (celsius == null || celsius.isNaN || celsius.isInfinite) return null;
    if (celsius <= 0.0 || celsius > 150.0) return null;
    return (celsius * 10).round() / 10.0;
  }

  /// sysfs `temp` 파일 내용(보통 밀리도 °C, 일부 드라이버는 0.1°C 또는 °C)을 섭씨로 파싱한다.
  static double? parseThermalRawValue(String? raw) {
    if (raw == null) return null;
    final trimmed = raw.trim();
    if (trimmed.isEmpty) return null;
    final parsed = double.tryParse(trimmed);
    if (parsed == null || parsed.isNaN || parsed.isInfinite) return null;

    double celsius;
    if (parsed.abs() >= 1000) {
      celsius = parsed / 1000.0;
    } else if (parsed.abs() >= 200) {
      celsius = parsed / 10.0;
    } else {
      celsius = parsed;
    }
    return normalizeCelsius(celsius);
  }

  /// 라즈베리파이 `vcgencmd measure_temp` 출력(`temp=48.5'C`)을 파싱한다.
  static double? parseVcgencmdOutput(String? output) {
    if (output == null) return null;
    final match = _vcgencmdPattern.firstMatch(output);
    if (match == null) return null;
    final parsed = double.tryParse(match.group(1) ?? '');
    return normalizeCelsius(parsed);
  }

  /// Windows PowerShell 열 센서 출력(`ACPI:3182` 또는 `PERF:318`)을 섭씨로 파싱한다.
  static double? parseWindowsTempOutput(String? output) {
    if (output == null) return null;
    for (final rawLine in output.split(RegExp(r'\r?\n'))) {
      final line = rawLine.trim();
      if (line.isEmpty) continue;
      if (line.startsWith('ACPI:')) {
        final raw = double.tryParse(line.substring(5).trim());
        if (raw != null) {
          final celsius = normalizeCelsius((raw / 10.0) - 273.15);
          if (celsius != null) return celsius;
        }
      } else if (line.startsWith('PERF:')) {
        final raw = double.tryParse(line.substring(5).trim());
        if (raw != null) {
          final celsius = normalizeCelsius(raw - 273.15);
          if (celsius != null) return celsius;
        }
      }
    }
    return null;
  }

  /// 센서 유형별 우선순위 (작을수록 우선, 99 이상은 CPU 외 장치로 간주해 제외).
  static int sensorTypePriority(String? type) {
    final lower = (type ?? '').trim().toLowerCase();
    if (lower.isEmpty) return 3;
    for (final token in _ignoredSensorTokens) {
      if (lower.contains(token)) return 99;
    }
    if (lower.contains('cpu') ||
        lower.contains('x86_pkg_temp') ||
        lower.contains('coretemp') ||
        lower.contains('k10temp') ||
        lower.contains('zenpower') ||
        lower.contains('package')) {
      return 0;
    }
    if (lower.contains('soc') ||
        lower.contains('bcm2835') ||
        lower.contains('aml_thermal') ||
        lower.contains('rockchip') ||
        lower.contains('tsens') ||
        lower.contains('exynos') ||
        lower.contains('mtkts')) {
      return 1;
    }
    if (lower.contains('acpitz')) return 2;
    return 3;
  }

  /// Android 네이티브 채널(`getCpuTemperature`)을 우선 호출하고, 실패 시 sysfs 폴백을 시도한다.
  static Future<double?> readAndroid({MethodChannel? channel}) async {
    final ch = channel ?? _defaultChannel;
    try {
      final raw = await ch.invokeMethod<dynamic>('getCpuTemperature');
      if (raw is num) {
        final temp = normalizeCelsius(raw.toDouble());
        if (temp != null) return temp;
      } else if (raw is String) {
        final temp = parseThermalRawValue(raw);
        if (temp != null) return temp;
      }
    } catch (e) {
      debugPrint('[Hardware] Android getCpuTemperature 호출 실패: $e');
    }

    return _readSysfsThermalZones();
  }

  /// Linux CPU 온도를 thermal_zone → hwmon → vcgencmd 순으로 읽는다.
  static Future<double?> readLinux({
    String thermalRoot = '/sys/class/thermal',
    String hwmonRoot = '/sys/class/hwmon',
    bool allowVcgencmd = true,
  }) async {
    final candidates = <_TempCandidate>[];

    candidates.addAll(await _scanThermalZones(thermalRoot));
    candidates.addAll(await _scanHwmon(hwmonRoot));

    if (candidates.isNotEmpty) {
      candidates.sort((a, b) => a.priority.compareTo(b.priority));
      return candidates.first.celsius;
    }

    if (allowVcgencmd) {
      try {
        final result = await Process.run('vcgencmd', ['measure_temp'])
            .timeout(const Duration(seconds: 2));
        if (result.exitCode == 0) {
          final temp = parseVcgencmdOutput(result.stdout.toString());
          if (temp != null) return temp;
        }
      } catch (_) {
        // 라즈베리파이 외 일반 Linux 에는 vcgencmd 가 없다.
      }
    }

    return null;
  }

  static Future<double?> _readSysfsThermalZones() async {
    final candidates = await _scanThermalZones('/sys/class/thermal');
    if (candidates.isEmpty) return null;
    candidates.sort((a, b) => a.priority.compareTo(b.priority));
    return candidates.first.celsius;
  }

  static Future<List<_TempCandidate>> _scanThermalZones(String rootPath) async {
    final results = <_TempCandidate>[];
    final dir = Directory(rootPath);
    if (!await dir.exists()) return results;

    try {
      await for (final entity in dir.list(followLinks: false)) {
        final name = entity.path.split(Platform.pathSeparator).last;
        if (!name.startsWith('thermal_zone')) continue;
        final type = await _readTrimmed('${entity.path}/type');
        final priority = sensorTypePriority(type);
        if (priority >= 99) continue;

        final tempRaw = await _readTrimmed('${entity.path}/temp');
        final celsius = parseThermalRawValue(tempRaw);
        if (celsius != null) {
          results.add(_TempCandidate(priority, celsius));
        }
      }
    } catch (_) {
      // 권한이 막힌 경로는 조용히 건너뛴다.
    }
    return results;
  }

  static Future<List<_TempCandidate>> _scanHwmon(String rootPath) async {
    final results = <_TempCandidate>[];
    final dir = Directory(rootPath);
    if (!await dir.exists()) return results;

    try {
      await for (final entity in dir.list(followLinks: false)) {
        final name = await _readTrimmed('${entity.path}/name');
        final priority = sensorTypePriority(name);
        if (priority >= 99) continue;

        final tempRaw = await _readTrimmed('${entity.path}/temp1_input');
        final celsius = parseThermalRawValue(tempRaw);
        if (celsius != null) {
          results.add(_TempCandidate(priority, celsius));
        }
      }
    } catch (_) {}
    return results;
  }

  static Future<String?> _readTrimmed(String path) async {
    try {
      final file = File(path);
      if (!await file.exists()) return null;
      return (await file.readAsString()).trim();
    } catch (_) {
      return null;
    }
  }

  /// Windows 에서 PowerShell CIM 쿼리로 열 센서 온도를 읽는다.
  /// 관리자 권한이 있으면 MSAcpi_ThermalZoneTemperature(0.1K 단위)를,
  /// 없으면 일반 사용자도 읽을 수 있는 ThermalZoneInformation(1K 단위)을 사용한다.
  static Future<double?> readWindows() async {
    const script = r'''
$t = Get-CimInstance -Namespace root/wmi -ClassName MSAcpi_ThermalZoneTemperature -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty CurrentTemperature
if ($null -ne $t) { Write-Output "ACPI:$t"; exit 0 }
$p = Get-CimInstance -ClassName Win32_PerfFormattedData_Counters_ThermalZoneInformation -ErrorAction SilentlyContinue | Where-Object { $_.Temperature -gt 200 } | Select-Object -First 1 -ExpandProperty Temperature
if ($null -ne $p) { Write-Output "PERF:$p"; exit 0 }
''';
    try {
      final result = await Process.run(
        'powershell',
        ['-NoProfile', '-NonInteractive', '-Command', script],
      ).timeout(const Duration(seconds: 4));
      if (result.exitCode == 0) {
        return parseWindowsTempOutput(result.stdout.toString());
      }
    } catch (e) {
      debugPrint('[Hardware] Windows CPU 온도 조회 실패: $e');
    }
    return null;
  }
}

class _TempCandidate {
  final int priority;
  final double celsius;
  const _TempCandidate(this.priority, this.celsius);
}
