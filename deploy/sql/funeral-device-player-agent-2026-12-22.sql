-- 장비 줄에 플레이어 허브 접속의 User-Agent 를 남긴다 — 플랫폼을 안 보내는 옛 플레이어도
-- 브라우저판(어느 브라우저 · OS)인지 설치본인지 가른다.
-- EF 마이그레이션 20261222091050_AddDevicePlayerAgent 와 같다. 운영 반영 완료(2026-12-22).

START TRANSACTION;
ALTER TABLE smfr.devices ADD player_agent character varying(400);
COMMENT ON COLUMN smfr.devices.player_agent IS '플레이어가 허브에 붙을 때 보낸 User-Agent (실행 프로그램 판별 근거)';

INSERT INTO smfr."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261222091050_AddDevicePlayerAgent', '10.0.11');

COMMIT;

