-- ============================================================
-- 장례식장 간편 현황(/funeral/status/simple) · 모바일 현황(/funeral/status/mobile) 메뉴 제거
-- ============================================================
--
-- 두 화면(SimpleStatus · MobileStatus) 제거에 따라 DB 메뉴(FUNERAL_SIMPLE · FUNERAL_MOBILE)와
-- 연결된 역할 권한, 즐겨찾기, 사용 기록을 함께 삭제한다.
--
-- 대상 DB: jsiniportal (스키마 scom)
-- 실행:
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -f deploy/sql/remove-funeral-status-mobile-simple-2026-12-13.sql
--
-- 두 번 돌려도 안전하다(멱등).

BEGIN;

-- 1. 메뉴 사용 기록 삭제
DELETE FROM scom.menu_usage_logs
 WHERE menu_id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE')
    OR menu_path IN ('/status/simple', '/status/mobile', '/funeral/status/simple', '/funeral/status/mobile')
    OR route_key IN ('funeral.status.simple', 'funeral.status.mobile');

-- 2. 역할-메뉴 권한 매핑 삭제
DELETE FROM scom.role_menus
 WHERE menu_id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE');

-- 3. 메뉴 즐겨찾기 삭제
DELETE FROM scom.menu_favorites
 WHERE menu_id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE');

-- 4. 시스템 메뉴 삭제
DELETE FROM scom.system_menus
 WHERE id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE')
    OR path IN ('/status/simple', '/status/mobile', '/funeral/status/simple', '/funeral/status/mobile')
    OR route_key IN ('funeral.status.simple', 'funeral.status.mobile');

COMMIT;

-- ── 확인 ─────────────────────────────────────────────────────
-- 모두 0 이어야 한다.
--
-- SELECT (SELECT count(*) FROM scom.system_menus    WHERE id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE') OR path IN ('/status/simple', '/status/mobile', '/funeral/status/simple', '/funeral/status/mobile') OR route_key IN ('funeral.status.simple', 'funeral.status.mobile')) AS menu_count,
--        (SELECT count(*) FROM scom.role_menus      WHERE menu_id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE')) AS role_menu_count,
--        (SELECT count(*) FROM scom.menu_favorites  WHERE menu_id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE')) AS favorite_count,
--        (SELECT count(*) FROM scom.menu_usage_logs WHERE menu_id IN ('FUNERAL_SIMPLE', 'FUNERAL_MOBILE') OR menu_path IN ('/status/simple', '/status/mobile', '/funeral/status/simple', '/funeral/status/mobile') OR route_key IN ('funeral.status.simple', 'funeral.status.mobile')) AS usage_log_count;
