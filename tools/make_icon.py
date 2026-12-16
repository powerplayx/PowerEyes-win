"""Generate the PowerEyes application icon (resources/powereyes.ico)."""
import os
from PIL import Image, ImageDraw, ImageFilter

S = 1024


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


def linear_gradient(size, c1, c2, diagonal=True):
    w, h = size
    img = Image.new("RGB", size)
    px = img.load()
    for y in range(h):
        for x in range(w):
            t = (x / max(1, w - 1) + y / max(1, h - 1)) / 2 if diagonal else y / max(1, h - 1)
            px[x, y] = lerp(c1, c2, t)
    return img


def bezier(p0, p1, p2, p3, n=40):
    pts = []
    for i in range(n + 1):
        t = i / n
        mt = 1 - t
        x = mt**3 * p0[0] + 3 * mt * mt * t * p1[0] + 3 * mt * t * t * p2[0] + t**3 * p3[0]
        y = mt**3 * p0[1] + 3 * mt * mt * t * p1[1] + 3 * mt * t * t * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def eye_path():
    left, right = (156, 512), (868, 512)
    top = bezier(left, (290, 326), (430, 270), (512, 270))
    top += bezier((512, 270), (594, 270), (734, 326), right)[1:]
    bottom = bezier(right, (734, 698), (594, 754), (512, 754))
    bottom += bezier((512, 754), (430, 754), (290, 698), left)[1:]
    return [(int(x), int(y)) for x, y in top + bottom]


def rounded_mask(size, radius, supersample=2):
    m = Image.new("L", (size * supersample, size * supersample), 0)
    ImageDraw.Draw(m).rounded_rectangle(
        [0, 0, size * supersample - 1, size * supersample - 1], radius * supersample, fill=255)
    return m.resize((size, size), Image.LANCZOS)


def make_base():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # Background gradient
    bg = linear_gradient((S, S), (8, 15, 27), (17, 38, 61)).convert("RGBA")
    mask = rounded_mask(S, 218)
    img.paste(bg, (0, 0), mask)
    # Soft top highlight
    hl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(hl).ellipse([-260, -520, S + 260, 380], fill=(58, 180, 255, 28))
    hl = hl.filter(ImageFilter.GaussianBlur(60))
    img = Image.alpha_composite(img, Image.composite(hl, Image.new("RGBA", hl.size, (0, 0, 0, 0)), mask))
    # Border
    border = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(border).rounded_rectangle([7, 7, S - 8, S - 8], 212, outline=(70, 142, 180, 150), width=9)
    img = Image.alpha_composite(img, border)
    return img, mask


def draw_eye(img, mask):
    path = eye_path()
    # Outer glow
    glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(glow).polygon(path, fill=(47, 224, 208, 150))
    glow = glow.filter(ImageFilter.GaussianBlur(34))
    img = Image.alpha_composite(img, Image.composite(glow, Image.new("RGBA", glow.size, (0, 0, 0, 0)), mask))

    # Sclera with soft white-cyan gradient
    sclera = linear_gradient((S, S), (250, 254, 255), (189, 233, 255)).convert("RGBA")
    mask_eye = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask_eye).polygon(path, fill=255)
    img.paste(sclera, (0, 0), mask_eye)
    d = ImageDraw.Draw(img)

    # Soft shade under the upper lid
    lid = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(lid).polygon(path, fill=(8, 32, 56, 0))
    top_shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(top_shadow).polygon(
        [(156, 512), (290, 326), (430, 270), (512, 270), (594, 270), (734, 326), (868, 512),
         (760, 420), (512, 352), (264, 420)], fill=(5, 28, 52, 42))
    top_shadow = top_shadow.filter(ImageFilter.GaussianBlur(10))
    img = Image.alpha_composite(img, Image.composite(top_shadow, Image.new("RGBA", top_shadow.size, (0, 0, 0, 0)), mask_eye))
    d = ImageDraw.Draw(img)

    # Iris
    ir = 172
    iris = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    grad = linear_gradient((ir * 2, ir * 2), (49, 235, 205), (43, 142, 255), diagonal=True).convert("RGBA")
    cm = Image.new("L", (ir * 2, ir * 2), 0)
    ImageDraw.Draw(cm).ellipse([0, 0, ir * 2 - 1, ir * 2 - 1], fill=255)
    iris.paste(grad, (512 - ir, 512 - ir), cm)
    d = ImageDraw.Draw(iris)
    d.ellipse([512 - ir, 512 - ir, 512 + ir, 512 + ir], outline=(7, 26, 44, 235), width=16)
    # Iris rings
    d.ellipse([512 - 132, 512 - 132, 512 + 132, 512 + 132], outline=(255, 255, 255, 38), width=7)
    img = Image.alpha_composite(img, iris)
    d = ImageDraw.Draw(img)

    # Pupil
    d.ellipse([512 - 84, 512 - 84, 512 + 84, 512 + 84], fill=(5, 17, 31, 255))
    # Pupil inner ring glint
    d.arc([512 - 70, 512 - 70, 512 + 70, 512 + 70], 200, 320, fill=(80, 180, 230, 120), width=8)
    # Highlights
    d.ellipse([436, 430, 500, 494], fill=(255, 255, 255, 235))
    d.ellipse([548, 548, 574, 574], fill=(255, 255, 255, 150))

    # Thin outline around the eyelid for crispness at small sizes
    outline = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(outline).line(path + [path[0]], fill=(8, 30, 52, 90), width=10, joint="curve")
    img = Image.alpha_composite(img, outline)
    return img


def main():
    img, mask = make_base()
    img = draw_eye(img, mask)
    img.save("docs/icon.png")
    os.makedirs("resources", exist_ok=True)
    img.save("resources/powereyes.ico", format="ICO",
             sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)])
    print("icon written")


if __name__ == "__main__":
    main()
