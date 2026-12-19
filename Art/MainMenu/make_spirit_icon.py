"""
仙力模式的龍頭圖示（左上角，SpiritPowerHud.cs）：跟招式圖示（Move_*.png）同一種金色圓章，底改成朱紅。
龍頭照〈海上鬥龍〉那幅畫的側臉重畫成粗一點的剪影，縮到很小也看得出來。

    python Art/MainMenu/make_spirit_icon.py                 # 輸出 Resources/UI/Spirit_Dragon.png
    python Art/MainMenu/make_spirit_icon.py --preview 路徑  # 另外拼一張大小對照圖
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_menu_art import fbm, OUT  # noqa: E402

N, SS = 256, 4          # 輸出大小、先畫幾倍大
W = N * SS
K = W / 512             # 下面的座標都以 512 為一邊


def smooth(pts, closed=True, n=10):
    """Catmull-Rom 把折線變成圓滑的線；點寫成 (x, y, 1) = 尖角，不圓滑"""
    P = [(p[0], p[1], len(p) > 2) for p in pts]
    L, out = len(P), []
    for i in range(L if closed else L - 1):
        p1, p2 = P[i], P[(i + 1) % L]
        p0 = p1 if p1[2] or (not closed and i == 0) else P[i - 1]
        p3 = p2 if p2[2] or (not closed and i == L - 2) else P[(i + 2) % L]
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * (2 * p1[a] + (p2[a] - p0[a]) * t + (2 * p0[a] - 5 * p1[a] + 4 * p2[a] - p3[a]) * t * t
                                    + (3 * p1[a] - p0[a] - 3 * p2[a] + p3[a]) * t ** 3) for a in (0, 1)))
    if not closed:
        out.append(P[-1][:2])
    return out


def shape(*polys):
    im = Image.new('L', (W, W), 0)
    d = ImageDraw.Draw(im)
    for pts in polys:
        d.polygon([(x * K, y * K) for x, y in smooth(pts)], fill=255)
    return im


def strokes(*lines):
    """一筆一筆的鬚、角：(點, 起頭寬, 收尾寬)"""
    im = Image.new('L', (W, W), 0)
    d = ImageDraw.Draw(im)
    for pts, w0, w1 in lines:
        c = smooth(pts, False, 24)
        for i, (x, y) in enumerate(c):
            r = (w0 + (w1 - w0) * i / (len(c) - 1)) * K / 2
            d.ellipse([x * K - r, y * K - r, x * K + r, y * K + r], fill=255)
    return im


def arr(im):
    return np.asarray(im.resize((N, N), Image.LANCZOS)).astype(float) / 255


def dragon():
    """回傳三層：鬃毛（暗金）、頭（亮金）、刻線和眼窩（深色）、眼睛"""
    mane = shape(
        # 往右後方飄的鬃毛：一撮一撮的尖
        [(286, 186), (352, 168), (440, 112, 1), (404, 182), (482, 172, 1), (420, 222), (490, 244, 1), (414, 264),
         (474, 316, 1), (396, 304), (438, 380, 1), (366, 340), (382, 428, 1), (322, 366), (304, 436, 1), (276, 366), (262, 300)],
    )
    horns = strokes(
        ([(302, 190), (322, 146), (350, 106), (404, 72)], 28, 5),      # 大角
        ([(336, 122), (366, 122), (404, 104)], 16, 4),                  # 分岔
        ([(262, 180), (262, 140), (250, 100), (268, 56)], 22, 4),      # 另一支角（遠的）
        ([(256, 120), (236, 100), (228, 74)], 12, 3),
    )
    head = shape(
        # 長吻、壓低的眉骨、臉後面三根尖刺
        [(52, 262), (54, 238), (74, 220), (98, 222), (116, 232), (144, 232), (170, 220), (192, 194), (206, 160, 1), (224, 184),
         (262, 176), (304, 190), (364, 176, 1), (336, 222), (384, 240, 1), (334, 262), (368, 306, 1), (314, 302), (326, 350, 1),
         (280, 330), (250, 322), (222, 300), (188, 290), (150, 290), (112, 296), (72, 290)],
    )
    jaw = shape(
        [(292, 300), (286, 336), (250, 366), (206, 382), (162, 382), (118, 388), (92, 376), (88, 356), (112, 350), (156, 350),
         (198, 342), (236, 316)],
    )
    teeth = shape(
        [(76, 286, 1), (100, 294, 1), (84, 334, 1)],
        [(122, 290, 1), (142, 286, 1), (134, 312, 1)],
        [(158, 286, 1), (178, 286, 1), (172, 310, 1)],
        [(194, 290, 1), (212, 296, 1), (210, 316, 1)],
        [(102, 356, 1), (124, 352, 1), (112, 320, 1)],
        [(146, 354, 1), (164, 352, 1), (156, 328, 1)],
        [(184, 348, 1), (200, 344, 1), (190, 324, 1)],
    )
    beard = shape(
        [(112, 382), (116, 412), (100, 438, 1), (142, 414), (146, 452, 1), (176, 410), (200, 446, 1), (206, 404), (238, 420, 1), (238, 366)],
    )
    whisker = strokes(
        ([(76, 232), (58, 198), (66, 154), (104, 126), (150, 130)], 11, 3),
        ([(62, 284), (46, 312), (58, 350), (70, 396)], 9, 3),
    )
    lines = strokes(
        ([(158, 258), (184, 232), (224, 226), (282, 204)], 15, 4),      # 壓低的眉
        ([(296, 220), (310, 250), (296, 290)], 9, 3),                   # 臉頰
        ([(262, 264), (276, 288), (262, 312)], 8, 3),
        ([(100, 268), (136, 262), (168, 270), (206, 284)], 6, 2),       # 吻部的皺
        ([(116, 246), (134, 244), (150, 248)], 6, 2),
        ([(140, 368), (196, 362), (248, 336)], 7, 2),                   # 下顎
        ([(378, 206), (410, 198), (436, 190)], 6, 2),                   # 鬃毛的絲
        ([(390, 250), (420, 246), (450, 246)], 6, 2),
        ([(376, 292), (404, 290), (432, 300)], 6, 2),
        ([(338, 346), (356, 362), (368, 390)], 6, 2),
    )
    socket = shape([(172, 262), (196, 240), (236, 232), (254, 240), (236, 260), (204, 268)], [(66, 246), (78, 236), (92, 246), (80, 258)])
    eye = shape([(194, 256, 1), (216, 242), (242, 238, 1), (222, 258)])
    u = lambda *a: np.maximum.reduce([arr(x) for x in a])
    return u(mane, beard), u(horns, head, jaw, whisker), u(teeth), u(lines, socket), arr(eye)


def build():
    mane, head, teeth, dark, eye = dragon()
    yy, xx = np.mgrid[0:N, 0:N].astype(float)
    c = (N - 1) / 2
    d = np.hypot(xx - c, yy - c) / (N / 2)
    glow = np.clip(1 - d, 0, 1)
    swirl = fbm(N, N, 40, 3, 88)[..., None]
    v = lambda *a: np.array(a)[None, None]
    col = v(.34, .05, .04) * (.65 + .7 * swirl) + v(.95, .28, .12) * (glow ** 1.5)[..., None] * .75     # 朱紅底，中間亮
    col *= 1 - np.clip(d - .6, 0, 1)[..., None] * 1.2

    body = np.maximum.reduce([mane, head, teeth])
    halo = np.clip(ndimage.gaussian_filter(body, 9) * 1.5, 0, 1)
    col = col + v(1., .62, .2) * halo[..., None] * .35
    rimline = np.clip(ndimage.gaussian_filter(ndimage.grey_dilation(body, size=(9, 9)), 1), 0, 1)
    over = lambda base, a, rgb: base * (1 - a[..., None]) + rgb * a[..., None]
    col = over(col, rimline * .85, v(.16, .03, .02))                       # 深色描邊
    shade = (1 - .28 * (yy / N))[..., None]                                # 上亮下暗
    col = over(col, mane, v(.88, .56, .2) * shade)
    edge = np.clip(ndimage.gaussian_filter(ndimage.grey_dilation(head, size=(5, 5)), .7), 0, 1)
    col = over(col, edge * mane, v(.3, .1, .04))                           # 頭和鬃毛分開
    col = over(col, head, v(1., .86, .5) * shade)
    col = over(col, teeth, v(1., .98, .9))
    col = over(col, dark * np.clip(body * 1.2, 0, 1) * .88, v(.26, .07, .03))
    col = over(col, eye, v(1., .2, .08))

    ring = np.clip(1 - np.abs(d - .95) / .045, 0, 1)
    col = over(col, ring * .85, v(.95, .72, .34))
    out = np.zeros((N, N, 4))
    out[..., :3] = np.clip(col, 0, 1)
    out[..., 3] = np.clip((1 - d) * N / 2 + .5, 0, 1)
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), 'RGBA')


if __name__ == '__main__':
    icon = build()
    if '--preview' in sys.argv:
        bg = Image.new('RGBA', (1000, 540), (104, 122, 98, 255))
        big = icon.resize((512, 512), Image.LANCZOS)
        bg.alpha_composite(big, (14, 14))
        x = 560
        for s in (128, 72, 54, 40):
            bg.alpha_composite(icon.resize((s, s), Image.LANCZOS), (x, 60))
            x += s + 20
        bg.convert('RGB').save(sys.argv[sys.argv.index('--preview') + 1])
    else:
        path = os.path.normpath(os.path.join(OUT, '..', 'UI', 'Spirit_Dragon.png'))
        icon.save(path, optimize=True)
        print('saved', path)
