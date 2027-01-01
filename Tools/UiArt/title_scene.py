"""用代码画标题画面 D 版的全部图层：夜海、日轮、乾坤圈、混天绫、海浪和按钮（需要 Python 和 Pillow）。

用法：python Tools/UiArt/title_scene.py [标题]
不写标题时用「封神」。除了标题字的字体，不用任何现有图片。会覆盖 Assets/Sprite/UI 里的 Title_Ink_*.png。
"""
import math
import random
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
FONT = ROOT / "Assets/Fonts/MaShanZheng-Regular.ttf"
OUT = ROOT / "Assets/Sprite/UI"
SS = 2  # 先画两倍大再缩小，边缘才平滑

GOLD, CREAM = (231, 190, 112), (250, 234, 196)
RING_R, RING_W = 330, 17  # 乾坤圈的半径、粗细的一半


def mix(a, b, t):
    t = min(1.0, max(0.0, t))
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def ramp(stops, t):
    """stops 是 [(位置, 颜色), ...]，取 t 处的颜色。"""
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        if t <= t1:
            return mix(c0, c1, (t - t0) / (t1 - t0))
    return stops[-1][1]


class Layer:
    """坐标一律按成品像素写，内部放大 SS 倍。"""

    def __init__(self, w, h, color=(0, 0, 0, 0)):
        self.size = (w, h)
        self.im = Image.new("RGBA", (w * SS, h * SS), color)
        self.draw = ImageDraw.Draw(self.im)

    def circle(self, x, y, r, fill):
        self.draw.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS], fill=fill)

    def poly(self, pts, fill):
        self.draw.polygon([(x * SS, y * SS) for x, y in pts], fill=fill)

    def line(self, pts, fill, width):
        self.draw.line([(x * SS, y * SS) for x, y in pts], fill=fill, width=round(width * SS), joint="curve")
        for x, y in (pts[0], pts[-1]):
            self.circle(x, y, width / 2, fill)

    def vertical_gradient(self, stops):
        column = Image.new("RGB", (1, self.im.height))
        for y in range(self.im.height):
            column.putpixel((0, y), ramp(stops, y / (self.im.height - 1)))
        self.paste(column.resize(self.im.size))

    def paste(self, image):
        self.im.paste(image)
        self.draw = ImageDraw.Draw(self.im)

    def add(self, image):
        self.im.alpha_composite(image)

    def glow(self, x, y, r, color, strength):
        """从圆心往外变淡的光。"""
        k = 8  # 光很柔，用小图放大即可
        small = Image.new("L", (self.im.width // k, self.im.height // k), 0)
        px = small.load()
        cx, cy, cr = x * SS / k, y * SS / k, r * SS / k
        for j in range(small.height):
            for i in range(small.width):
                d = math.hypot(i - cx, j - cy) / cr
                if d < 1:
                    px[i, j] = round(255 * strength * (1 - d) ** 2)
        light = Image.new("RGBA", self.im.size, color + (0,))
        light.putalpha(small.resize(self.im.size, Image.BICUBIC))
        self.add(light)

    def save(self, name):
        self.im.resize(self.size, Image.LANCZOS).save(OUT / f"Title_Ink_{name}.png", optimize=True)
        return name, self.size


# ---------- 天空、远山 ----------

def hill(layer, cx, base, width, height, colors):
    """江崖：一层套一层的山形，每层描一道金线。"""
    for i, color in enumerate(colors):
        k = 1 - i * 0.17
        pts = []
        for s in range(61):
            t = s / 60 * 2 - 1
            pts.append((cx + t * width * 0.5 * k, base - height * k * math.exp(-(t * 1.75) ** 2) * (1 - t * t) ** 0.25))
        layer.poly(pts + [(cx + width, base + 400), (cx - width, base + 400)] if i == 0 else pts, color)
        layer.line(pts, GOLD if i == 0 else mix(color, GOLD, 0.45), 3 if i == 0 else 1.8)


def sky(_):
    w, h = 1920, 1080
    layer = Layer(w, h)
    layer.vertical_gradient([(0, (8, 24, 38)), (0.45, (17, 62, 78)), (0.8, (52, 124, 126)), (1, (52, 124, 126))])
    rng = random.Random(7)
    for _ in range(150):
        x, y = rng.uniform(0, w), rng.uniform(0, 620) * rng.uniform(0.3, 1)
        layer.circle(x, y, rng.choice([0.9, 1.2, 1.2, 2.0]), mix((17, 62, 78), CREAM, rng.uniform(0.35, 0.95)))
    layer.glow(960, 440, 760, (214, 222, 176), 0.5)
    far = [(24, 78, 92), (32, 94, 106), (42, 110, 118)]
    near = [(16, 58, 74), (24, 74, 89), (34, 92, 103), (47, 112, 118)]
    for cx, width, height in ((330, 460, 330), (1610, 440, 300)):
        hill(layer, cx, 860, width, height, far)
    for cx, width, height in ((110, 560, 500), (1820, 600, 540), (520, 380, 190), (1420, 360, 170)):
        hill(layer, cx, 880, width, height, near)
    layer.im = layer.im.convert("RGB")
    return layer.save("Sky")


# ---------- 祥云 ----------

def spiral(cx, cy, r, turns, start, direction=1):
    pts = []
    for i in range(61):
        t = i / 60
        a = start + direction * t * turns * 2 * math.pi
        pts.append((cx + math.cos(a) * r * (1 - t * 0.86), cy + math.sin(a) * r * (1 - t * 0.86)))
    return pts


def cloud(layer, x, y, s, flip, fill, line):
    """几个圆头拼成的云，拖一条尾巴；先整体画大一圈当描边。"""
    f = -1 if flip else 1
    lobes = [(-96, 4, 38), (-42, -26, 52), (28, -40, 64), (92, -6, 46)]
    tails = [(-300, 30, 110, 12), (-60, 30, 330, 14)]
    for grow, color in ((3.2, line), (0, fill)):
        for lx, ly, r in lobes:
            layer.circle(x + f * lx * s, y + ly * s, r * s + grow, color)
        for x0, ty, x1, r in tails:
            a, b = sorted((x + f * x0 * s, x + f * x1 * s))
            box = [(a - grow) * SS, (y + (ty - r) * s - grow) * SS, (b + grow) * SS, (y + (ty + r) * s + grow) * SS]
            layer.draw.rounded_rectangle(box, radius=(r * s + grow) * SS, fill=color)
        layer.draw.rectangle([(x - 100 * s) * SS, y * SS, (x + 100 * s) * SS, (y + 40 * s) * SS], fill=fill)
    for lx, ly, r in lobes:
        layer.line(spiral(x + f * lx * s, y + ly * s, r * s * 0.72, 1.35, math.pi * (0.9 if f > 0 else 0.1), f), line, 2.6 * s)


def clouds(_):
    layer = Layer(2020, 560)
    back, front = (70, 142, 146, 255), (214, 228, 208, 255)
    for x, y, s, flip, near in ((560, 74, 0.5, False, 0), (1450, 66, 0.52, True, 0),
                                (250, 130, 0.9, True, 1), (1770, 120, 0.95, False, 1), (480, 530, 0.6, False, 1), (1540, 528, 0.6, True, 1)):
        cloud(layer, x, y, s, flip, front if near else back, (196, 146, 72, 255) if near else (160, 196, 180, 255))
    return layer.save("Clouds")


# ---------- 日轮、乾坤圈、混天绫、标题字 ----------

RW, RH, RX, RY = 2020, 900, 1010, 440  # 图的大小，圈心在图里的位置


def on_ring(angle, offset=0.0):
    a = math.radians(angle)
    return RX + math.cos(a) * (RING_R + offset), RY + math.sin(a) * (RING_R + offset)


def smooth(points, steps=26):
    """过所有点的平滑曲线（Catmull-Rom）。"""
    p = [points[0]] + points + [points[-1]]
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        for i in range(steps):
            t = i / steps
            out.append(tuple(0.5 * (2 * q1 + (q2 - q0) * t + (2 * q0 - 5 * q1 + 4 * q2 - q3) * t * t + (3 * q1 - q0 - 3 * q2 + q3) * t ** 3)
                             for q0, q1, q2, q3 in zip(a, b, c, d)))
    return out + [points[-1]]


def ribbon_path():
    """每个点是 (x, y, 半宽, 前后)；前后大于 0 时在圈前面。两端飘出画面，中间绕圈三周。"""
    wrap = []
    for i in range(49):
        t = i / 48
        phase = t * 3 * 2 * math.pi + math.pi * 0.5
        x, y = on_ring(188 + 164 * t, 52 * math.sin(phase))  # 摆幅要大过飘带半宽加圈的半粗，转到前后时才不会切出缺口
        wrap.append((x, y, 31 - 5 * abs(math.sin(phase)), math.cos(phase)))
    left = [(-60, 270, 30, 1), (110, 340, 44, 1), (270, 262, 34, 1), (400, 318, 44, 1), (490, 432, 40, 0.8), (572, 468, 32, 0.4)]
    right = [(1448, 468, 32, 0.4), (1530, 432, 40, 0.8), (1620, 318, 44, 1), (1750, 262, 34, 1), (1910, 340, 44, 1), (2080, 270, 30, 1)]
    return smooth(left + wrap + right, 14)


def ribbon(layer, path, front):
    """沿曲线铺一条条小四边形；绸面随方向明暗起伏，两边滚金线。"""
    edges = []
    for i, (x, y, half, depth) in enumerate(path):
        x0, y0 = path[max(0, i - 1)][:2]
        x1, y1 = path[min(len(path) - 1, i + 1)][:2]
        angle = math.atan2(y1 - y0, x1 - x0)
        tilt = math.pi * 0.5 + 0.35 * math.sin(i * 0.05)
        nx, ny = math.cos(angle + tilt) * half, math.sin(angle + tilt) * half
        edges.append(((x + nx, y + ny), (x - nx, y - ny), angle, depth))
    runs, run = [], []
    for a, b in zip(edges, edges[1:]):
        if (a[3] > 0) == front:
            run.append((a, b))
        elif run:
            runs.append(run)
            run = []
    if run:
        runs.append(run)
    for run in runs:
        for a, b in run:
            light = (0.55 + 0.45 * math.sin(a[2] * 2 + 0.6)) * min(1.0, max(0.25, 0.62 + a[3] * 0.5))  # 绕到后面时暗下去
            color = mix((132, 20, 22), (232, 62, 42), light)
            bands = 12
            for k in range(bands):  # 横向再分几条，中间亮两边暗
                u0, u1 = k / bands, (k + 1) / bands
                shade = mix(color, (255, 150, 104), 0.30 * math.sin(math.pi * (u0 + u1) / 2) ** 3 * light)
                layer.poly([mix_pt(a, u0), mix_pt(b, u0), mix_pt(b, u1), mix_pt(a, u1)], shade)
        for side in (0, 1):
            layer.line([run[0][0][side]] + [b[side] for _, b in run], GOLD if front else mix(GOLD, (90, 30, 20), 0.5), 2.4)


def mix_pt(edge, u):
    return edge[0][0] + (edge[1][0] - edge[0][0]) * u, edge[0][1] + (edge[1][1] - edge[0][1]) * u


def ring(layer):
    metal = [(0, (104, 58, 20)), (0.22, (196, 132, 52)), (0.45, (255, 236, 170)), (0.62, (226, 168, 76)), (1, (110, 62, 22))]
    for i in range(720):  # 一圈小段，每段从外到里六层颜色
        a0, a1 = i * 0.5, i * 0.5 + 0.7
        shine = 0.5 + 0.5 * math.cos(math.radians(a0 * 2 + 100))
        for k in range(8):
            o0, o1 = RING_W - k * RING_W / 4, RING_W - (k + 1) * RING_W / 4
            color = mix(ramp(metal, (k + 0.5) / 8), (255, 248, 214), shine * 0.35)
            layer.poly([on_ring(a0, o0), on_ring(a1, o0), on_ring(a1, o1), on_ring(a0, o1)], color)
    for i in range(36):  # 圈身的刻纹
        a = i * 10
        layer.line([on_ring(a - 1.6, -7), on_ring(a, 7), on_ring(a + 1.6, -7)], (126, 74, 26), 2)
    for offset in (RING_W, -RING_W):
        layer.line([on_ring(a * 2, offset) for a in range(181)], (84, 42, 16), 2.2)


def title_text(layer, title):
    size = 292 if len(title) <= 2 else round(560 / len(title))
    font = ImageFont.truetype(str(FONT), size * SS)
    for color, dx, dy in (((214, 160, 92), 5, 6), ((150, 24, 20), 0, 0)):
        for i, char in enumerate(title):
            x = RX + (i - (len(title) - 1) / 2) * size * 0.93 + dx
            layer.draw.text((x * SS, (RY + dy) * SS), char, color, font, "mm")


def ring_layer(title):
    layer = Layer(RW, RH)
    path = ribbon_path()
    for r in range(RING_R - 4, 0, -2):  # 日轮：中间亮，边上略深
        layer.circle(RX, RY, r, mix((251, 240, 210), (240, 204, 140), (r / RING_R) ** 2.4))
    title_text(layer, title)
    ribbon(layer, path, False)
    ring(layer)
    ribbon(layer, path, True)
    shadow = ImageChops.offset(layer.im.getchannel("A"), 0, 10 * SS).filter(ImageFilter.GaussianBlur(9 * SS)).point(lambda a: round(a * 0.28))
    result = Image.new("RGBA", layer.im.size, (30, 14, 10, 0))
    result.putalpha(shadow)
    result.alpha_composite(layer.im)
    layer.im = result
    return layer.save("Ring")


# ---------- 海浪 ----------

WAVES = {  # 名称: (图高, 浪半径, 行数, 两侧抬高, 深色, 浅色, 描线)
    "WaveBack": (420, 92, 4, 120, (44, 122, 128), (70, 152, 152), (206, 222, 190)),
    "WaveMid": (330, 112, 3, 90, (24, 88, 104), (40, 112, 122), (226, 196, 128)),
    "WaveFront": (240, 134, 3, 60, (11, 50, 68), (19, 70, 88), (231, 190, 112)),
}


def wave(name):
    h, r, rows, rise, dark, light, line = WAVES[name]
    w = 2020
    layer = Layer(w, h)
    for row in range(rows + 3):
        step = r * 1.62
        shift = step * 0.5 * (row % 2)
        for i in range(-1, int(w / step) + 3):
            x = i * step + shift
            side = (x - w / 2) / (w / 2)
            y = r + 6 + rise - rise * side * side + row * r * 0.52
            layer.circle(x, y, r, line)
            for k, color in enumerate((dark, light, dark, light, dark)):
                outer = r * (1 - k * 0.2)
                layer.circle(x, y, outer - 3, mix(line, color, 0.55) if k else color)
                layer.circle(x, y, outer - 5, color)
    return layer.save(name)


# ---------- 按钮 ----------

def button(name):
    """两头收成云头的长牌，里外两道金线。"""
    w, h = 420, 120
    top, bottom = ((214, 62, 44), (134, 22, 22)) if name == "BtnStart" else ((30, 88, 104), (10, 42, 58))

    def shape(inset):
        mask = Image.new("L", (w * SS, h * SS), 0)
        d = ImageDraw.Draw(mask)

        def box(x0, y0, x1, y1, r):
            d.rounded_rectangle([(x0 + inset) * SS, (y0 + inset) * SS, (x1 - inset) * SS, (y1 - inset) * SS], radius=max(1, r - inset) * SS, fill=255)
        box(44, 12, w - 44, h - 12, 14)
        box(24, 26, w - 24, h - 26, 34)
        box(6, 40, w - 6, h - 40, 20)
        return mask

    layer = Layer(w, h)
    fill = Layer(w, h)
    fill.vertical_gradient([(0, top), (1, bottom)])
    for inset, color in ((0, (70, 30, 14)), (2, GOLD), (5.5, None), (10, mix(top, GOLD, 0.6)), (11.6, None)):
        part = fill.im.copy() if color is None else Image.new("RGBA", layer.im.size, color + (255,))
        part.putalpha(shape(inset))
        layer.add(part)
    return layer.save(name)


def job(task):
    return task[0](task[1])


if __name__ == "__main__":
    title = sys.argv[1] if len(sys.argv) > 1 else "封神"
    tasks = [(sky, None), (clouds, None), (ring_layer, title)] + [(wave, n) for n in WAVES] + [(button, n) for n in ("BtnStart", "BtnQuit")]
    with ProcessPoolExecutor() as pool:
        for name, size in pool.map(job, tasks):
            print(name, size)
