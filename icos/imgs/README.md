# 공통그리드 하단 단추 아이콘

`CommGrd` · `CommTree` 아래 띠 왼쪽 단추에 쓰는 아이콘이다. 원본은 사용자가 준 PNG
(`ico_grid_*_off.png` · `_on.png`)이고, SVG 는 그것을 격자에 맞춰 다시 그린 것이다.
**손으로 고치지 말고 `make_grid_icons.py` 를 고쳐 다시 굽는다** — SVG 열 개와
`grid-icons-preview.png` 가 함께 나온다(미리보기에는 `pip install resvg-py` 가 필요하다).
`PREV_DIR` 에 이전 판 SVG 폴더를 주면 `grid-icons-small-compare.png`(모든 아이콘의 이전 판 ↔ 새 판, 실제 크기·4배, 밝은·어두운 바탕, 맨 아래에 띠 순서 1x)도 굽는다.
`grid-icons-redo-compare.png` 는 21×19 시절 필터·엑셀을 다시 그릴 때의 비교라 지금 그림과 다르다.

## 목록

| 파일 | 단추 | 지금 쓰는 클래스 | 강조색 변수 |
|---|---|---|---|
| `ico_grid_add.svg` | 등록 | `jsini-icon-plus` | — |
| `ico_grid_refresh.svg` | 다시 읽기 | `jsini-icon-refresh` | — |
| `ico_grid_filter.svg` | 칸별 검색 줄 보이기·감추기 — 2줄 띠 + 선 1 의 계단 윤곽 깔때기 + 3 폭 대 (켜짐은 `commgrd__icon--on`) | `jsini-icon-filter` | — |
| `ico_grid_filter-off.svg` | 칸별 검색 지우기 — 같은 깔때기 + 오른쪽 아래 5×5 × | `jsini-icon-filter-off` | `--grid-icon-warn` (`#e5534b`) |
| `ico_grid_excel.svg` | 엑셀 내려받기 — 초록 머리 띠 + 2×2 칸 시트(화살표 없음) | `jsini-icon-excel` | `--grid-icon-excel` (`#21a366`) |
| `ico_grid_expand-all.svg` | 나무 모두 펼치기 — 뿌리 아래 자식 셋이 다 선 나무(속 빈 마디 · 1px 가지) + 아래로 겹쐐기 | `jsini-icon-unfold` | — |
| `ico_grid_collapse-all.svg` | 나무 모두 접기 — 자식을 접어 넣은 뿌리 셋(마디 아래 겹친 한 줄) + 위로 겹쐐기 | `jsini-icon-fold` | — |
| `ico_grid_expand-children.svg` | 나무 선택 하위 모두 열기 — 고른 마디만 단단한 면, 그 아래 손자까지 열린 가지 + 아래로 홑쐐기 | `jsini-icon-child-unfold` | — |
| `ico_grid_copy.svg` | 행 복사 (원본만 있고 아래 띠에는 아직 없다) | — | — |
| `ico_grid_del.svg` | 행 삭제 (지금은 「⋮」 판 안의 `jsini-icon-trash`) | — | `--grid-icon-accent` (`#2ecb70`) |

## 규칙

- **격자는 14×13**(`viewBox="0 0 14 13"`)이고 포털은 **1:1(14×13px)로만** 세운다. 원본 21×19(및 이전 17×16)를 CSS 로 줄이면
  1px 선이 반 픽셀로 번지므로, 더 작은 정수 격자에 다시 그렸다. 글자 크기 단계(`--jsini-chrome-scale`)도 곱하지 않는다.
  격자를 바꾸면 생성기의 `W, H`, `app.css` 의 `.commgrd__gicon > svg` 크기, `GridIconTests` 의 `GridW/GridH` 를 함께 고친다.
- **모양이 아니라 느낌을 따른다.** 원본 넷(add·copy·del·refresh)의 막대·행 배치를 흉내 내지 않는다.
  따르는 것은 느낌이다. 직선과 직각만 쓰고, 단단한 면과 1px 선을 맞세우며, 모든 픽셀이 격자에 선다.
  아이콘마다 무엇인지 한눈에 알아보는 고유한 모양을 갖는다.
  - 모든 그림을 생성기의 `px()` 픽셀 그림으로 그려 정수 사각형으로 굽는다. 사선은 1:1 계단으로만, 둥근 모서리는 1px 깎기로 낸다
    (렌더 결과의 알파가 0·255 뿐이어야 한다). 그림의 줄 수·폭이 격자와 다르면 생성기가 굽기 전에 멈춘다.
  - 무게: 14×13 안의 칠한 픽셀이 대략 52~89(필터 52, 엑셀 89).
  - **add · del · copy** — 막대 3 · 틈 2 · 행 3 · 틈 2 · 막대 3(원본 5·2·5·2·5 의 비례). 막대·행은 9 폭(del 행은 8 폭)이고 막대는 모서리를 1px 깎는다.
    행은 선 1 의 속 빈 행(x5/x6), 왼쪽에 단단한 화살촉(add)이나 5×5 굵은 ×(del, accent).
  - **필터** — 꽉 찬 덩어리 대신 2줄 띠(14×2) 아래 선 1 의 1:1 계단 윤곽이 4 폭으로 닫히고, 그 아래 2 폭 단단한 대가 내려온다.
  - **필터 지우기** — 같은 깔때기 그대로, 오른쪽 아래 빈 자리(`x9 y8`)에 del 과 같은 5×5 각진 ×(warn). 대와 1px 떨어진다.
  - **나무 셋** — 마디는 속 빈 행(선 1), 가지는 1px 선, 방향은 5×4 계단 쐐기를 오른쪽 `x9` 에 둔다.
    펼치기(겹쐐기 ↓)와 접기(겹쐐기 ↑)는 나무 모양부터 다르고, 선택 하위는 **단단한 마디 하나 + 홑쐐기**로 「모두」와 갈린다.
  - **엑셀** — 13×13 시트 하나: 초록 머리 띠(13×3) 아래 선 1 의 2×2 칸(칸 5×4).
    화살표는 뺐다 — 좁은 칸에 몰려 지저분해지고, 「초록 머리 표 = 엑셀」만으로 읽힌다. 초록은 머리에만 쓴다.
- **색** — 기본 도형은 `fill="currentColor"`, 강조색만 따로 `<path>` 를 두고
  `fill="var(--grid-icon-…, 기본값)"` 을 준다. 기본값은 밝은·어두운 바탕 모두에서 읽히는 값이다.
- **상태는 CSS 가 정한다**(아이콘 하나에 SVG 하나). 원본 on/off 는 모양이 같고 색만 다르다(`#333333` · `#5c6469`).
  포털은 그 둘을 **평소 옅게 · 올리면 진하게** 쓴다 — 밝은 바탕 평소 `#5c6469` → 올림 `#333333`(초록 `#36e57f` → `#2ecb70`),
  어두운 바탕 평소 `#eef2f8` → 올림 `#c3ccd8`(초록 `#36e57f` → `#3ddc84`). 올림에는 옅은 강조색 바탕이 함께 깔린다.
  켜짐은 강조 글자색 + 옅은 강조 바탕, 비활성은 불투명도 0.38. 값은 `app.css` 의 `--grid-icon-*` 변수다.
- `<style>` · 외부 참조 · 글자 · 그라데이션을 쓰지 않는다. 겹치는 면은 따로 `<path>` 로 나누고,
  구멍은 바깥·안쪽 방향을 반대로 그린다(nonzero) — 한 경로에서 겹치면 겹친 곳이 구멍이 된다.

## 쓰는 법

`<img>` 로 넣으면 currentColor 가 안 먹는다. 둘 중 하나로 쓴다.

```css
/* CSS mask — app.css 의 다른 jsini-icon-* 와 같은 방식. 강조색은 사라지고 한 색이 된다 */
.jsini-icon-grid-add { mask-image: url("…/ico_grid_add.svg"); background-color: currentColor; }

/* 인라인 SVG — 강조색까지 살리려면 이쪽. 단추에서 변수만 바꾼다 */
.commgrd__footer { --grid-icon-fg: #5c6469; --grid-icon-accent: #36e57f; }
.commgrd__footer .dxbl-btn:hover .commgrd__gicon { color: var(--grid-icon-fg-hover); }
```

## 새 아이콘 더하기

1. `make_grid_icons.py` 의 `icons` 에 한 줄 더한다 — 14×13 픽셀 그림을 `px()` 로 굽는다.
   막대·행 배치를 따라 하지 말고, 위 「느낌」 규칙 안에서 그 동작의 고유한 모양을 만든다.
2. 강조색이 필요하면 `('경로', ('이름', '#기본값'))` 또는 `px(그림, x, y, ('이름', '#기본값'), '글자')` 로 적는다 → `--grid-icon-이름`.
3. 굽고 `grid-icons-preview.png` 를 눈으로 본다(4배 칸에서 흐린 반 픽셀이 없는지).
