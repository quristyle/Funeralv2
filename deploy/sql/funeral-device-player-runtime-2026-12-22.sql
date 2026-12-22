-- 장비 줄에 플레이어 실행 환경(플랫폼 · 버전 · 상세 · 보고 시각)을 남긴다.
-- EF 마이그레이션 20261222070336_AddDevicePlayerRuntime 과 같다. 운영 반영 완료(2026-12-22).

START TRANSACTION;
ALTER TABLE smfr.devices ADD player_platform character varying(20);
COMMENT ON COLUMN smfr.devices.player_platform IS '플레이어 실행 환경 (windows · android · linux · macos · web)';

ALTER TABLE smfr.devices ADD player_reported_at timestamp with time zone;
COMMENT ON COLUMN smfr.devices.player_reported_at IS '플레이어가 실행 환경을 마지막으로 보고한 시각';

ALTER TABLE smfr.devices ADD player_runtime character varying(200);
COMMENT ON COLUMN smfr.devices.player_runtime IS '플레이어 실행 환경 상세 (브라우저 이름 · OS 판)';

ALTER TABLE smfr.devices ADD player_version character varying(50);
COMMENT ON COLUMN smfr.devices.player_version IS '플레이어 앱 버전';

INSERT INTO smfr."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261222070336_AddDevicePlayerRuntime', '10.0.11');

COMMIT;

