import 'package:flutter_test/flutter_test.dart';
import 'package:funeralv2_player/models/device_models.dart';

/// 서버는 MALE/FEMALE 을 준다. 키오스크가 그 글자를 그대로 띄우고 있었다.
DeceasedDto _of(String gender) => DeceasedDto(
      id: 'd1', name: '홍길동', gender: gender, age: 88,
      mourners: const [], deviceRibbons: const [], deviceTextOverlays: const [],
    );

void main() {
  test('MALE·M 은 남, FEMALE·F 는 여', () {
    expect(_of('MALE').genderLabel, '남');
    expect(_of('M').genderLabel, '남');
    expect(_of('FEMALE').genderLabel, '여');
    expect(_of('female').genderLabel, '여');
    expect(_of('F').genderLabel, '여');
  });

  test('모르는 값은 빈 글자', () {
    expect(_of('').genderLabel, '');
    expect(_of('UNKNOWN').genderLabel, '');
  });
}
