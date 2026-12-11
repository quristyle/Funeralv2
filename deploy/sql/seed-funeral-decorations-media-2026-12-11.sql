-- ============================================================================
-- 영정 장식 기본 이미지 10종 등록 — funeralv2.smfr.media_sources (SourceType = IMAGE)
-- 멱등 스크립트(ON CONFLICT DO NOTHING).
-- ============================================================================
BEGIN;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('87eebeaa911c530ca4dd898a1c4390f3', '흰 국화 (영정 추모화)', '흰국화', 'IMAGE', '/api/file/download/7f195fe0-3dba-5ca5-9caf-9f0d00fe844d', 504295, 10, '영정 사진 하단·모서리 헌화 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/7f195fe0-3dba-5ca5-9caf-9f0d00fe844d', true, false, 'COMPLETED', false, false, '7f195fe0-3dba-5ca5-9caf-9f0d00fe844d', '7f195fe0-3dba-5ca5-9caf-9f0d00fe844d')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('57411d524d3e5ed3a9e20c0553d87db8', '흰 카라 백합 꽃다발', '카라꽃다발', 'IMAGE', '/api/file/download/a17ad924-80ac-5815-b731-b15b689ecef5', 568075, 20, '영정 좌하단·측면 헌화 장식 (Wikimedia Commons · CC BY 2.0)', NOW(), 'System', false, '/api/file/thumbnail/a17ad924-80ac-5815-b731-b15b689ecef5', true, false, 'COMPLETED', false, false, 'a17ad924-80ac-5815-b731-b15b689ecef5', 'a17ad924-80ac-5815-b731-b15b689ecef5')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('3343890621a95232ae022979e899fe4f', '흰 백합 (단송이)', '흰백합', 'IMAGE', '/api/file/download/1ffebd5a-8c53-535c-a155-7da81d1b53a0', 707529, 30, '기독교·천주교 및 일반 영정 헌화 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/1ffebd5a-8c53-535c-a155-7da81d1b53a0', true, false, 'COMPLETED', false, false, '1ffebd5a-8c53-535c-a155-7da81d1b53a0', '1ffebd5a-8c53-535c-a155-7da81d1b53a0')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('01698464e6c0573fa419d6095b41a8ad', '흰 장미 (추모 백장미)', '흰장미', 'IMAGE', '/api/file/download/cd9fb136-639d-5a62-9e16-aa3ef70e75d4', 726061, 40, '영정 사진 모서리·하단 추모 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/cd9fb136-639d-5a62-9e16-aa3ef70e75d4', true, false, 'COMPLETED', false, false, 'cd9fb136-639d-5a62-9e16-aa3ef70e75d4', 'cd9fb136-639d-5a62-9e16-aa3ef70e75d4')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('786f0b697fcc5b5dbb67e09f0e7c0a7c', '불교 백연화 (연꽃)', '불교연꽃', 'IMAGE', '/api/file/download/10128868-0798-596c-9aa5-6fe6b57ec7d1', 333164, 50, '불교 영정 사진 하단·상단 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/10128868-0798-596c-9aa5-6fe6b57ec7d1', true, false, 'COMPLETED', false, false, '10128868-0798-596c-9aa5-6fe6b57ec7d1', '10128868-0798-596c-9aa5-6fe6b57ec7d1')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('5f1dc955d14652a8bd435b57847a5d12', '불교 금장 법륜', '금장법륜', 'IMAGE', '/api/file/download/e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5', 878093, 60, '불교 영정 상단·모서리 상징 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5', true, false, 'COMPLETED', false, false, 'e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5', 'e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('326685405f6051a1bbb014f0e0fd33ef', '기독교 금장 십자가', '금장십자가', 'IMAGE', '/api/file/download/3ded100e-6300-5292-aa97-98e74c7c9584', 11491, 70, '기독교·천주교 영정 상단·모서리 상징 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/3ded100e-6300-5292-aa97-98e74c7c9584', true, false, 'COMPLETED', false, false, '3ded100e-6300-5292-aa97-98e74c7c9584', '3ded100e-6300-5292-aa97-98e74c7c9584')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('31fe0f4c48f558a08e8f2f3ef636d33c', '영정 모서리 추모 띠', '모서리추모띠', 'IMAGE', '/api/file/download/e8776014-9d03-5f62-aeee-bf5d02c84207', 15128, 80, '영정 좌상단 대각선 조의 띠 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/e8776014-9d03-5f62-aeee-bf5d02c84207', true, false, 'COMPLETED', false, false, 'e8776014-9d03-5f62-aeee-bf5d02c84207', 'e8776014-9d03-5f62-aeee-bf5d02c84207')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('9e8ec18d66b05044a3e5891266967abc', '금장 전통 모서리 문양', '금장코너문양', 'IMAGE', '/api/file/download/a2e8c0be-d042-51b4-a3a9-0a7d2db58d46', 139915, 90, '영정 액자 네 모서리 금장 테두리 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/a2e8c0be-d042-51b4-a3a9-0a7d2db58d46', true, false, 'COMPLETED', false, false, 'a2e8c0be-d042-51b4-a3a9-0a7d2db58d46', 'a2e8c0be-d042-51b4-a3a9-0a7d2db58d46')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('92b361f2bff55a2f851dcd79be9fc1cf', '금장 꽃모서리 장식', '금장꽃코너', 'IMAGE', '/api/file/download/c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a', 313812, 100, '영정 액자 우하단 꽃문양 코너 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a', true, false, 'COMPLETED', false, false, 'c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a', 'c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a')
ON CONFLICT (id) DO NOTHING;

COMMIT;
