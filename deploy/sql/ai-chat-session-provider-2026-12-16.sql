-- ============================================================
-- AI 대화별 선택 공급자 보관 — scom.ai_chat_sessions.provider (2026-12-16)
-- ============================================================
--
-- 화면: web/src/Shared/JSini.Web.Components/Layout/AiChatPanel.razor
-- 서버: microservices/AIAgentServer/Services/AiChatStore.cs
--
-- 대화 기록마다 시작 시 결정한 AI 공급자(jsini · exaone 등)를 유지한다.
-- 브라우저 localStorage 에만 두면 대화 기록을 오갈 때 AI 가 뒤섞이고
-- 기기(PC·모바일) 간에도 맞지 않는다.
--
--   psql -h … -U funeralv2 -d jsiniportal -f deploy/sql/ai-chat-session-provider-2026-12-16.sql
--
-- 두 번 돌려도 안전하다.
-- ============================================================

ALTER TABLE scom.ai_chat_sessions
    ADD COLUMN IF NOT EXISTS provider text;

COMMENT ON COLUMN scom.ai_chat_sessions.provider IS
    '대화 시작 시 선택한 AI 공급자(jsini · exaone 등). NULL이면 기본 공급자(jsini)';
