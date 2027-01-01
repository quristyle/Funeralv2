-- ============================================================
-- 메뉴 등록 — 생활과환경 › 만다라트 (2027-01-01)
-- ============================================================
--
-- 화면: web/src/Apps/JSini.Web.LifeEnv/Components/Pages/MandalartPage.razor
-- 표:   deploy/sql/mandalart-2027-01-01.sql (scom.mandalart_boards)
-- 대상 DB: jsiniportal (스키마 scom)
--
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -v ON_ERROR_STOP=1 -f deploy/sql/portal-menu-mandalart-2027-01-01.sql
--
-- 두 번 돌려도 안전하다 (ON CONFLICT DO UPDATE).
--
-- ── 배치와 권한 ─────────────────────────────────────────────
-- 생활과환경(LIFEENV) 아래 날씨(10) · 생일(20) 다음(30)에 둔다.
-- 개인 목표 관리 화면이라 모든 사용자(ALL_USERS)와 관리자(ADMINISTRATOR ·
-- SYSTEM_ADMINISTRATOR)가 자기 보드를 만들고 고칠 수 있게 권한을 준다.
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
VALUES (
    'LIFE_MANDALART',
    'LifeMandalart',
    '/life/mandalart',
    'life.mandalart',
    'LIFEENV',
    'MENU',
    '만다라트',
    'lucide:grid-3x3',
    30,
    1, false, false, false, false, false,
    false, false, false, false,
    true, true,
    true, true, true, true, true, false, false,
    false, false, false, false, false, false, false, false,
    now(), 'mandalart', '-infinity'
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
    use_mobile = true,
    use_tablet = true,
    use_view   = true,
    use_search = true,
    use_create = true,
    use_update = true,
    use_delete = true,
    use_print  = false,
    use_excel  = false,
    updated_at = now(),
    updated_by = 'mandalart';

INSERT INTO scom.role_menus (
    role_id, menu_id,
    can_view, can_search, can_create, can_delete, can_update, can_print, can_excel,
    can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
    created_at, created_by, is_deleted
)
SELECT r.role_id, 'LIFE_MANDALART',
       true, true, true, true, true, false, false,
       false, false, false, false, false, false, false, false,
       now(), 'mandalart', false
  FROM (VALUES ('ALL_USERS'), ('ADMINISTRATOR'), ('SYSTEM_ADMINISTRATOR')) AS r(role_id)
ON CONFLICT (role_id, menu_id) DO UPDATE SET
    can_view   = true,
    can_search = true,
    can_create = true,
    can_update = true,
    can_delete = true,
    can_print  = false,
    can_excel  = false,
    is_deleted = false,
    updated_at = now(),
    updated_by = 'mandalart';

COMMIT;

-- 반영 결과 확인
SELECT m.id, m.title, m.path, m.route_key, m.pid, m.icon, m.order_no, m.status,
       r.role_id, r.can_view, r.can_create, r.can_update, r.can_delete
  FROM scom.system_menus m
  LEFT JOIN scom.role_menus r ON r.menu_id = m.id AND NOT r.is_deleted
 WHERE m.id = 'LIFE_MANDALART'
 ORDER BY r.role_id;
