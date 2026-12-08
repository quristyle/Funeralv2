#!/usr/bin/env python3
"""
JS 계열 아이콘 생성기. 규칙은 같은 폴더의 README.md.

    python make_icon.py                                  # 기준 아이콘(favicon.ico 와 픽셀까지 같다)
    python make_icon.py --out funeral-player.ico --scale 0.85 \\
        --accent "#c2ad86" --marker playbar --side bottom --preview preview/funeral-player
    python make_icon.py <위와 같은 매개변수> --png 256=app_icon.png --android <res 폴더>

필요한 것: Python 3.10+ · Pillow.
"""

from __future__ import annotations

import argparse
import io
import struct
from pathlib import Path

from PIL import Image, ImageDraw

# ── 기준 마크 (scripts/build-favicon.py 의 S_PATH·J_PATH 와 같은 좌표, 84×60) ──
S_PTS = [(40, 0), (84, 0), (84, 12), (52, 12), (52, 24), (84, 24), (84, 60),
         (40, 60), (40, 48), (72, 48), (72, 36), (40, 36)]
J_PTS = [(32, 12), (44, 0), (44, 60), (0, 60), (0, 48), (32, 48)]

BG = (0x0A, 0x0A, 0x0A, 255)
CJ = (0xE6, 0xE8, 0xEA, 255)
CS = (0x9A, 0xA1, 0xAB, 255)

SIZES = [16, 32, 48, 64, 128, 256]

# 마크 폭(타일 100 기준). build-favicon.py 의 88/76 에 0.875 를 곱한 값.
BASE_MARK_W_SMALL = 88 * 0.875   # 32px 이하 → 77.0
BASE_MARK_W = 76 * 0.875         # 48px 이상 → 66.5

# 16px 손 격자. 마크 좌표 → 픽셀 칸.
#   기준: 글자 12×9, 2..14 열 · 4..12 행 (획 2px, S 가운데 획 1px)
X16_BASE = {0: 0, 32: 4, 40: 6, 44: 6, 52: 8, 72: 10, 84: 12}
Y16_BASE = {0: 0, 12: 2, 24: 4, 36: 5, 48: 7, 60: 9}
#   파생: 글자 10×7 (획 2px, 틈·S 가운데 획 1px)
X16_SMALL = {0: 0, 32: 3, 40: 5, 44: 5, 52: 7, 72: 8, 84: 10}
Y16_SMALL = {0: 0, 12: 2, 24: 3, 36: 4, 48: 5, 60: 7}

SIDES = ("bottom", "top", "left", "right")
CORNERS = ("tl", "tr", "bl", "br")
MARKERS = ("none", "bar", "band", "play", "playbar", "dot", "corner", "letter")


def hex_rgba(s: str) -> tuple[int, int, int, int]:
    s = s.lstrip("#")
    return (int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16), 255)


class Spec:
    """한 아이콘의 매개변수. 기본값이 곧 기준 아이콘이다."""

    def __init__(self, scale=1.0, accent="#c2ad86", marker="none", side="bottom",
                 shift=None, letter="P"):
        if marker not in MARKERS:
            raise ValueError(f"알 수 없는 표식: {marker}")
        if marker == "corner" and side not in CORNERS:
            side = "br"
        if marker != "corner" and marker != "dot" and side not in SIDES:
            raise ValueError(f"{marker} 는 변(bottom/top/left/right)에만 놓인다")
        self.scale = scale
        self.accent = hex_rgba(accent)
        self.marker = marker
        self.side = side
        self.letter = letter
        # 표식 반대쪽으로 마크를 미는 양(타일 100 기준). 기본: 표식이 변에 있으면 4.
        if shift is None:
            shift = 4.0 if (marker != "none" and side in SIDES) else 0.0
        self.shift = shift

    def with_accent(self, rgba) -> "Spec":
        import copy
        c = copy.copy(self)
        c.accent = rgba
        return c

    @property
    def derived(self) -> bool:
        return self.marker != "none" or self.scale != 1.0


# ── 32px 이상: 크게 그려 면적 평균으로 줄인다. 꼭짓점은 정수 픽셀에 맞춘다 ──

def _shift_vec(spec: Spec) -> tuple[float, float]:
    d = spec.shift
    return {"bottom": (0, -d), "top": (0, d), "left": (d, 0), "right": (-d, 0)}.get(spec.side, (0, 0))


def render_large(size: int, spec: Spec, bg: bool = True, mono=None) -> Image.Image:
    """bg=False 면 바탕 없이(투명) 그린다. mono 에 색을 주면 모두 그 색 하나로 칠하고
    J 둘레의 S 를 키라인만큼 파낸다(J 와 S 가 4단위 겹쳐 한 색이면 한 덩어리가 된다)."""
    ss = 64 if size <= 64 else 16
    px = size / 100.0
    mark_w = (BASE_MARK_W_SMALL if size <= 32 else BASE_MARK_W) * spec.scale
    sc = mark_w / 84 * px
    w, h = 84 * sc, 60 * sc
    dx, dy = _shift_vec(spec)
    ox = round((size - w) / 2 + dx * px)
    oy = round((size - h) / 2 + dy * px)

    def tf(p):
        return (round(ox + p[0] * sc) * ss, round(oy + p[1] * sc) * ss)

    N = size * ss
    im = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    if bg:
        d.rectangle([0, 0, N - 1, N - 1], fill=BG)
    d.polygon([tf(p) for p in S_PTS], fill=mono or CS)
    if mono:
        _knockout(d, [tf(p) for p in J_PTS], max(1, round(KEYLINE * sc)) * ss)
    d.polygon([tf(p) for p in J_PTS], fill=mono or CJ)

    if spec.marker != "none":
        # 마크 상자(정수 픽셀)
        box = (round(ox), round(oy), round(ox + w), round(oy + h))
        _marker_large(d, size, ss, box, spec if not mono else spec.with_accent(mono))

    return im.resize((size, size), Image.BOX)


# 1색 그림에서 J 둘레를 파내는 폭(마크 좌표 84×60 기준). J 획 12 의 1/4.
KEYLINE = 3


def _knockout(d: ImageDraw.ImageDraw, pts, k: int):
    """다각형을 k 픽셀 부풀린 자리를 투명으로 판다. ImageDraw 는 합성하지 않으므로
    알파 0 으로 칠하면 실제로 지워진다. 부풀리기는 16방향으로 옮겨 칠한 합집합으로 대신한다."""
    import math
    for i in range(16):
        a = i * math.pi / 8
        ddx, ddy = k * math.cos(a), k * math.sin(a)
        d.polygon([(x + ddx, y + ddy) for x, y in pts], fill=(0, 0, 0, 0))


def _band(size, box, side):
    """마크 상자와 그 변 사이의 띠(정수 픽셀): (x0, y0, x1, y1)."""
    x0, y0, x1, y1 = box
    return {"bottom": (0, y1, size, size), "top": (0, 0, size, y0),
            "left": (0, 0, x0, size), "right": (x1, 0, size, size)}[side]


def _marker_large(d: ImageDraw.ImageDraw, size, ss, box, spec: Spec):
    px = size / 100.0
    A = spec.accent
    R = lambda v: round(v)                                   # noqa: E731
    S = lambda *xy: [c * ss for c in xy]                     # noqa: E731
    horiz = spec.side in ("bottom", "top")
    bx0, by0, bx1, by1 = box
    th = max(2, R(5 * px))        # 막대 두께: 5단위, 최소 2px

    if spec.marker == "corner":
        L = max(4, R(18 * px))
        c = spec.side
        pts = {"tl": [(0, 0), (L, 0), (0, L)], "tr": [(size, 0), (size - L, 0), (size, L)],
               "bl": [(0, size), (L, size), (0, size - L)],
               "br": [(size, size), (size - L, size), (size, size - L)]}[c]
        d.polygon([(x * ss, y * ss) for x, y in pts], fill=A)
        return

    if spec.marker == "dot" and spec.side in CORNERS:
        s_ = max(2, R(8 * px)); m = max(2, R(8 * px))
        x = m if spec.side[1] == "l" else size - m - s_
        y = m if spec.side[0] == "t" else size - m - s_
        d.rectangle(S(x, y, x + s_, y + s_), fill=A)
        return

    if spec.marker == "band":
        t = max(2, R(8 * px))
        r = {"bottom": (0, size - t, size, size), "top": (0, 0, size, t),
             "left": (0, 0, t, size), "right": (size - t, 0, size, size)}[spec.side]
        d.rectangle(S(*r), fill=A)
        return

    # 나머지는 띠 가운데에 놓는다.
    fx0, fy0, fx1, fy1 = _band(size, box, spec.side)
    cx = (fx0 + fx1) / 2 if not horiz else (bx0 + bx1) / 2
    cy = (fy0 + fy1) / 2 if horiz else (by0 + by1) / 2

    if spec.marker == "bar":
        if horiz:
            y = R(cy - th / 2); d.rectangle(S(bx0, y, bx1, y + th), fill=A)
        else:
            x = R(cx - th / 2); d.rectangle(S(x, by0, x + th, by1), fill=A)
    elif spec.marker == "dot":
        s_ = max(2, R(8 * px))
        x = R(cx - s_ / 2); y = R(cy - s_ / 2)
        d.rectangle(S(x, y, x + s_, y + s_), fill=A)
    elif spec.marker in ("play", "playbar"):
        tri_h = max(5, R(16 * px))
        if spec.marker == "playbar" and (tri_h - th) % 2:
            tri_h += 1        # 막대가 삼각형 높이 가운데에 정수 픽셀로 앉도록
        tri_w = max(4, R(tri_h * 0.87))
        if spec.marker == "play" or not horiz:
            tx = R(cx - tri_w / 2); ty = R(cy - tri_h / 2)
        else:
            tx = bx0; ty = R(cy - tri_h / 2)
        d.polygon([(tx * ss, ty * ss), ((tx + tri_w) * ss, (ty + tri_h / 2) * ss),
                   (tx * ss, (ty + tri_h) * ss)], fill=A)
        if spec.marker == "playbar" and horiz:
            gap = max(1, R(5 * px))
            y = R(cy - th / 2)
            d.rectangle(S(tx + tri_w + gap, y, bx1, y + th), fill=A)
    elif spec.marker == "letter":
        from PIL import ImageFont
        hgt = R(16 * px) * ss
        try:
            font = ImageFont.truetype("arialbd.ttf", hgt)
        except OSError:
            font = ImageFont.load_default(size=hgt)
        d.text((cx * ss, cy * ss), spec.letter[:1], fill=A, font=font, anchor="mm")


# ── 16px: 손 격자 ──

def render16(spec: Spec) -> Image.Image:
    ss = 64
    N = 16 * ss
    im = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, N - 1, N - 1], fill=BG)

    if not spec.derived:
        X, Y, gw, gh = X16_BASE, Y16_BASE, 12, 9
        a, t = 2, 4
    else:
        X, Y, gw, gh = X16_SMALL, Y16_SMALL, 10, 7
        a, t = 3, 4          # 가운데: 3..13 열, 4..11 행 (윗변 4번째 줄)
        if spec.marker in ("play", "playbar") and spec.side in SIDES:
            # 삼각형이 5칸이라 마크를 한 칸 더 민다.
            a, t = {"bottom": (3, 2), "top": (3, 7), "left": (5, 4), "right": (1, 4)}[spec.side]
        elif spec.side in SIDES and spec.marker not in ("none", "band", "corner"):
            a, t = {"bottom": (3, 3), "top": (3, 6), "left": (5, 4), "right": (1, 4)}[spec.side]

    tf = lambda p: ((a + X[p[0]]) * ss, (t + Y[p[1]]) * ss)   # noqa: E731
    d.polygon([tf(p) for p in S_PTS], fill=CS)
    d.polygon([tf(p) for p in J_PTS], fill=CJ)

    if spec.marker != "none":
        _marker16(d, ss, (a, t, a + gw, t + gh), spec)
    return im.resize((16, 16), Image.BOX)


def _marker16(d, ss, box, spec: Spec):
    """16px 표식. 모두 정수 칸, 두께 2px 이상. 막대+삼각형처럼 둘인 것은 하나로 줄인다."""
    A = spec.accent
    S = lambda *xy: [c * ss for c in xy]                     # noqa: E731
    bx0, by0, bx1, by1 = box
    m = spec.marker
    side = spec.side

    if m == "corner":
        L = 4
        pts = {"tl": [(0, 0), (L, 0), (0, L)], "tr": [(16, 0), (16 - L, 0), (16, L)],
               "bl": [(0, 16), (L, 16), (0, 16 - L)], "br": [(16, 16), (16 - L, 16), (16, 16 - L)]}[side]
        d.polygon([(x * ss, y * ss) for x, y in pts], fill=A)
        return
    if m == "dot" and side in CORNERS:
        x = 1 if side[1] == "l" else 13
        y = 1 if side[0] == "t" else 13
        d.rectangle(S(x, y, x + 2, y + 2), fill=A)
        return
    if m == "band":
        r = {"bottom": (0, 14, 16, 16), "top": (0, 0, 16, 2),
             "left": (0, 0, 2, 16), "right": (14, 0, 16, 16)}[side]
        d.rectangle(S(*r), fill=A)
        return

    # 띠 안에서 마크와 1칸 이상 떨어진 2칸 줄(또는 열)
    if side == "bottom":
        lo = by1 + 2
    elif side == "top":
        lo = by0 - 4
    elif side == "left":
        lo = bx0 - 4
    else:
        lo = bx1 + 2
    horiz = side in ("bottom", "top")

    if m == "bar":
        r = (bx0, lo, bx1, lo + 2) if horiz else (lo, by0, lo + 2, by1)
        d.rectangle(S(*r), fill=A)
    elif m == "dot" or m == "letter":
        # 글자 1자는 16px 에서 읽히지 않는다 → 2×2 점으로 대신한다.
        if horiz:
            c = (bx0 + bx1) // 2 - 1; d.rectangle(S(c, lo, c + 2, lo + 2), fill=A)
        else:
            c = (by0 + by1) // 2 - 1; d.rectangle(S(lo, c, lo + 2, c + 2), fill=A)
    elif m in ("play", "playbar"):
        # 16px 에서는 삼각형 하나만 띠 가운데에 둔다. 사선 대신 계단(폭 3·높이 5)이라 흐려지지 않는다.
        if side == "bottom":
            x, y = (bx0 + bx1) // 2 - 1, by1 + 1
        elif side == "top":
            x, y = (bx0 + bx1) // 2 - 1, by0 - 6
        elif side == "left":
            x, y = bx0 - 4, by0 + 1
        else:
            x, y = bx1 + 1, by0 + 1
        for col, (r0, r1) in enumerate(((0, 5), (1, 4), (2, 3))):
            d.rectangle([(x + col) * ss, (y + r0) * ss, (x + col + 1) * ss - 1, (y + r1) * ss - 1], fill=A)


# ── ICO ──

def png_bytes(im: Image.Image) -> bytes:
    b = io.BytesIO()
    im.save(b, "PNG", optimize=True)
    return b.getvalue()


def ico(imgs: dict[int, Image.Image]) -> bytes:
    entries, blobs, off = [], [], 6 + 16 * len(imgs)
    for s in sorted(imgs):
        blob = png_bytes(imgs[s])
        entries.append(struct.pack("<BBBBHHII", s if s < 256 else 0, s if s < 256 else 0,
                                   0, 0, 1, 32, len(blob), off))
        blobs.append(blob)
        off += len(blob)
    return struct.pack("<HHH", 0, 1, len(imgs)) + b"".join(entries) + b"".join(blobs)


def build(spec: Spec) -> dict[int, Image.Image]:
    return {s: (render16(spec) if s == 16 else render_large(s, spec)) for s in SIZES}


def read_ico(path: Path) -> dict[int, Image.Image]:
    """ICO 안의 PNG 를 크기별로 꺼낸다(이 생성기가 만든 꼴만 읽는다)."""
    data = path.read_bytes()
    _, _, n = struct.unpack_from("<HHH", data, 0)
    out = {}
    for i in range(n):
        w, _, _, _, _, _, ln, off = struct.unpack_from("<BBBBHHII", data, 6 + 16 * i)
        out[w or 256] = Image.open(io.BytesIO(data[off:off + ln])).convert("RGBA")
    return out


# ── PNG (플랫폼 아이콘) ──

def render_square(size: int, spec: Spec) -> Image.Image:
    """바탕을 채운 정사각 아이콘. ICO 의 한 장과 같은 규칙으로 그 크기에서 다시 그린다."""
    return render16(spec) if size == 16 else render_large(size, spec)


# 안드로이드 적응형 아이콘: 108dp 캔버스 중 가운데 72dp 가 보이고 마스크(원·둥근 사각)는
# 기기가 정한다. 어떤 마스크에서도 남는 것은 지름 66dp 원이라 그림은 그 안에 넣는다.
ADAPT_DP = 108
ADAPT_SAFE_R_DP = 32          # 66dp 원보다 1dp 안쪽 — 면적 평균으로 번지는 가장자리 몫


def _foreground_fit(px_size: int, spec: Spec) -> int:
    """전경 캔버스(px)에 넣을 타일 크기. 그림 상자의 대각 절반이 안전 원 안에 드는 가장 큰 것."""
    r = ADAPT_SAFE_R_DP * px_size / ADAPT_DP
    t = int(px_size * 0.75)
    while t > 8:
        bx = render_large(t, spec, bg=False).getchannel("A").getbbox()
        w, h = bx[2] - bx[0], bx[3] - bx[1]
        if ((w / 2) ** 2 + (h / 2) ** 2) ** 0.5 <= r:
            return t
        t -= 1
    return t


def _place_center(tile: Image.Image, px_size: int) -> Image.Image:
    """타일의 그림(알파 상자)을 정수 픽셀 단위로 캔버스 가운데에 옮긴다."""
    crop = tile.crop(tile.getchannel("A").getbbox())
    out = Image.new("RGBA", (px_size, px_size), (0, 0, 0, 0))
    out.alpha_composite(crop, ((px_size - crop.width) // 2, (px_size - crop.height) // 2))
    return out


def render_foreground(px_size: int, spec: Spec) -> Image.Image:
    """적응형 아이콘 전경: 투명 바탕에 JS + 표식. 바탕색(#0A0A0A)은 따로 깔린다.
    정사각 아이콘은 표식 띠 때문에 그림이 아래로 치우쳐 있으므로 그림 상자를 가운데로 옮긴다."""
    t = _foreground_fit(px_size, spec)
    return _place_center(render_large(t, spec, bg=False), px_size)


def render_monochrome(px_size: int, spec: Spec) -> Image.Image:
    """API 33+ 테마 아이콘. 알파만 쓰이므로 J 둘레를 파내 S 와 갈라 둔다."""
    t = _foreground_fit(px_size, spec)
    return _place_center(render_large(t, spec, bg=False, mono=(255, 255, 255, 255)), px_size)


# TV 배너: 심볼(JS) 오른쪽에 JSINI 워드마크, 그 아래 강조색 표식 한 줄.
# 워드마크 글리프는 캡 높이 30 · 획 6(옛 docs/brand/generate.py 와 같다). 마크(높이 60 · 획 12)와
# 획 비율이 같도록 마크 좌표 그대로(= 마크의 절반 높이) 쓰고 마크 세로 가운데에 맞춘다.
WORD_GLYPHS = {
    "J": ([(16, 6), (22, 0), (22, 30), (0, 30), (0, 24), (16, 24)], 22),
    "S": ([(0, 0), (22, 0), (22, 6), (6, 6), (6, 12), (22, 12), (22, 30),
           (0, 30), (0, 24), (16, 24), (16, 18), (0, 18)], 22),
    "I": ([(0, 0), (6, 0), (6, 30), (0, 30)], 6),
    "N": ([(0, 30), (0, 0), (6, 0), (18, 20), (18, 0), (24, 0), (24, 30),
           (18, 30), (6, 10), (6, 30)], 24),
}
WORD = "JSINI"
WORD_TRACK = 10
LOCKUP_GAP = 24               # 심볼과 워드마크 사이(마크 좌표)


def render_banner(width: int, height: int, spec: Spec, lockup_w: float = 0.64) -> Image.Image:
    """lockup_w: 배너 폭 중 심볼+워드마크가 차지하는 비율."""
    ss = 16
    word_w = sum(WORD_GLYPHS[g][1] for g in WORD) + WORD_TRACK * (len(WORD) - 1)    # 120
    lock_u = 84 + LOCKUP_GAP + word_w                                                # 228
    u = width * lockup_w / lock_u                     # 마크 좌표 1 = u px
    # 표식 줄은 정사각 아이콘(글자 높이 40.4 에 삼각형 16 · 막대 5 · 간격 9)의 비율을
    # 3/4 로 줄여 쓴다. 배너는 가로로 길어 그대로 두면 표식이 워드마크보다 무거워 보인다.
    mh = 60 * u
    k = mh / 40.4
    tri_h = max(5, round(16 * k * 0.75))
    th = max(2, round(5 * k * 0.75))
    if (tri_h - th) % 2:
        tri_h += 1
    tri_w = max(4, round(tri_h * 0.87))
    gap_mark = round(9 * k)
    gap_bar = max(1, round(5 * k * 0.75))
    total_h = mh + gap_mark + tri_h
    ox = round((width - lock_u * u) / 2)
    oy = round((height - total_h) / 2)

    im = Image.new("RGBA", (width * ss, height * ss), BG)
    d = ImageDraw.Draw(im)

    def poly(pts, x0, y0, fill):
        d.polygon([(round(x0 + x * u) * ss, round(y0 + y * u) * ss) for x, y in pts], fill=fill)

    poly(S_PTS, ox, oy, CS)
    poly(J_PTS, ox, oy, CJ)
    x = ox + (84 + LOCKUP_GAP) * u
    for g in WORD:
        pts, gw = WORD_GLYPHS[g]
        poly(pts, x, oy + 15 * u, CJ)
        x += (gw + WORD_TRACK) * u

    if spec.marker in ("play", "playbar"):
        A = spec.accent
        x0, x1 = ox, round(ox + lock_u * u)
        ty = round(oy + mh + gap_mark)
        d.polygon([(x0 * ss, ty * ss), ((x0 + tri_w) * ss, (ty + tri_h / 2) * ss),
                   (x0 * ss, (ty + tri_h) * ss)], fill=A)
        if spec.marker == "playbar":
            by = ty + (tri_h - th) // 2
            d.rectangle([(x0 + tri_w + gap_bar) * ss, by * ss, x1 * ss, (by + th) * ss], fill=A)
    return im.resize((width, height), Image.BOX)


ANDROID_DENSITIES = {"mdpi": 1, "hdpi": 1.5, "xhdpi": 2, "xxhdpi": 3, "xxxhdpi": 4}


def write_png(im: Image.Image, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png_bytes(im))
    print(f"  {path} ({im.width}×{im.height})")


def write_android(res: Path, spec: Spec) -> None:
    """res/ 아래에 런처 아이콘(48dp) · 적응형 전경·테마(108dp) · TV 배너(320×180 xhdpi)를 쓴다.
    XML(mipmap-anydpi-v26/ic_launcher.xml · values/ic_launcher_background.xml)은 쓰지 않는다."""
    for dpi, k in ANDROID_DENSITIES.items():
        d = res / f"mipmap-{dpi}"
        write_png(render_square(int(48 * k), spec), d / "ic_launcher.png")
        write_png(render_foreground(int(ADAPT_DP * k), spec), d / "ic_launcher_foreground.png")
        write_png(render_monochrome(int(ADAPT_DP * k), spec), d / "ic_launcher_monochrome.png")
    write_png(render_banner(320, 180, spec), res / "drawable-xhdpi" / "tv_banner.png")


def _size_path(v: str) -> tuple[int, int, Path]:
    """'256=out.png' 또는 '320x180=out.png'."""
    size, _, path = v.partition("=")
    if not path:
        raise argparse.ArgumentTypeError(f"크기=경로 꼴이어야 한다: {v}")
    w, _, h = size.lower().partition("x")
    return int(w), int(h or w), Path(path)


# ── 확인용 그림 ──

def zoom(im: Image.Image, k: int) -> Image.Image:
    return im.resize((im.width * k, im.height * k), Image.NEAREST)


def on(bg, im: Image.Image, pad=8) -> Image.Image:
    c = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2), bg)
    c.alpha_composite(im, (pad, pad))
    return c


def sheet(rows: list[dict[int, Image.Image]]) -> Image.Image:
    """한 줄에 한 아이콘: 실제 크기 6장(밝은·어두운 바탕) + 16·32 확대본."""
    tiles = []
    for imgs in rows:
        parts = []
        for bg in ((255, 255, 255, 255), (32, 33, 36, 255)):
            for s in SIZES:
                parts.append(on(bg, imgs[s]))
        parts.append(on((255, 255, 255, 255), zoom(imgs[16], 16)))
        parts.append(on((255, 255, 255, 255), zoom(imgs[32], 8)))
        tiles.append(parts)
    W = max(sum(p.width for p in r) for r in tiles)
    H = sum(max(p.height for p in r) for r in tiles)
    out = Image.new("RGBA", (W, H), (200, 200, 200, 255))
    y = 0
    for r in tiles:
        x = 0
        hh = max(p.height for p in r)
        for p in r:
            out.alpha_composite(p, (x, y + (hh - p.height) // 2))
            x += p.width
        y += hh
    return out


def main() -> int:
    import sys
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    here = Path(__file__).resolve().parent
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out", help="ICO 경로. PNG 출력만 줄 때 생략하면 ICO 는 굽지 않는다")
    ap.add_argument("--scale", type=float, default=1.0, help="기준 대비 JS 크기 (파생 0.80~0.90)")
    ap.add_argument("--accent", default="#c2ad86", help="강조색 #RRGGBB")
    ap.add_argument("--marker", default="none", choices=MARKERS)
    ap.add_argument("--side", default="bottom", help="bottom|top|left|right, corner·dot 은 tl|tr|bl|br 도")
    ap.add_argument("--shift", type=float, default=None, help="마크를 표식 반대쪽으로 미는 양(타일 100 기준)")
    ap.add_argument("--letter", default="P", help="--marker letter 의 글자 1자")
    ap.add_argument("--preview", help="확인용 PNG 를 이 경로 접두로 뽑는다(예: preview/x)")
    ap.add_argument("--compare", nargs="*", help="나란히 놓을 다른 ICO (비교 이미지에 위 줄로 들어간다)")
    ap.add_argument("--verify", help="이 ICO 와 크기별 픽셀이 같은지 검사한다")
    ap.add_argument("--png", action="append", type=_size_path, default=[], metavar="N=경로",
                    help="바탕을 채운 정사각 PNG (여러 번 줄 수 있다)")
    ap.add_argument("--foreground", action="append", type=_size_path, default=[], metavar="N=경로",
                    help="안드로이드 적응형 전경 PNG (투명, 108dp 캔버스가 N px)")
    ap.add_argument("--monochrome", action="append", type=_size_path, default=[], metavar="N=경로",
                    help="안드로이드 테마 아이콘 PNG (1색, 108dp 캔버스가 N px)")
    ap.add_argument("--banner", action="append", type=_size_path, default=[], metavar="WxH=경로",
                    help="TV 배너 PNG (심볼 + JSINI + 표식)")
    ap.add_argument("--android", metavar="RES", help="안드로이드 res/ 에 런처·전경·테마·배너를 모두 쓴다")
    a = ap.parse_args()

    spec = Spec(a.scale, a.accent, a.marker, a.side, a.shift, a.letter)
    imgs = build(spec)
    png_out = bool(a.png or a.foreground or a.monochrome or a.banner or a.android)
    if a.out is None and not png_out:
        a.out = str(here / "favicon.rebuilt.ico")
    if a.verify and a.out is None:
        ap.error("--verify 는 --out 과 함께 준다")
    if a.out:
        out = Path(a.out)
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_bytes(ico(imgs))
        print(f"만들었다: {out} ({out.stat().st_size:,} 바이트, {len(SIZES)}장)")
    if png_out:
        print("PNG:")
    for w, _, path in a.png:
        write_png(render_square(w, spec), path)
    for w, _, path in a.foreground:
        write_png(render_foreground(w, spec), path)
    for w, _, path in a.monochrome:
        write_png(render_monochrome(w, spec), path)
    for w, h, path in a.banner:
        write_png(render_banner(w, h, spec), path)
    if a.android:
        write_android(Path(a.android), spec)

    if a.verify:
        ref = read_ico(Path(a.verify))
        ok = True
        for s in SIZES:
            same = s in ref and ref[s].tobytes() == imgs[s].tobytes()
            ok &= same
            print(f"  {s:>3}px {'같다' if same else '다르다'}")
        same_bytes = Path(a.verify).read_bytes() == out.read_bytes()
        print(f"  파일 바이트: {'같다' if same_bytes else '다르다(PNG 압축 차이일 수 있다)'}")
        if not ok:
            return 1

    if a.preview:
        p = Path(a.preview)
        p.parent.mkdir(parents=True, exist_ok=True)
        imgs[256].save(f"{p}_256.png")
        zoom(imgs[16], 16).save(f"{p}_16_x16.png")
        zoom(imgs[32], 8).save(f"{p}_32_x8.png")
        rows = [read_ico(Path(c)) for c in (a.compare or [])] + [imgs]
        sheet(rows).save(f"{p}_compare.png")
        print(f"확인용: {p}_256.png · _16_x16.png · _32_x8.png · _compare.png")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
