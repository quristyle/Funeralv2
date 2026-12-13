-- ============================================================
-- 「가입현황」 메뉴를 들인다 (scom · 포털 DB)
-- ============================================================
--
--   가입현황  SYS_SIGNUP  /admin/system/signup  admin.system.signup
--
-- 포털관리 › 시스템관리(`b24f9105-…`) 아래, 「계정」 다음 자리에 붙인다.
--
-- ── 화면은 전부터 있었고, 메뉴만 없었다 ─────────────────────
--
-- `/admin/system/signup` 은 이미 제 주소를 가진 화면이다. 다만 메뉴 표에 줄이
-- 없어 사이드바에 안 뜨고 계정 관리의 단추로만 들어왔다. 기본이 차단이라
-- (docs/screen-access.md) 그동안은 `[ScreenAccess("admin.system.account")]` 로
-- 계정 관리의 권한을 빌려 쓰고 있었다 — 이 줄이 들어오면 제 열쇠로 판정되므로
-- 그 신고를 걷어냈다. **이 SQL 을 안 돌리면 그 화면은 막힌다.**
--
-- ── 권한은 「계정」(ACCOUNT) 에서 베낀다 ────────────────────
--
-- 빌려 쓰던 권한이 바로 그것이라, 베끼면 **열리는 사람이 전과 같다.** 역할
-- 이름을 여기에 손으로 적지 않는다 — 적어 두면 역할이 늘거나 줄 때 이 화면만
-- 그날 자리에 남는다.
--
-- 저쪽에서 `can_view = false` 인 역할(FUNERAL_OPERATOR · SERVER_ADMIN)은 여기서도
-- 안 열린다 — 켜는 권한을 전부 저쪽 `can_view` 로 묶어 둔다.
--
-- 켜는 것은 보기·조회·수정·삭제·엑셀이다. 승인이 수정, 거절이 삭제고(신청을
-- 지운다), 결합도 수정이다. 새로 만드는 길은 없다(신청은 로그인 화면에서 들어온다).
--
-- ── 차례(order_no) ──────────────────────────────────────────
--
-- 3 은 비어 있던 번호다(0·1·2·4…9 가 차 있다). 「계정」 가까이 서면서 **다른
-- 메뉴 행은 한 줄도 안 건드린다.**
--
-- 두 번 돌려도 안전하다.

BEGIN;

-- ── 메뉴 한 줄 ───────────────────────────────────────────────
INSERT INTO scom.system_menus
    (id, name, path, pid, type, title, icon, order_no,
     hide_in_menu, status, created_at, created_by, keep_alive,
     use_view, use_search, use_create, use_update, use_delete, use_excel, use_print,
     use_mobile, use_tablet,
     route_key)
VALUES
    ('SYS_SIGNUP', 'Signup', '/admin/system/signup', 'b24f9105-0dbf-4d30-a13d-b7997def1d5d', 'MENU',
     '가입현황', 'lucide:clipboard-check', 3,
     false, 1, now(), 'signup-menu', false,
     true, true, false, true, true, true, false,
     true, true,
     'admin.system.signup')
ON CONFLICT (id) DO NOTHING;

-- ── 권한은 「계정」에서 베낀다 ───────────────────────────────
INSERT INTO scom.role_menus
    (role_id, menu_id, can_view, can_search, can_create, can_delete, can_update,
     can_print, can_excel,
     can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
     is_deleted, created_at, created_by)
SELECT s.role_id, 'SYS_SIGNUP',
       s.can_view, s.can_search, false, s.can_view AND s.can_delete, s.can_view AND s.can_update,
       false, s.can_view AND s.can_excel,
       false, false, false, false, false, false, false, false,
       false, now(), 'signup-menu'
  FROM scom.role_menus s
 WHERE s.menu_id = 'ACCOUNT'
   AND NOT s.is_deleted
   AND NOT EXISTS (
       SELECT 1 FROM scom.role_menus x
        WHERE x.role_id = s.role_id AND x.menu_id = 'SYS_SIGNUP');

COMMIT;

-- 확인
--   SELECT id, title, path, route_key, pid, order_no, icon
--     FROM scom.system_menus WHERE id = 'SYS_SIGNUP';
--   SELECT menu_id, role_id, can_view, can_search, can_update, can_delete, can_excel
--     FROM scom.role_menus WHERE menu_id = 'SYS_SIGNUP' ORDER BY role_id;
--
-- 되돌리기
--   DELETE FROM scom.menu_favorites WHERE menu_id = 'SYS_SIGNUP';
--   DELETE FROM scom.role_menus     WHERE menu_id = 'SYS_SIGNUP';
--   DELETE FROM scom.system_menus   WHERE id      = 'SYS_SIGNUP';
--   (그리고 SignupList.razor 에 [ScreenAccess("admin.system.account")] 를 되돌린다)
