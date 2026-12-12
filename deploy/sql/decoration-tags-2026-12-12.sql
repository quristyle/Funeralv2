-- ============================================================================
-- 장식 관리(/funeral/building/decoration) 다중 태그 분류 스키마 및 기본 태그 시드
-- 대상 DB: funeralv2 (스키마: smfr)
-- 멱등 스크립트: 이미 테이블·태그·매핑이 있으면 건너뛴다.
-- ============================================================================
BEGIN;

CREATE TABLE IF NOT EXISTS smfr.media_source_tags (
    id          character varying(50)  NOT NULL,
    name        character varying(50)  NOT NULL,
    source_type character varying(30)  NOT NULL DEFAULT 'IMAGE',
    color       character varying(30)  NULL,
    sort_order  integer                NOT NULL DEFAULT 0,
    remark      character varying(200) NULL,
    created_at  timestamp with time zone NOT NULL DEFAULT NOW(),
    created_by  character varying(100) NULL,
    updated_at  timestamp with time zone NULL,
    updated_by  character varying(100) NULL,
    is_deleted  boolean                NOT NULL DEFAULT false,
    CONSTRAINT "PK_media_source_tags" PRIMARY KEY (id)
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_media_source_tags_source_type_name"
    ON smfr.media_source_tags (source_type, name)
    WHERE is_deleted = false;

CREATE TABLE IF NOT EXISTS smfr.media_source_tag_maps (
    id              character varying(50) NOT NULL,
    media_source_id character varying(50) NOT NULL,
    tag_id          character varying(50) NOT NULL,
    created_at      timestamp with time zone NOT NULL DEFAULT NOW(),
    created_by      character varying(100) NULL,
    CONSTRAINT "PK_media_source_tag_maps" PRIMARY KEY (id),
    CONSTRAINT "FK_media_source_tag_maps_media_source_tags_tag_id"
        FOREIGN KEY (tag_id) REFERENCES smfr.media_source_tags (id) ON DELETE CASCADE,
    CONSTRAINT "FK_media_source_tag_maps_media_sources_media_source_id"
        FOREIGN KEY (media_source_id) REFERENCES smfr.media_sources (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_media_source_tag_maps_media_source_id_tag_id"
    ON smfr.media_source_tag_maps (media_source_id, tag_id);

CREATE INDEX IF NOT EXISTS "IX_media_source_tag_maps_tag_id"
    ON smfr.media_source_tag_maps (tag_id);

-- ── 기본 장식 태그 12종 ─────────────────────────────────────────────────────
INSERT INTO smfr.media_source_tags (id, name, source_type, color, sort_order, remark, created_at, created_by, is_deleted)
VALUES
    ('deco-tag-flower',   '꽃·헌화',     'IMAGE', '#2e7d32',  10, '국화·백합·장미·호접란 등 추모 꽃 장식', NOW(), 'System', false),
    ('deco-tag-buddhism', '불교',        'IMAGE', '#b45309',  20, '연꽃·법륜·만자·팔길상 등 불교 장식', NOW(), 'System', false),
    ('deco-tag-christian','기독교',      'IMAGE', '#1d4ed8',  30, '십자가·비둘기·천사날개 등 기독교 장식', NOW(), 'System', false),
    ('deco-tag-catholic', '천주교',      'IMAGE', '#6d28d9',  40, '성체·키로·성모백합·묵주 등 천주교 장식', NOW(), 'System', false),
    ('deco-tag-won',      '원불교',      'IMAGE', '#0f766e',  50, '일원상 등 원불교 장식', NOW(), 'System', false),
    ('deco-tag-ribbon',   '리본·추모띠', 'IMAGE', '#374151',  60, '근조 리본·영정 모서리 추모 띠', NOW(), 'System', false),
    ('deco-tag-corner',   '모서리',      'IMAGE', '#9a3412',  70, '영정 액자 모서리 코너 장식', NOW(), 'System', false),
    ('deco-tag-frame',    '액자·테두리', 'IMAGE', '#7c2d12',  80, '영정 전체 테두리 및 가로 명패 테두리', NOW(), 'System', false),
    ('deco-tag-divider',  '구분선·띠',   'IMAGE', '#0369a1',  90, '가로 장식선·구분선·띠 장식', NOW(), 'System', false),
    ('deco-tag-gold',     '금장',        'IMAGE', '#a16207', 100, '금장 색상 장식', NOW(), 'System', false),
    ('deco-tag-silver',   '은장',        'IMAGE', '#4b5563', 110, '은장 색상 장식', NOW(), 'System', false),
    ('deco-tag-emblem',   '화환·추모상징','IMAGE', '#be185d', 120, '월계관·화환·촛불·학 등 추모 상징', NOW(), 'System', false)
ON CONFLICT (id) DO NOTHING;

-- ── 기존 장식 75종에 다중 태그 자동 분류 반영 (존재하는 장식에만 멱등 삽입) ──
WITH seed_maps(media_source_id, tag_id) AS (
    VALUES
        -- 기존 리본 5종
        ('60f6aa52ffb74d07af184a7a237d535c', 'deco-tag-ribbon'),
        ('4e74d68fdd7b4a16b3d9463b8107bee3', 'deco-tag-ribbon'),
        ('4f17e8fb224843d089b04f896053a839', 'deco-tag-ribbon'),
        ('856c1411e49d47fe966b85e40027d101', 'deco-tag-ribbon'),
        ('856c1411e49d47fe966b85e40027d101', 'deco-tag-corner'),
        ('ada769c1de7f42a7b76a6621983e1c5d', 'deco-tag-ribbon'),

        -- 01~04 기본 추모화
        ('87eebeaa911c530ca4dd898a1c4390f3', 'deco-tag-flower'),
        ('57411d524d3e5ed3a9e20c0553d87db8', 'deco-tag-flower'),
        ('3343890621a95232ae022979e899fe4f', 'deco-tag-flower'),
        ('3343890621a95232ae022979e899fe4f', 'deco-tag-christian'),
        ('3343890621a95232ae022979e899fe4f', 'deco-tag-catholic'),
        ('01698464e6c0573fa419d6095b41a8ad', 'deco-tag-flower'),

        -- 05~10 종교·추모띠·모서리 기본
        ('786f0b697fcc5b5dbb67e09f0e7c0a7c', 'deco-tag-buddhism'),
        ('786f0b697fcc5b5dbb67e09f0e7c0a7c', 'deco-tag-flower'),
        ('5f1dc955d14652a8bd435b57847a5d12', 'deco-tag-buddhism'),
        ('5f1dc955d14652a8bd435b57847a5d12', 'deco-tag-gold'),
        ('326685405f6051a1bbb014f0e0fd33ef', 'deco-tag-christian'),
        ('326685405f6051a1bbb014f0e0fd33ef', 'deco-tag-catholic'),
        ('326685405f6051a1bbb014f0e0fd33ef', 'deco-tag-gold'),
        ('31fe0f4c48f558a08e8f2f3ef636d33c', 'deco-tag-ribbon'),
        ('31fe0f4c48f558a08e8f2f3ef636d33c', 'deco-tag-corner'),
        ('9e8ec18d66b05044a3e5891266967abc', 'deco-tag-corner'),
        ('9e8ec18d66b05044a3e5891266967abc', 'deco-tag-gold'),
        ('92b361f2bff55a2f851dcd79be9fc1cf', 'deco-tag-corner'),
        ('92b361f2bff55a2f851dcd79be9fc1cf', 'deco-tag-flower'),
        ('92b361f2bff55a2f851dcd79be9fc1cf', 'deco-tag-gold'),

        -- 11~22 추모 꽃·헌화
        ('aceffded9293517990722cc4faeae094', 'deco-tag-flower'),
        ('8ce39aadcf5351d2b9dca157d2ff883c', 'deco-tag-flower'),
        ('77e30b9dd01a555c9a5f52d24fd00342', 'deco-tag-flower'),
        ('b8b671f624b0573ba86cfc198f402a4a', 'deco-tag-flower'),
        ('97e3465f0f3f5ae3b9555f9b9f010b03', 'deco-tag-flower'),
        ('ec554e91f6f653b28729fd8cae567fce', 'deco-tag-flower'),
        ('1d269fbedb565b9ca383ef22da054ebc', 'deco-tag-flower'),
        ('359df2036beb57fab53ef7b4332fe841', 'deco-tag-flower'),
        ('2cd4aabcc99051fe8d79b56942074303', 'deco-tag-flower'),
        ('c385a43cd31659768b07dd4bf2c6f84a', 'deco-tag-flower'),
        ('26bc492b540c5347ad6243a1bad45b9c', 'deco-tag-flower'),
        ('c041124b718d593fbcef7a4df2df57fa', 'deco-tag-flower'),
        ('c041124b718d593fbcef7a4df2df57fa', 'deco-tag-emblem'),

        -- 23~27 화환·월계관·촛불
        ('e1dfd47cbe7f5c918c5bb579890d76ee', 'deco-tag-emblem'),
        ('e1dfd47cbe7f5c918c5bb579890d76ee', 'deco-tag-gold'),
        ('1137a576a6565a3a98502f0a1985dd32', 'deco-tag-emblem'),
        ('1137a576a6565a3a98502f0a1985dd32', 'deco-tag-silver'),
        ('6dde8b68b9f65e23896acc85dcd7f52f', 'deco-tag-emblem'),
        ('6dde8b68b9f65e23896acc85dcd7f52f', 'deco-tag-ribbon'),
        ('6dde8b68b9f65e23896acc85dcd7f52f', 'deco-tag-gold'),
        ('4f2a15ff3f6c5e8cab6cd4bb805597b0', 'deco-tag-emblem'),
        ('4f2a15ff3f6c5e8cab6cd4bb805597b0', 'deco-tag-gold'),
        ('7dc4848da89c5152a8f8514426a5e969', 'deco-tag-emblem'),
        ('7dc4848da89c5152a8f8514426a5e969', 'deco-tag-gold'),

        -- 28~33 기독교
        ('971396b1ab655b9d9711645bb28a83f9', 'deco-tag-christian'),
        ('971396b1ab655b9d9711645bb28a83f9', 'deco-tag-catholic'),
        ('971396b1ab655b9d9711645bb28a83f9', 'deco-tag-silver'),
        ('b215e187b54b59d8a7193d7be3c40ee2', 'deco-tag-christian'),
        ('b215e187b54b59d8a7193d7be3c40ee2', 'deco-tag-gold'),
        ('164df2b0d6555064a0ca60769f634aa6', 'deco-tag-christian'),
        ('164df2b0d6555064a0ca60769f634aa6', 'deco-tag-gold'),
        ('8eb4d524d7c552a1bf360be591986816', 'deco-tag-christian'),
        ('8eb4d524d7c552a1bf360be591986816', 'deco-tag-silver'),
        ('91d2f8e825c15b219bf8faccddc12d52', 'deco-tag-christian'),
        ('91d2f8e825c15b219bf8faccddc12d52', 'deco-tag-emblem'),
        ('f4b33138b4da5083bed2918c44861a53', 'deco-tag-christian'),
        ('f4b33138b4da5083bed2918c44861a53', 'deco-tag-emblem'),
        ('f4b33138b4da5083bed2918c44861a53', 'deco-tag-gold'),

        -- 34~37 천주교
        ('b85a5dc9d6d0534683015c798208063e', 'deco-tag-catholic'),
        ('b85a5dc9d6d0534683015c798208063e', 'deco-tag-gold'),
        ('6cce9c9e71b256bb948f2ffc8b4bf27b', 'deco-tag-catholic'),
        ('6cce9c9e71b256bb948f2ffc8b4bf27b', 'deco-tag-gold'),
        ('e059f43e5f6f5676a1e449c577a71dd8', 'deco-tag-catholic'),
        ('e059f43e5f6f5676a1e449c577a71dd8', 'deco-tag-flower'),
        ('e059f43e5f6f5676a1e449c577a71dd8', 'deco-tag-gold'),
        ('8f46a58f94dc5a868441802377255bae', 'deco-tag-catholic'),
        ('8f46a58f94dc5a868441802377255bae', 'deco-tag-gold'),

        -- 38~45 불교
        ('dfb70b1c95665a13be899ed9a59ea99a', 'deco-tag-buddhism'),
        ('dfb70b1c95665a13be899ed9a59ea99a', 'deco-tag-flower'),
        ('8af1bf4639f15b5bb195158ff366b973', 'deco-tag-buddhism'),
        ('8af1bf4639f15b5bb195158ff366b973', 'deco-tag-flower'),
        ('7a7ffef8d89656b69fd0807b8721907a', 'deco-tag-buddhism'),
        ('7a7ffef8d89656b69fd0807b8721907a', 'deco-tag-gold'),
        ('06148955a7c155298aab7609a577f0b3', 'deco-tag-buddhism'),
        ('06148955a7c155298aab7609a577f0b3', 'deco-tag-gold'),
        ('43daf7bb98ad5d87967e630805721b78', 'deco-tag-buddhism'),
        ('43daf7bb98ad5d87967e630805721b78', 'deco-tag-flower'),
        ('43daf7bb98ad5d87967e630805721b78', 'deco-tag-gold'),
        ('728ee0cf380a552b9f1a547aaa1b5e57', 'deco-tag-buddhism'),
        ('728ee0cf380a552b9f1a547aaa1b5e57', 'deco-tag-gold'),
        ('b8b667bd0c1b56ae8a29750e87109240', 'deco-tag-buddhism'),
        ('febf8a3aecd25461bd7c8fe4bb898aa8', 'deco-tag-buddhism'),

        -- 46 원불교
        ('97774136a52c5dfab1835845b367932e', 'deco-tag-won'),
        ('97774136a52c5dfab1835845b367932e', 'deco-tag-gold'),

        -- 47~49 근조 리본·추모 띠
        ('9e9d675a875c5ec89d8be9c7f1a512b0', 'deco-tag-ribbon'),
        ('c967e0f5c05a50549dabe645b25c7e55', 'deco-tag-ribbon'),
        ('77b21157ed2255f9a6ef766fbd45f771', 'deco-tag-ribbon'),
        ('77b21157ed2255f9a6ef766fbd45f771', 'deco-tag-corner'),

        -- 50~56 모서리 문양
        ('cd67146fb76359489fb8884402b348d0', 'deco-tag-corner'),
        ('cd67146fb76359489fb8884402b348d0', 'deco-tag-gold'),
        ('05ce8dc67ece54199ea304301841bc44', 'deco-tag-corner'),
        ('05ce8dc67ece54199ea304301841bc44', 'deco-tag-gold'),
        ('d47658a23f2250a49c9a7345181d8c75', 'deco-tag-corner'),
        ('d47658a23f2250a49c9a7345181d8c75', 'deco-tag-gold'),
        ('832b1f6ea39e54f3b20e73e202bbb799', 'deco-tag-corner'),
        ('832b1f6ea39e54f3b20e73e202bbb799', 'deco-tag-gold'),
        ('bcaa31c5101d5879a97f785dbcfb5a72', 'deco-tag-corner'),
        ('bcaa31c5101d5879a97f785dbcfb5a72', 'deco-tag-flower'),
        ('bcaa31c5101d5879a97f785dbcfb5a72', 'deco-tag-gold'),
        ('e8cccafb30605a468c72eda775edffcc', 'deco-tag-corner'),
        ('e8cccafb30605a468c72eda775edffcc', 'deco-tag-flower'),
        ('e8cccafb30605a468c72eda775edffcc', 'deco-tag-silver'),
        ('5cbbb063e9fe5652a51a961554384daf', 'deco-tag-corner'),
        ('5cbbb063e9fe5652a51a961554384daf', 'deco-tag-gold'),

        -- 57~62 액자·테두리
        ('45acc1a5437559dc882c7fdd740030dd', 'deco-tag-frame'),
        ('45acc1a5437559dc882c7fdd740030dd', 'deco-tag-corner'),
        ('45acc1a5437559dc882c7fdd740030dd', 'deco-tag-flower'),
        ('45acc1a5437559dc882c7fdd740030dd', 'deco-tag-gold'),
        ('b7f2c497bec552bd90fbb03c776be963', 'deco-tag-frame'),
        ('b7f2c497bec552bd90fbb03c776be963', 'deco-tag-gold'),
        ('75e5a66e5e88557b833d16c064fab7ae', 'deco-tag-frame'),
        ('75e5a66e5e88557b833d16c064fab7ae', 'deco-tag-silver'),
        ('8be25f6f020f5cf6a92a2879927aa128', 'deco-tag-frame'),
        ('8be25f6f020f5cf6a92a2879927aa128', 'deco-tag-flower'),
        ('8be25f6f020f5cf6a92a2879927aa128', 'deco-tag-gold'),
        ('7ea3a8f7986650a7ba14730055f55159', 'deco-tag-frame'),
        ('7ea3a8f7986650a7ba14730055f55159', 'deco-tag-gold'),
        ('c5b4f5b565a75655b1bb8e2d2acea14b', 'deco-tag-frame'),
        ('c5b4f5b565a75655b1bb8e2d2acea14b', 'deco-tag-silver'),

        -- 63~68 구분선·가로 띠
        ('038b5429e54457caa483035b4d8ffae8', 'deco-tag-divider'),
        ('038b5429e54457caa483035b4d8ffae8', 'deco-tag-gold'),
        ('e2aa14e1628457b6ad6662a6081cc1c0', 'deco-tag-divider'),
        ('e2aa14e1628457b6ad6662a6081cc1c0', 'deco-tag-gold'),
        ('3a1656243a6c5737b796645ac58fe43a', 'deco-tag-divider'),
        ('3a1656243a6c5737b796645ac58fe43a', 'deco-tag-silver'),
        ('9210582c5eb5535dad38d54960abce4c', 'deco-tag-divider'),
        ('9210582c5eb5535dad38d54960abce4c', 'deco-tag-flower'),
        ('9210582c5eb5535dad38d54960abce4c', 'deco-tag-gold'),
        ('d535b2302d1e5528b2a59144a9622e38', 'deco-tag-divider'),
        ('d535b2302d1e5528b2a59144a9622e38', 'deco-tag-flower'),
        ('d535b2302d1e5528b2a59144a9622e38', 'deco-tag-gold'),
        ('3bf8279a2064567f842582a32bcb7a4e', 'deco-tag-divider'),
        ('3bf8279a2064567f842582a32bcb7a4e', 'deco-tag-silver'),

        -- 69~70 전통 학·월계수 우측
        ('856ac7f8f0ec5b68939dc1ce883fdc24', 'deco-tag-emblem'),
        ('856ac7f8f0ec5b68939dc1ce883fdc24', 'deco-tag-gold'),
        ('b016aaf95d4957d49d2995bb93112a9f', 'deco-tag-emblem'),
        ('b016aaf95d4957d49d2995bb93112a9f', 'deco-tag-gold')
)
INSERT INTO smfr.media_source_tag_maps (id, media_source_id, tag_id, created_at, created_by)
SELECT
    md5(sm.media_source_id || ':' || sm.tag_id),
    sm.media_source_id,
    sm.tag_id,
    NOW(),
    'System'
FROM seed_maps sm
INNER JOIN smfr.media_sources ms ON ms.id = sm.media_source_id AND NOT ms.isdeleted
INNER JOIN smfr.media_source_tags t ON t.id = sm.tag_id AND NOT t.is_deleted
ON CONFLICT (media_source_id, tag_id) DO NOTHING;

COMMIT;
