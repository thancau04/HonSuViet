import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

BG_SRC = r"C:\Users\Administrator\Desktop\Model_Game\Map\BG_Riverside_TanVien.png"
GRASS_SRC = r"C:\Users\Administrator\Desktop\Model_Game\Map\Riverside_Grass_Sheet.png"

BG_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\Background\BG_Riverside_TanVien_Clean.png"
PROPS_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\Background\Props"
PREVIEW_OUT = r"C:\Users\Administrator\.gemini\antigravity\brain\a5ee2026-a766-439b-a3e8-048bd439b35d\scratch\riverside_sprites_preview.png"


def detect_bg(rgb: np.ndarray) -> np.ndarray:
    border = np.concatenate([rgb[0, :], rgb[-1, :], rgb[:, 0], rgb[:, -1]], axis=0)
    return np.median(border, axis=0).astype(np.int16)


def flood_fill_from_seeds(cand: np.ndarray, seeds: list) -> np.ndarray:
    h, w = cand.shape
    vis = np.zeros((h, w), dtype=bool)
    q = deque()
    for y, x in seeds:
        if 0 <= y < h and 0 <= x < w and cand[y, x] and not vis[y, x]:
            vis[y, x] = True
            q.append((int(y), int(x)))
    while q:
        cy, cx = q.popleft()
        if cy > 0 and cand[cy - 1, cx] and not vis[cy - 1, cx]:
            vis[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and cand[cy + 1, cx] and not vis[cy + 1, cx]:
            vis[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and cand[cy, cx - 1] and not vis[cy, cx - 1]:
            vis[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and cand[cy, cx + 1] and not vis[cy, cx + 1]:
            vis[cy, cx + 1] = True
            q.append((cy, cx + 1))
    return vis


def dilate4(mask: np.ndarray) -> np.ndarray:
    d = mask.copy()
    d[1:, :] |= mask[:-1, :]
    d[:-1, :] |= mask[1:, :]
    d[:, 1:] |= mask[:, :-1]
    d[:, :-1] |= mask[:, 1:]
    return d


def process_bg():
    im = Image.open(BG_SRC).convert("RGBA")
    w, h = im.size
    # Crop top y = 0..1408 (removing bottom 128px / 8.33% brown dirt bank & shoreline outline)
    crop_h = min(1408, h)
    clean = im.crop((0, 0, w, crop_h))
    os.makedirs(os.path.dirname(BG_OUT), exist_ok=True)
    clean.save(BG_OUT)
    arr = np.array(clean)
    bot_med = np.median(arr[-1, :, :3], axis=0).astype(int)
    print(f"BG_Riverside_TanVien_Clean.png: {clean.size}, bottom row median RGB={bot_med}")


def key_outer_and_pockets(crop_rgba: np.ndarray, bg: np.ndarray, pocket_y_limit_frac: float = 1.0) -> Image.Image:
    h, w, _ = crop_rgba.shape
    rgb = crop_rgba[:, :, :3].astype(np.int16)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    alpha = crop_rgba[:, :, 3] > 0
    pocket_zone = np.arange(h)[:, None] < int(round(h * pocket_y_limit_frac))
    # Clear enclosed gray background pockets (wider tolerance for slightly shaded/compressed gaps)
    pockets = alpha & pocket_zone & (diff <= 22) & (chroma <= 15)

    out = crop_rgba.copy()
    if np.any(pockets):
        out[pockets, 3] = 0
        # 2-pass anti-halo fringe cleanup around cleared pockets
        p_dil = dilate4(pockets)
        fringe1 = (out[:, :, 3] > 0) & pocket_zone & p_dil & (diff <= 34) & (chroma <= 20)
        out[fringe1, 3] = 0
        p_dil2 = dilate4(pockets | fringe1)
        fringe2 = (out[:, :, 3] > 0) & pocket_zone & p_dil2 & (diff <= 28) & (chroma <= 16)
        out[fringe2, 3] = 0
    return Image.fromarray(out, "RGBA")


def tight_crop(im: Image.Image, pad_lr_top: int = 4, pad_bot: int = 0) -> Image.Image:
    arr = np.array(im)
    a = arr[:, :, 3] > 0
    ys = np.flatnonzero(np.any(a, axis=1))
    xs = np.flatnonzero(np.any(a, axis=0))
    y0, y1 = int(ys[0]), int(ys[-1])
    x0, x1 = int(xs[0]), int(xs[-1])
    cropped = im.crop((x0, y0, x1 + 1, y1 + 1))
    if pad_lr_top == 0 and pad_bot == 0:
        return cropped
    canvas = Image.new("RGBA", (cropped.width + 2 * pad_lr_top, cropped.height + pad_lr_top + pad_bot), (0, 0, 0, 0))
    canvas.alpha_composite(cropped, (pad_lr_top, pad_lr_top))
    return canvas


def process_grass_sheet():
    arr = np.array(Image.open(GRASS_SRC).convert("RGBA"))
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    bg_cand = (diff <= 18) & (chroma <= 14)
    seeds = []
    for x in range(w):
        seeds.append((0, x))
        seeds.append((h - 1, x))
    for y in range(h):
        seeds.append((y, 0))
        seeds.append((y, w - 1))

    outer_bg = flood_fill_from_seeds(bg_cand, seeds)
    fg = ~outer_bg

    keyed = arr.copy()
    keyed[~fg, 3] = 0

    bg_dil = dilate4(outer_bg)
    edge_neutral = fg & bg_dil & (diff <= 28) & (chroma <= 18)
    keyed[edge_neutral, 3] = 0

    alpha = keyed[:, :, 3] > 0
    row_sum = alpha.sum(axis=1)
    # Find horizontal empty gap separating top strip and bottom clusters
    empty_rows = [y for y in range(int(0.2 * h), int(0.65 * h)) if row_sum[y] == 0]
    gap_mid = (empty_rows[0] + empty_rows[-1]) // 2

    # 1. Top strip -> Grass_Strip_New.png
    top_a = alpha[:gap_mid, :]
    ty = np.flatnonzero(np.any(top_a, axis=1))
    tx = np.flatnonzero(np.any(top_a, axis=0))
    strip_raw = keyed[int(ty[0]) : int(ty[-1]) + 1, int(tx[0]) : int(tx[-1]) + 1].copy()
    strip_clean = key_outer_and_pockets(strip_raw, bg, pocket_y_limit_frac=1.0)
    # Crop horizontally tightly to the solid opaque bottom-row span (+2px inward) with 0px padding
    sa = np.array(strip_clean)[:, :, 3] > 0
    bot_row_xs = np.flatnonzero(sa[-1, :])
    bx0 = int(bot_row_xs[0]) + 2
    bx1 = int(bot_row_xs[-1]) - 2
    strip_final = strip_clean.crop((bx0, 0, bx1 + 1, strip_clean.height))

    # 2. Bottom row -> 3 objects
    bot_a = alpha[gap_mid:, :]
    col_sum = bot_a.sum(axis=0)
    segs = []
    in_seg = False
    seg_s = 0
    for x in range(w):
        if col_sum[x] > 0 and not in_seg:
            in_seg = True
            seg_s = x
        elif col_sum[x] == 0 and in_seg:
            in_seg = False
            if x - seg_s > 40:
                segs.append((seg_s, x - 1))
    if in_seg and w - seg_s > 40:
        segs.append((seg_s, w - 1))

    if len(segs) != 3:
        raise RuntimeError(f"Expected 3 bottom objects, found {len(segs)}: {segs}")

    bottom_specs = [
        ("Reed_Cluster.png", segs[0], 1.0),
        ("Fern_Clump.png", segs[1], 1.0),
        ("Grass_Tuft_New.png", segs[2], 0.85),
    ]

    os.makedirs(PROPS_OUT, exist_ok=True)
    saved = [("Grass_Strip_New.png", strip_final)]
    strip_final.save(os.path.join(PROPS_OUT, "Grass_Strip_New.png"))
    print(f"Grass_Strip_New.png: {strip_final.size} (bottom_span_crop=[{bx0}..{bx1}])")

    for fname, (x0, x1), pocket_frac in bottom_specs:
        sub_a = bot_a[:, x0 : x1 + 1]
        ys = np.flatnonzero(np.any(sub_a, axis=1))
        y0 = gap_mid + int(ys[0])
        y1 = gap_mid + int(ys[-1])
        crop_rgba = keyed[y0 : y1 + 1, x0 : x1 + 1].copy()
        cleaned = key_outer_and_pockets(crop_rgba, bg, pocket_y_limit_frac=pocket_frac)
        final_im = tight_crop(cleaned, pad_lr_top=4, pad_bot=0)
        final_im.save(os.path.join(PROPS_OUT, fname))
        saved.append((fname, final_im))
        print(f"{fname}: {final_im.size}")

    # Visual preview sheet on dark slate checkerboard
    pw, ph = 1800, 950
    prev = Image.new("RGBA", (pw, ph), (38, 46, 56, 255))
    draw = ImageDraw.Draw(prev)
    for cy in range(0, ph, 24):
        for cx in range(0, pw, 24):
            if ((cx // 24) + (cy // 24)) % 2 == 0:
                draw.rectangle([cx, cy, cx + 23, cy + 23], fill=(48, 58, 70, 255))

    # Top row: Grass_Strip_New scaled to fit width
    s_im = saved[0][1]
    s_scale = min(1720.0 / s_im.width, 320.0 / s_im.height)
    s_rs = s_im.resize((int(s_im.width * s_scale), int(s_im.height * s_scale)), Image.Resampling.LANCZOS)
    prev.alpha_composite(s_rs, ((pw - s_rs.width) // 2, 40))

    # Bottom row: 3 clusters side-by-side
    bx = 60
    for fname, im in saved[1:]:
        sc = min(520.0 / im.width, 460.0 / im.height)
        rs = im.resize((int(im.width * sc), int(im.height * sc)), Image.Resampling.LANCZOS)
        prev.alpha_composite(rs, (bx, ph - 50 - rs.height))
        draw.line([(bx, ph - 50), (bx + rs.width, ph - 50)], fill=(255, 220, 80, 220), width=2)
        bx += 580

    os.makedirs(os.path.dirname(PREVIEW_OUT), exist_ok=True)
    prev.save(PREVIEW_OUT)
    print(f"Saved preview: {PREVIEW_OUT}")


if __name__ == "__main__":
    process_bg()
    process_grass_sheet()
