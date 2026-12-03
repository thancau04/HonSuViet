import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

SRC_DIR = r"C:\Users\Administrator\Desktop\Model_Game\CuaTuong"
OUT_DIR = r"D:\Unity\Lab\HonSuViet\Assets\Sprites\CuaTuong"
PREVIEW_DIR = r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af\scratch\cuatuong_sheets"

CELL_W = 1152
CELL_H = 1536
FLOOR_Y = 1444  # pivotY = (CELL_H - FLOOR_Y) / CELL_H = 92 / 1536
TARGET_IDLE_H = 840.0

SHEETS = [
    ("Idle.png", "CuaTuong_Idle.png", 4, "idle", None),
    ("Walk.png", "CuaTuong_Walk.png", 6, "walk", None),
    ("Attack.png", "CuaTuong_Attack.png", 5, "attack", None),
    ("Hurt.png", "CuaTuong_Hurt.png", 4, "hurt", [0, 850, 1622, 2313, 3168]),
    ("Death.png", "CuaTuong_Death.png", 5, "death", [0, 940, 1857, 2681, 3543, 4128]),
]


def detect_bg_color(rgb: np.ndarray) -> np.ndarray:
    border = np.concatenate([rgb[0, :], rgb[-1, :], rgb[:, 0], rgb[:, -1]], axis=0)
    return np.median(border, axis=0).astype(np.int16)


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


def key_background(arr: np.ndarray, kind: str) -> np.ndarray:
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg_color(rgb)

    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    bg_cand = (diff <= 16) & (chroma <= 12)
    if kind == "attack":
        min_rgb = np.min(rgb, axis=2)
        smudge = (np.arange(h)[:, None] > 1190) & (np.arange(w)[None, :] > 3000) & (chroma <= 14) & (min_rgb >= 145)
        bg_cand |= smudge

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

    # Remove enclosed neutral-gray pockets (skip Death Frame 3 [1857, 2681] gray dissolving head)
    trapped = (~outer_bg) & (diff <= 14) & (chroma <= 9)
    if kind == "death":
        trapped[:, 1857:2682] = False
    if np.any(trapped):
        labels, n = fast_cc(trapped)
        if n > 0:
            counts = np.bincount(labels.ravel())
            for lbl in range(1, n + 1):
                if counts[lbl] >= 40:
                    outer_bg[labels == lbl] = True

    fg = ~outer_bg
    if kind == "attack":
        fg &= ~((np.arange(h)[:, None] > 1190) & (np.arange(w)[None, :] > 3000) & (chroma <= 14) & (np.min(rgb, axis=2) >= 145))

    out = arr.copy()
    out[~fg, 3] = 0

    # Strip 1px neutral anti-aliased fringe adjacent to outer_bg
    bg_dil = outer_bg.copy()
    bg_dil[1:, :] |= outer_bg[:-1, :]
    bg_dil[:-1, :] |= outer_bg[1:, :]
    bg_dil[:, 1:] |= outer_bg[:, :-1]
    bg_dil[:, :-1] |= outer_bg[:, 1:]
    edge_neutral = fg & bg_dil & (diff <= 26) & (chroma <= 18)
    out[edge_neutral, 3] = 0

    return out


def extract_frames_by_cuts(rgba: np.ndarray, cuts: list):
    alpha = rgba[:, :, 3] > 0
    frames = []
    for i in range(len(cuts) - 1):
        x0, x1 = cuts[i], cuts[i + 1]
        sub = alpha[:, x0:x1]
        ys = np.flatnonzero(np.any(sub, axis=1))
        xs = np.flatnonzero(np.any(sub, axis=0))
        y0, y1 = int(ys[0]), int(ys[-1])
        tx0, tx1 = x0 + int(xs[0]), x0 + int(xs[-1])
        crop = rgba[y0 : y1 + 1, tx0 : tx1 + 1].copy()
        frames.append({"img": Image.fromarray(crop, "RGBA"), "x0": tx0, "y0": y0, "x1": tx1, "y1": y1})
    return frames


def extract_frames_by_cc(rgba: np.ndarray, expected_count: int, kind: str):
    alpha = rgba[:, :, 3] > 0
    cc_alpha = alpha.copy()
    severed_bridge = np.zeros_like(alpha)
    if kind == "idle":
        # Sever tiny touching bridge between Pose 0 small claw and Pose 1 large claw
        severed_bridge[732:762, 958:963] = cc_alpha[732:762, 958:963]
        cc_alpha[732:762, 958:963] = False

    labels, n = fast_cc(cc_alpha)
    counts = np.bincount(labels.ravel())

    # Identify major body CCs
    major = []
    for lbl in range(1, n + 1):
        if counts[lbl] >= 10000:
            ys, xs = np.nonzero(labels == lbl)
            cx = float(np.mean(xs))
            major.append((cx, lbl, int(counts[lbl])))

    major.sort(key=lambda t: t[0])
    if len(major) < expected_count:
        raise RuntimeError(f"{kind}: only found {len(major)} major CCs (< {expected_count}): {major}")
    if len(major) > expected_count:
        # Keep top expected_count by area, then sort by centroid X
        major.sort(key=lambda t: t[2], reverse=True)
        major = sorted(major[:expected_count], key=lambda t: t[0])

    # Create frame masks seeded from major CCs, then assign smaller debris/FX CCs (>=15px) to nearest major centroid X
    frame_masks = [labels == m[1] for m in major]
    centroids = [m[0] for m in major]
    major_set = {m[1] for m in major}

    if kind == "idle" and np.any(severed_bridge):
        xs_mask = np.arange(alpha.shape[1])[None, :]
        frame_masks[0] |= severed_bridge & (xs_mask <= 960)
        frame_masks[1] |= severed_bridge & (xs_mask > 960)

    for lbl in range(1, n + 1):
        if lbl in major_set or counts[lbl] < 15:
            continue
        ys, xs = np.nonzero(labels == lbl)
        cx = float(np.mean(xs))
        nearest = int(np.argmin([abs(cx - c) for c in centroids]))
        frame_masks[nearest] |= (labels == lbl)

    frames = []
    for mask in frame_masks:
        ys = np.flatnonzero(np.any(mask, axis=1))
        xs = np.flatnonzero(np.any(mask, axis=0))
        y0, y1 = int(ys[0]), int(ys[-1])
        x0, x1 = int(xs[0]), int(xs[-1])
        crop = rgba[y0 : y1 + 1, x0 : x1 + 1].copy()
        crop_mask = mask[y0 : y1 + 1, x0 : x1 + 1]
        crop[~crop_mask, 3] = 0
        frames.append({"img": Image.fromarray(crop, "RGBA"), "x0": x0, "y0": y0, "x1": x1, "y1": y1})
    return frames


def make_preview(sheet_img: Image.Image, n_frames: int, floor_y: int, out_path: str):
    bg = Image.new("RGBA", sheet_img.size, (43, 43, 54, 255))
    bg.alpha_composite(sheet_img)
    draw = ImageDraw.Draw(bg)
    for i in range(1, n_frames):
        x = i * CELL_W
        draw.line([(x, 0), (x, CELL_H)], fill=(255, 255, 255, 90), width=3)
    draw.line([(0, floor_y), (sheet_img.width, floor_y)], fill=(100, 255, 160, 140), width=2)
    bg.resize((bg.width // 2, bg.height // 2), Image.Resampling.BILINEAR).save(out_path)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    # Save 16x16 white TelegraphSquare.png
    Image.new("RGBA", (16, 16), (255, 255, 255, 255)).save(os.path.join(OUT_DIR, "TelegraphSquare.png"))

    for src_name, dst_name, n_frames, kind, cuts in SHEETS:
        src_path = os.path.join(SRC_DIR, src_name)
        arr = np.array(Image.open(src_path).convert("RGBA"))
        keyed = key_background(arr, kind)

        if cuts is not None:
            frames = extract_frames_by_cuts(keyed, cuts)
        else:
            frames = extract_frames_by_cc(keyed, n_frames, kind)

        # Reference standing pose height
        ref_idx = 3 if kind == "hurt" else 0
        ref_h = frames[ref_idx]["img"].height
        scale = TARGET_IDLE_H / float(ref_h)

        # Ground reference Y inside sheet
        bot_ys = [f["y1"] for f in frames]
        if kind == "attack":
            # F0/F1/F4 sit grounded (~1267), while F2/F3 slam dust bursts lower; keep feet at FLOOR_Y
            ref_bot_y = int(np.median([bot_ys[0], bot_ys[1], bot_ys[4]]))
        else:
            ref_bot_y = max(bot_ys)

        sheet = Image.new("RGBA", (CELL_W * n_frames, CELL_H), (0, 0, 0, 0))
        scaled_info = []
        for idx, fr in enumerate(frames):
            im = fr["img"]
            new_w = max(1, int(round(im.width * scale)))
            new_h = max(1, int(round(im.height * scale)))
            im = im.resize((new_w, new_h), Image.Resampling.LANCZOS)

            lift_px = int(round((ref_bot_y - fr["y1"]) * scale))
            if abs(lift_px) <= 12:
                lift_px = 0

            px = idx * CELL_W + (CELL_W - new_w) // 2
            py = (FLOOR_Y - lift_px) - new_h
            if py < 0:
                py = 0
            if py + new_h > CELL_H:
                py = CELL_H - new_h
            if px < idx * CELL_W or px + new_w > (idx + 1) * CELL_W:
                raise RuntimeError(f"{dst_name} frame {idx} overflows cell width: new_w={new_w}")

            sheet.alpha_composite(im, (px, py))
            scaled_info.append((new_w, new_h, lift_px))

        out_path = os.path.join(OUT_DIR, dst_name)
        sheet.save(out_path)
        make_preview(sheet, n_frames, FLOOR_Y, os.path.join(PREVIEW_DIR, dst_name.replace(".png", "_preview.png")))
        print(f"{dst_name}: {sheet.size}, ref_h={ref_h}, scale={scale:.3f}, frames={scaled_info}")


if __name__ == "__main__":
    main()
