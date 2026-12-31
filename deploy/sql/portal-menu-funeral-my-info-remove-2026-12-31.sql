-- ============================================================
-- 장례식장 「나의정보」 메뉴를 지운다 (scom 스키마 · 포털 DB)
-- ============================================================
--
-- `/info/my-info`(`MY_INFO`, 셸 주소 `/funeral/info/my-info`)는 쓰지 않는 화면이라
-- 화면(`MyInfoPage.razor`)과 그것만 부르던 `GET /api/funeral/info/my-info` 를
-- 함께 걷어냈다. 아이디·권한은 사용자 메뉴의 「내 정보」, 업무 규칙은 업무 설정이 보여 준다.
--
-- 지우기 전 실측: 하위 메뉴 0 · 즐겨찾기 0 · 권한 줄 6(모두 살아 있음).
-- `menu_usage_logs` 는 외래키가 없는 이력이라 그대로 둔다.
--
-- 포털 DB(jsiniportal)에 돌린다. 두 번 돌려도 안전하다.

-- `role_menus` · `menu_favorites` 가 외래키로 `system_menus.id` 를 본다 — 먼저 지운다.
DELETE FROM scom.role_menus     WHERE menu_id = 'MY_INFO';
DELETE FROM scom.menu_favorites WHERE menu_id = 'MY_INFO';

DELETE FROM scom.system_menus   WHERE id = 'MY_INFO';

-- ── 확인 ─────────────────────────────────────────────────────
-- 셋 다 0 이어야 한다.
--
--   SELECT (SELECT count(*) FROM scom.system_menus   WHERE id      = 'MY_INFO') AS menu,
--          (SELECT count(*) FROM scom.role_menus     WHERE menu_id = 'MY_INFO') AS role,
--          (SELECT count(*) FROM scom.menu_favorites WHERE menu_id = 'MY_INFO') AS fav;
