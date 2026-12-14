-- ============================================================
-- 메뉴 등록 — 상태관리 › 운영 제어 › JSini MSA 제어판 (2026-12-14)
-- ============================================================
--
-- 화면: 없다. 이 메뉴는 **바깥 화면을 끼워 넣는다**(type = EMBEDDED).
--       띄우는 것은 admin.jsini.co.kr — 이 저장소의 admin/JSini.AdminConsole 이다.
--       셸의 공용 화면(JSini.Web.Shell/Components/Pages/Embedded.razor)이 받고,
--       주소는 아래 iframe_src 가 정한다.
-- 문서: docs/msa-console.md
--
--   psql -h … -U funeralv2 -d jsiniportal -f portal-menu-msa-console-2026-12-14.sql
--
-- 두 번 돌려도 안전하다(ON CONFLICT).
--
-- ── 왜 「운영 제어」 묶음인가 ───────────────────────────────
--
-- 그 묶음(menu.status-control)에 이미 「UMS 운영 제어」(/nums_prod)가 있다.
-- 그쪽이 **남의 시스템**을 같은 방식으로 끼워 띄우고 있고, 이것은 **우리 것**이다.
-- 한 짝이라 한 자리에 있어야 나란히 읽힌다. order_no 는 그 다음(1)이다.
--
-- ── route_key 를 비운다 ────────────────────────────────────
--
-- EMBEDDED 메뉴에는 열쇠가 없다. 셸의 공용 화면이 포괄 라우트(/embed/{*경로})라
-- RouteKey 를 붙일 수 없고(아키텍처 테스트가 막는다), 주소는 이 메뉴의 path 를
-- 이어서 만든다 — 그래서 **path 가 곧 주소**다: /embed/msa_console.
-- component 칸은 라우팅에 쓰이지 않고 메뉴 관리 화면이 「어느 화면인가」를
-- 보여 줄 때만 읽는다(EmbeddedRoute.ScreenFile).
--
-- ── 누가 보는가 ────────────────────────────────────────────
--
-- 운영 서비스를 **끌 수 있는** 화면이다. 시스템관리자와 서버관리자 둘만 넣는다.
-- 더 줄 역할이 생기면 메뉴 권한 화면(/admin/auth/menu-role)에서 더한다.
--
-- **메뉴 권한이 제어판의 문지기가 아니다.** 메뉴를 감추면 포털에서 안 보일 뿐이고,
-- admin.jsini.co.kr 은 주소를 아는 누구에게나 열려 있다 — 거기서 막는 것은
-- 제어판 자신의 로그인 하나다(docs/msa-console.md 「문지기가 하나뿐이다」).
--
-- 조회만 하는 끼움 화면이라 권한 항목은 열람·조회 둘만 켠다. 등록·수정·삭제·엑셀을
-- 켜 두면 역할 권한 화면에 눌러도 아무 일 없는 체크칸이 생긴다.
-- ============================================================

BEGIN;

INSERT INTO scom.system_menus (
    id, name, path, route_key, component, pid, type, title, icon, order_no,
    status, hide_in_menu, is_deleted, keep_alive, affix_tab, dom_cached,
    menu_visible_with_forbidden, hide_children_in_menu, hide_in_breadcrumb, hide_in_tab,
    iframe_src,
    use_mobile, use_tablet,
    use_view, use_search, use_create, use_delete, use_update, use_print, use_excel,
    use_cust1, use_cust2, use_cust3, use_cust4, use_cust5, use_cust6, use_cust7, use_cust8,
    created_at, created_by, updated_at
)
VALUES (
    'SYS_MSA_CONSOLE',
    'msa_console',
    '/msa_console',
    NULL,                                        -- EMBEDDED 는 열쇠를 안 쓴다(머리말)
    'JSini.Web.Shell/Components/Pages/Embedded.razor',
    '67014435-6bd2-4cbf-a471-67d3d4104c45',      -- 상태관리 › 운영 제어(CATALOG)
    'EMBEDDED',
    'JSini MSA 제어판',
    'lucide:server-cog',
    1,
    1, false, false, false, false, false,
    false, false, false, false,
    'https://admin.jsini.co.kr/',
    true, true,
    true, true, false, false, false, false, false,
    false, false, false, false, false, false, false, false,
    now(), 'msa-console', '-infinity'
)
ON CONFLICT (id) DO UPDATE SET
    name       = EXCLUDED.name,
    path       = EXCLUDED.path,
    route_key  = EXCLUDED.route_key,
    component  = EXCLUDED.component,
    pid        = EXCLUDED.pid,
    type       = EXCLUDED.type,
    title      = EXCLUDED.title,
    icon       = EXCLUDED.icon,
    order_no   = EXCLUDED.order_no,
    iframe_src = EXCLUDED.iframe_src,
    status     = 1,
    is_deleted = false,
    updated_at = now(),
    updated_by = 'msa-console';

-- 시스템관리자 · 서버관리자에게만 열람·조회를 준다(머리말).
INSERT INTO scom.role_menus (
    role_id, menu_id,
    can_view, can_search, can_create, can_delete, can_update, can_print, can_excel,
    can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
    created_at, created_by, is_deleted
)
SELECT r.role_id, 'SYS_MSA_CONSOLE',
       true, true, false, false, false, false, false,
       false, false, false, false, false, false, false, false,
       now(), 'msa-console', false
  FROM (VALUES ('SYSTEM_ADMINISTRATOR'), ('SERVER_ADMIN')) AS r(role_id)
ON CONFLICT (role_id, menu_id) DO UPDATE SET
    can_view   = true,
    can_search = true,
    is_deleted = false,
    updated_at = now(),
    updated_by = 'msa-console';

COMMIT;

-- 넣은 결과 확인
SELECT m.id, m.title, m.path, m.type, m.iframe_src, m.order_no, m.status,
       r.role_id, r.can_view
  FROM scom.system_menus m
  LEFT JOIN scom.role_menus r ON r.menu_id = m.id AND NOT r.is_deleted
 WHERE m.id = 'SYS_MSA_CONSOLE'
 ORDER BY r.role_id;

-- 포털에서 열리는 주소는 /embed/msa_console 이다(path 를 이은 것).
