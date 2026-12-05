#!/usr/bin/env python3
"""Build BatteryMeter by GrafiGrow Store visual assets (v1.0.0).

Same family pipeline as the sibling apps (see
~/workspace/tools-income-plan/store-assets/build_icons.py):
- Dark rounded square #0E141B (SysMeter body), cyan #22D3EE border.
- Battery glyph: white outline + green #34D399 charge fill (~80%) + tip.
  Distinct from NetSpeedMeter's arrows and SysMeter's bars; reads as a
  battery even at 44px. Vector-style PIL drawing only — no photographic
  content, no text inside the icon glyph itself.
- Drawn at 2048 supersample, downscaled with LANCZOS.

Emits into ~/workspace/tools-income-plan/batterymeter/store-assets/:
  icon-512, icon-300, tile-310, tile-150, tile-71, tile-44, logo-50,
  tile-wide-310x150, splash-620x300, banner-1280x640.
"""
from PIL import Image, ImageDraw, ImageFont
import os

OUT = os.path.expanduser("~/workspace/tools-income-plan/batterymeter/store-assets")

SS = 2048  # supersample size

BODY = (0x0E, 0x14, 0x1B, 255)      # dark rounded-square body (SysMeter)
BORDER = (0x22, 0xD3, 0xEE, 255)    # cyan border
GREEN = (0x34, 0xD3, 0x99, 255)     # charge fill green
WHITE = (255, 255, 255, 255)
BG = (0x0A, 0x0F, 0x14, 255)        # dark tile / splash / banner background
SUB = (0xC7, 0xD0, 0xD8, 255)       # muted subtitle grey

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT_REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"

TITLE = "BatteryMeter by GrafiGrow"
TAGLINE = "Know your laptop battery's real health"


def draw_batterymeter(size=SS):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pad = size * 0.03
    r = size * 0.22
    bw = int(size * 0.045)
    # body: dark rounded square + cyan border (family style)
    d.rounded_rectangle([pad, pad, size - pad, size - pad], radius=r,
                        fill=BODY, outline=BORDER, width=bw)
    inner = size - 2 * pad
    # --- battery glyph, centred as one unit (body + tip) ---
    body_w = inner * 0.66
    body_h = inner * 0.44
    tip_w = inner * 0.055
    tip_h = inner * 0.20
    tip_gap = inner * 0.02
    total_w = body_w + tip_gap + tip_w
    x0 = (size - total_w) / 2
    x1 = x0 + body_w
    y0 = (size - body_h) / 2
    y1 = y0 + body_h
    tip_x0 = x1 + tip_gap
    tip_x1 = tip_x0 + tip_w
    tip_y0 = (size - tip_h) / 2
    tip_y1 = tip_y0 + tip_h
    # outline: thick white rounded rect so it survives down to 44px
    ow = int(inner * 0.038)
    d.rounded_rectangle([x0, y0, x1, y1], radius=int(body_h * 0.14),
                        outline=WHITE, width=ow)
    # tip: small solid white rounded rect on the right
    d.rounded_rectangle([tip_x0, tip_y0, tip_x1, tip_y1],
                        radius=int(tip_h * 0.28), fill=WHITE)
    # charge fill: green, ~80% of the interior width, inset from the outline
    inset = ow + int(inner * 0.012)
    fx0 = x0 + inset
    fy0 = y0 + inset
    fy1 = y1 - inset
    avail_w = (x1 - inset) - fx0
    fx1 = fx0 + avail_w * 0.80
    d.rounded_rectangle([fx0, fy0, fx1, fy1], radius=int((fy1 - fy0) * 0.16),
                        fill=GREEN)
    return im


def save_tiles(master):
    os.makedirs(OUT, exist_ok=True)
    # square tiles from the master
    for name, s in [("icon-512", 512), ("icon-300", 300), ("tile-310", 310),
                    ("tile-150", 150), ("tile-71", 71), ("tile-44", 44),
                    ("logo-50", 50)]:
        master.resize((s, s), Image.LANCZOS).save(os.path.join(OUT, f"{name}.png"))
    # wide tile 310x150: dark bg, icon left, name right on two lines
    # (same layout as the sibling wide tiles)
    wide = Image.new("RGBA", (310, 150), BG)
    wd = ImageDraw.Draw(wide)
    icon_small = master.resize((80, 80), Image.LANCZOS)
    wide.paste(icon_small, (14, 35), icon_small)
    f1 = ImageFont.truetype(FONT, 20)
    f2 = ImageFont.truetype(FONT, 20)
    wd.text((108, 49), "BatteryMeter", font=f1, fill=WHITE)
    wd.text((108, 75), "by GrafiGrow", font=f2, fill=WHITE)
    wide.save(os.path.join(OUT, "tile-wide-310x150.png"))
    # splash 620x300: dark bg, icon centred, full name + tagline below
    splash = Image.new("RGBA", (620, 300), BG)
    sd = ImageDraw.Draw(splash)
    icon_mid = master.resize((140, 140), Image.LANCZOS)
    splash.paste(icon_mid, (240, 30), icon_mid)
    f2_size = 44
    while f2_size > 20:
        f2 = ImageFont.truetype(FONT, f2_size)
        if sd.textlength(TITLE, font=f2) <= 560:
            break
        f2_size -= 1
    tw = sd.textlength(TITLE, font=f2)
    sd.text(((620 - tw) / 2, 190), TITLE, font=f2, fill=WHITE)
    f3 = ImageFont.truetype(FONT, 22)
    tw3 = sd.textlength(TAGLINE, font=f3)
    sd.text(((620 - tw3) / 2, 245), TAGLINE, font=f3, fill=SUB)
    splash.save(os.path.join(OUT, "splash-620x300.png"))
    # banner 1280x640: Store banner — dark bg, icon centred, full name + tagline
    banner = Image.new("RGBA", (1280, 640), BG)
    bd = ImageDraw.Draw(banner)
    icon_big = master.resize((220, 220), Image.LANCZOS)
    banner.paste(icon_big, ((1280 - 220) // 2, 70), icon_big)
    bsize = 64
    while bsize > 32:
        bf = ImageFont.truetype(FONT, bsize)
        if bd.textlength(TITLE, font=bf) <= 1180:
            break
        bsize -= 1
    btw = bd.textlength(TITLE, font=bf)
    bd.text(((1280 - btw) / 2, 330), TITLE, font=bf, fill=WHITE)
    bf2 = ImageFont.truetype(FONT_REG, 32)
    btw2 = bd.textlength(TAGLINE, font=bf2)
    bd.text(((1280 - btw2) / 2, 430), TAGLINE, font=bf2, fill=SUB)
    banner.save(os.path.join(OUT, "banner-1280x640.png"))


def main():
    master = draw_batterymeter().resize((512, 512), Image.LANCZOS)
    save_tiles(master)
    print("built batterymeter ->", OUT)


if __name__ == "__main__":
    main()
