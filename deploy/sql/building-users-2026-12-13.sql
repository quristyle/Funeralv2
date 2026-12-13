-- ============================================================================
-- 건물-사용자 배정 테이블 생성 (2026-12-13)
-- ============================================================================
--
-- 화면: web/src/Apps/JSini.Web.Funeral/Components/Pages/BuildingUserMapping.razor
-- API:  microservices/funeralv2Api/Endpoints/BuildingUserEndpoints.cs
-- 대상 DB: funeralv2 (스키마: smfr)
-- 실행:
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d funeralv2 -f deploy/sql/building-users-2026-12-13.sql
--
-- 두 번 돌려도 안전하다(멱등).
-- ============================================================================

BEGIN;

CREATE TABLE IF NOT EXISTS smfr.building_users (
    id          character varying(50)    NOT NULL,
    building_id character varying(50)    NOT NULL,
    user_id     character varying(100)   NOT NULL,
    created_at  timestamp with time zone NOT NULL DEFAULT NOW(),
    created_by  character varying(100)   NULL,
    updated_at  timestamp with time zone NULL,
    updated_by  character varying(100)   NULL,
    is_deleted  boolean                  NOT NULL DEFAULT false,
    CONSTRAINT "PK_building_users" PRIMARY KEY (id),
    CONSTRAINT "FK_building_users_buildings_building_id"
        FOREIGN KEY (building_id) REFERENCES smfr.buildings (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_building_users_building_id_user_id"
    ON smfr.building_users (building_id, user_id);

CREATE INDEX IF NOT EXISTS "IX_building_users_user_id"
    ON smfr.building_users (user_id);

COMMENT ON TABLE smfr.building_users IS '건물과 포털 사용자의 다대다 배정 연결. 건물별 사용자·사용자별 건물 할당의 정본이다.';
COMMENT ON COLUMN smfr.building_users.building_id IS '대상 건물 (smfr.buildings.id)';
COMMENT ON COLUMN smfr.building_users.user_id IS '배정한 사용자 로그인 아이디 (게이트웨이 X-User-Id · scom.accounts.user_id)';

COMMIT;

-- 반영 결과 확인
SELECT table_schema, table_name
  FROM information_schema.tables
 WHERE table_schema = 'smfr'
   AND table_name = 'building_users';
