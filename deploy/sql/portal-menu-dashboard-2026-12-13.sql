-- ============================================================
-- 「대시보드」 메뉴를 들인다 (scom · 포털 DB)
-- ============================================================
--
--   대시보드  PORTAL_DASHBOARD  /admin/dashboard  admin.dashboard
--
-- 사이드바 맨 위(뿌리, order_no -1)에 화면 하나로 선다. 묶음 아래에 두지 않는다 —
-- 모든 사용자가 여는 첫 판이라 펼치지 않고 바로 눌려야 한다.
--
-- 권한은 「모든사용자」(ALL_USERS) 하나에 보기·조회만 준다. 카드마다 다시
-- 권한을 따지므로(사이트 문의 카드는 문의내역 메뉴를 볼 수 있는 사람에게만 선다)
-- 화면 자체는 누구에게나 열어도 된다.
--
-- 두 번 돌려도 안전하다.

BEGIN;

INSERT INTO scom.system_menus
    (id, name, path, pid, type, title, icon, order_no,
     hide_in_menu, status, created_at, created_by, keep_alive,
     use_view, use_search, use_create, use_update, use_delete, use_excel, use_print,
     use_mobile, use_tablet,
     route_key)
VALUES
    ('PORTAL_DASHBOARD', 'PortalDashboard', '/admin/dashboard', NULL, 'MENU',
     '대시보드', 'lucide:layout-dashboard', -1,
     false, 1, now(), 'dashboard-menu', false,
     true, true, false, false, false, false, false,
     true, true,
     'admin.dashboard')
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.role_menus
    (role_id, menu_id, can_view, can_search, can_create, can_delete, can_update,
     can_print, can_excel,
     can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
     is_deleted, created_at, created_by)
SELECT 'ALL_USERS', 'PORTAL_DASHBOARD',
       true, true, false, false, false,
       false, false,
       false, false, false, false, false, false, false, false,
       false, now(), 'dashboard-menu'
 WHERE NOT EXISTS (
       SELECT 1 FROM scom.role_menus x
        WHERE x.role_id = 'ALL_USERS' AND x.menu_id = 'PORTAL_DASHBOARD');

COMMIT;

-- 확인
--   SELECT id, title, path, route_key, pid, order_no, icon
--     FROM scom.system_menus WHERE id = 'PORTAL_DASHBOARD';
--   SELECT role_id, can_view, can_search FROM scom.role_menus WHERE menu_id = 'PORTAL_DASHBOARD';
--
-- 되돌리기
--   DELETE FROM scom.role_menus   WHERE menu_id = 'PORTAL_DASHBOARD';
--   DELETE FROM scom.system_menus WHERE id      = 'PORTAL_DASHBOARD';
