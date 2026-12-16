"""Generate the branded WiX installer banner and dialog images.

Outputs:
  installer/banner.bmp   493 x 58   (top strip on installer dialogs)
  installer/dialog.bmp   493 x 312  (side panel on welcome / finish dialogs)
"""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SS = 3
SEMI = r"C:\Windows\Fonts\seguisb.ttf"
REG = r"C:\Windows\Fonts\segoeui.ttf"
BOLD = r"C:\Windows\Fonts\segoeuib.ttf"


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def gradient(w, h, c1, c2, vertical=True):
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        for x in range(w):
            t = (y / max(1, h - 1)) if vertical else (x / max(1, w - 1))
            px[x, y] = lerp(c1, c2, t)
    return img


def bezier(p0, p1, p2, p3, n=28):
    pts = []
    for i in range(n + 1):
        t = i / n
        mt = 1 - t
        pts.append((
            mt ** 3 * p0[0] + 3 * mt * mt * t * p1[0] + 3 * mt * t * t * p2[0] + t ** 3 * p3[0],
            mt ** 3 * p0[1] + 3 * mt * mt * t * p1[1] + 3 * mt * t * t * p2[1] + t ** 3 * p3[1],
        ))
    return pts


def eye_tile(size):
    n = size * SS
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    mask = Image.new("L", (n, n), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, n - 1, n - 1], radius=int(n * 0.27), fill=255)
    grad = gradient(n, n, (47, 227, 197), (46, 150, 250)).convert("RGBA")
    img.paste(grad, (0, 0), mask)
    # Soft glow
    glow = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    eye_w, eye_h = n * 0.68, n * 0.44
    ex, ey = (n - eye_w) / 2, (n - eye_h) / 2
    left, right = (ex, ey + eye_h / 2), (ex + eye_w, ey + eye_h / 2)
    top = bezier(left, (ex + eye_w * 0.22, ey + eye_h * 0.05), (ex + eye_w * 0.38, ey), (ex + eye_w * 0.5, ey))
    top += bezier((ex + eye_w * 0.5, ey), (ex + eye_w * 0.62, ey), (ex + eye_w * 0.78, ey + eye_h * 0.05), right)[1:]
    bottom = bezier(right, (ex + eye_w * 0.78, ey + eye_h * 0.95), (ex + eye_w * 0.62, ey + eye_h), (ex + eye_w * 0.5, ey + eye_h))
    bottom += bezier((ex + eye_w * 0.5, ey + eye_h), (ex + eye_w * 0.38, ey + eye_h), (ex + eye_w * 0.22, ey + eye_h * 0.95), left)[1:]
    path = [(int(x), int(y)) for x, y in top + bottom]
    ImageDraw.Draw(glow).polygon(path, fill=(5, 25, 36, 210))
    img = Image.alpha_composite(img, glow)
    d = ImageDraw.Draw(img)
    cx, cy = n / 2, n / 2
    iris = n * 0.145
    d.ellipse([cx - iris, cy - iris, cx + iris, cy + iris], fill=(248, 253, 255, 245))
    pupil = iris * 0.52
    d.ellipse([cx - pupil, cy - pupil, cx + pupil, cy + pupil], fill=(6, 24, 40, 255))
    hi = iris * 0.30
    d.ellipse([cx - iris * 0.55 - hi / 2, cy - iris * 0.60 - hi / 2, cx - iris * 0.55 + hi / 2, cy - iris * 0.60 + hi / 2], fill=(255, 255, 255, 235))
    return img.resize((size, size), Image.LANCZOS)


def soft_ellipse(layer, box, color, blur):
    ImageDraw.Draw(layer).ellipse(box, fill=color)
    return layer.filter(ImageFilter.GaussianBlur(blur))


def make_banner():
    W, H = 493, 58
    Ws, Hs = W * SS, H * SS
    bg = gradient(Ws, Hs, (8, 16, 29), (17, 35, 56), vertical=False).convert("RGBA")
    glow = soft_ellipse(Image.new("RGBA", (Ws, Hs), (0, 0, 0, 0)), (-80, -120, 220, 120), (47, 227, 197, 70), 34 * SS)
    bg = Image.alpha_composite(bg, glow)
    tile = eye_tile(42).resize((42 * SS, 42 * SS), Image.LANCZOS)
    bg.alpha_composite(tile, (16 * SS, 8 * SS))
    d = ImageDraw.Draw(bg)
    f_title = ImageFont.truetype(SEMI, 21 * SS)
    d.text((68 * SS, 8 * SS), "PowerEyes", font=f_title, fill=(234, 243, 252, 255))
    f_sub = ImageFont.truetype(BOLD, 8 * SS)
    x = 69 * SS
    for ch in "LAN DISCOVERY SUITE":
        d.text((x, 37 * SS), ch, font=f_sub, fill=(48, 227, 197, 255))
        x += d.textlength(ch, font=f_sub) + 1.0 * SS
    f_tag = ImageFont.truetype(REG, 11 * SS)
    tag = "LAN device scanner for Windows"
    tw = d.textlength(tag, font=f_tag)
    d.text((W * SS - 16 * SS - tw, 23 * SS), tag, font=f_tag, fill=(154, 173, 197, 255))
    bg = bg.convert("RGB").resize((W, H), Image.LANCZOS)
    bg.save("installer/banner.bmp", format="BMP")


def make_dialog():
    W, H = 493, 312
    Ws, Hs = W * SS, H * SS
    bg = gradient(Ws, Hs, (8, 14, 24), (15, 34, 54), vertical=True).convert("RGBA")
    # Soft teal glow top-left
    glow = soft_ellipse(Image.new("RGBA", (Ws, Hs), (0, 0, 0, 0)), (-190, -250, 430, 180), (48, 227, 197, 65), 52 * SS)
    bg = Image.alpha_composite(bg, glow)
    # Decorative radar rings on the right
    rings = Image.new("RGBA", (Ws, Hs), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rings)
    cx, cy = 402 * SS, 92 * SS
    for r in (34, 68, 104, 142):
        rr = r * SS
        rd.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], outline=(70, 150, 180, 60), width=max(1, 1 * SS))
    for i in range(32):
        a0 = -95 + i * 2.6
        rd.pieslice([cx - 142 * SS, cy - 142 * SS, cx + 142 * SS, cy + 142 * SS], a0, a0 + 2.6, fill=(48, 227, 197, 10))
    bg = Image.alpha_composite(bg, rings)

    tile = eye_tile(104).resize((104 * SS, 104 * SS), Image.LANCZOS)
    bg.alpha_composite(tile, (38 * SS, 38 * SS))
    d = ImageDraw.Draw(bg)
    # Accent rule
    d.rounded_rectangle([40 * SS, 166 * SS, 82 * SS, 169 * SS], radius=2 * SS, fill=(48, 227, 197, 255))
    f_title = ImageFont.truetype(SEMI, 36 * SS)
    d.text((38 * SS, 174 * SS), "PowerEyes", font=f_title, fill=(234, 243, 252, 255))
    f_tag = ImageFont.truetype(REG, 14 * SS)
    d.text((40 * SS, 226 * SS), "See every device on your LAN.", font=f_tag, fill=(201, 216, 234, 255))
    f_feat = ImageFont.truetype(BOLD, 10 * SS)
    features = "DISCOVER   \u00b7   FINGERPRINT   \u00b7   INSPECT"
    d.text((40 * SS, 254 * SS), features, font=f_feat, fill=(48, 227, 197, 235))
    f_foot = ImageFont.truetype(REG, 10 * SS)
    d.text((40 * SS, 280 * SS), "Windows 10 / 11  \u00b7  Dark & Light themes  \u00b7  Portable and MSI install", font=f_foot, fill=(130, 150, 176, 255))
    # Thin bottom accent fade line
    d.rectangle([0, Hs - 3 * SS, Ws, Hs], fill=(24, 48, 70, 255))
    bg = bg.convert("RGB").resize((W, H), Image.LANCZOS)
    bg.save("installer/dialog.bmp", format="BMP")


if __name__ == "__main__":
    os.makedirs("installer", exist_ok=True)
    make_banner()
    make_dialog()
    print("installer artwork written")
