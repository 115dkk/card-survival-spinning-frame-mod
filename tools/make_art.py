"""카드 그림을 상태별로 그린다.

    python tools/make_art.py

원작 그림을 쓰지 않고 붓 자국을 겹쳐 직접 그린다. 결과는 src/SpinningFrame/Images/에 저장된다.
원작의 시설 그림은 가로 330픽셀쯤이고 배경이 투명하다. 여기서는 그 두 배로 만든다.
numpy와 pillow가 필요하다.
"""
import math
import pathlib

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = pathlib.Path(__file__).parent.parent / "src/SpinningFrame/Images"
S = 2                       # 그릴 때만 두 배로 키워 가장자리를 다듬는다
WOOD, DARK = (122, 92, 52), (86, 70, 44)
CORD, CLOTH = (176, 124, 66), (226, 219, 190)
SAND = (205, 192, 146)
WATER = (104, 146, 152)


def shade(color, k):
    return tuple(int(max(0, min(255, c * k))) for c in color)


class Canvas:
    def __init__(self, w, h, seed):
        self.w, self.h = w, h
        self.im = Image.new("RGBA", (w * S, h * S))
        self.d = ImageDraw.Draw(self.im)
        self.rng = np.random.default_rng(seed)

    def line(self, pts, color, width):
        pts = [(x * S, y * S) for x, y in pts]
        w = max(1, int(width * S))
        self.d.line(pts, fill=color, width=w, joint="curve")
        for x, y in (pts[0], pts[-1]):
            self.d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=color)

    def poly(self, pts, color):
        self.d.polygon([(x * S, y * S) for x, y in pts], fill=color)

    def stick(self, a, b, width, color=WOOD, wobble=1.0):
        """손으로 다듬은 막대기. 위쪽은 밝고 아래쪽은 어둡게 여러 번 덧칠한다."""
        a, b = np.array(a, float), np.array(b, float)
        length = np.linalg.norm(b - a)
        u = (b - a) / length
        n = np.array([-u[1], u[0]])
        if n[1] > 0 or (abs(n[1]) < .2 and n[0] > 0):
            n = -n              # n은 빛이 오는 왼쪽 위를 향한다
        m = max(5, int(length / 26))
        t = np.linspace(0, 1, m)
        bend = np.cumsum(self.rng.normal(0, .9 * wobble, m))
        bend -= np.linspace(bend[0], bend[-1], m)
        thick = width * (1 + self.rng.normal(0, .05, m))
        mid = a + np.outer(t * length, u) + np.outer(bend, n)
        edge = [mid + n * thick[:, None] * .5, mid - n * thick[:, None] * .5]
        self.poly([*map(tuple, edge[0]), *map(tuple, edge[1][::-1])], shade(color, .55))
        for k in np.linspace(-.40, .42, max(5, int(width / 3))):
            tone = .72 + .55 * (k + .42) + self.rng.normal(0, .05)
            self.line([tuple(p) for p in mid + n * (thick * k)[:, None]], shade(color, tone), width / 6)
        for _ in range(int(length / 14)):       # 나뭇결
            i = self.rng.uniform(.03, .9)
            j = min(.98, i + self.rng.uniform(.03, .12))
            k = self.rng.uniform(-.36, .36) * width
            p, q = (a + u * length * v + n * (k + np.interp(v, t, bend)) for v in (i, j))
            self.line([tuple(p), tuple(q)], shade(color, self.rng.choice([.6, .7, 1.2, 1.3])), width / 11 + .5)

    def lashing(self, x, y, size, color=CORD):
        """기둥이 만나는 곳을 묶은 끈."""
        for i in range(4):
            o = (i - 1.5) * size * .17
            self.line([(x - size * .5 + o, y - size * .5 - o), (x + size * .5 + o, y + size * .5 - o)], shade(color, .62 + .13 * i), size * .12)
        for i in range(4):
            o = (i - 1.5) * size * .17
            self.line([(x + size * .5 + o, y - size * .5 + o), (x - size * .5 + o, y + size * .5 + o)], shade(color, .75 + .13 * i), size * .12)

    def ring(self, cx, cy, rx, ry, width, color, a0=0, a1=360, light=True):
        steps = max(24, int(abs(a1 - a0) / 5))
        for k in np.linspace(-.5, .5, max(5, int(width / 2.5))):
            for i in range(steps):
                p, q = (math.radians(a0 + (a1 - a0) * j / steps) for j in (i, i + 1.3))
                tone = .82 + (.28 * math.sin(-p - .6) if light else 0) - .30 * abs(k) + self.rng.normal(0, .045)
                r = width * k
                self.line([(cx + math.cos(v) * (rx + r), cy + math.sin(v) * (ry + r * ry / rx)) for v in (p, q)], shade(color, tone), width / 5)
        for r, tone in ((width / 2, .45), (-width / 2, .42)):
            pts = [(cx + math.cos(v) * (rx + r), cy + math.sin(v) * (ry + r * ry / rx)) for v in np.radians(np.linspace(a0, a1, 80))]
            self.line(pts, shade(color, tone), 1.8)

    def spindle(self, x, top, bottom):
        self.stick((x, top - 24), (x + 1, bottom + 42), 8, DARK, .3)

    def wind(self, x, top, bottom, r0, r1, color=CORD):
        """가락에 감긴 실. 위가 굵다."""
        for y in np.arange(top, bottom, 2.3):
            t = (y - top) / (bottom - top)
            r = (r0 + (r1 - r0) * t) * min(1, .72 + t * 4) + self.rng.normal(0, .7)
            for a, b, tone in ((-1, -.45, .92), (-.5, .15, 1.18), (.1, .6, .92), (.55, 1, .64)):
                self.line([(x + r * a, y - 3 * a), (x + r * b, y - 3 * b)], shade(color, tone + self.rng.normal(0, .07)), 2.5)

    def finish(self, name, shadow):
        im = self.im
        soft = im.filter(ImageFilter.ModeFilter(5))      # 선을 뭉개 붓질처럼 보이게 한다
        im = Image.blend(im, soft, .55).resize((self.w, self.h), Image.LANCZOS)
        base = Image.new("RGBA", im.size)
        d = ImageDraw.Draw(base)
        for a, b, w in shadow:      # 바닥 그림자도 원작처럼 넓은 붓으로 여러 번 긋는다
            for _ in range(5):
                j = self.rng.normal(0, w * .14, 4)
                d.line([(a[0] + j[0], a[1] + j[1]), (b[0] + j[2], b[1] + j[3])], fill=shade(SAND, self.rng.uniform(.95, 1.06)) + (255,), width=int(w * .75))
        color = Image.new("RGBA", im.size, SAND + (255,))      # 흐릴 때 투명한 검정이 섞이지 않게 색은 따로 채운다
        color.alpha_composite(base)
        color.putalpha(base.getchannel("A").filter(ImageFilter.GaussianBlur(1.5)))
        base = color
        base.alpha_composite(im)
        OUT.mkdir(parents=True, exist_ok=True)
        base.save(OUT / f"{name}.png", optimize=True)
        print(name, base.size)


def curve(a, m, b, n=14):
    """a에서 m 쪽으로 처졌다가 b로 가는 곡선."""
    return [tuple((1 - t) ** 2 * p + 2 * t * (1 - t) * q + t * t * v for p, q, v in zip(a, m, b)) for t in np.linspace(0, 1, n)]


def spokes(c, cx, cy, r, n, width, color, start=0):
    for i in range(n):
        a = math.radians(start + 180 * i / n)
        dx, dy = math.cos(a) * r, math.sin(a) * r
        c.stick((cx - dx, cy - dy), (cx + dx, cy + dy), width, color, .4)


def fluff(c, x, y, w, h, n):
    """아직 꼬지 않은 섬유 뭉치."""
    for _ in range(n):
        px, py, a = x + c.rng.normal(0, w), y + c.rng.normal(0, h), c.rng.uniform(-.6, .6)
        c.line([(px, py), (px + 16, py - 9 * a - 5), (px + 34, py + 16 * a)], shade((206, 184, 128), c.rng.uniform(.68, 1.15)), 2.6)


def spinning_frame(name, state):
    """state: empty(빈 틀), few(섬유가 모자람), yarn(실을 뽑는 중), cloth(천을 짜는 중)"""
    c = Canvas(676, 700, 11)
    left, right, top, mid, low = 252, 636, 92, 350, 610
    c.stick((left + 34, top - 20), (left + 58, low - 20), 17, shade(WOOD, .72))       # 뒤쪽 기둥
    c.stick((right - 34, top - 20), (right - 58, low - 20), 17, shade(WOOD, .72))
    # 짜는 중인 천: 가로대에서 내려온 날실과 아래에 감긴 천
    if state == "cloth":
        for x in np.arange(left + 62, right - 58, 5.2):
            c.line([(x + c.rng.normal(0, 1.2), mid), (x, mid + 96)], shade(CLOTH, c.rng.uniform(.72, 1.03)), 2.4)
        for y in np.arange(mid + 92, low - 26, 3.2):
            for x in np.arange(left + 56, right - 56, 17):
                c.line([(x, y + c.rng.normal(0, .8)), (x + 19, y + c.rng.normal(0, .8))], shade(CLOTH, c.rng.uniform(.86, 1.06)), 3.6)
    c.stick((left + 24, mid + 94), (right - 24, mid + 92), 13, DARK, .5)
    # 바퀴의 줄이 가락을 돌린다
    for dy in (0, 7):
        if state in ("yarn", "cloth"):
            c.line([(176 + dy, 236), (right - 40, 150 + dy)], shade(CORD, .8 + dy * .05), 4)
        elif state == "few":        # 가락이 비어 줄이 팽팽하지 않다
            c.line(curve((176 + dy, 236), (330, 258 + dy * 2), (right - 40, 150 + dy)), shade(CORD, .8 + dy * .05), 4)
    xs = np.linspace(left + 62, right - 62, 5)
    c.stick((left - 6, 150), (right + 6, 147), 15, shade(WOOD, .85), .5)      # 가락을 거는 가로대
    for i, x in enumerate(xs):
        c.spindle(x, 172, 306)
        if state == "few" and i in (1, 3):      # 두 가락에만, 그것도 엉성하게 감겼다
            c.wind(x, 206 + i * 9, 262 + i * 7, 13, 8)
            c.line(curve((x + 4, 262 + i * 7), (x + 26, 322), (x - 14 + i * 9, 398)), shade(CORD, .95), 2.8)
            c.line(curve((x - 5, 250), (x - 30, 300), (x - 20, 338)), shade(CORD, 1.15), 2.2)
        elif state in ("yarn", "cloth"):
            c.wind(x, 172, 306, 26, 13)
        c.stick((x - 27, 158), (x + 27, 154), 13, DARK, .3)
    c.stick((left - 34, top), (right + 34, top - 4), 25)
    c.stick((left - 30, mid), (right + 34, mid + 3), 25)
    c.stick((left - 40, low), (right + 36, low + 3), 27)
    c.stick((left, top - 48), (left - 12, low + 66), 29)
    c.stick((right, top - 48), (right + 10, low + 66), 29)
    for x in (left - 4, right + 3):
        for y in (top, mid, low):
            c.lashing(x, y, 34)
    # 손잡이가 달린 큰 바퀴
    cx, cy, r = 172, 372, 150
    c.stick((60, low + 48), (cx, cy), 23, shade(WOOD, .85))
    c.stick((left + 26, low + 48), (cx, cy), 23, shade(WOOD, .85))
    spokes(c, cx, cy, r, 4, 15, WOOD, 14)
    c.ring(cx, cy, r, r, 25, WOOD)
    c.ring(cx, cy, 24, 24, 20, DARK)
    c.stick((cx, cy), (cx - 72, cy + 44), 17, DARK, .4)
    c.stick((cx - 72, cy + 58), (cx - 74, cy + 2), 15, shade(WOOD, 1.15), .3)
    if state == "few":
        fluff(c, 400, 640, 34, 6, 46)
    elif state in ("yarn", "cloth"):
        fluff(c, 430, 640, 78, 11, 190)
    c.finish(name, [((40, 662), (300, 668), 24), ((230, 676), (660, 680), 24), ((250, 640), (640, 646), 12)])


def animal_drive(name, feed):
    c = Canvas(676, 600, 23)
    cx = 330
    # 가축이 도는 길
    for _ in range(420):
        a, k = c.rng.uniform(0, 2 * math.pi), c.rng.normal(0, .045)
        p = [(cx + math.cos(v) * 286 * (1 + k), 474 + math.sin(v) * 92 * (1 + k)) for v in (a, a + .05, a + .1)]
        c.line(p, shade((178, 158, 112), c.rng.uniform(.85, 1.12)), 6)
    # 뒤쪽 받침과 기둥
    c.stick((cx - 118, 500), (cx - 6, 408), 23, shade(WOOD, .8))
    c.stick((cx + 118, 500), (cx + 6, 408), 23, shade(WOOD, .8))
    # 톱니가 달린 위쪽 바퀴
    for i in range(20):
        a = math.radians(i * 18)
        x, y = cx + math.cos(a) * 158, 128 + math.sin(a) * 44
        if math.sin(a) < 0:
            c.stick((x, y - 4), (x, y - 40), 11, DARK, .2)
    c.stick((cx, 58), (cx + 2, 520), 42, WOOD, .8)
    spokes(c, cx, 128, 4, 1, 4, WOOD)
    for a in (20, 80, 140):
        dx, dy = math.cos(math.radians(a)) * 150, math.sin(math.radians(a)) * 42
        c.stick((cx - dx, 128 - dy), (cx + dx, 128 + dy), 15, shade(WOOD, .9), .3)
    c.ring(cx, 128, 158, 44, 25, WOOD)
    for i in range(20):
        a = math.radians(i * 18)
        x, y = cx + math.cos(a) * 158, 128 + math.sin(a) * 44
        if math.sin(a) >= 0:
            c.stick((x, y + 4), (x, y - 34), 12, DARK, .2)
    c.stick((cx, 40), (cx, 122), 36, shade(WOOD, 1.05), .4)
    # 가축을 매는 긴 채
    c.stick((cx - 30, 292), (628, 372), 27)
    c.lashing(cx + 4, 300, 48)
    c.stick((cx + 4, 214), (cx + 170, 326), 13, DARK, .5)
    c.lashing(cx + 168, 326, 24)
    # 멍에와 끈
    for x in (590, 622):
        c.line([(x, 366), (x - 8, 402), (x - 4, 438)], shade(CORD, .78), 6)
        c.line([(x + 2, 366), (x - 6, 402), (x - 2, 438)], shade(CORD, 1.1), 2.5)
    c.ring(604, 456, 33, 22, 11, CORD)
    # 여물통
    x0, x1, y0 = 34, 214, 478
    for x in np.arange(x0 + 12, x1 - 8, 5):
        for _ in range(3 if feed else 0):
            y = y0 + c.rng.uniform(-4, 14)
            a = c.rng.uniform(-2.5, -.6)
            c.line([(x, y), (x + math.cos(a) * 24, y + math.sin(a) * 24)], shade((132, 140, 54), c.rng.uniform(.65, 1.25)), 3)
    for i, y in enumerate((y0 + 12, y0 + 32, y0 + 52)):
        c.stick((x0 + i * 5, y), (x1 - i * 5, y + 2), 22, DARK, .4)
    c.stick((x0 + 6, y0 - 8), (x0 + 24, y0 + 82), 17, WOOD, .5)
    c.stick((x1 - 6, y0 - 8), (x1 - 24, y0 + 82), 17, WOOD, .5)
    c.finish(name, [((50, 558), (220, 562), 20), ((210, 522), (460, 526), 22)])


def water_drive(name, running):
    c = Canvas(676, 700, 37)
    cx, cy, r = 372, 402, 196
    # 뒤쪽 받침
    c.stick((cx - 116, 650), (cx - 6, cy - 18), 22, shade(WOOD, .7))
    c.stick((cx + 152, 650), (cx + 12, cy - 18), 22, shade(WOOD, .7))
    spokes(c, cx + 14, cy - 10, r, 6, 11, shade(DARK, .9), 8)
    c.ring(cx + 14, cy - 10, r, r, 17, shade(DARK, .95))
    # 물받이 판
    for i in range(16):
        a = math.radians(i * 22.5 + 6)
        u, v = np.array([math.cos(a), math.sin(a)]), np.array([-math.sin(a), math.cos(a)])
        p = np.array([cx + 5, cy - 4])
        c.stick(tuple(p + u * (r - 20)), tuple(p + u * (r + 34) - v * 12), 27, shade(WOOD, .92), .2)
    spokes(c, cx, cy, r - 4, 6, 15, WOOD, 8)
    c.ring(cx, cy, r, r, 24, WOOD)
    c.ring(cx, cy, 25, 25, 22, DARK)
    # 물길에서 떨어지는 물
    for i in range(46 if running else 0):
        x = 330 + c.rng.normal(0, 13)
        y = c.rng.uniform(132, 176)
        k = c.rng.uniform(.8, 1.45)
        c.line([(x - 26, 122 + c.rng.uniform(-4, 6)), (x, y), (x + 5 + c.rng.uniform(0, 8), y + c.rng.uniform(26, 96))], shade(WATER, k), 7)
    # 집수지에서 오는 물길
    c.stick((22, 74), (322, 100), 20, shade(WOOD, .75), .5)
    for i in range(26 if running else 0):
        x = c.rng.uniform(26, 250)
        y = 88 + (x - 22) * .087 + c.rng.uniform(-5, 7)
        c.line([(x, y), (x + c.rng.uniform(26, 66), y + 4)], shade(WATER, c.rng.uniform(.75, 1.3)), 7)
    c.stick((16, 112), (318, 138), 27, WOOD, .5)
    c.stick((74, 78), (58, 660), 21, WOOD)
    c.stick((212, 92), (188, 650), 21, WOOD)
    c.stick((44, 330), (212, 520), 13, DARK, .5)
    c.lashing(72, 116, 32)
    c.lashing(209, 128, 32)
    # 앞쪽 받침과 축
    c.stick((cx - 142, 668), (cx, cy), 25)
    c.stick((cx + 142, 668), (cx, cy), 25)
    c.stick((cx - 122, 624), (cx + 122, 624), 19)
    c.lashing(cx - 112, 622, 28)
    c.lashing(cx + 112, 622, 28)
    c.ring(cx, cy, 12, 12, 18, shade(WOOD, 1.1))
    for i in range(70 if running else 0):         # 아래로 튀어 흐르는 물
        x = cx + c.rng.normal(30, 120)
        y = 664 + c.rng.uniform(-10, 16)
        c.line([(x, y), (x + c.rng.uniform(14, 60), y + c.rng.uniform(-2, 3))], shade(WATER, c.rng.uniform(.75, 1.4)), 6)
    c.finish(name, [((46, 668), (210, 664), 20), ((210, 682), (610, 684), 24)])


def fiber_crusher(name, loaded):
    c = Canvas(676, 560, 41)
    # 다리
    for x, dx in ((150, -34), (548, 34)):
        c.stick((x + 14, 330), (x + 14 + dx * .4, 486), 21, shade(WOOD, .72))
        c.stick((x, 340), (x + dx, 524), 26)
    # 아래 틀: 홈이 나란히 파인 받침
    for i, k in enumerate((.72, .85, 1.0)):
        c.stick((86, 296 + i * 24), (616, 290 + i * 24), 25, shade(WOOD, k))
    c.stick((92, 368), (610, 362), 17, DARK, .4)
    # 틀 사이에 끼운 뱀풀과 삐져나온 섬유
    for i in range(150 if loaded else 0):
        x, a = c.rng.uniform(236, 442), c.rng.normal(0, .5)
        g = i < 95
        length = c.rng.uniform(46, 116) if g else c.rng.uniform(50, 150)
        y = 286 + c.rng.uniform(-8, 10)
        side = 1 if i % 2 else -1
        end = (x + math.sin(a) * length * .7, y + side * length * (.8 if side > 0 else .5))
        mid = ((x + end[0]) / 2 + c.rng.normal(0, 8), (y + end[1]) / 2 - 8)
        c.line([(x, y), mid, end], shade((92, 128, 56) if g else (206, 184, 128), c.rng.uniform(.7, 1.2)), 5 if g else 2.6)
    # 내리찧는 위쪽 날. 왼쪽 끝을 축으로 들어 올린 모습
    c.stick((104, 262), (596, 128), 34, shade(WOOD, 1.02))
    c.stick((150, 284), (520, 186), 15, DARK, .4)
    c.stick((560, 150), (648, 92), 23, shade(WOOD, 1.12), .4)
    c.stick((100, 208), (92, 352), 27, WOOD, .5)
    c.lashing(104, 262, 38)
    c.lashing(558, 142, 30)
    c.lashing(150, 336, 30)
    c.lashing(548, 332, 30)
    # 바닥에 떨어진 섬유 뭉치
    if loaded:
        fluff(c, 340, 500, 52, 9, 120)
    c.finish(name, [((96, 526), (300, 530), 18), ((520, 526), (610, 528), 18)] + ([((250, 514), (450, 516), 22)] if loaded else []))


if __name__ == "__main__":
    for state in ("empty", "few", "yarn", "cloth"):
        spinning_frame("SpinningFrame_" + state, state)
    fiber_crusher("FiberCrusher_empty", False)
    fiber_crusher("FiberCrusher_loaded", True)
    animal_drive("AnimalDrive_empty", False)
    animal_drive("AnimalDrive_feed", True)
    water_drive("WaterDrive_stopped", False)
    water_drive("WaterDrive_running", True)
