-- ============================================================
-- 메뉴 등록 — 장례식장 › 건물관리 › 시설 · 건물별 시설 (2026-12-16)
-- ============================================================
--
-- 화면: web/src/Apps/JSini.Web.Funeral/Components/Pages/FacilityList.razor
--       web/src/Apps/JSini.Web.Funeral/Components/Pages/BuildingFacilityMapping.razor
-- 대상 DB: jsiniportal (스키마 scom). 권한은 시스템관리자(SYSTEM_ADMINISTRATOR)에게만 준다.
--
--   psql -h jin114.co.kr -p 31015 -U funeralv2 -d jsiniportal -v ON_ERROR_STOP=1 -f deploy/sql/portal-menu-funeral-facility-2026-12-16.sql
--
-- 두 번 돌려도 안전하다 (ON CONFLICT DO UPDATE).
-- ============================================================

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
VALUES
(
    'FACILITY', 'FacilityList', '/funeral/building/facility', 'funeral.building.facility',
    'BUILDING', 'MENU', '시설', 'lucide:boxes', 6,
    1, false, false, false, false, false,
    false, false, false, false,
    true, true,
    true, true, true, true, true, false, true,
    false, false, false, false, false, false, false, false,
    now(), 'admin', '-infinity'
),
(
    'BUILDING_FACILITY', 'BuildingFacilityMapping', '/funeral/building/facility-map', 'funeral.building.facility-map',
    'BUILDING', 'MENU', '건물별 시설', 'lucide:list-checks', 7,
    1, false, false, false, false, false,
    false, false, false, false,
    true, true,
    true, true, true, true, true, false, true,
    false, false, false, false, false, false, false, false,
    now(), 'admin', '-infinity'
)
ON CONFLICT (id) DO UPDATE SET
    name = EXCLUDED.name,
    path = EXCLUDED.path,
    route_key = EXCLUDED.route_key,
    pid = EXCLUDED.pid,
    title = EXCLUDED.title,
    icon = EXCLUDED.icon,
    order_no = EXCLUDED.order_no,
    is_deleted = false,
    updated_at = now(),
    updated_by = 'admin';

INSERT INTO scom.role_menus (
    role_id, menu_id,
    can_view, can_search, can_create, can_delete, can_update, can_print, can_excel,
    can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
    created_at, created_by, is_deleted
)
SELECT 'SYSTEM_ADMINISTRATOR', m.id,
       true, true, true, true, true, false, true,
       false, false, false, false, false, false, false, false,
       now(), 'admin', false
FROM (VALUES ('FACILITY'), ('BUILDING_FACILITY')) AS m(id)
ON CONFLICT (role_id, menu_id) DO UPDATE SET
    can_view = true,
    can_search = true,
    can_create = true,
    can_delete = true,
    can_update = true,
    can_excel = true,
    is_deleted = false,
    updated_at = now(),
    updated_by = 'admin';

COMMIT;
