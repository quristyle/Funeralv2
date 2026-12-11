-- ============================================================================
-- 영정 장식 기본 이미지 10종 등록 — jsiniportal.scom.filemetadatas
-- 멱등 스크립트(ON CONFLICT DO NOTHING). FileServer 기동 시 DecorationAssetSeeder도
-- 동일한 fileId 로 물리 파일(funeralv2/decoration/Original/{id}.png)을 배치한다.
-- ============================================================================
BEGIN;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('7f195fe0-3dba-5ca5-9caf-9f0d00fe844d', '01_white_chrysanthemum.png', '7f195fe0-3dba-5ca5-9caf-9f0d00fe844d.png', 'funeralv2/decoration/Original/7f195fe0-3dba-5ca5-9caf-9f0d00fe844d.png', 504295, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('a17ad924-80ac-5815-b731-b15b689ecef5', '02_white_calla_lilies.png', 'a17ad924-80ac-5815-b731-b15b689ecef5.png', 'funeralv2/decoration/Original/a17ad924-80ac-5815-b731-b15b689ecef5.png', 568075, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('1ffebd5a-8c53-535c-a155-7da81d1b53a0', '03_white_easter_lily.png', '1ffebd5a-8c53-535c-a155-7da81d1b53a0.png', 'funeralv2/decoration/Original/1ffebd5a-8c53-535c-a155-7da81d1b53a0.png', 707529, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('cd9fb136-639d-5a62-9e16-aa3ef70e75d4', '04_white_rose.png', 'cd9fb136-639d-5a62-9e16-aa3ef70e75d4.png', 'funeralv2/decoration/Original/cd9fb136-639d-5a62-9e16-aa3ef70e75d4.png', 726061, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('10128868-0798-596c-9aa5-6fe6b57ec7d1', '05_buddhist_sacred_lotus.png', '10128868-0798-596c-9aa5-6fe6b57ec7d1.png', 'funeralv2/decoration/Original/10128868-0798-596c-9aa5-6fe6b57ec7d1.png', 333164, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5', '06_buddhist_dharma_wheel.png', 'e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5.png', 'funeralv2/decoration/Original/e7b7b7ac-a0f2-5acb-8724-c8af8ea6b3a5.png', 878093, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('3ded100e-6300-5292-aa97-98e74c7c9584', '07_christian_gold_cross.png', '3ded100e-6300-5292-aa97-98e74c7c9584.png', 'funeralv2/decoration/Original/3ded100e-6300-5292-aa97-98e74c7c9584.png', 11491, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('e8776014-9d03-5f62-aeee-bf5d02c84207', '08_mourning_corner_ribbon.png', 'e8776014-9d03-5f62-aeee-bf5d02c84207.png', 'funeralv2/decoration/Original/e8776014-9d03-5f62-aeee-bf5d02c84207.png', 15128, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('a2e8c0be-d042-51b4-a3a9-0a7d2db58d46', '09_gold_corner_ornament.png', 'a2e8c0be-d042-51b4-a3a9-0a7d2db58d46.png', 'funeralv2/decoration/Original/a2e8c0be-d042-51b4-a3a9-0a7d2db58d46.png', 139915, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a', '10_floral_corner_ornament.png', 'c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a.png', 'funeralv2/decoration/Original/c311e9dd-e9b1-539a-af32-6e7d0f5b6a0a.png', 313812, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

COMMIT;
