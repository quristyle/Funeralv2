-- 프로젝트 상태(진행중 · 종료). 값은 코드로 두고 이름은 화면이 붙인다.
-- 이미 있던 프로젝트는 모두 진행중으로 든다.
ALTER TABLE projmng.dev_proj ADD COLUMN IF NOT EXISTS prj_status varchar(10) NOT NULL DEFAULT 'ING';
ALTER TABLE projmng.dev_proj DROP CONSTRAINT IF EXISTS dev_proj_prj_status_chk;
ALTER TABLE projmng.dev_proj ADD CONSTRAINT dev_proj_prj_status_chk CHECK (prj_status IN ('ING', 'END'));
COMMENT ON COLUMN projmng.dev_proj.prj_status IS '상태: ING 진행중 · END 종료';
