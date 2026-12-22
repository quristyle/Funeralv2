-- 건물약어는 기기 코드의 머리라 지우지 않은 건물 사이에서 하나뿐이어야 한다.
-- 서버(BuildingService)가 먼저 걸러 409 로 돌려주고, 이 색인은 동시에 저장한 둘을 막는 마지막 자리다.
-- 이름(ux_buildings_abbreviation)을 서버가 잡아 읽으므로 바꾸지 않는다.
-- DB: funeralv2 (스키마 smfr). 멱등.
create unique index if not exists ux_buildings_abbreviation
    on smfr.buildings (upper(abbreviation))
 where not isdeleted and abbreviation is not null;
