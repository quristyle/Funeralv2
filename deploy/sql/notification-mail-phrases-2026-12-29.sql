-- ============================================================
-- 메일 추천 문구 — 표 · 메뉴 · 권한 · 기본 문구 (scom · 포털 DB)
-- ============================================================
--
--   표    scom.mail_phrases
--   메뉴  SYS_MAIL_PHRASE  /admin/mail/phrase  admin.mail.phrase  (알림 관리 HD_PUSH 아래, 메일 보내기 다음)
--   권한  SYSTEM_ADMINISTRATOR 만 (조회 · 등록 · 수정 · 삭제)
--
-- 메일 보내기(/admin/mail/send)의 「추천 문구」 칸이 is_active 인 것을 읽는다.
-- 읽는 길은 메일 보내기 권한으로도 열리므로, 메일 보내기를 쓰는 사람에게
-- 이 메뉴를 따로 줄 필요는 없다.
--
-- 본문은 평문이다(줄바꿈 그대로) — 넣는 쪽이 빈 줄마다 문단으로 바꾼다.
-- 기본 문구는 업무 메일 갈래(요청 · 독촉 · 회의 · 자료 전달 · 일정 변경 ·
-- 거절 · 감사 · 사과 · 보고 · 연말 인사 …)를 참고해 새로 적은 것이다.
--
-- 두 번 돌려도 안전하다. 되돌리기는 맨 아래.

BEGIN;

CREATE TABLE IF NOT EXISTS scom.mail_phrases (
    id          text                     PRIMARY KEY,
    category    text                     NOT NULL,
    title       text                     NOT NULL,
    body        text                     NOT NULL,
    sort_order  integer                  NOT NULL DEFAULT 0,
    is_active   boolean                  NOT NULL DEFAULT true,

    created_at  timestamp with time zone NOT NULL DEFAULT now(),
    created_by  text,
    updated_at  timestamp with time zone,
    updated_by  text,
    is_deleted  boolean                  NOT NULL DEFAULT false
);

CREATE INDEX IF NOT EXISTS "IX_mail_phrases_category"
    ON scom.mail_phrases (category, sort_order);

-- ── 메뉴 ─────────────────────────────────────────────────────
INSERT INTO scom.system_menus
    (id, name, path, pid, type, title, icon, order_no,
     hide_in_menu, status, created_at, created_by, keep_alive,
     use_view, use_search, use_create, use_update, use_delete, use_excel, use_print,
     route_key)
VALUES
    ('SYS_MAIL_PHRASE', 'MailPhrase', '/admin/mail/phrase', 'HD_PUSH', 'MENU',
     '메일 추천 문구', 'lucide:clipboard-pen', 9,
     false, 1, now(), 'mail-phrase-menu', false,
     true, true, true, true, true, true, false,
     'admin.mail.phrase')
ON CONFLICT (id) DO NOTHING;

-- ── 권한은 시스템관리자에게 ──────────────────────────────────
INSERT INTO scom.role_menus
    (role_id, menu_id, can_view, can_search, can_create, can_delete, can_update,
     can_print, can_excel,
     can_cust1, can_cust2, can_cust3, can_cust4, can_cust5, can_cust6, can_cust7, can_cust8,
     is_deleted, created_at, created_by)
SELECT 'SYSTEM_ADMINISTRATOR', 'SYS_MAIL_PHRASE',
       true, true, true, true, true,
       false, true,
       false, false, false, false, false, false, false, false,
       false, now(), 'mail-phrase-menu'
 WHERE NOT EXISTS (
     SELECT 1 FROM scom.role_menus x
      WHERE x.role_id = 'SYSTEM_ADMINISTRATOR' AND x.menu_id = 'SYS_MAIL_PHRASE');

-- ── 기본 문구 ────────────────────────────────────────────────
INSERT INTO scom.mail_phrases (id, category, title, body, sort_order, created_by) VALUES
('seed-hello-01', '인사말', '기본 인사', E'안녕하십니까, JSini (이름)입니다.', 10, 'mail-phrase-seed'),
('seed-hello-02', '인사말', '처음 연락드릴 때', E'안녕하십니까. 처음 인사드립니다.\n(회사명) (부서) (이름)입니다. (소개해 주신 분)을 통해 연락처를 받아 메일 드립니다.', 20, 'mail-phrase-seed'),
('seed-hello-03', '인사말', '오랜만에 연락드릴 때', E'안녕하십니까, 오랜만에 인사드립니다.\n그간 별고 없으셨는지요. JSini (이름)입니다.', 30, 'mail-phrase-seed'),
('seed-hello-04', '인사말', '회신에 대한 인사', E'빠르게 회신해 주셔서 감사합니다.', 40, 'mail-phrase-seed'),

('seed-request-01', '요청', '업무 요청', E'(자료명) 작성을 부탁드리고자 연락드립니다.\n\n1. 목적: (무엇에 쓰는지)\n2. 범위: (대상 · 기간)\n3. 양식: 첨부한 양식을 참고해 주십시오.\n4. 기한: (월/일)까지\n\n바쁘신 중에 번거롭게 해 드려 죄송합니다. 궁금하신 점은 편하게 말씀해 주십시오.', 10, 'mail-phrase-seed'),
('seed-request-02', '요청', '검토 요청', E'첨부한 (문서명)의 검토를 부탁드립니다.\n특히 (확인할 부분)을 중심으로 봐 주시면 감사하겠습니다.\n(월/일)까지 의견을 주시면 반영해 다음 단계를 진행하겠습니다.', 20, 'mail-phrase-seed'),
('seed-request-03', '요청', '확인 요청', E'아래 내용이 맞는지 확인 부탁드립니다.\n\n- (확인할 사항 1)\n- (확인할 사항 2)\n\n다른 점이 있으면 알려 주십시오.', 30, 'mail-phrase-seed'),

('seed-remind-01', '독촉', '진행 상황 확인', E'지난 (월/일)에 부탁드린 (요청 건)의 진행 상황을 확인하고자 연락드립니다.\n후속 일정 때문에 (월/일)까지 회신을 받을 수 있으면 큰 도움이 되겠습니다.\n혹시 진행에 어려움이 있으시면 말씀해 주십시오. 함께 방법을 찾아보겠습니다.', 10, 'mail-phrase-seed'),
('seed-remind-02', '독촉', '기한 임박 안내', E'(요청 건)의 기한이 (월/일)로 다가와 다시 한번 말씀드립니다.\n이미 보내 주셨다면 이 메일은 넘겨 주십시오.', 20, 'mail-phrase-seed'),

('seed-meeting-01', '회의 요청', '회의 요청', E'(안건) 관련하여 회의를 요청드립니다.\n\n- 목적: (이번 회의에서 정할 것)\n- 후보 일시: ① (월/일 시각) ② (월/일 시각)\n- 장소: (회의실 / 화상회의)\n\n편하신 시간을 알려 주시면 일정 초대를 보내 드리겠습니다.', 10, 'mail-phrase-seed'),
('seed-meeting-02', '회의 요청', '회의 결과 공유', E'오늘 회의에 참석해 주셔서 감사합니다. 논의한 내용을 정리해 공유드립니다.\n\n1. 결정 사항: (내용)\n2. 할 일: (담당자 · 기한)\n3. 다음 회의: (일시)\n\n빠진 내용이 있으면 말씀해 주십시오.', 20, 'mail-phrase-seed'),

('seed-deliver-01', '자료 전달', '요청 자료 전달', E'요청하신 (자료명)을 첨부해 보내 드립니다.\n\n주요 내용은 다음과 같습니다.\n- (핵심 1)\n- (핵심 2)\n\n검토하시고 고칠 부분이 있으면 말씀해 주십시오. 반영하겠습니다.', 10, 'mail-phrase-seed'),
('seed-deliver-02', '자료 전달', '수정본 전달', E'말씀해 주신 의견을 반영한 수정본을 보내 드립니다.\n바뀐 부분은 (표시 방법)으로 표시해 두었습니다.', 20, 'mail-phrase-seed'),

('seed-reschedule-01', '일정 변경', '일정 변경 요청', E'(사유)로 인해 (월/일)로 잡혀 있던 (일정)을 조정해야 할 것 같습니다.\n갑작스럽게 변경을 말씀드리게 되어 죄송합니다.\n\n가능한 일정은 ① (월/일 시각) ② (월/일 시각) 입니다.\n다른 편한 시간이 있으시면 알려 주십시오.', 10, 'mail-phrase-seed'),

('seed-decline-01', '거절·보류', '정중한 거절', E'제안해 주셔서 감사합니다.\n내부에서 검토한 결과 (이유)로 이번에는 진행이 어렵게 되었습니다.\n대신 (가능한 대안)은 도와드릴 수 있으니, 필요하시면 말씀해 주십시오.\n좋은 기회를 주셔서 다시 한번 감사드립니다.', 10, 'mail-phrase-seed'),
('seed-decline-02', '거절·보류', '검토 보류', E'보내 주신 (안건)은 (사유)로 결정이 조금 늦어질 것 같습니다.\n(월/일)까지 결과를 다시 말씀드리겠습니다.', 20, 'mail-phrase-seed'),

('seed-thanks-01', '감사', '도움에 대한 감사', E'(도와주신 일) 덕분에 (결과)를 잘 마무리할 수 있었습니다. 진심으로 감사드립니다.\n저희가 도울 일이 있으면 언제든 말씀해 주십시오.', 10, 'mail-phrase-seed'),

('seed-apology-01', '사과·해명', '사과와 조치 안내', E'불편을 드려 진심으로 사과드립니다.\n\n1. 발생 내용: (무슨 일이 있었는지)\n2. 조치 내용: (지금까지 한 일)\n3. 재발 방지: (앞으로 할 일)\n\n같은 일이 반복되지 않도록 더욱 주의하겠습니다.', 10, 'mail-phrase-seed'),
('seed-apology-02', '사과·해명', '회신 지연 사과', E'회신이 늦어 죄송합니다.', 20, 'mail-phrase-seed'),

('seed-report-01', '보고', '결과 보고', E'(업무명) 결과를 보고드립니다.\n\n결론: (한 문장)\n\n근거\n- (숫자 · 사실)\n\n다음 단계\n- (할 일 · 일정)\n\n확인이 필요한 사항\n- (결정해 주실 것)\n\n자세한 내용은 첨부를 참고해 주십시오.', 10, 'mail-phrase-seed'),

('seed-ack-01', '확인 회신', '받았다는 회신', E'메일 잘 받았습니다. 확인 후 (요일)까지 답변드리겠습니다.', 10, 'mail-phrase-seed'),
('seed-ack-02', '확인 회신', '처리 완료 알림', E'말씀하신 (요청 건)은 처리를 마쳤습니다. 확인 부탁드립니다.', 20, 'mail-phrase-seed'),

('seed-closing-01', '맺음말', '기본 맺음', E'감사합니다.', 10, 'mail-phrase-seed'),
('seed-closing-02', '맺음말', '문의 안내 맺음', E'궁금하신 점은 언제든 연락 주십시오.\n감사합니다.', 20, 'mail-phrase-seed'),
('seed-closing-03', '맺음말', '좋은 하루 맺음', E'오늘도 좋은 하루 보내십시오.\n감사합니다.', 30, 'mail-phrase-seed'),

('seed-yearend-01', '연말 인사', '한 해 감사 인사', E'올 한 해 함께해 주셔서 진심으로 감사드립니다.\n(함께한 일)을 무사히 마칠 수 있었던 것은 모두 보내 주신 협조 덕분입니다.\n새해에도 좋은 동반자로 함께할 수 있기를 바랍니다.\n건강하고 따뜻한 연말 보내십시오.', 10, 'mail-phrase-seed'),
('seed-yearend-02', '연말 인사', '새해 인사', E'새해 복 많이 받으십시오.\n올해도 변함없는 관심과 협조 부탁드립니다.', 20, 'mail-phrase-seed')
ON CONFLICT (id) DO NOTHING;

COMMIT;

-- ── 확인 ─────────────────────────────────────────────────────
-- SELECT category, count(*) FROM scom.mail_phrases WHERE NOT is_deleted GROUP BY 1 ORDER BY 1;
-- SELECT id, title, path, route_key, pid, order_no FROM scom.system_menus WHERE id = 'SYS_MAIL_PHRASE';
-- SELECT role_id, can_view, can_create, can_update, can_delete FROM scom.role_menus WHERE menu_id = 'SYS_MAIL_PHRASE';
--
-- 되돌리기
--   DELETE FROM scom.menu_favorites WHERE menu_id = 'SYS_MAIL_PHRASE';
--   DELETE FROM scom.role_menus     WHERE menu_id = 'SYS_MAIL_PHRASE';
--   DELETE FROM scom.system_menus   WHERE id      = 'SYS_MAIL_PHRASE';
--   DROP TABLE scom.mail_phrases;
