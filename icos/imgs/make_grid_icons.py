# 공통그리드(CommGrd)·공통나무(CommTree) 하단 단추 아이콘을 굽는다 — ico_grid_*.svg 와 미리보기 시트.
# 규칙은 README.md. 미리보기는 resvg-py 가 있으면 쓰고, 없으면 정수 사각형 경로를 PIL 로 직접 그린다.
import os
OUT = os.path.dirname(os.path.abspath(__file__))
W, H = 14, 13
HEAD = f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" fill="currentColor">'
def px(art, ox=0, oy=0, acc=None, ch='#'):
    """픽셀 그림 → 한 경로. 같은 가로 줄 조각이 아래로 이어지면 한 사각형으로 묶는다."""
    rows = art.strip('\n').split('\n')
    rects, open_ = [], {}                        # open_: 아직 아래로 이어지는 조각 (x0, x1) -> 시작 y
    for y, r in enumerate(rows + ['']):
        cur, x = set(), 0
        while x < len(r):
            if r[x] == ch:
                s = x
                while x < len(r) and r[x] == ch: x += 1
                cur.add((s, x))
            else:
                x += 1
        for k in list(open_):
            if k not in cur:
                y0 = open_.pop(k)
                rects.append((k[0], y0, k[1] - k[0], y - y0))
        for k in cur:
            open_.setdefault(k, y)
    if not rects:
        return []
    d = ' '.join(f'M{x+ox} {y+oy}h{w}v{h}h-{w}z' for x, y, w, h in sorted(rects, key=lambda t: (t[1], t[0])))
    return [(d, acc)]

# 원본 넷(add·copy·del·refresh)의 느낌 — 모서리를 1px 깎은 막대 면, 선 1 의 속 빈 행, 단단한 화살촉.
# 막대 3 · 틈 2 · 행 3 · 틈 2 · 막대 3 = 13 (원본 5·2·5·2·5 의 비례). 막대·행은 9 폭(del 행은 8 폭), 14×13 격자.
ADD = """
.#######......
#########.....
.#######......
..............
..#...........
.##..#########
######.......#
.##..#########
..#...........
..............
.#######......
#########.....
.#######......
"""
DEL_ROWS = """
.#######......
#########.....
.#######......
..............
..............
......########
......#......#
......########
..............
..............
.#######......
#########.....
.#######......
"""
XMARK = """
##.##
.###.
..#..
.###.
##.##
"""
COPY = """
.#######......
##############
.#######.....#
.............#
.............#
.............#
.............#
.............#
.............#
.............#
#########..#.#
#.......#.####
#########..#..
"""
REFRESH = """
...........#..
...........##.
.#############
.#############
.##........##.
.##........#..
..............
..#........##.
.##........##.
#############.
#############.
.##...........
..#...........
"""
# 깔때기 — 위는 2줄 띠, 몸은 선 1 의 1:1 계단 윤곽으로 닫고, 아래는 2 폭 단단한 대. 꽉 찬 덩어리보다 가볍다.
FUNNEL = """
##############
##############
.#..........#.
..#........#..
...#......#...
....#....#....
.....####.....
......##......
......##......
......##......
......##......
......##......
......##......
"""
# 지우기 — 같은 깔때기의 오른쪽 아래 빈 자리(x9 y8)에 5x5 각진 × (warn). 대와는 1px 떨어진다.
# 시트 — 초록 머리 띠(13×3) 아래 2x2 칸(선 1, 칸 5×4). 화살표는 두지 않는다.
SHEET = """
.GGGGGGGGGGGGG
.GGGGGGGGGGGGG
.GGGGGGGGGGGGG
.#.....#.....#
.#.....#.....#
.#.....#.....#
.#.....#.....#
.#############
.#.....#.....#
.#.....#.....#
.#.....#.....#
.#.....#.....#
.#############
"""
# 나무 단추 셋 — 마디는 속 빈 행(선 1), 가지는 1px 선, 방향은 5x4 쐐기(1:1 계단)를 오른쪽 x9 에 둔다.
# 모두 펼치기: 뿌리 아래 자식이 선 나무 + 아래로 겹쐐기
EXPAND_ALL = """
#######.......
#.....#.......
#######.......
.#............
.#.......#...#
.#.#####.##.##
.###...#..###.
.#.#####...#..
.#.......#...#
.#.......##.##
.#.#####..###.
.###...#...#..
...#####......
"""
# 모두 접기: 자식을 접어 넣은 뿌리 둘(아래에 겹친 한 줄) + 위로 겹쐐기
COLLAPSE_ALL = """
..............
########......
#......#......
########...#..
..######..###.
.........##.##
.........#...#
...........#..
########..###.
#......#.##.##
########.#...#
..######......
..............
"""
# 선택 하위 모두 열기: 고른 마디만 단단한 면이고 그 아래 손자까지 열린다 + 아래로 홑쐐기
EXPAND_CHILDREN = """
..............
######........
######........
######........
.#............
.#.#####.#...#
.###...#.##.##
...#####..###.
....#......#..
....#.###.....
....###.#.....
......###.....
..............
"""
ACC = lambda var, dflt: f'fill="var(--grid-icon-{var}, {dflt})"'

icons = {
 "add": px(ADD),
 "copy": px(COPY),
 "del": px(DEL_ROWS) + px(XMARK, 0, 4, ('accent', '#2ecb70')),
 "refresh": px(REFRESH),
 "filter": px(FUNNEL),
 "filter-off": px(FUNNEL) + px(XMARK, 9, 8, ('warn', '#e5534b')),
 "excel": px(SHEET) + px(SHEET, 0, 0, ('excel', '#21a366'), 'G'),
 # 나무(CommTree) 아래 띠 전용
 "expand-all": px(EXPAND_ALL),
 "collapse-all": px(COLLAPSE_ALL),
 "expand-children": px(EXPAND_CHILDREN),
}
# 모든 그림이 격자 안에 꼭 맞는지 — 줄 수·폭이 어긋나면 굽기 전에 멈춘다.
for _n, _a in [("ADD", ADD), ("DEL", DEL_ROWS), ("COPY", COPY), ("REFRESH", REFRESH), ("FUNNEL", FUNNEL),
               ("SHEET", SHEET), ("EXPAND_ALL", EXPAND_ALL), ("COLLAPSE_ALL", COLLAPSE_ALL), ("EXPAND_CHILDREN", EXPAND_CHILDREN)]:
    _r = _a.strip('\n').split('\n')
    assert len(_r) == H and all(len(x) == W for x in _r), (_n, len(_r), [len(x) for x in _r])
for name, parts in icons.items():
    body = []
    for d, acc in parts:
        a = (' ' + ACC(*acc)) if acc else ''
        body.append(f'  <path{a} d="{d}"/>')
    svg = HEAD + '\n' + '\n'.join(body) + '\n</svg>\n'
    with open(os.path.join(OUT, f'ico_grid_{name}.svg'), 'w', encoding='utf-8', newline='\n') as f:
        f.write(svg)

# ---- 미리보기: 원본 PNG 와 나란히, 실제 크기·4배, 밝은·어두운 바탕 ----
try:
    import resvg_py
except ImportError:
    resvg_py = None
import io, re
from PIL import Image, ImageDraw, ImageFont
D = OUT
def _load_font(bold=False):
    candidates = (
        [r"C:\Windows\Fonts\malgunbd.ttf", "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"]
        if bold else
        [r"C:\Windows\Fonts\malgun.ttf", "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"]
    )
    for p in candidates:
        if os.path.exists(p):
            return ImageFont.truetype(p, 13)
    return ImageFont.load_default()
F = _load_font(False)
FB = _load_font(True)
names = list(icons)
# 상태별 색: (이름, 바탕, 글자색, 강조색 덮어쓰기)
LIGHT, DARK = "#ffffff", "#1f2328"
def _rasterize_svg(svg_text):
    if resvg_py is not None:
        return Image.open(io.BytesIO(resvg_py.svg_to_bytes(svg_string=svg_text))).convert("RGBA")
    m_vb = re.search(r'viewBox="0 0 (\d+) (\d+)"', svg_text)
    sw, sh = int(m_vb.group(1)), int(m_vb.group(2))
    m_fill = re.search(r'<svg[^>]*\bfill="(#[0-9a-fA-F]{6})"', svg_text)
    base_col = m_fill.group(1) if m_fill else "#000000"
    im = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
    pix = im.load()
    for pm in re.finditer(r'<path([^>]*)d="([^"]+)"', svg_text):
        attrs, d = pm.group(1), pm.group(2)
        fm = re.search(r'fill="(#[0-9a-fA-F]{6})"', attrs)
        h = (fm.group(1) if fm else base_col).lstrip('#')
        rgba = (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), 255)
        for rm in re.finditer(r'M(\d+)\s+(\d+)h(\d+)v(\d+)h-\d+z', d):
            x0, y0, rw, rh = map(int, rm.groups())
            for yy in range(y0, y0 + rh):
                for xx in range(x0, x0 + rw):
                    pix[xx, yy] = rgba
    return im
def render(name, color, acc=None):
    s = open(os.path.join(D, f"ico_grid_{name}.svg"), encoding="utf-8").read()
    s = s.replace("currentColor", color)
    # acc 는 올림 때 바뀌는 --grid-icon-accent 만 덮는다(warn·excel 은 상태와 무관하다).
    s = re.sub(r"var\(--grid-icon-([\w-]+), (#[0-9a-fA-F]+)\)", (lambda m: (acc if acc and m.group(1) == "accent" else m.group(2))), s)
    return _rasterize_svg(s)
def orig(name, st):
    p = os.path.join(D, f"ico_grid_{name}_{st}.png")
    return Image.open(p).convert("RGBA") if os.path.exists(p) else None
cols = [("원본 off", LIGHT), ("원본 on", LIGHT),
        ("밝게 평소 #5c6469", LIGHT), ("밝게 올림 #333", LIGHT),
        ("어둡게 평소 #eef2f8", DARK), ("어둡게 올림 #c3ccd8", DARK)]
CW, RH, LW, TOPH = 150, 110, 90, 30
SW, SH = LW + CW*len(cols), TOPH + RH*len(names)
sheet = Image.new("RGBA", (SW, SH), "#e9ecef")
dr = ImageDraw.Draw(sheet)
for ci, (t, bg) in enumerate(cols):
    x = LW + ci*CW
    dr.rectangle([x, TOPH, x+CW-1, SH], fill=bg)
    dr.text((x+6, 7), t, font=FB, fill="#222")
for ri, n in enumerate(names):
    y = TOPH + ri*RH
    dr.text((6, y+8), n, font=FB, fill="#222")
    if ri: dr.line([LW, y, SW, y], fill="#bbb")
    imgs = [orig(n,"off"), orig(n,"on"), render(n,"#5c6469", "#36e57f"), render(n,"#333333"),
            render(n,"#eef2f8", "#36e57f"), render(n,"#c3ccd8", "#3ddc84")]
    for ci, im in enumerate(imgs):
        x = LW + ci*CW
        if im is None:
            dr.text((x+8, y+40), "(원본 없음)", font=F, fill="#888"); continue
        sheet.alpha_composite(im, (x+10, y+12))                       # 실제 크기
        sheet.alpha_composite(im.resize((im.width*4, im.height*4), Image.NEAREST), (x+50, y+12))  # 4배
    dr.text((6, y+30), "1x  ·  4x", font=F, fill="#666")
sheet.convert("RGB").save(os.path.join(D, "grid-icons-preview.png"))
print("ok", sheet.size)

# ---- 이전 판과 새 판 비교: PREV_DIR 환경변수에 이전 SVG 폴더가 있을 때만 ----
PREV = os.environ.get("PREV_DIR")
if PREV:
    def render_file(path, color):
        s = open(path, encoding="utf-8").read().replace("currentColor", color)
        s = re.sub(r"var\(--[\w-]+, (#[0-9a-fA-F]+)\)", lambda m: m.group(1), s)
        return _rasterize_svg(s)
    ccols = [("이전 판 · 밝게", LIGHT, "#5c6469", PREV), ("새 판 · 밝게", LIGHT, "#5c6469", D),
             ("이전 판 · 어둡게", DARK, "#eef2f8", PREV), ("새 판 · 어둡게", DARK, "#eef2f8", D)]
    CW2, RH2 = 150, 104
    c = Image.new("RGBA", (LW + CW2*len(ccols), TOPH + RH2*len(names) + 60), "#e9ecef")
    cd = ImageDraw.Draw(c)
    for ci, (t, bg, _, _) in enumerate(ccols):
        x = LW + ci*CW2
        cd.rectangle([x, TOPH, x+CW2-1, c.height], fill=bg)
        cd.text((x+6, 7), t, font=FB, fill="#222")
    for ri, n in enumerate(names):
        y = TOPH + ri*RH2
        cd.text((6, y+8), n, font=FB, fill="#222")
        cd.text((6, y+30), "1x  ·  4x", font=F, fill="#666")
        if ri: cd.line([LW, y, c.width, y], fill="#bbb")
        for ci, (_, _, col, folder) in enumerate(ccols):
            im = render_file(os.path.join(folder, f"ico_grid_{n}.svg"), col)
            x = LW + ci*CW2
            c.alpha_composite(im, (x+10, y+12))
            c.alpha_composite(im.resize((im.width*4, im.height*4), Image.NEAREST), (x+50, y+12))
    # 맨 아래: 한 줄에 늘어선 실제 크기(아래 띠 순서) — 이전 판 위, 새 판 아래
    y = TOPH + RH2*len(names) + 6
    cd.text((6, y+12), "띠 1x", font=FB, fill="#222")
    strip = ["add", "refresh", "filter", "excel"]
    for ci, (_, _, col, folder) in enumerate(ccols):
        x = LW + ci*CW2 + 10
        for k, n in enumerate(strip):
            im = render_file(os.path.join(folder, f"ico_grid_{n}.svg"), col)
            c.alpha_composite(im, (x + k*32 + (32-im.width)//2, y + 6 + (24-im.height)//2))
    c.convert("RGB").save(os.path.join(D, "grid-icons-small-compare.png"))
    print("compare", c.size)
