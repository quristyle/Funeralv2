-- ============================================================
-- 레이아웃 상단 아이콘 등록 — 내 개인일정 (2026-12-15)
-- ============================================================
--
-- scom.layout_header_icons 에 'private_schedule' 아이콘을 넣는다.
-- 누르면 오른쪽 서랍에 로그인한 사람의 개인일정(projmng.dev_wbs 의 Private 줄)이 열린다.
-- 권한은 프로젝트 일정표(/projmng/proj/scheduler)를 따른다. 자리는 「AI 일정 메모」 바로 뒤다.
--
-- 두 번 돌려도 안전하다(밀어내기는 아직 5 번 이상에 들어서지 않은 줄만 · ON CONFLICT).
-- ============================================================

BEGIN;

UPDATE scom.layout_header_icons
   SET order_no = order_no + 1, updated_at = now()
 WHERE order_no >= 5
   AND icon_key <> 'private_schedule'
   AND NOT EXISTS (SELECT 1 FROM scom.layout_header_icons WHERE icon_key = 'private_schedule');

INSERT INTO scom.layout_header_icons (id, icon_key, title, icon, route_key, path, default_enabled, order_no, description, created_at, is_deleted)
VALUES ('private_schedule', 'private_schedule', '내 개인일정', 'jsini-icon-calendar-user',
        'projmng.proj.scheduler', '/projmng/proj/scheduler', true, 5, '내 개인일정 서랍 열기', now(), false)
ON CONFLICT (icon_key) DO UPDATE SET
    title = EXCLUDED.title,
    icon = EXCLUDED.icon,
    route_key = EXCLUDED.route_key,
    path = EXCLUDED.path,
    default_enabled = EXCLUDED.default_enabled,
    order_no = 5,
    description = EXCLUDED.description,
    is_deleted = false,
    updated_at = now();

COMMIT;

SELECT id, icon_key, title, icon, route_key, path, default_enabled, order_no
  FROM scom.layout_header_icons
 WHERE NOT is_deleted
 ORDER BY order_no;
