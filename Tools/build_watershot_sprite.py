import math
from pathlib import Path
from PIL import Image, ImageDraw

OUT_DIR = Path(r"C:\Users\Administrator\Desktop\Model_Game\CaBanNuoc")
ART_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af")

SHEET_W = 3600
SHEET_H = 1536
CELL_W = 900
NUM_FRAMES = 4


def draw_watershot_frame(idx: int) -> Image.Image:
    """Draw 1 frame of a 2x-supersampled compact ~2.5:1 cel-shaded water bolt pointing RIGHT."""
    band_w, band_h = CELL_W, 420
    ss = 2
    img = Image.new("RGBA", (band_w * ss, band_h * ss), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    phase = 2.0 * math.pi * idx / NUM_FRAMES
    cx = (band_w * ss) * 0.5 + 35  # leave trail space on left, nose sharp on right
    cy = (band_h * ss) * 0.5

    # Colors: bold flat 2-tone cel shading, uniform dark-teal/brown outline, NO soft airbrush
    OUTLINE = (24, 38, 44, 255)
    OCEAN_DARK = (14, 116, 184, 255)
    CYAN_MID = (44, 226, 255, 255)
    FOAM_WHITE = (240, 255, 255, 255)

    # Torpedo bolt (~410x164 in 1x -> 820x328 in 2x):
    # Nose at x = cx + 335, rear core at x = cx - 230, trailing splash fins back to cx - 350
    w_sin = math.sin(phase)
    w_cos = math.cos(phase)

    # Sleek curved aerodynamic water-bolt silhouette (~2.5:1)
    outer_poly = [
        (cx + 340, cy),                                      # sharp leading tip
        (cx + 235, cy - 52 - 4 * w_sin),
        (cx + 100, cy - 88 - 5 * w_cos),
        (cx - 55, cy - 96 + 6 * w_sin),
        (cx - 195, cy - 118 - 10 * w_cos),                   # upper tail wave curl
        (cx - 148, cy - 52 + 5 * w_sin),
        (cx - 305 - 16 * w_sin, cy - 12 + 8 * w_cos),        # rear center jet spike
        (cx - 152, cy + 48 - 5 * w_sin),
        (cx - 210, cy + 112 + 10 * w_cos),                   # lower tail wave curl
        (cx - 55, cy + 94 - 6 * w_sin),
        (cx + 100, cy + 86 + 5 * w_cos),
        (cx + 235, cy + 50 + 4 * w_sin),
    ]
    draw.polygon(outer_poly, fill=OCEAN_DARK)
    draw.line(outer_poly + [outer_poly[0]], fill=OUTLINE, width=10, joint="curve")

    # Bright vibrant cyan inner torpedo body
    inner_poly = [
        (cx + 314, cy),
        (cx + 210, cy - 34 - 3 * w_sin),
        (cx + 85, cy - 62 - 4 * w_cos),
        (cx - 55, cy - 66 + 5 * w_sin),
        (cx - 148, cy - 72 - 7 * w_cos),
        (cx - 115, cy - 28),
        (cx - 225 - 10 * w_sin, cy),
        (cx - 115, cy + 28),
        (cx - 148, cy + 68 + 7 * w_cos),
        (cx - 55, cy + 64 - 5 * w_sin),
        (cx + 85, cy + 60 + 4 * w_cos),
        (cx + 210, cy + 32 + 3 * w_sin),
    ]
    draw.polygon(inner_poly, fill=CYAN_MID)

    # Scrolling water rings strictly contained inside torpedo inner hull
    scroll_step = (idx / float(NUM_FRAMES)) * 135.0
    for k in range(3):
        rx = cx + 150 - k * 135 - scroll_step
        if rx < cx - 150:
            rx += 405
        # Envelope strictly capped inside nose & body contour
        ry_end = max(14.0, min(62.0, (cx + 255 - (rx + 22)) * 0.24))
        ry_mid = ry_end * 0.42
        ring_pts = [
            (rx + 20, cy - ry_end),
            (rx - 12, cy - ry_mid),
            (rx - 22, cy),
            (rx - 12, cy + ry_mid),
            (rx + 20, cy + ry_end),
        ]
        draw.line(ring_pts, fill=OCEAN_DARK, width=13, joint="curve")
        draw.line([(px + 9, py) for px, py in ring_pts], fill=FOAM_WHITE, width=6, joint="curve")

    # Frame 2 (index 2): secondary foam curl cleanly inside mid-body
    if idx == 2:
        curl = [
            (cx + 45, cy - 60),
            (cx + 8, cy - 24),
            (cx - 12, cy + 8),
            (cx + 18, cy + 50),
            (cx + 55, cy + 60),
        ]
        draw.line(curl, fill=FOAM_WHITE, width=9, joint="curve")

    # Leading bright white-cyan tip highlight strictly inside nose
    tip_scale = 1.14 if idx == 2 else (1.07 if idx in (1, 3) else 1.0)
    tip_poly = [
        (cx + 320, cy),
        (cx + 320 - 115 * tip_scale, cy - 24 * tip_scale),
        (cx + 320 - 80 * tip_scale, cy),
        (cx + 320 - 115 * tip_scale, cy + 24 * tip_scale),
    ]
    draw.polygon(tip_poly, fill=FOAM_WHITE)

    # 5 seamless looping trailing cel-shaded water droplets behind the tail
    for d in range(5):
        u_loop = ((d * 0.23) + (idx / float(NUM_FRAMES))) % 1.0
        dx_d = cx - 295 - u_loop * 225
        dy_d = cy + math.sin(d * 2.1 + phase) * 86
        rx_d = int((18 + 14 * (1.0 - abs(u_loop - 0.35))) * (1.25 if idx == 1 else 1.0))
        ry_d = max(8, int(rx_d * 0.52))
        bbox = [dx_d - rx_d, dy_d - ry_d, dx_d + rx_d, dy_d + ry_d]
        draw.ellipse(bbox, fill=CYAN_MID if d % 2 == 0 else OCEAN_DARK, outline=OUTLINE, width=7)
        draw.ellipse([dx_d - rx_d * 0.4, dy_d - ry_d * 0.4, dx_d + rx_d * 0.35, dy_d + ry_d * 0.25], fill=FOAM_WHITE)

    return img.resize((band_w, band_h), Image.Resampling.LANCZOS)


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    ART_DIR.mkdir(parents=True, exist_ok=True)

    sheet = Image.new("RGBA", (SHEET_W, SHEET_H), (0, 0, 0, 0))
    gif_frames = []
    strip = Image.new("RGB", (360 * NUM_FRAMES, 168), (42, 48, 46))

    y_paste = (SHEET_H - 420) // 2  # centered vertically at cy = 768

    for f in range(NUM_FRAMES):
        band = draw_watershot_frame(f)
        sheet.paste(band, (f * CELL_W, y_paste), band)

        # GIF & strip cropped cleanly around the horizontal centerline so bolt looks large and clear
        gw, gh = 450, 210
        gbg = Image.new("RGBA", (gw, gh), (42, 48, 46, 255))
        sm = band.resize((gw, gh), Image.Resampling.LANCZOS)
        gbg = Image.alpha_composite(gbg, sm).convert("RGB")
        gif_frames.append(gbg.quantize(colors=256, method=Image.Quantize.MEDIANCUT))

        st_sm = band.resize((360, 168), Image.Resampling.LANCZOS)
        strip.paste(st_sm, (f * 360, 0), st_sm)

    sheet_path = OUT_DIR / "WaterShot.png"
    gif_path = OUT_DIR / "WaterShot_preview.gif"
    strip_path = ART_DIR / "watershot_strip.png"
    art_gif = ART_DIR / "watershot_preview.gif"

    sheet.save(sheet_path)
    gif_frames[0].save(gif_path, save_all=True, append_images=gif_frames[1:], duration=90, loop=0)
    gif_frames[0].save(art_gif, save_all=True, append_images=gif_frames[1:], duration=90, loop=0)
    strip.save(strip_path)

    print(f"Saved:\n  {sheet_path} ({sheet.size}, 4 frames @ {CELL_W}x{SHEET_H})\n  {gif_path}")


if __name__ == "__main__":
    main()
