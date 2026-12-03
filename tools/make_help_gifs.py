# Makes the How-it-works GIFs from assets/help/steps.txt + screenshots recorded from the app.
# usage: python make_help_gifs.py <help folder>
import os, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

help_dir = sys.argv[1]
SCALE = 0.62
tuts = []
for line in open(os.path.join(help_dir, "steps.txt"), encoding="utf-8"):
    line = line.strip()
    if not line or line.startswith("#"):
        continue
    p = line.split("|")
    if p[0] == "tutorial":
        tuts.append({"key": p[1], "title": p[2], "steps": []})
    elif p[0] == "step":
        tuts[-1]["steps"].append((p[1], [int(v) for v in p[2].split(",")], p[3]))

def font(sz, bold=False):
    for f in (["segoeuib.ttf", "bahnschrift.ttf"] if bold else ["segoeui.ttf"]):
        try:
            return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", f), sz)
        except OSError:
            pass
    return ImageFont.load_default()

F_CAP, F_TITLE = font(17), font(15, True)

def wrap(draw, text, fnt, width):
    words, lines, cur = text.split(), [], ""
    for w in words:
        t = (cur + " " + w).strip()
        if draw.textlength(t, font=fnt) > width and cur:
            lines.append(cur); cur = w
        else:
            cur = t
    if cur:
        lines.append(cur)
    return lines

for t in tuts:
    frames, durs = [], []
    n = len(t["steps"])
    for si, (img, (x, y, w, h), cap) in enumerate(t["steps"]):
        base = Image.open(os.path.join(help_dir, img)).convert("RGB")
        W, H = int(base.width * SCALE), int(base.height * SCALE)
        base = base.resize((W, H), Image.LANCZOS)
        x, y, w, h = [int(v * SCALE) for v in (x, y, w, h)]
        dim = Image.new("RGBA", (W, H), (2, 6, 14, 150))
        ImageDraw.Draw(dim).rounded_rectangle([x - 6, y - 6, x + w + 6, y + h + 6], 10, fill=(0, 0, 0, 0))
        lit = base.convert("RGBA"); lit.alpha_composite(dim)
        for k, (grow, alpha) in enumerate([(10, 120), (4, 255), (7, 200), (4, 255)]):
            fr = lit.copy()
            glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            gd = ImageDraw.Draw(glow)
            gd.rounded_rectangle([x - grow, y - grow, x + w + grow, y + h + grow], 12, outline=(34, 211, 255, alpha), width=6)
            fr.alpha_composite(glow.filter(ImageFilter.GaussianBlur(5)))
            ImageDraw.Draw(fr).rounded_rectangle([x - 6, y - 6, x + w + 6, y + h + 6], 10, outline=(34, 211, 255, 255), width=2)
            # caption bar
            d = ImageDraw.Draw(fr)
            lines = wrap(d, cap, F_CAP, W - 160)
            bh = 30 + 24 * len(lines)
            bar = Image.new("RGBA", (W, bh), (6, 14, 28, 235))
            fr.alpha_composite(bar, (0, H - bh))
            d = ImageDraw.Draw(fr)
            d.rectangle([0, H - bh, W, H - bh + 2], fill=(0, 183, 255, 255))
            d.text((18, H - bh + 12), "%s  ·  step %d of %d" % (t["title"].upper(), si + 1, n), font=F_TITLE, fill=(57, 227, 122))
            for li, l in enumerate(lines):
                d.text((18, H - bh + 32 + li * 24 - 6), l, font=F_CAP, fill=(255, 255, 255))
            frames.append(fr.convert("RGB").quantize(colors=200, method=Image.MEDIANCUT))
            durs.append(300 if k < 3 else 2600)
    out = os.path.join(help_dir, t["key"] + ".gif")
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=durs, loop=0, optimize=True)
    print(out, os.path.getsize(out) // 1024, "KB")
