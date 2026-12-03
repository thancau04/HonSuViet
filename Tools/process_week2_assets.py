import os
import shutil
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

MAP_SRC = r"C:\Users\Administrator\Desktop\Model_Game\Map"
SONTINH_SRC = r"C:\Users\Administrator\Desktop\Model_Game\SonTinh"

ENV_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\Environment"
VFX_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\VFX"
SONTINH_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Sprites\SonTinh"
PREVIEW_DIR = r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af\scratch\week2_polish_check"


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


def outer_flood_key(arr: np.ndarray, extra_seeds=None, clear_corner_wm=True) -> np.ndarray:
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    bg_cand = (diff <= 16) & (chroma <= 12)
    if clear_corner_wm:
        min_rgb = np.min(rgb, axis=2)
        wm = (np.arange(h)[:, None] >= h - 140) & (np.arange(w)[None, :] >= w - 140) & (chroma <= 16) & (min_rgb >= bg[0] - 25)
        bg_cand |= wm

    seeds = []
    for x in range(w):
        seeds.append((0, x))
        seeds.append((h - 1, x))
    for y in range(h):
        seeds.append((y, 0))
        seeds.append((y, w - 1))
    if extra_seeds:
        for sy, sx in extra_seeds:
            if bg_cand[sy, sx]:
                seeds.append((sy, sx))

    outer_bg = flood_fill_from_seeds(bg_cand, seeds)
    fg = ~outer_bg
    if clear_corner_wm:
        fg &= ~((np.arange(h)[:, None] >= h - 140) & (np.arange(w)[None, :] >= w - 140) & (chroma <= 16) & (np.min(rgb, axis=2) >= bg[0] - 25))

    out = arr.copy()
    out[~fg, 3] = 0

    bg_dil = outer_bg.copy()
    bg_dil[1:, :] |= outer_bg[:-1, :]
    bg_dil[:-1, :] |= outer_bg[1:, :]
    bg_dil[:, 1:] |= outer_bg[:, :-1]
    bg_dil[:, :-1] |= outer_bg[:, 1:]
    edge_neutral = fg & bg_dil & (diff <= 26) & (chroma <= 18)
    out[edge_neutral, 3] = 0
    return out


def fast_cc(mask: np.ndarray):
    h, w = mask.shape
    labels = np.zeros((h, w), dtype=np.int32)
    cur = 0
    ys, xs = np.nonzero(mask)
    for y, x in zip(ys, xs):
        if labels[y, x] != 0:
            continue
        cur += 1
        q = deque([(int(y), int(x))])
        labels[y, x] = cur
        while q:
            cy, cx = q.popleft()
            if cy > 0 and mask[cy - 1, cx] and labels[cy - 1, cx] == 0:
                labels[cy - 1, cx] = cur
                q.append((cy - 1, cx))
            if cy + 1 < h and mask[cy + 1, cx] and labels[cy + 1, cx] == 0:
                labels[cy + 1, cx] = cur
                q.append((cy + 1, cx))
            if cx > 0 and mask[cy, cx - 1] and labels[cy, cx - 1] == 0:
                labels[cy, cx - 1] = cur
                q.append((cy, cx - 1))
            if cx + 1 < w and mask[cy, cx + 1] and labels[cy, cx + 1] == 0:
                labels[cy, cx + 1] = cur
                q.append((cy, cx + 1))
    return labels, cur


def split_by_valleys(rgba: np.ndarray, n_frames: int):
    alpha = rgba[:, :, 3] > 0
    h, w = alpha.shape
    col = alpha.sum(axis=0)
    cuts = [0]
    for i in range(1, n_frames):
        c0 = int(i * w / n_frames - w / (n_frames * 3))
        c1 = int(i * w / n_frames + w / (n_frames * 3))
        best = c0 + int(np.argmin(col[c0 : c1 + 1]))
        cuts.append(best)
    cuts.append(w)

    frames = []
    for i in range(n_frames):
        x0, x1 = cuts[i], cuts[i + 1]
        sub = alpha[:, x0:x1]
        ys = np.flatnonzero(np.any(sub, axis=1))
        xs = np.flatnonzero(np.any(sub, axis=0))
        y0, y1 = int(ys[0]), int(ys[-1])
        tx0, tx1 = x0 + int(xs[0]), x0 + int(xs[-1])
        crop = rgba[y0 : y1 + 1, tx0 : tx1 + 1].copy()
        frames.append({"img": Image.fromarray(crop, "RGBA"), "x0": tx0, "y0": y0, "x1": tx1, "y1": y1})
    return frames, cuts


def process_endgate():
    arr = np.array(Image.open(os.path.join(MAP_SRC, "EndGate_Sheet.png")).convert("RGBA"))
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    # Find Frame 0 center roughly in [0, w//4] to seed inside the empty archway
    fg_rough = ~((diff <= 16) & (chroma <= 12))
    col0 = np.flatnonzero(np.any(fg_rough[:, : w // 4 + 60], axis=0))
    row0 = np.flatnonzero(np.any(fg_rough[:, col0[0] : col0[-1] + 1], axis=1))
    arch_x = (int(col0[0]) + int(col0[-1])) // 2
    arch_seeds = [(y, arch_x) for y in range(int(row0[0] + 0.45 * (row0[-1] - row0[0])), int(row0[0] + 0.85 * (row0[-1] - row0[0])), 4)]

    keyed = outer_flood_key(arr, extra_seeds=arch_seeds, clear_corner_wm=True)
    frames, cuts = split_by_valleys(keyed, 4)

    cell_w, cell_h = 800, 1024
    max_w = max(f["img"].width for f in frames)
    max_h = max(f["img"].height for f in frames)
    scale = min(760.0 / max_w, 960.0 / max_h, 1.0)

    sheet = Image.new("RGBA", (cell_w * 4, cell_h), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        im = fr["img"]
        nw = int(round(im.width * scale))
        nh = int(round(im.height * scale))
        if abs(scale - 1.0) > 1e-3:
            im = im.resize((nw, nh), Image.Resampling.LANCZOS)
        px = i * cell_w + (cell_w - nw) // 2
        py = cell_h - nh
        sheet.alpha_composite(im, (px, py))

    out_path = os.path.join(ENV_OUT, "EndGate_Sheet.png")
    sheet.save(out_path)
    save_strip_preview(sheet, 4, cell_w, cell_h, os.path.join(PREVIEW_DIR, "EndGate_preview.png"))
    print(f"EndGate_Sheet.png: {sheet.size}, scale={scale:.3f}, cuts={cuts}")


def process_waterpit():
    arr = np.array(Image.open(os.path.join(MAP_SRC, "WaterPit_Sheet.png")).convert("RGBA"))
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)
    fg = ~((diff <= 16) & (chroma <= 12))

    # Measure bottom Y and Frame 3 exact box before painting over watermark
    col_sums = fg.sum(axis=0)
    f2_mid = int(2.5 * w / 4)
    f0_rows = np.flatnonzero(np.any(fg[:, : w // 4], axis=1))
    y_bot = int(f0_rows[-1])

    # Find Frame 3's left/right border from upper wave band (y_bot - 130 .. y_bot - 90, avoiding bottom-right star!)
    f3_search_x0 = int(0.73 * w)
    f3_upper_cols = np.flatnonzero(np.any(fg[y_bot - 140 : y_bot - 85, f3_search_x0:], axis=0))
    f3_left = f3_search_x0 + int(f3_upper_cols[0])
    f3_right = f3_search_x0 + int(f3_upper_cols[-1])

    # Sample deep teal water color from left interior of Frame 3 & dark border color from bottom edge of Frame 0
    deep_water_rgba = np.median(arr[y_bot - 50 : y_bot - 15, f3_left + 40 : f3_left + 120], axis=(0, 1)).astype(np.uint8)
    border_rgba = np.median(arr[y_bot - 4 : y_bot, int(0.08 * w) : int(0.18 * w)], axis=(0, 1)).astype(np.uint8)

    # Clean Frame 3 bottom-right corner where the star watermark overlaps the deep teal water + border
    clean_arr = arr.copy()
    # Outside Frame 3 right or below y_bot in Frame 3 region -> reset to pure bg gray
    clean_arr[y_bot + 1 :, f3_left - 20 :] = [bg[0], bg[1], bg[2], 255]
    clean_arr[:, f3_right + 1 :] = [bg[0], bg[1], bg[2], 255]
    # Inside bottom-right corner of Frame 3 box (x in [f3_right-130..f3_right-4], y in [y_bot-110..y_bot-4]):
    # replace any pixel that isn't saturated cyan/teal water (bright gray/white star!) with deep_water_rgba
    sub = clean_arr[y_bot - 115 : y_bot - 3, f3_right - 135 : f3_right - 3]
    sub_rgb = sub[:, :, :3].astype(np.int16)
    sub_chroma = np.max(sub_rgb, axis=2) - np.min(sub_rgb, axis=2)
    is_star = (sub_chroma < 28) | (sub_rgb[:, :, 0] > deep_water_rgba[0] + 45)
    sub[is_star] = deep_water_rgba
    # Restore crisp 4px dark border along bottom & right of that corner
    clean_arr[y_bot - 4 : y_bot + 1, f3_right - 135 : f3_right + 1] = border_rgba
    clean_arr[y_bot - 115 : y_bot + 1, f3_right - 4 : f3_right + 1] = border_rgba

    keyed = outer_flood_key(clean_arr, clear_corner_wm=False)
    frames, cuts = split_by_valleys(keyed, 4)

    cell_w, cell_h = 720, 480
    max_w = max(f["img"].width for f in frames)
    scale = min(680.0 / max_w, 420.0 / max(f["img"].height for f in frames), 1.0)

    sheet = Image.new("RGBA", (cell_w * 4, cell_h), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        im = fr["img"]
        nw = int(round(im.width * scale))
        nh = int(round(im.height * scale))
        if abs(scale - 1.0) > 1e-3:
            im = im.resize((nw, nh), Image.Resampling.LANCZOS)
        px = i * cell_w + (cell_w - nw) // 2
        py = cell_h - nh
        sheet.alpha_composite(im, (px, py))

    out_path = os.path.join(ENV_OUT, "WaterPit_Sheet.png")
    sheet.save(out_path)
    save_strip_preview(sheet, 4, cell_w, cell_h, os.path.join(PREVIEW_DIR, "WaterPit_preview.png"))
    print(f"WaterPit_Sheet.png: {sheet.size}, f3_box=({f3_left}..{f3_right}, bot={y_bot}), scale={scale:.3f}")


def process_fx_doinui():
    arr = np.array(Image.open(os.path.join(SONTINH_SRC, "FX_DoiNui_Sheet.png")).convert("RGBA"))
    keyed = outer_flood_key(arr, clear_corner_wm=True)
    frames, cuts = split_by_valleys(keyed, 5)

    cell_w, cell_h = 640, 1200
    max_w = max(f["img"].width for f in frames)
    max_h = max(f["img"].height for f in frames)
    scale = min(610.0 / max_w, 1140.0 / max_h, 1.0)

    ref_bot = int(np.median([f["y1"] for f in frames]))
    sheet = Image.new("RGBA", (cell_w * 5, cell_h), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        im = fr["img"]
        nw = int(round(im.width * scale))
        nh = int(round(im.height * scale))
        if abs(scale - 1.0) > 1e-3:
            im = im.resize((nw, nh), Image.Resampling.LANCZOS)
        lift = int(round((ref_bot - fr["y1"]) * scale))
        if abs(lift) <= 10:
            lift = 0
        px = i * cell_w + (cell_w - nw) // 2
        py = min(cell_h - nh, max(0, (cell_h - lift) - nh))
        sheet.alpha_composite(im, (px, py))

    out_path = os.path.join(VFX_OUT, "FX_DoiNui_Sheet.png")
    sheet.save(out_path)
    save_strip_preview(sheet, 5, cell_w, cell_h, os.path.join(PREVIEW_DIR, "FX_DoiNui_preview.png"))
    print(f"FX_DoiNui_Sheet.png: {sheet.size}, scale={scale:.3f}, cuts={cuts}")


def process_platforms():
    arr = np.array(Image.open(os.path.join(MAP_SRC, "Platform_Rock_Sheet.png")).convert("RGBA"))
    keyed = outer_flood_key(arr, clear_corner_wm=True)
    alpha = keyed[:, :, 3] > 0

    labels, n = fast_cc(alpha)
    counts = np.bincount(labels.ravel())
    major = []
    for lbl in range(1, n + 1):
        if counts[lbl] >= 25000:
            ys, xs = np.nonzero(labels == lbl)
            major.append((float(np.mean(xs)), float(np.mean(ys)), lbl, int(counts[lbl])))

    if len(major) != 3:
        raise RuntimeError(f"Expected 3 rock platforms, got {len(major)}: {major}")

    # Assign minor dangling root/vine speckles (>=15px) to nearest major centroid
    masks = [labels == m[2] for m in major]
    major_set = {m[2] for m in major}
    for lbl in range(1, n + 1):
        if lbl in major_set or counts[lbl] < 15:
            continue
        ys, xs = np.nonzero(labels == lbl)
        cx, cy = float(np.mean(xs)), float(np.mean(ys))
        nearest = int(np.argmin([(cx - m[0]) ** 2 + (cy - m[1]) ** 2 for m in major]))
        masks[nearest] |= (labels == lbl)

    # Clear any remaining enclosed flat gray vine-loop pockets ONLY in the bottom root region (y > 62%)
    crops = []
    for m in masks:
        ys = np.flatnonzero(np.any(m, axis=1))
        xs = np.flatnonzero(np.any(m, axis=0))
        y0, y1 = int(ys[0]), int(ys[-1])
        x0, x1 = int(xs[0]), int(xs[-1])
        c = keyed[y0 : y1 + 1, x0 : x1 + 1].copy()
        crop_m = m[y0 : y1 + 1, x0 : x1 + 1].copy()
        c_rgb = c[:, :, :3].astype(np.int16)
        bg = detect_bg(arr[:, :, :3].astype(np.int16))
        c_diff = np.max(np.abs(c_rgb - bg[None, None, :]), axis=2)
        c_chroma = np.max(c_rgb, axis=2) - np.min(c_rgb, axis=2)
        low_zone = np.arange(c.shape[0])[:, None] > int(0.62 * c.shape[0])
        pockets = crop_m & low_zone & (c_diff <= 7) & (c_chroma <= 4)
        if np.any(pockets):
            p_lab, p_n = fast_cc(pockets)
            p_cnt = np.bincount(p_lab.ravel())
            for pl in range(1, p_n + 1):
                if p_cnt[pl] >= 120:
                    crop_m[p_lab == pl] = False
        c[~crop_m, 3] = 0
        im = Image.fromarray(c, "RGBA")
        padded = Image.new("RGBA", (im.width + 8, im.height + 8), (0, 0, 0, 0))
        padded.alpha_composite(im, (4, 4))
        crops.append(padded)

    crops.sort(key=lambda im: im.width)
    names = ["Platform_Short.png", "Platform_Medium.png", "Platform_Wide.png"]
    for name, im in zip(names, crops):
        im.save(os.path.join(ENV_OUT, name))
        prev = Image.new("RGBA", im.size, (43, 43, 54, 255))
        prev.alpha_composite(im)
        prev.save(os.path.join(PREVIEW_DIR, name.replace(".png", "_preview.png")))
        print(f"{name}: {im.size}")


def save_strip_preview(sheet_img: Image.Image, n_frames: int, cw: int, ch: int, out_path: str):
    bg = Image.new("RGBA", sheet_img.size, (43, 43, 54, 255))
    bg.alpha_composite(sheet_img)
    draw = ImageDraw.Draw(bg)
    for i in range(1, n_frames):
        draw.line([(i * cw, 0), (i * cw, ch)], fill=(255, 255, 255, 95), width=3)
    bg.resize((max(1, bg.width // 2), max(1, bg.height // 2)), Image.Resampling.BILINEAR).save(out_path)


def main():
    os.makedirs(ENV_OUT, exist_ok=True)
    os.makedirs(VFX_OUT, exist_ok=True)
    os.makedirs(SONTINH_OUT, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    process_endgate()
    process_waterpit()
    process_fx_doinui()
    process_platforms()

    src_sp = os.path.join(SONTINH_SRC, "Special_v4_3600x1536_rgba.png")
    dst_sp = os.path.join(SONTINH_OUT, "SonTinh_Special.png")
    shutil.copy2(src_sp, dst_sp)
    print(f"Copied SonTinh_Special.png: {Image.open(dst_sp).size}")


if __name__ == "__main__":
    main()
