-- ============================================================
-- 장례식장 「자료실」 화면을 메뉴에서 걷어낸다 (scom 스키마 · 포털 DB)
-- ============================================================
--
-- `/funeral/help/archive`(DB 경로는 옛 `/help/archive`, 메뉴 ID `ARCHIVE`) 화면
-- `ArchiveListPage.razor` 를 지웠으므로 메뉴만 남으면 눌렀을 때 「준비 중」이 뜬다.
-- AuthServer 의 자료실 API·표(`help_archives`)는 그대로 둔다.
--
-- 두 번 돌려도 안전하다.

-- role_menus · menu_favorites 가 system_menus.id 를 참조하므로 먼저 지운다.
DELETE FROM scom.role_menus     WHERE menu_id = 'ARCHIVE';
DELETE FROM scom.menu_favorites WHERE menu_id = 'ARCHIVE';
DELETE FROM scom.system_menus   WHERE id      = 'ARCHIVE';

-- 확인 — 셋 다 0 이어야 한다.
--
--   SELECT (SELECT count(*) FROM scom.system_menus   WHERE id      = 'ARCHIVE') AS menu,
--          (SELECT count(*) FROM scom.role_menus     WHERE menu_id = 'ARCHIVE') AS role,
--          (SELECT count(*) FROM scom.menu_favorites WHERE menu_id = 'ARCHIVE') AS fav;
