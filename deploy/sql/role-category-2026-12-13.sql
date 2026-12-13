-- ============================================================================
-- 역할 카테고리 컬럼 추가 및 기본 카테고리 분류 (2026-12-13)
-- ============================================================================
--
-- 화면: web/src/Apps/JSini.Web.Admin/Components/Pages/RoleList.razor (/admin/auth/role)
-- API:  microservices/AuthServer/Services/RoleService.cs
-- 마이그레이션: 20261213095030_AddRoleCategory
-- 대상 DB: jsiniportal (스키마: scom)
-- 실행:
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -f deploy/sql/role-category-2026-12-13.sql
--
-- 두 번 돌려도 안전하다(멱등). 이미 카테고리가 적힌 역할은 덮어쓰지 않는다.
-- ============================================================================

BEGIN;

ALTER TABLE scom.roles
    ADD COLUMN IF NOT EXISTS category character varying(100) NULL;

COMMENT ON COLUMN scom.roles.category IS '역할 카테고리 (분류)';

-- 기존 시스템 역할에 기본 카테고리 채우기 (비어 있는 행만 대상)
UPDATE scom.roles
   SET category = CASE id
       WHEN 'ALL_USERS'                    THEN '공통'
       WHEN 'SYSTEM_ADMINISTRATOR'         THEN '시스템'
       WHEN 'ADMINISTRATOR'                THEN '시스템'
       WHEN 'SERVER_ADMIN'                 THEN '시스템'
       WHEN 'HIDDEN_ADMIN'                 THEN '시스템'
       WHEN 'DEVELOPMENT_TEST1'            THEN '시스템'
       WHEN 'FUNERAL_HOME_OPERATION'       THEN '장례식장'
       WHEN 'FUNERAL_OPERATOR'             THEN '장례식장'
       WHEN 'FUNERAL_PHOTO_MANAGEMENT'     THEN '장례식장'
       WHEN 'HELPDESK_MANAGER'             THEN '헬프데스크'
       WHEN 'HELPDESK_USER'                THEN '헬프데스크'
       WHEN 'PROJMNG_ADMIN'                THEN '프로젝트관리'
       WHEN 'PROJECT_MANAGEMENT_DEVELOPER' THEN '프로젝트관리'
       WHEN 'PROJMNG_JSINITEAM'            THEN '프로젝트관리'
       WHEN 'PROJMNG_MNM_SMG'              THEN '프로젝트관리'
       WHEN 'TRANSPORT_MANAGER'            THEN '운송관리'
       WHEN 'TRANSPORT_USER'               THEN '운송관리'
       WHEN 'PARTNER_ADMINISTRATOR'        THEN '파트너'
       WHEN 'PARTNER'                      THEN '파트너'
       ELSE category
   END
 WHERE category IS NULL;

INSERT INTO scom."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261213095030_AddRoleCategory', '10.0.11')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;

-- 반영 결과 확인
SELECT column_name, data_type, character_maximum_length, is_nullable
  FROM information_schema.columns
 WHERE table_schema = 'scom'
   AND table_name = 'roles'
   AND column_name = 'category';

SELECT COALESCE(category, '(미분류)') AS category, id, name, status
  FROM scom.roles
 ORDER BY category NULLS LAST, name;

SELECT "MigrationId", "ProductVersion"
  FROM scom."__EFMigrationsHistory"
 WHERE "MigrationId" = '20261213095030_AddRoleCategory';
