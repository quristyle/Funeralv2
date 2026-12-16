-- ============================================================
-- 장례 시설 공통 목록 · 건물별 시설 지정 (2026-12-16)
-- ============================================================
--
-- EF 마이그레이션 20261216083523_AddFacilities 의 DDL 과 기본 시설 자료.
-- 대상 DB: funeralv2 (스키마 smfr). funeralv2Api 는 기동할 때 마이그레이션을 돌리지 않으므로 손으로 넣는다.
--
--   psql -h jin114.co.kr -p 31015 -U funeralv2 -d funeralv2 -v ON_ERROR_STOP=1 -f deploy/sql/funeral-facilities-2026-12-16.sql
--
-- smfr.building_users 는 마이그레이션 스냅숏에만 있고 이미 SQL 로 만들어져 있어 여기 없다.
-- ============================================================

START TRANSACTION;
COMMENT ON COLUMN smfr.deceased_facilities.facility_type IS '시설 이름(정산 항목 이름으로 쓰인다). 목록에서 고르면 그 시설의 이름이 적힌다';

ALTER TABLE smfr.deceased_facilities ADD facility_id character varying(50);
COMMENT ON COLUMN smfr.deceased_facilities.facility_id IS '공통 시설 목록(smfr.facilities)에서 고른 시설. 그 목록이 생기기 전의 줄은 비어 있다.';

CREATE TABLE smfr.facilities (
    id character varying(50) NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    category character varying(30),
    charge_unit character varying(10) NOT NULL,
    unit_price numeric NOT NULL,
    sort_order integer NOT NULL,
    is_active boolean NOT NULL,
    remark character varying(500),
    created_at timestamp with time zone NOT NULL,
    created_by character varying(100),
    updated_at timestamp with time zone,
    updated_by character varying(100),
    is_deleted boolean NOT NULL,
    CONSTRAINT "PK_facilities" PRIMARY KEY (id)
);
COMMENT ON TABLE smfr.facilities IS '장례 시설 공통 목록(안치실·염습실·영결식장 …). 건물과 무관한 한 벌이고, 건물마다 쓸 시설은 smfr.building_facilities 로 고른다.';
COMMENT ON COLUMN smfr.facilities.code IS '시설 코드 (예: MORGUE). 삭제되지 않은 것 사이에서 유일하다.';
COMMENT ON COLUMN smfr.facilities.name IS '시설명. 고인 시설 사용의 facility_type 과 정산 항목 이름으로 그대로 옮겨 적힌다.';
COMMENT ON COLUMN smfr.facilities.category IS '분류 (안치 · 염습 · 의식 · 접객 · 편의 · 기타)';
COMMENT ON COLUMN smfr.facilities.charge_unit IS '과금 단위 — HOUR(시간) · DAY(일) · ONCE(1회)';
COMMENT ON COLUMN smfr.facilities.unit_price IS '기본 단가. 건물 지정에서 따로 적으면 그 값이 앞선다.';
COMMENT ON COLUMN smfr.facilities.is_active IS '사용 여부. 끄면 건물 지정·고인 등록의 고르개에서 빠진다(옛 사용 내역은 남는다).';

CREATE TABLE smfr.building_facilities (
    id character varying(50) NOT NULL,
    building_id character varying(50) NOT NULL,
    facility_id character varying(50) NOT NULL,
    unit_price numeric,
    sort_order integer NOT NULL,
    remark character varying(500),
    created_at timestamp with time zone NOT NULL,
    created_by character varying(100),
    updated_at timestamp with time zone,
    updated_by character varying(100),
    is_deleted boolean NOT NULL,
    CONSTRAINT "PK_building_facilities" PRIMARY KEY (id),
    CONSTRAINT "FK_building_facilities_buildings_building_id" FOREIGN KEY (building_id) REFERENCES smfr.buildings (id) ON DELETE CASCADE,
    CONSTRAINT "FK_building_facilities_facilities_facility_id" FOREIGN KEY (facility_id) REFERENCES smfr.facilities (id) ON DELETE CASCADE
);
COMMENT ON TABLE smfr.building_facilities IS '건물에 지정된 시설. 고인은 자기 호실이 속한 건물에 지정된 시설만 고른다. 지정을 풀면 줄을 지운다.';
COMMENT ON COLUMN smfr.building_facilities.unit_price IS '이 건물의 단가. 비우면 시설의 기본 단가를 쓴다.';

CREATE UNIQUE INDEX "IX_building_facilities_building_id_facility_id" ON smfr.building_facilities (building_id, facility_id);

CREATE INDEX "IX_building_facilities_facility_id" ON smfr.building_facilities (facility_id);

CREATE UNIQUE INDEX "IX_facilities_code" ON smfr.facilities (code) WHERE is_deleted = false;

INSERT INTO smfr."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261216083523_AddFacilities', '10.0.11');

COMMIT;

-- ── 기본 시설: 장례식장에서 흔히 쓰는 자리 ──
-- 단가는 시작값이다. 건물마다 다르면 「건물별 시설」에서 덮는다. 아이디가 고정이라 두 번 돌려도 안전하다.
BEGIN;

INSERT INTO smfr.facilities (id, code, name, category, charge_unit, unit_price, sort_order, is_active, remark, created_at, created_by, is_deleted)
VALUES
    ('FAC_MORGUE',       'MORGUE',       '안치실',         '안치', 'DAY',  100000,  10, true, '고인 냉장 안치',            now(), 'system', false),
    ('FAC_WASH_ROOM',    'WASH_ROOM',    '염습실',         '염습', 'ONCE', 150000,  20, true, '염습(수시·습염)',           now(), 'system', false),
    ('FAC_ENCOFFIN',     'ENCOFFIN',     '입관실',         '염습', 'ONCE', 100000,  30, true, '입관 의식',                 now(), 'system', false),
    ('FAC_VIEWING',      'VIEWING',      '입관 참관실',    '염습', 'ONCE',      0,  40, true, '유족 입관 참관',            now(), 'system', false),
    ('FAC_CEREMONY',     'CEREMONY',     '영결식장',       '의식', 'ONCE', 200000,  50, true, '발인 전 영결식',            now(), 'system', false),
    ('FAC_RITE',         'RITE',         '제례실',         '의식', 'ONCE', 100000,  60, true, '발인제·제례',               now(), 'system', false),
    ('FAC_RELIGIOUS',    'RELIGIOUS',    '종교의식실',     '의식', 'ONCE', 100000,  70, true, '예배·미사·불교 의식',       now(), 'system', false),
    ('FAC_RECEPTION',    'RECEPTION',    '접객실',         '접객', 'DAY',  300000,  80, true, '조문객 접대',               now(), 'system', false),
    ('FAC_FAMILY_ROOM',  'FAMILY_ROOM',  '상주 휴게실',    '접객', 'DAY',   50000,  90, true, '유족 휴식·숙박',            now(), 'system', false),
    ('FAC_RESTAURANT',   'RESTAURANT',   '식당',           '접객', 'DAY',       0, 100, true, '조문객 식사 제공',          now(), 'system', false),
    ('FAC_SHOWER',       'SHOWER',       '샤워실',         '편의', 'ONCE',      0, 110, true, NULL,                        now(), 'system', false),
    ('FAC_NURSING',      'NURSING',      '수유실',         '편의', 'ONCE',      0, 120, true, NULL,                        now(), 'system', false),
    ('FAC_WREATH',       'WREATH',       '화환 보관실',    '편의', 'DAY',       0, 130, true, '근조화환 보관',             now(), 'system', false),
    ('FAC_SUPPLY_SHOP',  'SUPPLY_SHOP',  '장례용품 판매실','편의', 'ONCE',      0, 140, true, '수의·관·상복 등',           now(), 'system', false),
    ('FAC_PARKING',      'PARKING',      '주차장',         '편의', 'DAY',       0, 150, true, NULL,                        now(), 'system', false)
ON CONFLICT (id) DO NOTHING;

-- 지금 있는 건물에는 기본 시설을 모두 지정해 둔다 — 고인 등록에서 바로 고를 수 있게. 필요 없는 것은 화면에서 푼다.
INSERT INTO smfr.building_facilities (id, building_id, facility_id, unit_price, sort_order, remark, created_at, created_by, is_deleted)
SELECT md5(b.id || ':' || f.id), b.id, f.id, NULL, f.sort_order, NULL, now(), 'system', false
FROM smfr.buildings b
CROSS JOIN smfr.facilities f
WHERE NOT b.isdeleted AND NOT f.is_deleted AND f.created_by = 'system'
ON CONFLICT (building_id, facility_id) DO NOTHING;

COMMIT;
