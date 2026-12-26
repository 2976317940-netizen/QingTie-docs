"""Render five distinct icon directions for QingTie (轻贴).

All icons share the product story "double-press a key / click -> quick-pick
panel -> paste", and are rendered as transparent 1024px PNGs from a 2x
supersampled canvas so curves stay crisp.
"""

from __future__ import annotations

from pathlib import Path
from typing import Iterable, Sequence

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "design" / "icon-candidates"
OUT.mkdir(parents=True, exist_ok=True)

SIZE = 1024
S = 2
W = SIZE * S
H = SIZE * S
RESAMPLE = Image.Resampling.LANCZOS
BICUBIC = Image.Resampling.BICUBIC

INK = (27, 39, 58)
INK_DEEP = (13, 21, 35)
IVORY = (248, 243, 234)
CORAL = (242, 106, 75)
FONT_BOLD = r"C:\Windows\Fonts\msyhbd.ttc"
FONT_REGULAR = r"C:\Windows\Fonts\msyh.ttc"
FONT_SERIF_CN = r"C:\Windows\Fonts\STZHONGS.TTF"
FONT_LATIN = r"C:\Windows\Fonts\bahnschrift.ttf"


def new_layer() -> Image.Image:
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))


def sc(value: float) -> int:
    return int(round(value * S))


def sc_box(box: Sequence[float]) -> tuple[int, int, int, int]:
    return tuple(sc(v) for v in box)


def sc_points(points: Iterable[tuple[float, float]]) -> list[tuple[int, int]]:
    return [(sc(x), sc(y)) for x, y in points]


def vgrad(top: Sequence[int], bottom: Sequence[int]) -> Image.Image:
    line = Image.new("RGBA", (1, H))
    pixels = []
    for y in range(H):
        t = y / (H - 1)
        pixels.append(tuple(round(top[i] * (1 - t) + bottom[i] * t) for i in range(4)))
    line.putdata(pixels)
    return line.resize((W, H), BICUBIC)


def rounded_mask(box: Sequence[float], radius: float) -> Image.Image:
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle(sc_box(box), radius=sc(radius), fill=255)
    return mask


def rr(
    draw: ImageDraw.ImageDraw,
    box: Sequence[float],
    radius: float,
    fill=None,
    outline=None,
    width: float = 1,
) -> None:
    draw.rounded_rectangle(
        sc_box(box),
        radius=sc(radius),
        fill=fill,
        outline=outline,
        width=max(1, sc(width)),
    )


def paint_gradient(
    target: Image.Image,
    box: Sequence[float],
    radius: float,
    top: Sequence[int],
    bottom: Sequence[int],
) -> None:
    mask = rounded_mask(box, radius)
    target.alpha_composite(Image.composite(vgrad(top, bottom), new_layer(), mask))


def radial_blob(
    target: Image.Image,
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    color: Sequence[int],
    strength: float = 1.0,
) -> None:
    w = max(2, sc(rx * 2))
    h = max(2, sc(ry * 2))
    mask = ImageOps.invert(Image.radial_gradient("L").resize((w, h), BICUBIC))
    mask = mask.point(lambda v: int(v * strength))
    alpha = mask.point(lambda v: int(v * color[3] / 255))
    blob = Image.new("RGBA", (w, h), tuple(color[:3]) + (255,))
    blob.putalpha(alpha)
    target.alpha_composite(blob, dest=(sc(cx) - w // 2, sc(cy) - h // 2))


def blurred_layer(
    target: Image.Image,
    draw_fn,
    blur_radius: float,
    opacity: float = 1.0,
) -> None:
    temp = new_layer()
    draw_fn(ImageDraw.Draw(temp))
    temp = temp.filter(ImageFilter.GaussianBlur(sc(blur_radius)))
    if opacity < 1.0:
        temp.putalpha(temp.getchannel("A").point(lambda v: int(v * opacity)))
    target.alpha_composite(temp)


def overlaid(layer: Image.Image, draw_fn) -> None:
    """Draw translucent details on a scratch layer, then alpha-blend them.

    ImageDraw draws raw RGBA pixels and does not blend, so drawing a
    semi-transparent color directly on a finished layer would punch a hole in
    it instead of tinting it. This helper keeps every translucent accent safe.
    """
    temp = new_layer()
    draw_fn(ImageDraw.Draw(temp))
    layer.alpha_composite(temp)


def rr_over(
    layer: Image.Image,
    box: Sequence[float],
    radius: float,
    fill=None,
    outline=None,
    width: float = 1,
) -> None:
    overlaid(layer, lambda d: rr(d, box, radius, fill=fill, outline=outline, width=width))


def new_tile(
    inset: float,
    radius: float,
    top: Sequence[int],
    bottom: Sequence[int],
    glows: Sequence[tuple[float, float, float, float, Sequence[int], float]] = (),
) -> tuple[Image.Image, Image.Image]:
    tile = new_layer()
    box = (inset, inset, SIZE - inset, SIZE - inset)
    paint_gradient(tile, box, radius, top, bottom)
    for cx, cy, rx, ry, color, strength in glows:
        radial_blob(tile, cx, cy, rx, ry, color, strength)
    return tile, rounded_mask(box, radius)


def finish(tile: Image.Image, mask: Image.Image, name: str) -> Image.Image:
    tile.putalpha(ImageChops.multiply(tile.getchannel("A"), mask))
    final = tile.resize((SIZE, SIZE), RESAMPLE)
    final.save(OUT / name, optimize=True)
    return final


def bolt_points(cx: float, cy: float, height: float) -> list[tuple[float, float]]:
    h = height
    return [
        (cx + 0.15 * h, cy - 0.50 * h),
        (cx - 0.32 * h, cy + 0.06 * h),
        (cx - 0.04 * h, cy + 0.06 * h),
        (cx - 0.16 * h, cy + 0.50 * h),
        (cx + 0.36 * h, cy - 0.12 * h),
        (cx + 0.05 * h, cy - 0.12 * h),
    ]


def draw_bolt(layer: Image.Image, cx: float, cy: float, height: float, fill) -> None:
    ImageDraw.Draw(layer).polygon(sc_points(bolt_points(cx, cy, height)), fill=fill)


ARROW_REL = [
    (0, 0),
    (0, 142),
    (39, 108),
    (72, 177),
    (105, 162),
    (72, 95),
    (124, 95),
]


def draw_cursor(
    layer: Image.Image,
    tip_x: float,
    tip_y: float,
    scale: float,
    fill,
    border_fill=None,
    border_scale: float = 1.12,
) -> None:
    draw = ImageDraw.Draw(layer)
    if border_fill is not None:
        outer = [(tip_x + dx * scale * border_scale, tip_y + dy * scale * border_scale) for dx, dy in ARROW_REL]
        draw.polygon(sc_points(outer), fill=border_fill)
    inner = [(tip_x + dx * scale, tip_y + dy * scale) for dx, dy in ARROW_REL]
    draw.polygon(sc_points(inner), fill=fill)


def draw_sparkle(layer: Image.Image, cx: float, cy: float, r: float, fill) -> None:
    k = 0.18
    pts = [
        (cx, cy - r),
        (cx + r * k, cy - r * k),
        (cx + r, cy),
        (cx + r * k, cy + r * k),
        (cx, cy + r),
        (cx - r * k, cy + r * k),
        (cx - r, cy),
        (cx - r * k, cy - r * k),
    ]
    ImageDraw.Draw(layer).polygon(sc_points(pts), fill=fill)


def sparkle_over(layer: Image.Image, cx: float, cy: float, r: float, fill) -> None:
    k = 0.18
    pts = [
        (cx, cy - r), (cx + r * k, cy - r * k), (cx + r, cy),
        (cx + r * k, cy + r * k), (cx, cy + r),
        (cx - r * k, cy + r * k), (cx - r, cy), (cx - r * k, cy - r * k),
    ]
    overlaid(layer, lambda d: d.polygon(sc_points(pts), fill=fill))


def centered_text(
    layer: Image.Image,
    text: str,
    cx: float,
    cy: float,
    font: ImageFont.FreeTypeFont,
    fill,
) -> None:
    draw = ImageDraw.Draw(layer)
    bbox = draw.textbbox((0, 0), text, font=font)
    tw = bbox[2] - bbox[0]
    th = bbox[3] - bbox[1]
    draw.text((sc(cx) - tw / 2 - bbox[0], sc(cy) - th / 2 - bbox[1]), text, font=font, fill=fill)


# ---------------------------------------------------------------------------
# 01 · 墨蓝软胶 / 双空格键 + 快捷贴纸
# ---------------------------------------------------------------------------


def draw_keycap(
    layer: Image.Image,
    cx: float,
    cy: float,
    w: float,
    h: float,
    radius: float,
    angle: float,
    top: Sequence[int],
    bottom: Sequence[int],
    side: Sequence[int],
    bar: Sequence[int],
    thickness: float = 22,
    shadow_blur: float = 52,
) -> None:
    cx_s, cy_s = sc(cx), sc(cy)

    shadow = new_layer()
    sd = ImageDraw.Draw(shadow)
    rr(sd, (cx - w / 2 + 8, cy - h / 2 + 42, cx + w / 2 + 8, cy + h / 2 + 42), radius, fill=(2, 6, 16, 180))
    shadow = shadow.filter(ImageFilter.GaussianBlur(sc(shadow_blur)))
    shadow = shadow.rotate(angle, resample=BICUBIC, center=(cx_s, cy_s))
    layer.alpha_composite(shadow)

    key = new_layer()
    kd = ImageDraw.Draw(key)
    rr(kd, (cx - w / 2, cy - h / 2 + thickness, cx + w / 2, cy + h / 2 + thickness), radius, fill=side)
    paint_gradient(key, (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), radius, top, bottom)
    kd = ImageDraw.Draw(key)
    rr_over(key, (cx - w / 2 + 8, cy - h / 2 + 8, cx + w / 2 - 8, cy + h / 2 - 8),
            radius - 8, outline=(255, 255, 255, 46), width=3)
    bar_w = w * 0.25
    bar_h = h * 0.082
    bar_y = cy + h * 0.185
    rr_over(key, (cx - bar_w / 2, bar_y, cx + bar_w / 2, bar_y + bar_h), bar_h / 2, fill=bar)

    def _specular(sd2: ImageDraw.ImageDraw) -> None:
        rr(sd2, (cx - w * 0.30, cy - h * 0.31, cx + w * 0.10, cy - h * 0.06), 34, fill=(255, 255, 255, 86))

    blurred_layer(key, _specular, 10)
    key = key.rotate(angle, resample=BICUBIC, center=(cx_s, cy_s))
    layer.alpha_composite(key)


def icon_01_soft3d() -> Image.Image:
    tile, mask = new_tile(
        40, 232,
        (37, 51, 73, 255), (8, 14, 26, 255),
        glows=[
            (215, 180, 420, 390, (90, 122, 170, 80), 1.0),
            (790, 760, 430, 420, (255, 118, 82, 72), 1.0),
            (560, 420, 520, 470, (20, 28, 46, 80), 1.0),
        ],
    )
    rr_over(tile, (50, 50, 974, 974), 223, outline=(255, 255, 255, 28), width=4)

    # Back short spacebar, slightly tilted.
    draw_keycap(
        tile, 456, 342, 560, 164, 82, -11,
        (255, 250, 241, 255), (228, 214, 192, 255),
        (163, 140, 111, 255), (142, 117, 87, 160),
        thickness=23, shadow_blur=52,
    )

    # A coral quick-paste slip peeks out from beneath the second key.
    slip = new_layer()
    slip_shadow = new_layer()
    ImageDraw.Draw(slip_shadow).rounded_rectangle(
        sc_box((596, 632, 856, 872)), radius=sc(52), fill=(3, 8, 16, 180)
    )
    slip_shadow = slip_shadow.filter(ImageFilter.GaussianBlur(sc(46)))
    slip_shadow = slip_shadow.rotate(9, resample=BICUBIC, center=(sc(722), sc(746)))
    tile.alpha_composite(slip_shadow)
    sd = ImageDraw.Draw(slip)
    rr(sd, (598, 644, 850, 872), 48, fill=(177, 55, 38, 255))
    paint_gradient(slip, (592, 616, 844, 846), 48, (255, 137, 110, 255), (229, 79, 56, 255))
    sd = ImageDraw.Draw(slip)
    rr_over(slip, (605, 629, 831, 823), 38, outline=(255, 228, 211, 80), width=4)
    rr_over(slip, (626, 651, 710, 667), 8, fill=(255, 236, 220, 95))
    draw_bolt(slip, 724, 730, 146, (255, 249, 237, 255))
    slip = slip.rotate(9, resample=BICUBIC, center=(sc(722), sc(746)))
    tile.alpha_composite(slip)

    # Front short spacebar, brighter and slightly angled the other way.
    draw_keycap(
        tile, 540, 504, 592, 190, 95, 6,
        (255, 253, 246, 255), (239, 226, 207, 255),
        (189, 163, 129, 255), (145, 119, 91, 150),
        thickness=25, shadow_blur=56,
    )

    # Tiny press-indicator glint between keys.
    sparkle_over(tile, 790, 288, 24, (255, 228, 202, 220))
    sparkle_over(tile, 834, 338, 11, (255, 228, 202, 150))
    return finish(tile, mask, "01_double_space_soft3d.png")


# ---------------------------------------------------------------------------
# 02 · 珊瑚纸贴 / 扁平纸感 + 光标轻点
# ---------------------------------------------------------------------------


def icon_02_paper_flat() -> Image.Image:
    tile, mask = new_tile(
        40, 232,
        (255, 134, 106, 255), (224, 76, 53, 255),
        glows=[
            (255, 205, 390, 370, (255, 225, 183, 100), 1.0),
            (815, 810, 400, 370, (128, 25, 19, 95), 1.0),
        ],
    )
    rr_over(tile, (50, 50, 974, 974), 223, outline=(255, 255, 255, 50), width=4)
    overlaid(tile, lambda d2: (
        d2.ellipse(sc_box((-96, -120, 446, 398)), outline=(255, 255, 255, 28), width=sc(5)),
        d2.ellipse(sc_box((706, 762, 1090, 1128)), outline=(125, 27, 19, 36), width=sc(5)),
    ))

    # Paper geometry.
    cx, cy = 490, 480
    w, h = 552, 566
    r = 73
    angle = -7
    xl, xr = cx - w / 2, cx + w / 2
    yt, yb = cy - h / 2, cy + h / 2
    fold = 118

    shadow = new_layer()
    ImageDraw.Draw(shadow).rounded_rectangle(
        sc_box((xl + 8, yt + 36, xr + 12, yb + 36)), radius=sc(r), fill=(97, 27, 16, 155)
    )
    shadow = shadow.filter(ImageFilter.GaussianBlur(sc(36)))
    shadow = shadow.rotate(angle, resample=BICUBIC, center=(sc(cx), sc(cy)))
    tile.alpha_composite(shadow)

    def cut_mask(dx: float, dy: float) -> Image.Image:
        m = Image.new("L", (W, H), 0)
        md = ImageDraw.Draw(m)
        md.rounded_rectangle(sc_box((xl + dx, yt + dy, xr + dx, yb + dy)), radius=sc(r), fill=255)
        md.polygon(
            sc_points([
                (xr - fold + 10 + dx, yt - 6 + dy),
                (xr + 8 + dx, yt - 6 + dy),
                (xr + 8 + dx, yt + fold - 10 + dy),
            ]), fill=0
        )
        return m

    paper = new_layer()
    side_color = Image.new("RGBA", (W, H), (190, 63, 45, 255))
    paper.alpha_composite(Image.composite(side_color, new_layer(), cut_mask(2, 24)))
    body_mask = cut_mask(0, 0)
    body = Image.composite(vgrad((255, 254, 249, 255), (245, 237, 223, 255)), new_layer(), body_mask)
    paper.alpha_composite(body)
    pd = ImageDraw.Draw(paper)

    # Content lines and a small coral tag.
    rr(pd, (xl + 68, yt + 94, xl + 190, yt + 136), 21, fill=(242, 106, 75, 255))
    rr(pd, (xl + 68, yt + 196, xr - 138, yt + 240), 22, fill=(27, 39, 58, 255))
    rr_over(paper, (xl + 68, yt + 272, xr - 204, yt + 312), 20, fill=(27, 39, 58, 235))
    rr(pd, (xl + 68, yt + 344, xr - 286, yt + 384), 20, fill=(242, 106, 75, 255))
    # small ink dot accent on the lower left.
    pd.ellipse(sc_box((xl + 70, yb - 130, xl + 106, yb - 94)), fill=(27, 39, 58, 255))
    rr_over(paper, (xl + 124, yb - 125, xl + 264, yb - 101), 12, fill=(27, 39, 58, 150))

    # Folded corner flap.
    a = (xr - fold, yt)
    b = (xr, yt + fold)
    c = (xr - fold, yt + fold)
    pd.polygon(sc_points([a, c, b]), fill=(255, 216, 193, 255))
    pd.line(sc_points([a, c, b]), fill=(214, 145, 113, 255), width=sc(4), joint="curve")
    pd.line(sc_points([a, b]), fill=(255, 233, 218, 255), width=sc(5))

    paper = paper.rotate(angle, resample=BICUBIC, center=(sc(cx), sc(cy)))
    tile.alpha_composite(paper)

    # Large sticker-like cursor overlapping the note's lower-right corner.
    cursor_layer = new_layer()
    draw_cursor(
        cursor_layer, 608, 528, 1.52,
        fill=(24, 37, 56, 255),
    )
    tile.alpha_composite(cursor_layer)
    return finish(tile, mask, "02_paper_cursor_flat.png")


# ---------------------------------------------------------------------------
# 03 · 留白瑞士 / 极简光标 + 浮层菜单
# ---------------------------------------------------------------------------


def icon_03_swiss_menu() -> Image.Image:
    tile, mask = new_tile(
        40, 232,
        (253, 249, 242, 255), (237, 228, 214, 255),
        glows=[
            (240, 230, 420, 390, (255, 255, 255, 160), 1.0),
        ],
    )
    d = ImageDraw.Draw(tile)
    # Confident frame gives the light icon a strong silhouette on any taskbar.
    rr(d, (64, 64, 960, 960), 208, outline=(27, 39, 58, 255), width=10)
    # Tiny coral registration dot in the quiet upper-left corner.
    d.ellipse(sc_box((129, 122, 175, 168)), fill=(242, 106, 75, 255))

    # Menu panel with a crisp hard offset shadow (Swiss / print feel).
    px1, py1, px2, py2 = 300, 190, 846, 598
    pr = 62
    rr(d, (px1 + 17, py1 + 19, px2 + 17, py2 + 19), pr, fill=(27, 39, 58, 255))
    rr(d, (px1, py1, px2, py2), pr, fill=(255, 252, 246, 255), outline=(27, 39, 58, 255), width=12)

    # Three menu rows: selected middle row in coral with a small bolt.
    rx1, rx2 = 352, 794
    bg_row = (240, 231, 218, 255)
    rr(d, (rx1, 248, rx2, 318), 25, fill=bg_row)
    rr(d, (374, 266, 406, 298), 15, fill=(27, 39, 58, 255))
    rr(d, (430, 270, 742, 294), 12, fill=(27, 39, 58, 255))

    rr(d, (rx1, 336, rx2, 438), 30, fill=(242, 106, 75, 255))
    rr(d, (374, 368, 410, 404), 17, fill=(255, 252, 246, 255))
    rr(d, (434, 373, 712, 399), 13, fill=(255, 252, 246, 255))
    draw_bolt(tile, 756, 386, 57, (255, 252, 246, 255))

    rr(d, (rx1, 456, rx2, 526), 25, fill=bg_row)
    rr(d, (374, 474, 406, 506), 15, fill=(27, 39, 58, 255))
    rr(d, (430, 478, 660, 502), 12, fill=(27, 39, 58, 255))

    # Click ring behind the cursor, then the cursor itself.
    d.ellipse(sc_box((262, 492, 394, 624)), outline=(242, 106, 75, 255), width=sc(13))
    cursor_layer = new_layer()
    draw_cursor(
        cursor_layer, 324, 554, 1.46,
        fill=(27, 39, 58, 255), border_fill=(255, 250, 240, 255), border_scale=1.115,
    )
    tile.alpha_composite(cursor_layer)
    return finish(tile, mask, "03_swiss_cursor_menu.png")


# ---------------------------------------------------------------------------
# 04 · 极光玻璃 / 霓虹双击键
# ---------------------------------------------------------------------------


def draw_neon_pill(
    layer: Image.Image,
    cx: float,
    cy: float,
    w: float,
    h: float,
    radius: float,
    angle: float,
    top: Sequence[int],
    bottom: Sequence[int],
    glow: Sequence[int],
    bar: Sequence[int],
) -> None:
    cx_s, cy_s = sc(cx), sc(cy)
    halo = new_layer()
    hd = ImageDraw.Draw(halo)
    rr(hd, (cx - w / 2 - 12, cy - h / 2 - 12, cx + w / 2 + 12, cy + h / 2 + 12), radius + 12, fill=glow)
    halo = halo.filter(ImageFilter.GaussianBlur(sc(32)))
    halo = halo.rotate(angle, resample=BICUBIC, center=(cx_s, cy_s))
    layer.alpha_composite(halo)

    pill = new_layer()
    pd = ImageDraw.Draw(pill)
    rr(pd, (cx - w / 2, cy - h / 2 + 8, cx + w / 2, cy + h / 2 + 8), radius, fill=(7, 10, 27, 110))
    paint_gradient(pill, (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), radius, top, bottom)
    rr_over(pill, (cx - w / 2 + 7, cy - h / 2 + 7, cx + w / 2 - 7, cy + h / 2 - 7),
            radius - 7, outline=(255, 255, 255, 145), width=4)
    bar_w, bar_h = w * 0.23, h * 0.095
    rr_over(pill, (cx - bar_w / 2, cy + h * 0.16, cx + bar_w / 2, cy + h * 0.16 + bar_h),
            bar_h / 2, fill=bar)

    def _highlight(d2: ImageDraw.ImageDraw) -> None:
        rr(d2, (cx - w * 0.31, cy - h * 0.33, cx + w * 0.10, cy - h * 0.06), 28, fill=(255, 255, 255, 90))

    blurred_layer(pill, _highlight, 9)
    pill = pill.rotate(angle, resample=BICUBIC, center=(cx_s, cy_s))
    layer.alpha_composite(pill)


def icon_04_aurora_glass() -> Image.Image:
    tile, mask = new_tile(
        40, 232,
        (9, 15, 35, 255), (27, 17, 48, 255),
        glows=[
            (240, 220, 470, 420, (106, 96, 255, 225), 1.0),
            (820, 170, 430, 390, (55, 150, 255, 190), 1.0),
            (805, 760, 450, 440, (255, 96, 119, 200), 1.0),
            (190, 815, 420, 400, (159, 84, 255, 160), 1.0),
        ],
    )
    rr_over(tile, (48, 48, 976, 976), 224, outline=(255, 255, 255, 36), width=3)

    # Outer glass card.
    card = (186, 176, 838, 832)
    card_radius = 154
    shadow = new_layer()
    ImageDraw.Draw(shadow).rounded_rectangle(sc_box(card), radius=sc(card_radius), fill=(0, 0, 0, 135))
    shadow = shadow.filter(ImageFilter.GaussianBlur(sc(38)))
    tile.alpha_composite(shadow, dest=(0, sc(18)))
    paint_gradient(tile, card, card_radius, (255, 255, 255, 48), (255, 255, 255, 16))

    glass_layer = new_layer()
    glass_mask = rounded_mask(card, card_radius)
    spec = new_layer()
    ImageDraw.Draw(spec).ellipse(sc_box((140, 60, 580, 350)), fill=(255, 255, 255, 62))
    spec = spec.filter(ImageFilter.GaussianBlur(sc(40)))
    glass_layer.alpha_composite(spec)
    # subtle inner sheen on lower-right.
    spec2 = new_layer()
    ImageDraw.Draw(spec2).ellipse(sc_box((560, 620, 930, 900)), fill=(154, 143, 255, 55))
    spec2 = spec2.filter(ImageFilter.GaussianBlur(sc(50)))
    glass_layer.alpha_composite(spec2)
    glass_layer.putalpha(ImageChops.multiply(glass_layer.getchannel("A"), glass_mask))
    tile.alpha_composite(glass_layer)

    rr_over(tile, card, card_radius, outline=(255, 255, 255, 132), width=4)
    rr_over(tile, (204, 194, 820, 814), card_radius - 18, outline=(255, 255, 255, 22), width=2)
    # Bright top-left glint on the glass edge.
    overlaid(tile, lambda d2: d2.arc(
        sc_box((212, 202, 814, 804)), start=184, end=252, fill=(255, 255, 255, 165), width=sc(5)))

    # Two luminous keys: periwinkle + coral.
    draw_neon_pill(
        tile, 512, 394, 418, 108, 54, -9,
        (226, 232, 255, 235), (125, 143, 255, 235),
        (85, 108, 255, 190), (47, 61, 155, 125),
    )
    draw_neon_pill(
        tile, 512, 558, 468, 120, 60, 6,
        (255, 229, 208, 245), (255, 124, 97, 245),
        (255, 98, 86, 190), (162, 57, 42, 120),
    )

    # Quick-paste bolt with warm glow underneath the keys.
    glow = new_layer()
    draw_bolt(glow, 512, 701, 104, (255, 170, 114, 170))
    glow = glow.filter(ImageFilter.GaussianBlur(sc(18)))
    tile.alpha_composite(glow)
    draw_bolt(tile, 512, 701, 96, (255, 243, 224, 255))

    # A few tiny star glints in the aurora.
    for sx, sy, sr, alpha in [(170, 704, 17, 160), (848, 278, 14, 145), (840, 660, 10, 125), (166, 278, 9, 120)]:
        sparkle_over(tile, sx, sy, sr, (255, 248, 240, alpha))
    return finish(tile, mask, "04_aurora_glass_keys.png")


# ---------------------------------------------------------------------------
# 05 · 朱砂金印 / 现代东方奢华
# ---------------------------------------------------------------------------


def icon_05_ink_gold_seal() -> Image.Image:
    tile, mask = new_tile(
        40, 232,
        (31, 45, 65, 255), (9, 15, 25, 255),
        glows=[
            (235, 180, 450, 420, (79, 112, 158, 62), 1.0),
            (735, 770, 410, 380, (240, 120, 80, 36), 1.0),
        ],
    )
    d = ImageDraw.Draw(tile)
    gold = (208, 171, 116, 255)
    gold_soft = (208, 171, 116, 105)
    rr(d, (62, 62, 962, 962), 210, outline=gold, width=6)
    rr_over(tile, (82, 82, 942, 942), 193, outline=gold_soft, width=2)

    # Two slim champagne-gold spacebars at the top.
    def gold_bar(cx: float, cy: float, w: float, h: float, angle: float) -> None:
        layer = new_layer()
        paint_gradient(layer, (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), h / 2,
                       (249, 224, 178, 255), (173, 127, 78, 255))
        rr_over(layer, (cx - w / 2 + 6, cy - h / 2 + 5, cx + w / 2 - 6, cy - 4), h / 2 - 5,
                outline=(255, 241, 211, 140), width=3)
        rr_over(layer, (cx - w * 0.12, cy + h * 0.17, cx + w * 0.12, cy + h * 0.17 + h * 0.12), 4,
                fill=(105, 73, 41, 105))
        layer = layer.rotate(angle, resample=BICUBIC, center=(sc(cx), sc(cy)))
        tile.alpha_composite(layer)

    gold_bar(512, 174, 244, 42, -4)
    gold_bar(512, 242, 326, 50, 3)

    # Seal shadow + gold rim + coral face.
    cx, cy = 512, 566
    shadow = new_layer()
    ImageDraw.Draw(shadow).ellipse(sc_box((cx - 220, cy - 200, cx + 228, cy + 248)), fill=(2, 6, 13, 185))
    shadow = shadow.filter(ImageFilter.GaussianBlur(sc(34)))
    tile.alpha_composite(shadow)
    d = ImageDraw.Draw(tile)
    d.ellipse(sc_box((cx - 218, cy - 218, cx + 218, cy + 218)), fill=gold)
    seal_mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(seal_mask).ellipse(sc_box((cx - 202, cy - 202, cx + 202, cy + 202)), fill=255)
    seal_grad = vgrad((248, 133, 105, 255), (199, 57, 39, 255))
    tile.alpha_composite(Image.composite(seal_grad, new_layer(), seal_mask))
    overlaid(tile, lambda d2: d2.ellipse(
        sc_box((cx - 175, cy - 175, cx + 175, cy + 175)), outline=(255, 238, 214, 105), width=sc(3)))
    overlaid(tile, lambda d2: d2.arc(
        sc_box((cx - 188, cy - 188, cx + 188, cy + 188)), start=198, end=292,
        fill=(255, 226, 199, 130), width=sc(5)))

    # Character "贴" in a refined Chinese serif, centered on its visible ink.
    char_layer = new_layer()
    char_glow = new_layer()
    font_big = ImageFont.truetype(FONT_SERIF_CN, sc(262))
    centered_text(char_glow, "贴", cx, cy - 2, font_big, (72, 17, 12, 150))
    char_glow = char_glow.filter(ImageFilter.GaussianBlur(sc(7)))
    tile.alpha_composite(char_glow, dest=(0, sc(7)))
    centered_text(char_layer, "贴", cx, cy - 2, font_big, (255, 244, 228, 255))
    tile.alpha_composite(char_layer)

    # Quick-paste lightning seal at lower-right.
    bx, by, br = 736, 710, 66
    badge_shadow = new_layer()
    ImageDraw.Draw(badge_shadow).ellipse(sc_box((bx - br, by - br + 8, bx + br, by + br + 8)), fill=(2, 6, 13, 145))
    badge_shadow = badge_shadow.filter(ImageFilter.GaussianBlur(sc(18)))
    tile.alpha_composite(badge_shadow)
    d = ImageDraw.Draw(tile)
    d.ellipse(sc_box((bx - br, by - br, bx + br, by + br)), fill=gold)
    d.ellipse(sc_box((bx - br + 7, by - br + 7, bx + br - 7, by + br - 7)), fill=(19, 31, 48, 255))
    draw_bolt(tile, bx + 1, by, 74, (244, 215, 164, 255))

    # Tiny gold wordmark anchors the icon as a luxury badge.
    word_font = ImageFont.truetype(FONT_LATIN, sc(23))
    word = "QINGTIE"
    spacing = 7.0
    widths = [word_font.getlength(ch) for ch in word]
    total = sum(widths) + spacing * S * (len(word) - 1)
    x = sc(512) - total / 2
    word_layer = new_layer()
    for ch, cw in zip(word, widths):
        ImageDraw.Draw(word_layer).text((x, sc(870)), ch, font=word_font, fill=(205, 172, 120, 255))
        x += cw + spacing * S
    tile.alpha_composite(word_layer)
    return finish(tile, mask, "05_ink_gold_seal.png")


# ---------------------------------------------------------------------------
# Presentation sheet
# ---------------------------------------------------------------------------


CONCEPTS = [
    (
        "01_double_space_soft3d.png", "双空格软胶", "软糖 3D · 旗舰推荐",
        "两枚立体空格键 + 珊瑚色快捷贴纸\n把「双击空格→马上贴上」直接画出来",
    ),
    (
        "02_paper_cursor_flat.png", "珊瑚纸贴", "扁平纸感 · 轻快",
        "便签纸 + 点击光标 + 闪电\n突出快速记录与一键粘贴的轻盈感",
    ),
    (
        "03_swiss_cursor_menu.png", "指针浮层", "瑞士极简 · 纸白",
        "鼠标指针点开三行快捷面板\n一眼看懂「鼠标触发 + 选择粘贴」",
    ),
    (
        "04_aurora_glass_keys.png", "极光玻璃", "玻璃拟态 · 未来感",
        "极光背景里的两枚发光空格键\n最现代、最有科技感的一版",
    ),
    (
        "05_ink_gold_seal.png", "朱砂金印", "现代东方 · 奢华",
        "华文中宋「贴」字朱砂印章\n双金条 + 金边，最有品牌记忆点",
    ),
]


def fit_font(path: str, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(path, size)


def draw_wrapped(draw: ImageDraw.ImageDraw, text: str, x: int, y: int, font, fill, line_h: int) -> int:
    for line in text.split("\n"):
        draw.text((x, y), line, font=font, fill=fill)
        y += line_h
    return y


def make_preview(icons: Sequence[Image.Image]) -> Image.Image:
    width, height = 2000, 960
    bg = (238, 233, 224, 255)
    sheet = Image.new("RGBA", (width, height), bg)
    draw = ImageDraw.Draw(sheet)
    ink = (27, 39, 58, 255)
    muted = (107, 118, 133, 255)
    coral = (242, 106, 75, 255)
    title_font = fit_font(FONT_BOLD, 50)
    sub_font = fit_font(FONT_REGULAR, 23)
    num_font = fit_font(FONT_LATIN, 25)
    card_title_font = fit_font(FONT_BOLD, 31)
    tag_font = fit_font(FONT_BOLD, 18)
    cap_font = fit_font(FONT_REGULAR, 20)
    mini_font = fit_font(FONT_REGULAR, 16)

    draw.text((60, 42), "轻贴 · 五版图标提案", font=title_font, fill=ink)
    draw.text((64, 113), "同一个核心动作：双击空格 / 鼠标  →  快捷面板  →  一键粘贴", font=sub_font, fill=muted)
    draw.text((width - 60, 63), "ICON EXPLORATION  /  01—05", font=fit_font(FONT_LATIN, 23), fill=muted, anchor="ra")

    card_y, card_h, card_w = 182, 708, 358
    gap = 19
    x0 = 60
    for i, (icon, (_, title, tag, caption)) in enumerate(zip(icons, CONCEPTS)):
        x = x0 + i * (card_w + gap)
        # soft card shadow + card
        shadow = Image.new("RGBA", (card_w + 40, card_h + 40), (0, 0, 0, 0))
        ImageDraw.Draw(shadow).rounded_rectangle((20, 22, card_w + 20, card_h + 22), radius=30, fill=(27, 39, 58, 28))
        shadow = shadow.filter(ImageFilter.GaussianBlur(12))
        sheet.alpha_composite(shadow, dest=(x - 18, card_y - 14))
        draw = ImageDraw.Draw(sheet)
        draw.rounded_rectangle((x, card_y, x + card_w, card_y + card_h), radius=28,
                               fill=(252, 249, 243, 255), outline=(225, 216, 203, 255), width=2)

        big = icon.resize((278, 278), RESAMPLE)
        sheet.alpha_composite(big, dest=(x + (card_w - 278) // 2, card_y + 25))
        draw = ImageDraw.Draw(sheet)
        draw.text((x + 28, card_y + 321), f"0{i + 1}", font=num_font, fill=coral)
        draw.text((x + 28, card_y + 354), title, font=card_title_font, fill=ink)
        # Style tag
        tag_w = int(draw.textlength(tag, font=tag_font))
        draw.rounded_rectangle((x + 28, card_y + 409, x + 28 + tag_w + 26, card_y + 442),
                               radius=16, fill=(27, 39, 58, 255))
        draw.text((x + 41, card_y + 416), tag, font=tag_font, fill=(250, 246, 237, 255))
        draw_wrapped(draw, caption, x + 28, card_y + 463, cap_font, muted, 29)

        # Small-size strip on a quiet inset background.
        strip_y = card_y + 577
        draw.rounded_rectangle((x + 24, strip_y, x + card_w - 24, strip_y + 102), radius=18,
                               fill=(241, 236, 227, 255))
        draw.text((x + 40, strip_y + 10), "小尺寸预览", font=mini_font, fill=muted)
        sx = x + 40
        for size in (58, 38, 26):
            small = icon.resize((size, size), RESAMPLE)
            sheet.alpha_composite(small, dest=(sx, strip_y + 69 - size // 2))
            sx += size + 19
        draw = ImageDraw.Draw(sheet)
        draw.text((x + card_w - 40, strip_y + 70), "58 / 38 / 26", font=fit_font(FONT_LATIN, 14),
                  fill=(140, 146, 154, 255), anchor="ra")

    draw.text((62, 920), "配色延续现有软件的墨蓝、象牙白与珊瑚橙；五版在材质、构图和气质上各自独立。", font=fit_font(FONT_REGULAR, 19), fill=(120, 127, 137, 255))
    return sheet


def main() -> None:
    icon_01_soft3d()
    icon_02_paper_flat()
    icon_03_swiss_menu()
    icon_04_aurora_glass()
    icon_05_ink_gold_seal()
    icons = [Image.open(OUT / item[0]).convert("RGBA") for item in CONCEPTS]
    sheet = make_preview(icons)
    sheet.save(OUT / "preview-sheet.png", optimize=True)
    for item in CONCEPTS:
        img = Image.open(OUT / item[0])
        print(f"{item[0]}  {img.size}  {img.mode}")
    print(f"preview-sheet.png  {sheet.size}  {sheet.mode}")


if __name__ == "__main__":
    main()
