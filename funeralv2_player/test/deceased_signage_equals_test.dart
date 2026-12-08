import 'package:flutter_test/flutter_test.dart';
import 'package:funeralv2_player/models/device_models.dart';

/// [고인 정보 변경 판정 시험]
///
/// 플레이어는 이 판정이 「같다」고 하면 사진을 다시 받지 않는다.
/// id·이름만 보던 때는 사진이 나중에 등록돼도 같다고 보아 현장 장비가 사진을 끝내 받지 않았다.
Map<String, dynamic> _json({
  String? photoUrl,
  String? photoFileId,
  String? editedUrl,
  String name = '홍길동',
  List<Map<String, dynamic>> ribbons = const [],
}) =>
    {
      'id': 'd1',
      'name': name,
      'gender': 'M',
      'age': 88,
      'religion': '불교',
      'deathDate': '2026-12-06',
      'funeralDate': '2026-12-08',
      'burialDate': '2026-12-08',
      'roomId': 'r1',
      'roomName': 'JS VIP 1호실',
      'chiefMourner': '홍철수',
      'mourners': [
        {'name': '홍철수', 'relation': 'SON', 'relationName': '자', 'isChief': true},
      ],
      'familyPhotos': <String>[],
      'memorialPhotoUrl': photoUrl,
      'memorialPhotoFileId': photoFileId,
      'memorialEditedPhotoUrl': editedUrl,
      'deviceRibbons': ribbons,
      'deviceTextOverlays': <Map<String, dynamic>>[],
    };

DeceasedDto _dec({String? photoUrl, String? photoFileId, String? editedUrl, String name = '홍길동', List<Map<String, dynamic>> ribbons = const []}) =>
    DeceasedDto.fromJson(_json(photoUrl: photoUrl, photoFileId: photoFileId, editedUrl: editedUrl, name: name, ribbons: ribbons));

void main() {
  group('DeceasedDto.signageEquals', () {
    test('같은 정보는 같다', () {
      final a = _dec(photoUrl: '/api/file/download/aaa', photoFileId: 'aaa');
      final b = _dec(photoUrl: '/api/file/download/aaa', photoFileId: 'aaa');
      expect(a.signageEquals(b), isTrue);
      expect(DeceasedDto.sameForSignage(a, b), isTrue);
    });

    test('사진이 없다가 생기면 다르다', () {
      final before = _dec();
      final after = _dec(photoUrl: '/api/file/download/aaa', photoFileId: 'aaa');
      expect(before.signageEquals(after), isFalse);
    });

    test('사진 URL 만 바뀌어도 다르다', () {
      final a = _dec(photoUrl: '/api/file/download/aaa');
      final b = _dec(photoUrl: '/api/file/download/bbb');
      expect(a.signageEquals(b), isFalse);
    });

    test('보정본이 새로 붙으면 다르다', () {
      final a = _dec(photoUrl: '/api/file/download/aaa');
      final b = _dec(photoUrl: '/api/file/download/aaa', editedUrl: '/api/file/download/ccc');
      expect(a.signageEquals(b), isFalse);
    });

    test('사진이 지워지면 다르다', () {
      final a = _dec(photoUrl: '/api/file/download/aaa');
      final b = _dec();
      expect(a.signageEquals(b), isFalse);
    });

    test('리본만 바뀌어도 다르다', () {
      final ribbon = {'id': 'rb1', 'deviceId': 'dv', 'mediaSourceId': 'm1', 'mediaSourceUrl': '/x/m1.png', 'positionLeft': 10, 'positionTop': 20, 'width': 100, 'height': 50};
      final a = _dec(ribbons: [ribbon]);
      final b = _dec(ribbons: [{...ribbon, 'positionLeft': 11}]);
      expect(a.signageEquals(b), isFalse);
    });

    test('로컬 DB 를 거쳐 되읽은 것과 서버 응답은 같다', () {
      final ribbon = {'id': 'rb1', 'deviceId': 'dv', 'mediaSourceId': 'm1', 'mediaSourceUrl': '/x/m1.png', 'positionLeft': 10, 'positionTop': 20, 'width': 100, 'height': 50};
      final fetched = _dec(photoUrl: '/api/file/download/aaa', ribbons: [ribbon]);
      // 로컬 DB 는 toMap 을 그대로 담았다가 fromJson 으로 되읽는다.
      final cached = DeceasedDto.fromJson(fetched.toMap());
      expect(cached.signageEquals(fetched), isTrue);
    });

    test('한쪽만 없으면 다르고, 둘 다 없으면 같다', () {
      expect(DeceasedDto.sameForSignage(null, _dec()), isFalse);
      expect(DeceasedDto.sameForSignage(_dec(), null), isFalse);
      expect(DeceasedDto.sameForSignage(null, null), isTrue);
    });
  });

  group('displayPhotoUrl', () {
    test('보정본이 있으면 보정본, 비었으면 원본', () {
      expect(_dec(photoUrl: '/o', editedUrl: '/e').displayPhotoUrl, '/e');
      expect(_dec(photoUrl: '/o', editedUrl: '').displayPhotoUrl, '/o');
      expect(_dec(photoUrl: '/o').displayPhotoUrl, '/o');
      expect(_dec().displayPhotoUrl, isNull);
    });
  });

  group('EntranceGuideRoomDto.listSignageEquals', () {
    EntranceGuideRoomDto room(String id, {String? photoUrl, int sort = 0}) => EntranceGuideRoomDto.fromJson({
          'roomId': id,
          'roomName': '$id호실',
          'floorName': '1층',
          'sortOrder': sort,
          'deceasedDetail': _json(photoUrl: photoUrl),
        });

    test('같은 목록은 같다', () {
      expect(EntranceGuideRoomDto.listSignageEquals([room('a'), room('b')], [room('a'), room('b')]), isTrue);
    });

    test('개수가 다르면 다르다', () {
      expect(EntranceGuideRoomDto.listSignageEquals([room('a')], [room('a'), room('b')]), isFalse);
    });

    test('순서가 다르면 다르다', () {
      expect(EntranceGuideRoomDto.listSignageEquals([room('a'), room('b')], [room('b'), room('a')]), isFalse);
    });

    test('한 호실의 고인 사진만 생겨도 다르다', () {
      expect(
        EntranceGuideRoomDto.listSignageEquals(
          [room('a'), room('b')],
          [room('a'), room('b', photoUrl: '/api/file/download/aaa')],
        ),
        isFalse,
      );
    });
  });
}
