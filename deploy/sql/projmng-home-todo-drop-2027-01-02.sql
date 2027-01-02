-- 프로젝트관리 「할일」 기능 제거 — 화면 /projmng/todo/list · /projmng/todo/monitor 와
-- 그 자료를 걷어낸다. 코드(화면·HomeTodoService·업무 비서 search_todos)는 같은 커밋에서 지웠다.
-- DB 가 둘이다. 위는 projmng(별칭 jsini), 아래는 jsiniportal(별칭 jsini-comm).

-- ── projmng ──────────────────────────────────────────────
DROP TABLE IF EXISTS projmng.home_todo;

-- 할일만 쓰던 공통코드 묶음(상태 · 되풀이 할 일 목록)과 그 머리 줄.
DELETE FROM projmng.devcomm
 WHERE cm_pcd IN ('TODO_STATE', 'HOMEWORK')
    OR (cm_pcd = '' AND cm_cd IN ('TODO_STATE', 'HOMEWORK'));

-- ── jsiniportal ──────────────────────────────────────────
-- role_menus · menu_favorites 는 외래키 ON DELETE CASCADE 로 함께 지워진다.
-- menu_usage_logs 는 기록이라 남긴다.
DELETE FROM scom.system_menus WHERE id IN ('PM_TODO_LIST', 'PM_TODO_MONITOR');
DELETE FROM scom.system_menus WHERE id = 'PM_TODO';
