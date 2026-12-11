-- ============================================================================
-- 영정 장식 기본 이미지 70종 등록 — jsiniportal.scom.filemetadatas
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

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('9d4573d6-ffb8-5e9a-a393-3877f51e7ab5', '11_white_orchid_cascade.png', '9d4573d6-ffb8-5e9a-a393-3877f51e7ab5.png', 'funeralv2/decoration/Original/9d4573d6-ffb8-5e9a-a393-3877f51e7ab5.png', 241047, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('62f4f2f4-dd75-5548-96b2-fe8fce0b6bba', '12_white_orchid_spray.png', '62f4f2f4-dd75-5548-96b2-fe8fce0b6bba.png', 'funeralv2/decoration/Original/62f4f2f4-dd75-5548-96b2-fe8fce0b6bba.png', 410706, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('31ff1a41-6d3f-59b0-b47c-6fe05bef7944', '13_blush_orchid_cluster.png', '31ff1a41-6d3f-59b0-b47c-6fe05bef7944.png', 'funeralv2/decoration/Original/31ff1a41-6d3f-59b0-b47c-6fe05bef7944.png', 463019, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('4f0a2a3d-3ace-517e-b100-27018b98fbfd', '14_white_magnolia.png', '4f0a2a3d-3ace-517e-b100-27018b98fbfd.png', 'funeralv2/decoration/Original/4f0a2a3d-3ace-517e-b100-27018b98fbfd.png', 246682, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('70566112-a4f2-5337-8371-297fae69318a', '15_white_peony.png', '70566112-a4f2-5337-8371-297fae69318a.png', 'funeralv2/decoration/Original/70566112-a4f2-5337-8371-297fae69318a.png', 585705, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('57fd9342-c365-50ac-9980-9bae73daa6a3', '16_white_camellia.png', '57fd9342-c365-50ac-9980-9bae73daa6a3.png', 'funeralv2/decoration/Original/57fd9342-c365-50ac-9980-9bae73daa6a3.png', 127963, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('ccb8e9ed-92fb-5d8d-94b4-b2175062a28b', '17_ivory_rose_bud.png', 'ccb8e9ed-92fb-5d8d-94b4-b2175062a28b.png', 'funeralv2/decoration/Original/ccb8e9ed-92fb-5d8d-94b4-b2175062a28b.png', 522254, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('8b1478e4-63d3-5f7c-b0b5-532fbaed3d21', '18_white_wildflower_pair.png', '8b1478e4-63d3-5f7c-b0b5-532fbaed3d21.png', 'funeralv2/decoration/Original/8b1478e4-63d3-5f7c-b0b5-532fbaed3d21.png', 336012, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('00a1697d-b9e8-5708-94ac-52ef55477959', '19_pink_white_lily.png', '00a1697d-b9e8-5708-94ac-52ef55477959.png', 'funeralv2/decoration/Original/00a1697d-b9e8-5708-94ac-52ef55477959.png', 547550, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('5107e939-fbdb-5408-a411-114a7cd5610b', '20_gold_open_tulip.png', '5107e939-fbdb-5408-a411-114a7cd5610b.png', 'funeralv2/decoration/Original/5107e939-fbdb-5408-a411-114a7cd5610b.png', 291090, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('d480809c-9c35-5de2-977c-d89f2881ccff', '21_yellow_tulip.png', 'd480809c-9c35-5de2-977c-d89f2881ccff.png', 'funeralv2/decoration/Original/d480809c-9c35-5de2-977c-d89f2881ccff.png', 129977, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('fd5b00f4-ca77-5eb4-995a-dac652944d29', '22_white_rose_emblem.png', 'fd5b00f4-ca77-5eb4-995a-dac652944d29.png', 'funeralv2/decoration/Original/fd5b00f4-ca77-5eb4-995a-dac652944d29.png', 272527, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('682c7af2-96e5-5e83-8efa-a5aa69b2334a', '23_gold_laurel_wreath.png', '682c7af2-96e5-5e83-8efa-a5aa69b2334a.png', 'funeralv2/decoration/Original/682c7af2-96e5-5e83-8efa-a5aa69b2334a.png', 268044, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('c5adfeac-c141-5d79-9c28-cd1fa440950d', '24_silver_olive_wreath.png', 'c5adfeac-c141-5d79-9c28-cd1fa440950d.png', 'funeralv2/decoration/Original/c5adfeac-c141-5d79-9c28-cd1fa440950d.png', 174366, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('290a8e90-d30a-599d-9645-6adda5ddcd78', '25_gold_laurel_mourning_wreath.png', '290a8e90-d30a-599d-9645-6adda5ddcd78.png', 'funeralv2/decoration/Original/290a8e90-d30a-599d-9645-6adda5ddcd78.png', 182698, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('6202cb83-0093-5ab2-a85a-75382eff309d', '26_gold_laurel_branch.png', '6202cb83-0093-5ab2-a85a-75382eff309d.png', 'funeralv2/decoration/Original/6202cb83-0093-5ab2-a85a-75382eff309d.png', 111468, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('7d6099d4-57c8-52ed-9014-1d5139f237a0', '27_memorial_candle.png', '7d6099d4-57c8-52ed-9014-1d5139f237a0.png', 'funeralv2/decoration/Original/7d6099d4-57c8-52ed-9014-1d5139f237a0.png', 37713, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('b97d36bb-6823-5125-bfe1-ab332ddb3746', '28_christian_silver_cross.png', 'b97d36bb-6823-5125-bfe1-ab332ddb3746.png', 'funeralv2/decoration/Original/b97d36bb-6823-5125-bfe1-ab332ddb3746.png', 28551, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('c5481cee-086b-5eab-bb3d-51f7ebf7273a', '29_christian_fleury_cross.png', 'c5481cee-086b-5eab-bb3d-51f7ebf7273a.png', 'funeralv2/decoration/Original/c5481cee-086b-5eab-bb3d-51f7ebf7273a.png', 62987, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('8863966a-49b3-5379-8469-abcd208d389a', '30_christian_celtic_cross.png', '8863966a-49b3-5379-8469-abcd208d389a.png', 'funeralv2/decoration/Original/8863966a-49b3-5379-8469-abcd208d389a.png', 42402, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('cebc8567-210d-5179-8d71-5f3f5877fe1b', '31_christian_pattee_cross.png', 'cebc8567-210d-5179-8d71-5f3f5877fe1b.png', 'funeralv2/decoration/Original/cebc8567-210d-5179-8d71-5f3f5877fe1b.png', 91597, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('b5fff785-9d7c-5071-a314-5e94858c952f', '32_christian_peace_dove.png', 'b5fff785-9d7c-5071-a314-5e94858c952f.png', 'funeralv2/decoration/Original/b5fff785-9d7c-5071-a314-5e94858c952f.png', 199767, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('8130667f-05e7-560e-92ec-e370a03d2b22', '33_christian_angel_wings.png', '8130667f-05e7-560e-92ec-e370a03d2b22.png', 'funeralv2/decoration/Original/8130667f-05e7-560e-92ec-e370a03d2b22.png', 265242, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('04c4a98b-9e15-5afc-9d07-73947b9bcd11', '34_catholic_ihs_monogram.png', '04c4a98b-9e15-5afc-9d07-73947b9bcd11.png', 'funeralv2/decoration/Original/04c4a98b-9e15-5afc-9d07-73947b9bcd11.png', 122513, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('70fa2ee5-598a-5edc-87ff-dd8a16ee77aa', '35_catholic_chi_rho.png', '70fa2ee5-598a-5edc-87ff-dd8a16ee77aa.png', 'funeralv2/decoration/Original/70fa2ee5-598a-5edc-87ff-dd8a16ee77aa.png', 28511, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('229b01f6-37c8-5de1-ae25-30b62741c632', '36_catholic_fleur_de_lis.png', '229b01f6-37c8-5de1-ae25-30b62741c632.png', 'funeralv2/decoration/Original/229b01f6-37c8-5de1-ae25-30b62741c632.png', 123267, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('29c1a1a1-8200-5a76-98d4-6efcaba76fb6', '37_catholic_rosary.png', '29c1a1a1-8200-5a76-98d4-6efcaba76fb6.png', 'funeralv2/decoration/Original/29c1a1a1-8200-5a76-98d4-6efcaba76fb6.png', 51830, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('4efb7498-a9db-5b3a-9738-035d05f9c4e3', '38_buddhist_lotus_emblem.png', '4efb7498-a9db-5b3a-9738-035d05f9c4e3.png', 'funeralv2/decoration/Original/4efb7498-a9db-5b3a-9738-035d05f9c4e3.png', 327749, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f', '39_buddhist_lotus_lantern.png', 'ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f.png', 'funeralv2/decoration/Original/ca2b2d5d-f57b-5121-b0f7-bcc1067c1b2f.png', 365069, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('aaae42eb-0012-50e4-9ba6-ca9b652b5f69', '40_buddhist_lotus_pedestal.png', 'aaae42eb-0012-50e4-9ba6-ca9b652b5f69.png', 'funeralv2/decoration/Original/aaae42eb-0012-50e4-9ba6-ca9b652b5f69.png', 231658, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('833c96a3-de76-522d-8a54-71565a1cdc4a', '41_buddhist_manja_gold.png', '833c96a3-de76-522d-8a54-71565a1cdc4a.png', 'funeralv2/decoration/Original/833c96a3-de76-522d-8a54-71565a1cdc4a.png', 35688, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('1f5536d6-9997-5baa-9086-5705c5d55aa1', '42_buddhist_lotus_manja.png', '1f5536d6-9997-5baa-9086-5705c5d55aa1.png', 'funeralv2/decoration/Original/1f5536d6-9997-5baa-9086-5705c5d55aa1.png', 260786, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('4a9bd848-87d9-5490-9647-8878d56bbc2e', '43_buddhist_endless_knot.png', '4a9bd848-87d9-5490-9647-8878d56bbc2e.png', 'funeralv2/decoration/Original/4a9bd848-87d9-5490-9647-8878d56bbc2e.png', 211349, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('65bbcf90-7ca4-581e-bfe5-194b2e56cf7d', '44_buddhist_treasure_vase.png', '65bbcf90-7ca4-581e-bfe5-194b2e56cf7d.png', 'funeralv2/decoration/Original/65bbcf90-7ca4-581e-bfe5-194b2e56cf7d.png', 297538, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('1ee541f2-15b0-5194-beab-49454df9f43d', '45_buddhist_color_wheel.png', '1ee541f2-15b0-5194-beab-49454df9f43d.png', 'funeralv2/decoration/Original/1ee541f2-15b0-5194-beab-49454df9f43d.png', 330124, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c', '46_won_buddhism_ilwonsang.png', '5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c.png', 'funeralv2/decoration/Original/5ca9498f-4b49-5b86-bf7c-ee3b9c32a92c.png', 96412, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('e801e34c-1008-551e-887d-76828cc370ad', '47_mourning_ribbon_loop.png', 'e801e34c-1008-551e-887d-76828cc370ad.png', 'funeralv2/decoration/Original/e801e34c-1008-551e-887d-76828cc370ad.png', 73119, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('8b82c4f4-c48b-5f5c-8f39-c2f48be75a63', '48_mourning_bow_ribbon.png', '8b82c4f4-c48b-5f5c-8f39-c2f48be75a63.png', 'funeralv2/decoration/Original/8b82c4f4-c48b-5f5c-8f39-c2f48be75a63.png', 117082, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('de9e0edd-48fd-5db1-b60d-c06c53b303c3', '49_mourning_corner_ribbon_right.png', 'de9e0edd-48fd-5db1-b60d-c06c53b303c3.png', 'funeralv2/decoration/Original/de9e0edd-48fd-5db1-b60d-c06c53b303c3.png', 34399, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('76731824-2ea7-50f0-9b03-101143fee5f8', '50_gold_corner_ornament_ur.png', '76731824-2ea7-50f0-9b03-101143fee5f8.png', 'funeralv2/decoration/Original/76731824-2ea7-50f0-9b03-101143fee5f8.png', 160082, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('c77c4564-b198-581d-b66f-2eecb26ff5af', '51_gold_corner_ornament_dl.png', 'c77c4564-b198-581d-b66f-2eecb26ff5af.png', 'funeralv2/decoration/Original/c77c4564-b198-581d-b66f-2eecb26ff5af.png', 158459, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('00141552-a00c-5adc-838d-978dcbe78677', '52_gold_corner_ornament_dr.png', '00141552-a00c-5adc-838d-978dcbe78677.png', 'funeralv2/decoration/Original/00141552-a00c-5adc-838d-978dcbe78677.png', 157403, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('84ea85fa-9973-5fbf-a702-f2f6a6a0bf61', '53_gold_corner_endless_knot.png', '84ea85fa-9973-5fbf-a702-f2f6a6a0bf61.png', 'funeralv2/decoration/Original/84ea85fa-9973-5fbf-a702-f2f6a6a0bf61.png', 328765, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('cfe8ad3c-044a-5747-9040-99685896c6d8', '54_gold_floral_corner_chrysanthemum.png', 'cfe8ad3c-044a-5747-9040-99685896c6d8.png', 'funeralv2/decoration/Original/cfe8ad3c-044a-5747-9040-99685896c6d8.png', 321706, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6', '55_silver_floral_corner_lily.png', 'f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6.png', 'funeralv2/decoration/Original/f547ccaf-9a62-5c5b-9e13-d697f8a1d8f6.png', 274993, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('eb408501-18e6-505f-9073-25b6fae704c8', '56_gold_baroque_leaf_corner.png', 'eb408501-18e6-505f-9073-25b6fae704c8.png', 'funeralv2/decoration/Original/eb408501-18e6-505f-9073-25b6fae704c8.png', 116097, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('3d47d86b-4387-5a4c-be07-021f7b52f5a3', '57_gold_daisy_halfframe.png', '3d47d86b-4387-5a4c-be07-021f7b52f5a3.png', 'funeralv2/decoration/Original/3d47d86b-4387-5a4c-be07-021f7b52f5a3.png', 332540, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('f15dd577-da9d-5939-87bd-d2cf9494a7e5', '58_gold_portrait_frame_double.png', 'f15dd577-da9d-5939-87bd-d2cf9494a7e5.png', 'funeralv2/decoration/Original/f15dd577-da9d-5939-87bd-d2cf9494a7e5.png', 79896, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('08249d07-1afe-5d27-9ec9-1ec7cee58030', '59_silver_portrait_frame_classic.png', '08249d07-1afe-5d27-9ec9-1ec7cee58030.png', 'funeralv2/decoration/Original/08249d07-1afe-5d27-9ec9-1ec7cee58030.png', 168035, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('69cc17d9-d037-5c97-946a-82aedd55ece8', '60_gold_jugendstil_floral_frame.png', '69cc17d9-d037-5c97-946a-82aedd55ece8.png', 'funeralv2/decoration/Original/69cc17d9-d037-5c97-946a-82aedd55ece8.png', 344952, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('92aa59ce-8295-5b99-97a6-734492517ab1', '61_gold_horizontal_name_frame.png', '92aa59ce-8295-5b99-97a6-734492517ab1.png', 'funeralv2/decoration/Original/92aa59ce-8295-5b99-97a6-734492517ab1.png', 39381, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('bbd6c0d2-4a13-5968-8338-8443bb927758', '62_silver_horizontal_name_frame.png', 'bbd6c0d2-4a13-5968-8338-8443bb927758.png', 'funeralv2/decoration/Original/bbd6c0d2-4a13-5968-8338-8443bb927758.png', 84707, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('f38d73b4-2db4-595b-a95b-f5a8743b3015', '63_gold_horizontal_flourish.png', 'f38d73b4-2db4-595b-a95b-f5a8743b3015.png', 'funeralv2/decoration/Original/f38d73b4-2db4-595b-a95b-f5a8743b3015.png', 93938, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('ebf43436-3888-5dc4-805c-f0896ab189fd', '64_gold_calligraphy_divider.png', 'ebf43436-3888-5dc4-805c-f0896ab189fd.png', 'funeralv2/decoration/Original/ebf43436-3888-5dc4-805c-f0896ab189fd.png', 41387, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('756cd316-d7bd-562f-bb90-d4fe98d2bc3e', '65_silver_knot_flourish.png', '756cd316-d7bd-562f-bb90-d4fe98d2bc3e.png', 'funeralv2/decoration/Original/756cd316-d7bd-562f-bb90-d4fe98d2bc3e.png', 67548, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('bc0c4132-0f05-59d4-b4bd-da818ef60d2b', '66_gold_floral_band_divider.png', 'bc0c4132-0f05-59d4-b4bd-da818ef60d2b.png', 'funeralv2/decoration/Original/bc0c4132-0f05-59d4-b4bd-da818ef60d2b.png', 287051, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('5118015a-f4eb-5f95-8d74-01f6a6a17ebe', '67_gold_chrysanthemum_border_band.png', '5118015a-f4eb-5f95-8d74-01f6a6a17ebe.png', 'funeralv2/decoration/Original/5118015a-f4eb-5f95-8d74-01f6a6a17ebe.png', 268064, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('043be724-f420-5c9e-8469-b4e218b5da11', '68_silver_vine_border_band.png', '043be724-f420-5c9e-8469-b4e218b5da11.png', 'funeralv2/decoration/Original/043be724-f420-5c9e-8469-b4e218b5da11.png', 163030, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('dafb5955-57e3-55e5-ada8-94ec921b3526', '69_gold_traditional_crane.png', 'dafb5955-57e3-55e5-ada8-94ec921b3526.png', 'funeralv2/decoration/Original/dafb5955-57e3-55e5-ada8-94ec921b3526.png', 404694, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

INSERT INTO scom.filemetadatas (id, originalname, storedname, path, size, contenttype, isimage, createdat, createdby, isdeleted, isrepresentative, sortorder, ispublic)
VALUES ('2bd7cd6c-0ccb-56d4-b007-4620525df756', '70_gold_laurel_branch_right.png', '2bd7cd6c-0ccb-56d4-b007-4620525df756.png', 'funeralv2/decoration/Original/2bd7cd6c-0ccb-56d4-b007-4620525df756.png', 111046, 'image/png', true, NOW(), 'System', false, false, 0, true)
ON CONFLICT (id) DO NOTHING;

COMMIT;
