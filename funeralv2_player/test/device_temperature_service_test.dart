import 'dart:io';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:funeralv2_player/services/device_temperature_service.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  const channel = MethodChannel('com.quristyle.funeralv2_player/device_info');
  final messenger =
      TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;

  tearDown(() {
    messenger.setMockMethodCallHandler(channel, null);
  });

  group('parseThermalRawValue', () {
    test('밀리도·0.1도·섭씨 원시 값을 소수 첫째 자리로 변환한다', () {
      expect(DeviceTemperatureService.parseThermalRawValue('48520'), 48.5);
      expect(DeviceTemperatureService.parseThermalRawValue('42000\n'), 42.0);
      expect(DeviceTemperatureService.parseThermalRawValue('485'), 48.5);
      expect(DeviceTemperatureService.parseThermalRawValue('51.34'), 51.3);
    });

    test('유효 범위를 벗어나거나 빈 값은 null 을 돌려준다', () {
      expect(DeviceTemperatureService.parseThermalRawValue(null), isNull);
      expect(DeviceTemperatureService.parseThermalRawValue(''), isNull);
      expect(DeviceTemperatureService.parseThermalRawValue('0'), isNull);
      expect(DeviceTemperatureService.parseThermalRawValue('-15000'), isNull);
      expect(DeviceTemperatureService.parseThermalRawValue('180000'), isNull);
      expect(DeviceTemperatureService.parseThermalRawValue('not-a-number'), isNull);
    });
  });

  group('parseVcgencmdOutput', () {
    test('라즈베리파이 vcgencmd 출력을 파싱한다', () {
      expect(DeviceTemperatureService.parseVcgencmdOutput("temp=48.5'C\n"), 48.5);
      expect(DeviceTemperatureService.parseVcgencmdOutput("temp=62.12'C"), 62.1);
      expect(DeviceTemperatureService.parseVcgencmdOutput('error'), isNull);
    });
  });

  group('parseWindowsTempOutput', () {
    test('ACPI(0.1K)와 PERF(1K) 출력을 섭씨로 변환한다', () {
      // 3182 * 0.1 - 273.15 = 45.05 -> 45.1
      expect(DeviceTemperatureService.parseWindowsTempOutput('ACPI:3182\r\n'), 45.1);
      // 320 - 273.15 = 46.85 -> 46.9
      expect(DeviceTemperatureService.parseWindowsTempOutput('PERF:320\n'), 46.9);
      expect(DeviceTemperatureService.parseWindowsTempOutput('ACPI:0\nPERF:325'), 51.9);
      expect(DeviceTemperatureService.parseWindowsTempOutput(''), isNull);
    });
  });

  group('sensorTypePriority', () {
    test('CPU 센서를 일반 ACPI 센서보다 우선하고 비CPU 장치는 제외한다', () {
      expect(
        DeviceTemperatureService.sensorTypePriority('x86_pkg_temp'),
        lessThan(DeviceTemperatureService.sensorTypePriority('acpitz')),
      );
      expect(
        DeviceTemperatureService.sensorTypePriority('cpu-thermal'),
        lessThan(DeviceTemperatureService.sensorTypePriority('soc-thermal')),
      );
      expect(DeviceTemperatureService.sensorTypePriority('nvme'), 99);
      expect(DeviceTemperatureService.sensorTypePriority('iwlwifi_1'), 99);
      expect(DeviceTemperatureService.sensorTypePriority('battery'), 99);
    });
  });

  group('readLinux', () {
    test('thermal_zone 중 acpitz 보다 CPU 패키지 센서를 우선 선택하고 비CPU hwmon 은 무시한다', () async {
      final tmp = await Directory.systemTemp.createTemp('cpu_temp_test_');
      try {
        final thermal = Directory('${tmp.path}/thermal');
        final hwmon = Directory('${tmp.path}/hwmon');

        await Directory('${thermal.path}/thermal_zone0').create(recursive: true);
        await File('${thermal.path}/thermal_zone0/type').writeAsString('acpitz\n');
        await File('${thermal.path}/thermal_zone0/temp').writeAsString('27800\n');

        await Directory('${thermal.path}/thermal_zone1').create(recursive: true);
        await File('${thermal.path}/thermal_zone1/type').writeAsString('x86_pkg_temp\n');
        await File('${thermal.path}/thermal_zone1/temp').writeAsString('53400\n');

        await Directory('${hwmon.path}/hwmon0').create(recursive: true);
        await File('${hwmon.path}/hwmon0/name').writeAsString('nvme\n');
        await File('${hwmon.path}/hwmon0/temp1_input').writeAsString('39000\n');

        final celsius = await DeviceTemperatureService.readLinux(
          thermalRoot: thermal.path,
          hwmonRoot: hwmon.path,
          allowVcgencmd: false,
        );

        expect(celsius, 53.4);
      } finally {
        await tmp.delete(recursive: true);
      }
    });

    test('thermal_zone 이 없어도 hwmon coretemp 를 읽는다', () async {
      final tmp = await Directory.systemTemp.createTemp('cpu_temp_hwmon_');
      try {
        final hwmon = Directory('${tmp.path}/hwmon');
        await Directory('${hwmon.path}/hwmon0').create(recursive: true);
        await File('${hwmon.path}/hwmon0/name').writeAsString('coretemp\n');
        await File('${hwmon.path}/hwmon0/temp1_input').writeAsString('46250\n');

        final celsius = await DeviceTemperatureService.readLinux(
          thermalRoot: '${tmp.path}/missing_thermal',
          hwmonRoot: hwmon.path,
          allowVcgencmd: false,
        );

        expect(celsius, 46.3);
      } finally {
        await tmp.delete(recursive: true);
      }
    });
  });

  group('readAndroid', () {
    test('네이티브 채널 getCpuTemperature 응답을 정규화해 반환한다', () async {
      messenger.setMockMethodCallHandler(channel, (call) async {
        if (call.method == 'getCpuTemperature') {
          return 54.26;
        }
        return null;
      });

      final celsius = await DeviceTemperatureService.readAndroid(channel: channel);
      expect(celsius, 54.3);
    });
  });

  group('formatCelsius', () {
    test('유효 온도는 소수 첫째 자리 °C, null 은 알 수 없음으로 표기한다', () {
      expect(DeviceTemperatureService.formatCelsius(48.5), '48.5°C');
      expect(DeviceTemperatureService.formatCelsius(null), '알 수 없음');
      expect(DeviceTemperatureService.formatCelsius(0), '알 수 없음');
    });
  });
}
