"""生成标题画面的标题字（需要 Python 和 Pillow）。

用法：python Tools/UiArt/title_logo.py [标题]
不写标题时用「封神」。会覆盖 Assets/Sprite/UI 里的 Title_Logo_H.png（横排）和 Title_Logo_V.png（竖排）。
"""
import sys
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
FONT = ROOT / "Assets/Fonts/MaShanZheng-Regular.ttf"
OUT = ROOT / "Assets/Sprite/UI"

SIZE = 640          # 字号（像素）；游戏里会缩小显示，大屏幕上才不糊
PAD = 90            # 四周留白，放描边和投影
DARK, RED = (75, 12, 16), (179, 38, 28)
GOLD = [(0.0, (255, 251, 233)), (0.5, (251, 226, 164)), (1.0, (220, 154, 62))]


def text_mask(title, vertical, stroke):
    """整个标题的白底黑字遮罩；stroke 是描边宽度。"""
    font = ImageFont.truetype(str(FONT), SIZE)
    step = SIZE * (1.04 if vertical else 0.94)
    long = round(step * (len(title) - 1) + SIZE) + PAD * 2
    short = SIZE + PAD * 2
    mask = Image.new("L", (short, long) if vertical else (long, short), 0)
    draw = ImageDraw.Draw(mask)
    for i, char in enumerate(title):
        x, y = (0, i * step) if vertical else (i * step, 0)
        draw.text((PAD + SIZE / 2 + x, PAD + SIZE / 2 + y), char, 255, font, "mm", stroke_width=stroke, stroke_fill=255)
    return mask


def gradient(size, box):
    """从上到下的金色渐变，只在 box 的高度范围内变化。"""
    column = Image.new("RGB", (1, size[1]))
    for y in range(size[1]):
        t = min(1.0, max(0.0, (y - box[1]) / (box[3] - box[1])))
        for (t0, c0), (t1, c1) in zip(GOLD, GOLD[1:]):
            if t <= t1:
                k = (t - t0) / (t1 - t0)
                column.putpixel((0, y), tuple(round(a + (b - a) * k) for a, b in zip(c0, c1)))
                break
    return column.resize(size)


def make(title, vertical):
    outer, inner, face = (text_mask(title, vertical, w) for w in (20, 9, 0))
    shadow = ImageChops.offset(outer, 0, 18).filter(ImageFilter.GaussianBlur(18)).point(lambda a: round(a * 0.7))
    logo = Image.new("RGBA", outer.size, (26, 4, 5, 0))
    logo.putalpha(shadow)
    for color, mask in ((Image.new("RGB", outer.size, DARK), outer), (Image.new("RGB", outer.size, RED), inner),
                        (gradient(outer.size, face.getbbox()), face)):
        layer = color.convert("RGBA")
        layer.putalpha(mask)
        logo = Image.alpha_composite(logo, layer)
    return logo


if __name__ == "__main__":
    title = sys.argv[1] if len(sys.argv) > 1 else "封神"
    for name, vertical in (("Title_Logo_H", False), ("Title_Logo_V", True)):
        image = make(title, vertical)
        image.save(OUT / f"{name}.png", optimize=True)
        print(name, image.size)
