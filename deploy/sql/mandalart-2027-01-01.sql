-- ============================================================
-- 만다라트(Mandalart) 보드 테이블 생성 (2027-01-01)
-- ============================================================
--
-- 화면: web/src/Apps/JSini.Web.LifeEnv/Components/Pages/MandalartPage.razor
-- API:  microservices/AuthServer/Endpoints/MandalartEndpoints.cs
-- 대상 DB: jsiniportal (스키마 scom)
--
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -v ON_ERROR_STOP=1 -f deploy/sql/mandalart-2027-01-01.sql
--
-- 두 번 돌려도 안전하다 (IF NOT EXISTS).
--
-- ── 구조 ────────────────────────────────────────────────────
-- 9x9 만다라트 한 장은 1개의 핵심 목표(core), 8개의 세부 목표(subGoals),
-- 각 세부 목표별 8개의 실천 항목(actions[8][8])으로 고정된 73개 슬롯이다.
-- 계정별(account_id = scom.accounts.id)로 여러 보드를 두고 cells_json(jsonb)에 담는다.
-- ============================================================

BEGIN;

CREATE TABLE IF NOT EXISTS scom.mandalart_boards (
    id          uuid         PRIMARY KEY,
    account_id  varchar(100) NOT NULL,
    title       varchar(200) NOT NULL,
    cells_json  jsonb        NOT NULL DEFAULT '{}'::jsonb,
    created_at  timestamptz  NOT NULL DEFAULT now(),
    updated_at  timestamptz  NOT NULL DEFAULT now(),
    is_deleted  boolean      NOT NULL DEFAULT false
);

CREATE INDEX IF NOT EXISTS ix_mandalart_boards_account_active
    ON scom.mandalart_boards (account_id, updated_at DESC)
    WHERE NOT is_deleted;

COMMIT;
