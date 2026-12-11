-- ============================================================================
-- 영정 장식 기본 이미지 70종 등록 — funeralv2.smfr.media_sources (SourceType = IMAGE)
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

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('aceffded9293517990722cc4faeae094', '흰 호접란 줄기 (추모 난초)', '호접란줄기', 'IMAGE', '/api/file/download/9d4573d6-ffb8-5e9a-a393-3877f51e7ab5', 241047, 110, '영정 좌우 측면 헌화 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/9d4573d6-ffb8-5e9a-a393-3877f51e7ab5', true, false, 'COMPLETED', false, false, '9d4573d6-ffb8-5e9a-a393-3877f51e7ab5', '9d4573d6-ffb8-5e9a-a393-3877f51e7ab5')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('8ce39aadcf5351d2b9dca157d2ff883c', '흰 호접란 꽃송이 (단송이)', '흰호접란', 'IMAGE', '/api/file/download/62f4f2f4-dd75-5548-96b2-fe8fce0b6bba', 410706, 120, '영정 모서리·하단 백난초 헌화 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/62f4f2f4-dd75-5548-96b2-fe8fce0b6bba', true, false, 'COMPLETED', false, false, '62f4f2f4-dd75-5548-96b2-fe8fce0b6bba', '62f4f2f4-dd75-5548-96b2-fe8fce0b6bba')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('77e30b9dd01a555c9a5f52d24fd00342', '연분홍 호접란 꽃다발', '연분홍난초', 'IMAGE', '/api/file/download/31ff1a41-6d3f-59b0-b47c-6fe05bef7944', 463019, 130, '영정 하단·측면 은은한 호접란 꽃다발 장식 (Wikimedia Commons · CC BY 4.0)', NOW(), 'System', false, '/api/file/thumbnail/31ff1a41-6d3f-59b0-b47c-6fe05bef7944', true, false, 'COMPLETED', false, false, '31ff1a41-6d3f-59b0-b47c-6fe05bef7944', '31ff1a41-6d3f-59b0-b47c-6fe05bef7944')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('b8b671f624b0573ba86cfc198f402a4a', '흰 목련 (추모 백목련)', '흰목련', 'IMAGE', '/api/file/download/4f0a2a3d-3ace-517e-b100-27018b98fbfd', 246682, 140, '영정 사진 하단·모서리 순백 목련 추모화 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/4f0a2a3d-3ace-517e-b100-27018b98fbfd', true, false, 'COMPLETED', false, false, '4f0a2a3d-3ace-517e-b100-27018b98fbfd', '4f0a2a3d-3ace-517e-b100-27018b98fbfd')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('97e3465f0f3f5ae3b9555f9b9f010b03', '흰 작약 (추모 백작약)', '흰작약', 'IMAGE', '/api/file/download/70566112-a4f2-5337-8371-297fae69318a', 585705, 150, '영정 하단 풍성한 백작약 헌화 장식 (Wikimedia Commons · CC BY-SA 2.0)', NOW(), 'System', false, '/api/file/thumbnail/70566112-a4f2-5337-8371-297fae69318a', true, false, 'COMPLETED', false, false, '70566112-a4f2-5337-8371-297fae69318a', '70566112-a4f2-5337-8371-297fae69318a')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('ec554e91f6f653b28729fd8cae567fce', '흰 동백꽃 (추모 백동백)', '흰동백', 'IMAGE', '/api/file/download/57fd9342-c365-50ac-9980-9bae73daa6a3', 127963, 160, '영정 모서리·측면 단아한 백동백 추모화 (Wikimedia Commons · CC BY 2.0)', NOW(), 'System', false, '/api/file/thumbnail/57fd9342-c365-50ac-9980-9bae73daa6a3', true, false, 'COMPLETED', false, false, '57fd9342-c365-50ac-9980-9bae73daa6a3', '57fd9342-c365-50ac-9980-9bae73daa6a3')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('1d269fbedb565b9ca383ef22da054ebc', '상아빛 백장미 (단송이)', '상아장미', 'IMAGE', '/api/file/download/ccb8e9ed-92fb-5d8d-94b4-b2175062a28b', 522254, 170, '영정 모서리·하단 은은한 상아빛 백장미 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/ccb8e9ed-92fb-5d8d-94b4-b2175062a28b', true, false, 'COMPLETED', false, false, 'ccb8e9ed-92fb-5d8d-94b4-b2175062a28b', 'ccb8e9ed-92fb-5d8d-94b4-b2175062a28b')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('359df2036beb57fab53ef7b4332fe841', '흰 들꽃 한 쌍 (추모화)', '흰들꽃', 'IMAGE', '/api/file/download/8b1478e4-63d3-5f7c-b0b5-532fbaed3d21', 336012, 180, '영정 하단 소박한 흰 들꽃 추모 장식 (Wikimedia Commons · CC BY 2.0)', NOW(), 'System', false, '/api/file/thumbnail/8b1478e4-63d3-5f7c-b0b5-532fbaed3d21', true, false, 'COMPLETED', false, false, '8b1478e4-63d3-5f7c-b0b5-532fbaed3d21', '8b1478e4-63d3-5f7c-b0b5-532fbaed3d21')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('2cd4aabcc99051fe8d79b56942074303', '연분홍 백합 (추모화)', '연분홍백합', 'IMAGE', '/api/file/download/00a1697d-b9e8-5708-94ac-52ef55477959', 547550, 190, '영정 하단·모서리 연분홍 백합 헌화 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/00a1697d-b9e8-5708-94ac-52ef55477959', true, false, 'COMPLETED', false, false, '00a1697d-b9e8-5708-94ac-52ef55477959', '00a1697d-b9e8-5708-94ac-52ef55477959')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('c385a43cd31659768b07dd4bf2c6f84a', '황금빛 만개 튤립 (추모화)', '황금튤립', 'IMAGE', '/api/file/download/5107e939-fbdb-5408-a411-114a7cd5610b', 291090, 200, '영정 하단 따뜻한 황금빛 튤립 헌화 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/5107e939-fbdb-5408-a411-114a7cd5610b', true, false, 'COMPLETED', false, false, '5107e939-fbdb-5408-a411-114a7cd5610b', '5107e939-fbdb-5408-a411-114a7cd5610b')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('26bc492b540c5347ad6243a1bad45b9c', '노란 튤립 (단송이)', '노란튤립', 'IMAGE', '/api/file/download/d480809c-9c35-5de2-977c-d89f2881ccff', 129977, 210, '영정 측면 단정한 노란 튤립 추모화 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/d480809c-9c35-5de2-977c-d89f2881ccff', true, false, 'COMPLETED', false, false, 'd480809c-9c35-5de2-977c-d89f2881ccff', 'd480809c-9c35-5de2-977c-d89f2881ccff')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('c041124b718d593fbcef7a4df2df57fa', '흰 장미 문양 (백장미)', '백장미문양', 'IMAGE', '/api/file/download/fd5b00f4-ca77-5eb4-995a-dac652944d29', 272527, 220, '영정 상단·모서리 백장미 상징 문양 (Wikimedia Commons · CC BY-SA 3.0)', NOW(), 'System', false, '/api/file/thumbnail/fd5b00f4-ca77-5eb4-995a-dac652944d29', true, false, 'COMPLETED', false, false, 'fd5b00f4-ca77-5eb4-995a-dac652944d29', 'fd5b00f4-ca77-5eb4-995a-dac652944d29')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('e1dfd47cbe7f5c918c5bb579890d76ee', '금장 월계수 화환', '금장월계관', 'IMAGE', '/api/file/download/682c7af2-96e5-5e83-8efa-a5aa69b2334a', 268044, 230, '고인의 영예를 기리는 금장 월계수 화환 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/682c7af2-96e5-5e83-8efa-a5aa69b2334a', true, false, 'COMPLETED', false, false, '682c7af2-96e5-5e83-8efa-a5aa69b2334a', '682c7af2-96e5-5e83-8efa-a5aa69b2334a')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('1137a576a6565a3a98502f0a1985dd32', '은장 올리브 화환', '은장화환', 'IMAGE', '/api/file/download/c5adfeac-c141-5d79-9c28-cd1fa440950d', 174366, 240, '평화와 안식을 기원하는 은장 올리브 화환 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/c5adfeac-c141-5d79-9c28-cd1fa440950d', true, false, 'COMPLETED', false, false, 'c5adfeac-c141-5d79-9c28-cd1fa440950d', 'c5adfeac-c141-5d79-9c28-cd1fa440950d')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('6dde8b68b9f65e23896acc85dcd7f52f', '금장 근조 리본 월계관', '근조월계관', 'IMAGE', '/api/file/download/290a8e90-d30a-599d-9645-6adda5ddcd78', 182698, 250, '검은 근조 리본이 감긴 금장 월계수 추모 화환 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/290a8e90-d30a-599d-9645-6adda5ddcd78', true, false, 'COMPLETED', false, false, '290a8e90-d30a-599d-9645-6adda5ddcd78', '290a8e90-d30a-599d-9645-6adda5ddcd78')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('4f2a15ff3f6c5e8cab6cd4bb805597b0', '금장 월계수 가지 (좌측)', '월계수좌측', 'IMAGE', '/api/file/download/6202cb83-0093-5ab2-a85a-75382eff309d', 111468, 260, '영정 좌측 테두리 감싸는 금장 월계수 가지 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/6202cb83-0093-5ab2-a85a-75382eff309d', true, false, 'COMPLETED', false, false, '6202cb83-0093-5ab2-a85a-75382eff309d', '6202cb83-0093-5ab2-a85a-75382eff309d')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('7dc4848da89c5152a8f8514426a5e969', '추모 촛불 (황금 불꽃)', '추모촛불', 'IMAGE', '/api/file/download/7d6099d4-57c8-52ed-9014-1d5139f237a0', 37713, 270, '영정 하단·측면 헌화용 추모 촛불 장식 (Wikimedia Commons · CC BY-SA 3.0)', NOW(), 'System', false, '/api/file/thumbnail/7d6099d4-57c8-52ed-9014-1d5139f237a0', true, false, 'COMPLETED', false, false, '7d6099d4-57c8-52ed-9014-1d5139f237a0', '7d6099d4-57c8-52ed-9014-1d5139f237a0')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('971396b1ab655b9d9711645bb28a83f9', '기독교 은장 십자가', '은장십자가', 'IMAGE', '/api/file/download/b97d36bb-6823-5125-bfe1-ab332ddb3746', 28551, 280, '기독교·천주교 영정 상단·모서리 입체 은장 십자가 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/b97d36bb-6823-5125-bfe1-ab332ddb3746', true, false, 'COMPLETED', false, false, 'b97d36bb-6823-5125-bfe1-ab332ddb3746', 'b97d36bb-6823-5125-bfe1-ab332ddb3746')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('b215e187b54b59d8a7193d7be3c40ee2', '기독교 백합 십자가 (금장)', '백합십자가', 'IMAGE', '/api/file/download/c5481cee-086b-5eab-bb3d-51f7ebf7273a', 62987, 290, '기독교·천주교 영정용 백합 문양 금장 십자가 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/c5481cee-086b-5eab-bb3d-51f7ebf7273a', true, false, 'COMPLETED', false, false, 'c5481cee-086b-5eab-bb3d-51f7ebf7273a', 'c5481cee-086b-5eab-bb3d-51f7ebf7273a')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('164df2b0d6555064a0ca60769f634aa6', '기독교 켈틱 십자가 (금장)', '켈틱십자가', 'IMAGE', '/api/file/download/8863966a-49b3-5379-8469-abcd208d389a', 42402, 300, '기독교·천주교 영정용 전통 원형 고리 금장 십자가 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/8863966a-49b3-5379-8469-abcd208d389a', true, false, 'COMPLETED', false, false, '8863966a-49b3-5379-8469-abcd208d389a', '8863966a-49b3-5379-8469-abcd208d389a')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('8eb4d524d7c552a1bf360be591986816', '기독교 파테 십자가 (은장)', '파테십자가', 'IMAGE', '/api/file/download/cebc8567-210d-5179-8d71-5f3f5877fe1b', 91597, 310, '기독교·천주교 영정 상단 은장 파테 십자가 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/cebc8567-210d-5179-8d71-5f3f5877fe1b', true, false, 'COMPLETED', false, false, 'cebc8567-210d-5179-8d71-5f3f5877fe1b', 'cebc8567-210d-5179-8d71-5f3f5877fe1b')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('91d2f8e825c15b219bf8faccddc12d52', '기독교 평화의 비둘기', '평화비둘기', 'IMAGE', '/api/file/download/b5fff785-9d7c-5071-a314-5e94858c952f', 199767, 320, '올리브 가지를 문 흰 평화의 비둘기 추모 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/b5fff785-9d7c-5071-a314-5e94858c952f', true, false, 'COMPLETED', false, false, 'b5fff785-9d7c-5071-a314-5e94858c952f', 'b5fff785-9d7c-5071-a314-5e94858c952f')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('f4b33138b4da5083bed2918c44861a53', '천사 날개 추모 문양 (금장)', '천사날개', 'IMAGE', '/api/file/download/8130667f-05e7-560e-92ec-e370a03d2b22', 265242, 330, '영정 상단·하단 천국 안식 기원 금장 날개 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/8130667f-05e7-560e-92ec-e370a03d2b22', true, false, 'COMPLETED', false, false, '8130667f-05e7-560e-92ec-e370a03d2b22', '8130667f-05e7-560e-92ec-e370a03d2b22')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('b85a5dc9d6d0534683015c798208063e', '천주교 IHS 성체 문양', '성체문양', 'IMAGE', '/api/file/download/04c4a98b-9e15-5afc-9d07-73947b9bcd11', 122513, 340, '천주교 영정 상단·모서리 IHS 금장 성체 문양 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/04c4a98b-9e15-5afc-9d07-73947b9bcd11', true, false, 'COMPLETED', false, false, '04c4a98b-9e15-5afc-9d07-73947b9bcd11', '04c4a98b-9e15-5afc-9d07-73947b9bcd11')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('6cce9c9e71b256bb948f2ffc8b4bf27b', '천주교 키로(☧) 금장 문양', '키로문양', 'IMAGE', '/api/file/download/70fa2ee5-598a-5edc-87ff-dd8a16ee77aa', 28511, 350, '천주교 영정 상단 알파·오메가 키로 금장 상징 (Wikimedia Commons · CC BY 4.0)', NOW(), 'System', false, '/api/file/thumbnail/70fa2ee5-598a-5edc-87ff-dd8a16ee77aa', true, false, 'COMPLETED', false, false, '70fa2ee5-598a-5edc-87ff-dd8a16ee77aa', '70fa2ee5-598a-5edc-87ff-dd8a16ee77aa')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('e059f43e5f6f5676a1e449c577a71dd8', '천주교 성모 백합 문양 (금장)', '성모백합', 'IMAGE', '/api/file/download/229b01f6-37c8-5de1-ae25-30b62741c632', 123267, 360, '천주교 영정 상단·모서리 금장 성모 백합 문양 (Wikimedia Commons · CC BY 1.0)', NOW(), 'System', false, '/api/file/thumbnail/229b01f6-37c8-5de1-ae25-30b62741c632', true, false, 'COMPLETED', false, false, '229b01f6-37c8-5de1-ae25-30b62741c632', '229b01f6-37c8-5de1-ae25-30b62741c632')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('8f46a58f94dc5a868441802377255bae', '천주교 금장 묵주', '금장묵주', 'IMAGE', '/api/file/download/29c1a1a1-8200-5a76-98d4-6efcaba76fb6', 51830, 370, '천주교 영정 측면·모서리 금장 묵주 장식 (Wikimedia Commons · CC BY-SA 2.5)', NOW(), 'System', false, '/api/file/thumbnail/29c1a1a1-8200-5a76-98d4-6efcaba76fb6', true, false, 'COMPLETED', false, false, '29c1a1a1-8200-5a76-98d4-6efcaba76fb6', '29c1a1a1-8200-5a76-98d4-6efcaba76fb6')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('dfb70b1c95665a13be899ed9a59ea99a', '불교 전통 연꽃 문양 (팔길상)', '전통연꽃', 'IMAGE', '/api/file/download/4efb7498-a9db-5b3a-9738-035d05f9c4e3', 327749, 380, '불교 영정 하단·상단 전통 채색 연꽃 상징 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/4efb7498-a9db-5b3a-9738-035d05f9c4e3', true, false, 'COMPLETED', false, false, '4efb7498-a9db-5b3a-9738-035d05f9c4e3', '4efb7498-a9db-5b3a-9738-035d05f9c4e3')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('8af1bf4639f15b5bb195158ff366b973', '불교 추모 연등 (빛나는 연꽃)', '추모연등', 'IMAGE', '/api/file/download/ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f', 365069, 390, '불교 영정 하단 극락왕생 기원 연등 장식 (Wikimedia Commons · CC BY 2.0)', NOW(), 'System', false, '/api/file/thumbnail/ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f', true, false, 'COMPLETED', false, false, 'ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f', 'ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('7a7ffef8d89656b69fd0807b8721907a', '불교 금장 연화대', '금장연화대', 'IMAGE', '/api/file/download/aaae42eb-0012-50e4-9ba6-ca9b652b5f69', 231658, 400, '불교 영정 사진 하단 받침 금장 연화대 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/aaae42eb-0012-50e4-9ba6-ca9b652b5f69', true, false, 'COMPLETED', false, false, 'aaae42eb-0012-50e4-9ba6-ca9b652b5f69', 'aaae42eb-0012-50e4-9ba6-ca9b652b5f69')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('06148955a7c155298aab7609a577f0b3', '불교 금장 만자 (卍)', '금장만자', 'IMAGE', '/api/file/download/833c96a3-de76-522d-8a54-71565a1cdc4a', 35688, 410, '불교 영정 상단·모서리 전통 금장 만자(卍) 상징 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/833c96a3-de76-522d-8a54-71565a1cdc4a', true, false, 'COMPLETED', false, false, '833c96a3-de76-522d-8a54-71565a1cdc4a', '833c96a3-de76-522d-8a54-71565a1cdc4a')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('43daf7bb98ad5d87967e630805721b78', '불교 연꽃 만자 만다라 (금장)', '연꽃만자', 'IMAGE', '/api/file/download/1f5536d6-9997-5baa-9086-5705c5d55aa1', 260786, 420, '불교 영정 상단 연꽃과 만자가 어우러진 금장 문양 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/1f5536d6-9997-5baa-9086-5705c5d55aa1', true, false, 'COMPLETED', false, false, '1f5536d6-9997-5baa-9086-5705c5d55aa1', '1f5536d6-9997-5baa-9086-5705c5d55aa1')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('728ee0cf380a552b9f1a547aaa1b5e57', '불교 금장 길상결 (팔길상)', '금장길상결', 'IMAGE', '/api/file/download/4a9bd848-87d9-5490-9647-8878d56bbc2e', 211349, 430, '불교 영정 상단·모서리 팔길상 금장 매듭 문양 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/4a9bd848-87d9-5490-9647-8878d56bbc2e', true, false, 'COMPLETED', false, false, '4a9bd848-87d9-5490-9647-8878d56bbc2e', '4a9bd848-87d9-5490-9647-8878d56bbc2e')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('b8b667bd0c1b56ae8a29750e87109240', '불교 전통 보병 (팔길상)', '불교보병', 'IMAGE', '/api/file/download/65bbcf90-7ca4-581e-bfe5-194b2e56cf7d', 297538, 440, '불교 영정 측면 팔길상 전통 보병 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/65bbcf90-7ca4-581e-bfe5-194b2e56cf7d', true, false, 'COMPLETED', false, false, '65bbcf90-7ca4-581e-bfe5-194b2e56cf7d', '65bbcf90-7ca4-581e-bfe5-194b2e56cf7d')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('febf8a3aecd25461bd7c8fe4bb898aa8', '불교 오색 법륜 (태극 법륜)', '오색법륜', 'IMAGE', '/api/file/download/1ee541f2-15b0-5194-beab-49454df9f43d', 330124, 450, '불교 영정 상단·모서리 전통 오색 법륜 문양 (Wikimedia Commons · CC BY-SA 3.0)', NOW(), 'System', false, '/api/file/thumbnail/1ee541f2-15b0-5194-beab-49454df9f43d', true, false, 'COMPLETED', false, false, '1ee541f2-15b0-5194-beab-49454df9f43d', '1ee541f2-15b0-5194-beab-49454df9f43d')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('97774136a52c5dfab1835845b367932e', '원불교 금장 일원상', '일원상', 'IMAGE', '/api/file/download/5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c', 96412, 460, '원불교 영정 상단·모서리 금장 일원상(○) 상징 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c', true, false, 'COMPLETED', false, false, '5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c', '5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('9e9d675a875c5ec89d8be9c7f1a512b0', '근조 검은 리본 (세로형)', '근조리본', 'IMAGE', '/api/file/download/e801e34c-1008-551e-887d-76828cc370ad', 73119, 470, '영정 모서리·측면 추모용 검은 근조 리본 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/e801e34c-1008-551e-887d-76828cc370ad', true, false, 'COMPLETED', false, false, 'e801e34c-1008-551e-887d-76828cc370ad', 'e801e34c-1008-551e-887d-76828cc370ad')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('c967e0f5c05a50549dabe645b25c7e55', '근조 검은 나비 리본', '나비리본', 'IMAGE', '/api/file/download/8b82c4f4-c48b-5f5c-8f39-c2f48be75a63', 117082, 480, '영정 상단·하단 중앙 배치용 검은 나비 리본 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/8b82c4f4-c48b-5f5c-8f39-c2f48be75a63', true, false, 'COMPLETED', false, false, '8b82c4f4-c48b-5f5c-8f39-c2f48be75a63', '8b82c4f4-c48b-5f5c-8f39-c2f48be75a63')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('77b21157ed2255f9a6ef766fbd45f771', '영정 우상단 추모 띠', '우상단추모띠', 'IMAGE', '/api/file/download/de9e0edd-48fd-5db1-b60d-c06c53b303c3', 34399, 490, '영정 우상단 대각선 조의 띠 장식 (좌상단 띠 대칭) (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/de9e0edd-48fd-5db1-b60d-c06c53b303c3', true, false, 'COMPLETED', false, false, 'de9e0edd-48fd-5db1-b60d-c06c53b303c3', 'de9e0edd-48fd-5db1-b60d-c06c53b303c3')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('cd67146fb76359489fb8884402b348d0', '금장 전통 모서리 문양 (우상단)', '금장코너우상', 'IMAGE', '/api/file/download/76731824-2ea7-50f0-9b03-101143fee5f8', 160082, 500, '영정 액자 우상단 금장 테두리 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/76731824-2ea7-50f0-9b03-101143fee5f8', true, false, 'COMPLETED', false, false, '76731824-2ea7-50f0-9b03-101143fee5f8', '76731824-2ea7-50f0-9b03-101143fee5f8')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('05ce8dc67ece54199ea304301841bc44', '금장 전통 모서리 문양 (좌하단)', '금장코너좌하', 'IMAGE', '/api/file/download/c77c4564-b198-581d-b66f-2eecb26ff5af', 158459, 510, '영정 액자 좌하단 금장 테두리 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/c77c4564-b198-581d-b66f-2eecb26ff5af', true, false, 'COMPLETED', false, false, 'c77c4564-b198-581d-b66f-2eecb26ff5af', 'c77c4564-b198-581d-b66f-2eecb26ff5af')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('d47658a23f2250a49c9a7345181d8c75', '금장 전통 모서리 문양 (우하단)', '금장코너우하', 'IMAGE', '/api/file/download/00141552-a00c-5adc-838d-978dcbe78677', 157403, 520, '영정 액자 우하단 금장 테두리 장식 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/00141552-a00c-5adc-838d-978dcbe78677', true, false, 'COMPLETED', false, false, '00141552-a00c-5adc-838d-978dcbe78677', '00141552-a00c-5adc-838d-978dcbe78677')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('832b1f6ea39e54f3b20e73e202bbb799', '전통 매듭 모서리 문양 (금장)', '전통매듭코너', 'IMAGE', '/api/file/download/84ea85fa-9973-5fbf-a702-f2f6a6a0bf61', 328765, 530, '영정 액자 모서리 전통 매듭·구름 금장 문양 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/84ea85fa-9973-5fbf-a702-f2f6a6a0bf61', true, false, 'COMPLETED', false, false, '84ea85fa-9973-5fbf-a702-f2f6a6a0bf61', '84ea85fa-9973-5fbf-a702-f2f6a6a0bf61')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('bcaa31c5101d5879a97f785dbcfb5a72', '금장 국화 모서리 문양', '국화코너문양', 'IMAGE', '/api/file/download/cfe8ad3c-044a-5747-9040-99685896c6d8', 321706, 540, '영정 액자 모서리 국화꽃 금장 조각 문양 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/cfe8ad3c-044a-5747-9040-99685896c6d8', true, false, 'COMPLETED', false, false, 'cfe8ad3c-044a-5747-9040-99685896c6d8', 'cfe8ad3c-044a-5747-9040-99685896c6d8')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('e8cccafb30605a468c72eda775edffcc', '은장 은방울꽃 모서리 문양', '은장꽃코너', 'IMAGE', '/api/file/download/f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6', 274993, 550, '영정 액자 모서리 은방울꽃 은장 문양 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6', true, false, 'COMPLETED', false, false, 'f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6', 'f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('5cbbb063e9fe5652a51a961554384daf', '금장 바로크 잎사귀 모서리', '바로크코너', 'IMAGE', '/api/file/download/eb408501-18e6-505f-9073-25b6fae704c8', 116097, 560, '영정 액자 모서리 고전 잎사귀 금장 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/eb408501-18e6-505f-9073-25b6fae704c8', true, false, 'COMPLETED', false, false, 'eb408501-18e6-505f-9073-25b6fae704c8', 'eb408501-18e6-505f-9073-25b6fae704c8')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('45acc1a5437559dc882c7fdd740030dd', '금장 국화 반테두리 장식', '국화반테두리', 'IMAGE', '/api/file/download/3d47d86b-4387-5a4c-be07-021f7b52f5a3', 332540, 570, '영정 좌상단을 우아하게 감싸는 금장 꽃 반테두리 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/3d47d86b-4387-5a4c-be07-021f7b52f5a3', true, false, 'COMPLETED', false, false, '3d47d86b-4387-5a4c-be07-021f7b52f5a3', '3d47d86b-4387-5a4c-be07-021f7b52f5a3')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('b7f2c497bec552bd90fbb03c776be963', '금장 이중 영정 액자 테두리', '금장이중액자', 'IMAGE', '/api/file/download/f15dd577-da9d-5939-87bd-d2cf9494a7e5', 79896, 580, '상단 영정과 하단 명패를 함께 담는 금장 이중 테두리 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/f15dd577-da9d-5939-87bd-d2cf9494a7e5', true, false, 'COMPLETED', false, false, 'f15dd577-da9d-5939-87bd-d2cf9494a7e5', 'f15dd577-da9d-5939-87bd-d2cf9494a7e5')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('75e5a66e5e88557b833d16c064fab7ae', '은장 클래식 영정 액자 테두리', '은장클래식액자', 'IMAGE', '/api/file/download/08249d07-1afe-5d27-9ec9-1ec7cee58030', 168035, 590, '영정 사진 전체를 감싸는 은장 클래식 세로 테두리 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/08249d07-1afe-5d27-9ec9-1ec7cee58030', true, false, 'COMPLETED', false, false, '08249d07-1afe-5d27-9ec9-1ec7cee58030', '08249d07-1afe-5d27-9ec9-1ec7cee58030')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('8be25f6f020f5cf6a92a2879927aa128', '금장 꽃무늬 영정 액자 테두리', '금장꽃액자', 'IMAGE', '/api/file/download/69cc17d9-d037-5c97-946a-82aedd55ece8', 344952, 600, '흰 꽃과 금장 선이 어우러진 세로 영정 액자 테두리 (Wikimedia Commons · CC BY 2.5)', NOW(), 'System', false, '/api/file/thumbnail/69cc17d9-d037-5c97-946a-82aedd55ece8', true, false, 'COMPLETED', false, false, '69cc17d9-d037-5c97-946a-82aedd55ece8', '69cc17d9-d037-5c97-946a-82aedd55ece8')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('7ea3a8f7986650a7ba14730055f55159', '금장 가로 명패 테두리', '금장명패테두리', 'IMAGE', '/api/file/download/92aa59ce-8295-5b99-97a6-734492517ab1', 39381, 610, '고인 성함·추모 문구를 감싸는 금장 가로 명패 테두리 (Wikimedia Commons · CC BY 4.0)', NOW(), 'System', false, '/api/file/thumbnail/92aa59ce-8295-5b99-97a6-734492517ab1', true, false, 'COMPLETED', false, false, '92aa59ce-8295-5b99-97a6-734492517ab1', '92aa59ce-8295-5b99-97a6-734492517ab1')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('c5b4f5b565a75655b1bb8e2d2acea14b', '은장 가로 명패 테두리', '은장명패테두리', 'IMAGE', '/api/file/download/bbd6c0d2-4a13-5968-8338-8443bb927758', 84707, 620, '고인 성함·추모 문구를 감싸는 은장 가로 직선 테두리 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/bbd6c0d2-4a13-5968-8338-8443bb927758', true, false, 'COMPLETED', false, false, 'bbd6c0d2-4a13-5968-8338-8443bb927758', 'bbd6c0d2-4a13-5968-8338-8443bb927758')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('038b5429e54457caa483035b4d8ffae8', '금장 잎사귀 가로 장식선', '금장장식선', 'IMAGE', '/api/file/download/f38d73b4-2db4-595b-a95b-f5a8743b3015', 93938, 630, '영정 상하단 문구 구분용 금장 잎사귀 장식선 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/f38d73b4-2db4-595b-a95b-f5a8743b3015', true, false, 'COMPLETED', false, false, 'f38d73b4-2db4-595b-a95b-f5a8743b3015', 'f38d73b4-2db4-595b-a95b-f5a8743b3015')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('e2aa14e1628457b6ad6662a6081cc1c0', '금장 서예 가로 구분선', '금장구분선', 'IMAGE', '/api/file/download/ebf43436-3888-5dc4-805c-f0896ab189fd', 41387, 640, '고인 성함 하단 간결한 금장 필기체 구분선 (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/ebf43436-3888-5dc4-805c-f0896ab189fd', true, false, 'COMPLETED', false, false, 'ebf43436-3888-5dc4-805c-f0896ab189fd', 'ebf43436-3888-5dc4-805c-f0896ab189fd')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('3a1656243a6c5737b796645ac58fe43a', '은장 매듭 추모 장식선', '은장매듭장식', 'IMAGE', '/api/file/download/756cd316-d7bd-562f-bb90-d4fe98d2bc3e', 67548, 650, '영정 하단·문구 아래 은장 전통 매듭 장식 (Wikimedia Commons · CC BY-SA 4.0)', NOW(), 'System', false, '/api/file/thumbnail/756cd316-d7bd-562f-bb90-d4fe98d2bc3e', true, false, 'COMPLETED', false, false, '756cd316-d7bd-562f-bb90-d4fe98d2bc3e', '756cd316-d7bd-562f-bb90-d4fe98d2bc3e')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('9210582c5eb5535dad38d54960abce4c', '금장 꽃무늬 가로 띠 장식', '꽃띠장식', 'IMAGE', '/api/file/download/bc0c4132-0f05-59d4-b4bd-da818ef60d2b', 287051, 660, '영정 상하단 장식용 금장 꽃무늬 가로 띠 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/bc0c4132-0f05-59d4-b4bd-da818ef60d2b', true, false, 'COMPLETED', false, false, 'bc0c4132-0f05-59d4-b4bd-da818ef60d2b', 'bc0c4132-0f05-59d4-b4bd-da818ef60d2b')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('d535b2302d1e5528b2a59144a9622e38', '금장 국화 가로 띠 장식', '국화띠장식', 'IMAGE', '/api/file/download/5118015a-f4eb-5f95-8d74-01f6a6a17ebe', 268064, 670, '영정 하단 국화 문양 금장 가로 띠 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/5118015a-f4eb-5f95-8d74-01f6a6a17ebe', true, false, 'COMPLETED', false, false, '5118015a-f4eb-5f95-8d74-01f6a6a17ebe', '5118015a-f4eb-5f95-8d74-01f6a6a17ebe')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('3bf8279a2064567f842582a32bcb7a4e', '은장 넝쿨 가로 띠 장식', '은장넝쿨띠', 'IMAGE', '/api/file/download/043be724-f420-5c9e-8469-b4e218b5da11', 163030, 680, '영정 상하단 은장 식물 넝쿨 가로 띠 장식 (Wikimedia Commons · Public domain)', NOW(), 'System', false, '/api/file/thumbnail/043be724-f420-5c9e-8469-b4e218b5da11', true, false, 'COMPLETED', false, false, '043be724-f420-5c9e-8469-b4e218b5da11', '043be724-f420-5c9e-8469-b4e218b5da11')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('856ac7f8f0ec5b68939dc1ce883fdc24', '전통 금장 학 문양 (장수·영면)', '금장학문양', 'IMAGE', '/api/file/download/dafb5955-57e3-55e5-ada8-94ec921b3526', 404694, 690, '고인의 평안한 영면을 기원하는 전통 금장 학 문양 (Wikimedia Commons · CC BY-SA 3.0)', NOW(), 'System', false, '/api/file/thumbnail/dafb5955-57e3-55e5-ada8-94ec921b3526', true, false, 'COMPLETED', false, false, 'dafb5955-57e3-55e5-ada8-94ec921b3526', 'dafb5955-57e3-55e5-ada8-94ec921b3526')
ON CONFLICT (id) DO NOTHING;

INSERT INTO smfr.media_sources (id, name, shortname, sourcetype, url, filesize, sortorder, remark, createdat, createdby, isdeleted, thumbnailurl, hasthumbnail, haswebm, status, hasaac, hasogg, originalfileid, thumbnailfileid)
VALUES ('b016aaf95d4957d49d2995bb93112a9f', '금장 월계수 가지 (우측)', '월계수우측', 'IMAGE', '/api/file/download/2bd7cd6c-0ccb-56d4-b007-4620525df756', 111046, 700, '영정 우측 테두리 감싸는 금장 월계수 가지 (좌측 대칭) (Wikimedia Commons · CC0)', NOW(), 'System', false, '/api/file/thumbnail/2bd7cd6c-0ccb-56d4-b007-4620525df756', true, false, 'COMPLETED', false, false, '2bd7cd6c-0ccb-56d4-b007-4620525df756', '2bd7cd6c-0ccb-56d4-b007-4620525df756')
ON CONFLICT (id) DO NOTHING;

COMMIT;
