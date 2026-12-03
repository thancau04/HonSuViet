import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

SRC_DIR = r"C:\Users\Administrator\Desktop\Model_Game\CaBanNuoc"
OUT_DIR = r"D:\Unity\Lab\HonSuViet\Assets\Sprites\CaBanNuoc"
PREVIEW_DIR = r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af\scratch\caphunnuoc_sheets"

CELL_W = 1024
CELL_H = 1088
FLOOR_Y = 996  # pivotY = (CELL_H - FLOOR_Y) / CELL_H = 92 / 1088

WS_CELL_W = 768
WS_CELL_H = 320

SHEETS = [
    ("Idle.png", "CaPhunNuoc_Idle.png", 4, 845.0 / 845.0, "idle"),
    ("Walk.png", "CaPhunNuoc_Walk.png", 6, 845.0 / 675.0, "walk"),
    ("Attack.png", "CaPhunNuoc_Attack.png", 5, 845.0 / 632.0, "attack"),
    ("Hurt.png", "CaPhunNuoc_Hurt.png", 4, 845.0 / 768.0, "hurt"),
    ("Death.png", "CaPhunNuoc_Death.png", 5, 845.0 / 757.0, "death"),
    ("WaterShot.png", "CaPhunNuoc_WaterShot.png", 4, 1.0, "watershot"),
]


def detect_bg_color(arr: np.ndarray) -> np.ndarray:
    border = np.concatenate(
        [arr[0, :, :3], arr[-1, :, :3], arr[:, 0, :3], arr[:, -1, :3]], axis=0
    )
    return np.median(border, axis=0).astype(np.int16)


def fast_cc(mask: np.ndarray):
    """Return (labels, num_labels) using 4-connected union-find over runs or BFS."""
    h, w = mask.shape
    labels = np.zeros((h, w), dtype=np.int32)
    cur_label = 0
    for y in range(h):
        xs = np.flatnonzero(mask[y])
        if xs.size == 0:
            continue
        for x in xs:
            if labels[y, x] != 0:
                continue
            cur_label += 1
            q = deque([(y, x)])
            labels[y, x] = cur_label
            while q:
                cy, cx = q.popleft()
                if cy > 0 and mask[cy - 1, cx] and labels[cy - 1, cx] == 0:
                    labels[cy - 1, cx] = cur_label
                    q.append((cy - 1, cx))
                if cy + 1 < h and mask[cy + 1, cx] and labels[cy + 1, cx] == 0:
                    labels[cy + 1, cx] = cur_label
                    q.append((cy + 1, cx))
                if cx > 0 and mask[cy, cx - 1] and labels[cy, cx - 1] == 0:
                    labels[cy, cx - 1] = cur_label
                    q.append((cy, cx - 1))
                if cx + 1 < w and mask[cy, cx + 1] and labels[cy, cx + 1] == 0:
                    labels[cy, cx + 1] = cur_label
                    q.append((cy, cx + 1))
    return labels, cur_label


def key_background(arr: np.ndarray, kind: str) -> np.ndarray:
    """Remove flat gray background, trapped neutral gray pockets, and 1px fringe."""
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg_color(arr)

    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    # Candidate background pixels: close to background gray & low chroma
    bg_cand = (diff <= 16) & (chroma <= 12)

    # Specific sheet artifact masks
    if kind == "attack":
        bg_cand[:333, :] = True
    elif kind == "watershot":
        bg_cand[h - 140 :, w - 160 :] = True

    # 1) Flood-fill from all 4 edges on bg_cand to mark definite outer background
    outer_bg = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if bg_cand[0, x] and not outer_bg[0, x]:
            outer_bg[0, x] = True
            q.append((0, x))
        if bg_cand[h - 1, x] and not outer_bg[h - 1, x]:
            outer_bg[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_cand[y, 0] and not outer_bg[y, 0]:
            outer_bg[y, 0] = True
            q.append((y, 0))
        if bg_cand[y, w - 1] and not outer_bg[y, w - 1]:
            outer_bg[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        if cy > 0 and bg_cand[cy - 1, cx] and not outer_bg[cy - 1, cx]:
            outer_bg[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and bg_cand[cy + 1, cx] and not outer_bg[cy + 1, cx]:
            outer_bg[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and bg_cand[cy, cx - 1] and not outer_bg[cy, cx - 1]:
            outer_bg[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and bg_cand[cy, cx + 1] and not outer_bg[cy, cx + 1]:
            outer_bg[cy, cx + 1] = True
            q.append((cy, cx + 1))

    # 1b) Secondary outer flood-fill stripping neutral light-gray glow/halo outside dark outlines
    min_rgb = np.min(rgb, axis=2)
    max_rgb = np.max(rgb, axis=2)
    halo_cand = (chroma <= 12) & (min_rgb >= 95) & (max_rgb <= 212)
    q2 = deque()
    halo_seed = (~outer_bg) & halo_cand
    if np.any(halo_seed):
        # Seed from halo pixels 4-adjacent to outer_bg
        adj = np.zeros((h, w), dtype=bool)
        adj[1:, :] |= outer_bg[:-1, :]
        adj[:-1, :] |= outer_bg[1:, :]
        adj[:, 1:] |= outer_bg[:, :-1]
        adj[:, :-1] |= outer_bg[:, 1:]
        seeds = np.argwhere(halo_seed & adj)
        for sy, sx in seeds:
            outer_bg[sy, sx] = True
            q2.append((int(sy), int(sx)))
        while q2:
            cy, cx = q2.popleft()
            if cy > 0 and halo_cand[cy - 1, cx] and not outer_bg[cy - 1, cx]:
                outer_bg[cy - 1, cx] = True
                q2.append((cy - 1, cx))
            if cy + 1 < h and halo_cand[cy + 1, cx] and not outer_bg[cy + 1, cx]:
                outer_bg[cy + 1, cx] = True
                q2.append((cy + 1, cx))
            if cx > 0 and halo_cand[cy, cx - 1] and not outer_bg[cy, cx - 1]:
                outer_bg[cy, cx - 1] = True
                q2.append((cy, cx - 1))
            if cx + 1 < w and halo_cand[cy, cx + 1] and not outer_bg[cy, cx + 1]:
                outer_bg[cy, cx + 1] = True
                q2.append((cy, cx + 1))

    # 2) Enclosed neutral-gray pockets (strictly neutral gray matching bg)
    trapped_cand = (~outer_bg) & (diff <= 13) & (chroma <= 9)
    # Only check if there are any trapped candidates
    if np.any(trapped_cand):
        labels, n = fast_cc(trapped_cand)
        if n > 0:
            counts = np.bincount(labels.ravel())
            for lbl in range(1, n + 1):
                if counts[lbl] >= 40:
                    outer_bg[labels == lbl] = True

    fg = ~outer_bg
    if kind == "attack":
        fg[:333, :] = False
    elif kind == "watershot":
        fg[h - 140 :, w - 160 :] = False

    # Build RGBA
    out = arr[:, :, :4].copy() if arr.shape[2] == 4 else np.dstack([arr[:, :, :3], np.full((h, w), 255, dtype=np.uint8)])
    out[~fg, 3] = 0

    # 3) Remove tiny isolated 1-15px background specks
    # Compute dilated outer_bg to clean 1px soft gray anti-aliased fringe
    bg_dil = outer_bg.copy()
    bg_dil[1:, :] |= outer_bg[:-1, :]
    bg_dil[:-1, :] |= outer_bg[1:, :]
    bg_dil[:, 1:] |= outer_bg[:, :-1]
    bg_dil[:, :-1] |= outer_bg[:, 1:]
    edge_px = fg & bg_dil

    # On 1px edge touching background: if pixel is mostly gray-ish (close to bg & low chroma), feather/strip it
    edge_neutral = edge_px & (diff <= 26) & (chroma <= 18)
    out[edge_neutral, 3] = 0

    return out


def extract_frames(rgba: np.ndarray, expected_count: int):
    """Split horizontally into expected_count pose bounding boxes."""
    alpha_mask = rgba[:, :, 3] > 0
    col_has = np.any(alpha_mask, axis=0)
    xs = np.flatnonzero(col_has)
    if xs.size == 0:
        raise RuntimeError("No foreground pixels found!")

    # Group contiguous X spans
    raw_spans = []
    start = xs[0]
    prev = xs[0]
    for x in xs[1:]:
        if x - prev > 1:
            raw_spans.append((int(start), int(prev)))
            start = x
        prev = x
    raw_spans.append((int(start), int(prev)))

    # Filter tiny specks (< 30 px total)
    spans = []
    for x0, x1 in raw_spans:
        area = int(np.sum(alpha_mask[:, x0 : x1 + 1]))
        if area >= 40:
            spans.append((x0, x1, area))

    # Merge nearby spans if we have more than expected_count (e.g., floating droplets/bubbles)
    while len(spans) > expected_count:
        # Find smallest gap between adjacent spans
        gaps = [spans[i + 1][0] - spans[i][1] for i in range(len(spans) - 1)]
        idx = int(np.argmin(gaps))
        merged = (
            spans[idx][0],
            spans[idx + 1][1],
            spans[idx][2] + spans[idx + 1][2],
        )
        spans = spans[:idx] + [merged] + spans[idx + 2 :]

    if len(spans) != expected_count:
        raise RuntimeError(f"Expected {expected_count} frames, got {len(spans)}: {spans}")

    frames = []
    for x0, x1, area in spans:
        sub_mask = alpha_mask[:, x0 : x1 + 1]
        ys = np.flatnonzero(np.any(sub_mask, axis=1))
        y0, y1 = int(ys[0]), int(ys[-1])
        xs_tight = np.flatnonzero(np.any(sub_mask[y0 : y1 + 1, :], axis=0))
        tx0 = x0 + int(xs_tight[0])
        tx1 = x0 + int(xs_tight[-1])
        crop = rgba[y0 : y1 + 1, tx0 : tx1 + 1].copy()
        frames.append({"img": Image.fromarray(crop, "RGBA"), "x0": tx0, "y0": y0, "x1": tx1, "y1": y1, "area": area})
    return frames


def make_preview(sheet_img: Image.Image, n_frames: int, cell_w: int, cell_h: int, floor_y: int, out_path: str):
    bg = Image.new("RGBA", sheet_img.size, (43, 43, 54, 255))
    bg.alpha_composite(sheet_img)
    draw = ImageDraw.Draw(bg)
    for i in range(1, n_frames):
        x = i * cell_w
        draw.line([(x, 0), (x, cell_h)], fill=(255, 255, 255, 90), width=3)
    if floor_y is not None:
        draw.line([(0, floor_y), (sheet_img.width, floor_y)], fill=(100, 255, 160, 140), width=2)
    # Downscale preview by 2x for quick inspection
    bg.resize((bg.width // 2, bg.height // 2), Image.Resampling.BILINEAR).save(out_path)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    for src_name, dst_name, n_frames, scale, kind in SHEETS:
        src_path = os.path.join(SRC_DIR, src_name)
        arr = np.array(Image.open(src_path).convert("RGBA"))
        keyed = key_background(arr, kind)
        frames = extract_frames(keyed, n_frames)

        if kind == "watershot":
            sheet = Image.new("RGBA", (WS_CELL_W * n_frames, WS_CELL_H), (0, 0, 0, 0))
            for idx, fr in enumerate(frames):
                im = fr["img"]
                px = idx * WS_CELL_W + (WS_CELL_W - im.width) // 2
                py = (WS_CELL_H - im.height) // 2
                sheet.alpha_composite(im, (px, py))
            out_path = os.path.join(OUT_DIR, dst_name)
            sheet.save(out_path)
            make_preview(sheet, n_frames, WS_CELL_W, WS_CELL_H, None, os.path.join(PREVIEW_DIR, dst_name.replace(".png", "_preview.png")))
            print(f"{dst_name}: {sheet.size}, frames={[(f['img'].size, f['y1']) for f in frames]}")
        else:
            # Ground reference inside the sheet (preserve slight lift of recoil/splash frames)
            bot_ys = [f["y1"] for f in frames]
            ref_bot_y = max(bot_ys) if kind != "idle" else int(np.median(bot_ys))
            # Note: for Hurt & Attack, keep grounded baseline from max bottom
            if kind == "idle":
                ref_bot_y = max(bot_ys)

            sheet = Image.new("RGBA", (CELL_W * n_frames, CELL_H), (0, 0, 0, 0))
            scaled_sizes = []
            for idx, fr in enumerate(frames):
                im = fr["img"]
                new_w = max(1, int(round(im.width * scale)))
                new_h = max(1, int(round(im.height * scale)))
                if abs(scale - 1.0) > 1e-4:
                    im = im.resize((new_w, new_h), Image.Resampling.LANCZOS)
                lift_px = int(round((ref_bot_y - fr["y1"]) * scale))
                # Clamp tiny jitter (<= 10px scaled) to flat floor for crisp grounded stance
                if abs(lift_px) <= 10:
                    lift_px = 0
                px = idx * CELL_W + (CELL_W - new_w) // 2
                py = (FLOOR_Y - lift_px) - new_h
                if py < 0:
                    py = 0
                if px < idx * CELL_W or px + new_w > (idx + 1) * CELL_W:
                    raise RuntimeError(f"{dst_name} frame {idx} overflows cell width: new_w={new_w}")
                sheet.alpha_composite(im, (px, py))
                scaled_sizes.append((new_w, new_h, lift_px))
            out_path = os.path.join(OUT_DIR, dst_name)
            sheet.save(out_path)
            make_preview(sheet, n_frames, CELL_W, CELL_H, FLOOR_Y, os.path.join(PREVIEW_DIR, dst_name.replace(".png", "_preview.png")))
            print(f"{dst_name}: {sheet.size}, scale={scale:.3f}, frames={scaled_sizes}")


if __name__ == "__main__":
    main()

