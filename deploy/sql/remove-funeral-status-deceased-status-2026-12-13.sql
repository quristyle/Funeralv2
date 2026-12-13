-- ============================================================
-- 장례식장 고인 현황(/funeral/status/deceased-status) 메뉴 제거
-- ============================================================
--
-- 고인 현황(DeceasedStatus) 화면 제거에 따라 DB 메뉴(DECEASED_STATUS)와
-- 연결된 역할 권한, 즐겨찾기, 사용 기록을 함께 삭제한다.
--
-- 대상 DB: jsiniportal (스키마 scom)
-- 실행:
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -f deploy/sql/remove-funeral-status-deceased-status-2026-12-13.sql
--
-- 두 번 돌려도 안전하다(멱등).

BEGIN;

-- 1. 메뉴 사용 기록 삭제
DELETE FROM scom.menu_usage_logs
 WHERE menu_id = 'DECEASED_STATUS'
    OR menu_id IN (
        SELECT id FROM scom.system_menus
         WHERE path IN ('/status/deceased-status', '/funeral/status/deceased-status')
            OR route_key = 'funeral.status.deceased-status'
    )
    OR menu_path IN ('/status/deceased-status', '/funeral/status/deceased-status')
    OR route_key = 'funeral.status.deceased-status';

-- 2. 역할-메뉴 권한 매핑 삭제
DELETE FROM scom.role_menus
 WHERE menu_id = 'DECEASED_STATUS'
    OR menu_id IN (
        SELECT id FROM scom.system_menus
         WHERE path IN ('/status/deceased-status', '/funeral/status/deceased-status')
            OR route_key = 'funeral.status.deceased-status'
    );

-- 3. 메뉴 즐겨찾기 삭제
DELETE FROM scom.menu_favorites
 WHERE menu_id = 'DECEASED_STATUS'
    OR menu_id IN (
        SELECT id FROM scom.system_menus
         WHERE path IN ('/status/deceased-status', '/funeral/status/deceased-status')
            OR route_key = 'funeral.status.deceased-status'
    );

-- 4. 시스템 메뉴 삭제
DELETE FROM scom.system_menus
 WHERE id = 'DECEASED_STATUS'
    OR path IN ('/status/deceased-status', '/funeral/status/deceased-status')
    OR route_key = 'funeral.status.deceased-status';

COMMIT;

-- ── 확인 ─────────────────────────────────────────────────────
-- 모두 0 이어야 한다.
--
-- SELECT (SELECT count(*) FROM scom.system_menus    WHERE id = 'DECEASED_STATUS' OR path IN ('/status/deceased-status', '/funeral/status/deceased-status') OR route_key = 'funeral.status.deceased-status') AS menu_count,
--        (SELECT count(*) FROM scom.role_menus      WHERE menu_id = 'DECEASED_STATUS') AS role_menu_count,
--        (SELECT count(*) FROM scom.menu_favorites  WHERE menu_id = 'DECEASED_STATUS') AS favorite_count,
--        (SELECT count(*) FROM scom.menu_usage_logs WHERE menu_id = 'DECEASED_STATUS' OR menu_path IN ('/status/deceased-status', '/funeral/status/deceased-status') OR route_key = 'funeral.status.deceased-status') AS usage_log_count;
