-- ============================================================================
-- 메뉴 등록 — 장례식장 관리시스템 › 건물관리 › 건물별 사용자 (2026-12-13)
-- ============================================================================
--
-- 화면: web/src/Apps/JSini.Web.Funeral/Components/Pages/BuildingUserMapping.razor
-- 표:   deploy/sql/building-users-2026-12-13.sql (smfr.building_users)
-- 대상 DB: jsiniportal (스키마: scom)
-- 실행:
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -f deploy/sql/building-users-menu-2026-12-13.sql
--
-- 두 번 돌려도 안전하다(ON CONFLICT).
--
-- ── 위치와 경로 ──────────────────────────────────────────────────────────────
-- 장례식장 관리시스템 › 건물관리(BUILDING) 아래 「장비」(order_no 4) 다음(5)에 둔다.
-- 새 메뉴이므로 path 를 @page 와 같은 '/funeral/building/user' 로 적고,
-- route_key 는 'funeral.building.user' 로 맞춘다.
--
-- ── 권한 ─────────────────────────────────────────────────────────────────────
-- 시스템관리자(SYSTEM_ADMINISTRATOR) 역할에 열람·조회·등록·수정·삭제·엑셀 권한을 부여한다.
-- ============================================================================

BEGIN;

INSERT INTO scom.system_menus (
    id, name, path, route_key, pid, type, title, icon, order_no,
    status, hide_in_menu, is_deleted, keep_alive, affix_tab, dom_cached,
    menu_visible_with_forbidden, hide_children_in_menu, hide_in_breadcrumb, hide_in_tab,
    use_mobile, use_tablet,
    use_view, use_search, use_create, use_delete, use_update, use_print, use_excel,
    use_cust1, use_cust2, use_cust3, use_cust4, use_cust5, use_cust6, use_cust7, use_cust8,
    created_at, created_by, updated_at
)
VALUES (
    'BUILDING_USER',
    '건물별 사용자',
    '/funeral/building/user',
    'funeral.building.user',
    'BUILDING',
    'MENU',
    '건물별 사용자',
    'lucide:users',
    5,
    1, false, false, false, false, false,
    false, false, false, false,
    true, true,
    true, true, true, true, true, false, true,
    false, false, false, false, false, false, false, false,
    now(), 'building-user', '-infinity'
)
ON CONFLICT (id) DO UPDATE SET
    name       = EXCLUDED.name,
    path       = EXCLUDED.path,
    route_key  = EXCLUDED.route_key,
    pid        = EXCLUDED.pid,
    type       = EXCLUDED.type,
    title      = EXCLUDED.title,
    icon       = EXCLUDED.icon,
    order_no   = EXCLUDED.order_no,
    status     = 1,
    is_deleted = false,
    use_view   = true,
    use_search = true,
    use_create = true,
    use_delete = true,
    use_update = true,
    use_print  = false,
    use_excel  = true,
    updated_at = now(),
    updated_by = 'building-user';

INSERT INTO scom.role_menus (
    role_id, menu_id,
    can_view, can_search, can_create, can_delete, can_update, can_print, can_excel,
    can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
    created_at, created_by, is_deleted
)
VALUES (
    'SYSTEM_ADMINISTRATOR', 'BUILDING_USER',
    true, true, true, true, true, false, true,
    false, false, false, false, false, false, false, false,
    now(), 'building-user', false
)
ON CONFLICT (role_id, menu_id) DO UPDATE SET
    can_view   = true,
    can_search = true,
    can_create = true,
    can_update = true,
    can_delete = true,
    can_print  = false,
    can_excel  = true,
    is_deleted = false,
    updated_at = now(),
    updated_by = 'building-user';

COMMIT;

-- 반영 결과 확인
SELECT m.id, m.pid, m.title, m.path, m.route_key, m.icon, m.order_no, m.status, m.is_deleted,
       r.role_id, r.can_view, r.can_search, r.can_create, r.can_update, r.can_delete, r.can_excel
  FROM scom.system_menus m
  LEFT JOIN scom.role_menus r ON r.menu_id = m.id AND NOT r.is_deleted
 WHERE m.id = 'BUILDING_USER';
