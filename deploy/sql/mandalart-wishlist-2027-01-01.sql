-- ============================================================
-- 만다라트 항목별 위시리스트 테이블 생성 (2027-01-01)
-- ============================================================
--
-- 화면: web/src/Apps/JSini.Web.LifeEnv/Components/Pages/MandalartPage.razor
-- API:  microservices/AuthServer/Endpoints/MandalartEndpoints.cs
-- 대상 DB: jsiniportal (스키마 scom)
--
--   psql -h 127.0.0.1 -p 31015 -U funeralv2 -d jsiniportal -v ON_ERROR_STOP=1 -f deploy/sql/mandalart-wishlist-2027-01-01.sql
--
-- 두 번 돌려도 안전하다 (IF NOT EXISTS).
--
-- ── 구조 ────────────────────────────────────────────────────
-- 만다라트 9x9 보드의 73개 고유 슬롯(core · sub:0..7 · act:0..7:0..7)에
-- 항목별 위시리스트를 연결해 관리한다.
-- 중앙 블록의 세부 목표(sub:i)와 외곽 블록의 중심(sub:i)은 같은 slot_key 를 쓴다.
-- ============================================================

BEGIN;

CREATE TABLE IF NOT EXISTS scom.mandalart_wishlists (
    id           uuid          PRIMARY KEY,
    board_id     uuid          NOT NULL REFERENCES scom.mandalart_boards(id) ON DELETE CASCADE,
    account_id   varchar(100)  NOT NULL,
    slot_key     varchar(20)   NOT NULL,
    title        varchar(200)  NOT NULL,
    memo         text          NOT NULL DEFAULT '',
    link_url     varchar(500)  NOT NULL DEFAULT '',
    target_price bigint        NULL,
    is_completed boolean       NOT NULL DEFAULT false,
    sort_order   integer       NOT NULL DEFAULT 0,
    created_at   timestamptz   NOT NULL DEFAULT now(),
    updated_at   timestamptz   NOT NULL DEFAULT now(),
    is_deleted   boolean       NOT NULL DEFAULT false
);

CREATE INDEX IF NOT EXISTS ix_mandalart_wishlists_board_slot
    ON scom.mandalart_wishlists (board_id, slot_key, sort_order, created_at)
    WHERE NOT is_deleted;

CREATE INDEX IF NOT EXISTS ix_mandalart_wishlists_account_board
    ON scom.mandalart_wishlists (account_id, board_id)
    WHERE NOT is_deleted;

COMMIT;
