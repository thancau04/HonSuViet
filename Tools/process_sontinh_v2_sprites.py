import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

SRC_PRIMARY = r"C:\Users\Administrator\Desktop\Model_Game\SonTinh"
SRC_FALLBACK = r"D:\Unity\Lab\HonSuViet\Assets\Art\Characters\SonTinh_v2"
OUT_DIR = r"D:\Unity\Lab\HonSuViet\Assets\Art\Characters\SonTinh_v2"
SUBSOIL_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\Background\Ground_Subsoil.png"
PREVIEW_OUT = r"C:\Users\Administrator\.gemini\antigravity\brain\a5ee2026-a766-439b-a3e8-048bd439b35d\scratch\sontinh_v2_sheets_preview.png"

TARGET_BODY_H = 760.0
CELL_W = 1088
CELL_H = 1152

# (src_name, out_name, n_frames, ref_body_h, vertical_mode, pocket_mode)
SPECS = [
    ("Idle.png",     "SonTinh_v2_Idle.png",     4, 1044.0, "bottom", "full"),
    ("Run.png",      "SonTinh_v2_Run.png",      6,  740.0, "bounce", "full"),
    ("Jump.png",     "SonTinh_v2_Jump.png",     4,  920.0, "bounce", "full"),
    ("Dash.png",     "SonTinh_v2_Dash.png",     4,  781.0, "bottom", "full"),
    ("Attack_1.png", "SonTinh_v2_Attack_1.png", 4,  920.0, "bottom", "full"),
    ("Attack_2.png", "SonTinh_v2_Attack_2.png", 4,  782.0, "bottom", "upper_strict"),
    ("Attack_3.png", "SonTinh_v2_Attack_3.png", 5,  860.0, "bottom", "upper_strict"),
    ("Special.png",  "SonTinh_v2_Special.png",  5,  992.0, "bottom", "full"),
    ("Hurt.png",     "SonTinh_v2_Hurt.png",     4, 1062.0, "bottom", "full"),
    ("Death.png",    "SonTinh_v2_Death.png",    5,  930.0, "bottom", "full"),
]


def detect_bg(rgb: np.ndarray) -> np.ndarray:
    border = np.concatenate([rgb[0, :], rgb[-1, :], rgb[:, 0], rgb[:, -1]], axis=0)
    return np.median(border, axis=0).astype(np.int16)


def dilate4(mask: np.ndarray) -> np.ndarray:
    d = mask.copy()
    d[1:, :] |= mask[:-1, :]
    d[:-1, :] |= mask[1:, :]
    d[:, 1:] |= mask[:, :-1]
    d[:, :-1] |= mask[:, 1:]
    return d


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


def key_sheet(src_name: str, path: str, pocket_mode: str) -> np.ndarray:
    arr = np.array(Image.open(path).convert("RGBA"))
    h, w, _ = arr.shape
    rgb_init = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb_init)

    # Pre-clean horizontal black baseline guide in Jump.png (y=1252..1260)
    if src_name == "Jump.png":
        arr[1252:1261, :, 0] = bg[0]
        arr[1252:1261, :, 1] = bg[1]
        arr[1252:1261, :, 2] = bg[2]
        arr[1252:1261, :, 3] = 255

    rgb = arr[:, :, :3].astype(np.int16)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)
    min_rgb = np.min(rgb, axis=2)
    max_rgb = np.max(rgb, axis=2)

    cand = (diff <= 18) & (chroma <= 14)

    # Bottom-right 140x140 corner bright neutral-gray/white watermark candidate ONLY
    yy = np.arange(h)[:, None]
    xx = np.arange(w)[None, :]
    wm = (yy >= h - 140) & (xx >= w - 140) & (chroma <= 18) & (min_rgb >= bg[0] + 4)
    cand |= wm

    # Dash.png: include baked flat dark-gray elliptical drop shadows under frames 1,2,3
    if src_name == "Dash.png":
        dash_shadow = (yy >= 1065) & (chroma <= 10) & (max_rgb <= 108) & (min_rgb >= 75)
        cand |= dash_shadow

    seeds = []
    for x in range(w):
        seeds.append((0, x))
        seeds.append((h - 1, x))
    for y in range(h):
        seeds.append((y, 0))
        seeds.append((y, w - 1))

    outer_bg = flood_fill_from_seeds(cand, seeds)
    fg = ~outer_bg & ~wm

    out = arr.copy()
    out[~fg, 3] = 0

    bg_dil = dilate4(outer_bg | wm)
    edge_neutral = fg & bg_dil & (diff <= 28) & (chroma <= 18)
    out[edge_neutral, 3] = 0

    # Enclosed background-gray pockets (safe for rocks & armor)
    cur_fg = out[:, :, 3] > 0
    if pocket_mode == "full":
        pockets = cur_fg & (diff <= 14) & (chroma <= 10)
        if np.any(pockets):
            out[pockets, 3] = 0
            p_dil = dilate4(pockets)
            fringe = (out[:, :, 3] > 0) & p_dil & (diff <= 24) & (chroma <= 16)
            out[fringe, 3] = 0
    elif pocket_mode == "upper_strict":
        upper_zone = yy < int(0.72 * h)
        pockets = cur_fg & upper_zone & (diff <= 10) & (chroma <= 6)
        if np.any(pockets):
            out[pockets, 3] = 0

    return out


def label_cc(mask: np.ndarray):
    h, w = mask.shape
    labels = np.zeros((h, w), dtype=np.int32)
    cur = 0
    stats = []
    ys, xs = np.nonzero(mask)
    for y, x in zip(ys, xs):
        if labels[y, x] != 0:
            continue
        cur += 1
        q = deque([(int(y), int(x))])
        labels[y, x] = cur
        cnt = 0
        sum_x = 0
        sum_y = 0
        min_x = max_x = int(x)
        min_y = max_y = int(y)
        while q:
            cy, cx = q.popleft()
            cnt += 1
            sum_x += cx
            sum_y += cy
            if cx < min_x: min_x = cx
            if cx > max_x: max_x = cx
            if cy < min_y: min_y = cy
            if cy > max_y: max_y = cy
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
        stats.append((cur, cnt, sum_x / cnt, sum_y / cnt, min_x, min_y, max_x, max_y))
    return labels, stats


def split_frames(rgba: np.ndarray, n_frames: int):
    alpha = rgba[:, :, 3] > 0
    labels, stats = label_cc(alpha)
    # Top n_frames largest components are the character poses (sorted left-to-right)
    by_area = sorted(stats, key=lambda s: s[1], reverse=True)
    bodies = sorted(by_area[:n_frames], key=lambda s: s[2])
    body_ids = [b[0] for b in bodies]

    # Precompute 4x downsampled pixel coords for each body CC for accurate 2D distance assignment
    alpha4 = alpha[::4, ::4]
    lab4 = labels[::4, ::4]
    body_pts = []
    for bid in body_ids:
        bys, bxs = np.nonzero(lab4 == bid)
        body_pts.append(np.stack([bxs * 4, bys * 4], axis=1))

    frame_masks = [labels == bid for bid in body_ids]
    body_set = set(body_ids)
    for lbl, cnt, cx, cy, min_x, min_y, max_x, max_y in stats:
        if lbl in body_set or cnt < 8:
            continue
        # Nearest body CC in 2D pixel space from small CC's centroid
        pt = np.array([cx, cy])
        dists = [float(np.min(np.sum((pts - pt) ** 2, axis=1))) for pts in body_pts]
        best_idx = int(np.argmin(dists))
        frame_masks[best_idx] |= (labels == lbl)

    frames = []
    cuts = []
    for fm in frame_masks:
        ys = np.flatnonzero(np.any(fm, axis=1))
        xs = np.flatnonzero(np.any(fm, axis=0))
        y0, y1 = int(ys[0]), int(ys[-1])
        tx0, tx1 = int(xs[0]), int(xs[-1])
        crop = rgba[y0 : y1 + 1, tx0 : tx1 + 1].copy()
        sub_m = fm[y0 : y1 + 1, tx0 : tx1 + 1]
        crop[~sub_m, 3] = 0

        # Find body center X inside this crop using headband + bronze torso (fallback median non-FX X)
        crgb = crop[:, :, :3].astype(np.int16)
        ca = crop[:, :, 3] > 0
        hb = ca & (crgb[:, :, 0] > 140) & (crgb[:, :, 1] < 75) & (crgb[:, :, 2] < 75)
        bronze = ca & (crgb[:, :, 0] > 125) & (crgb[:, :, 1] > 85) & (crgb[:, :, 2] < 75)
        body_mask = hb | bronze
        _, bxs = np.nonzero(body_mask)
        if len(bxs) >= 50:
            body_cx = float(np.median(bxs))
        else:
            non_fx = ca & ~(crgb[:, :, 1] > crgb[:, :, 0] + 35)
            _, nxs = np.nonzero(non_fx if np.any(non_fx) else ca)
            body_cx = float(np.median(nxs))

        cuts.append((tx0, tx1))
        frames.append(
            {
                "img": Image.fromarray(crop, "RGBA"),
                "x0": tx0,
                "y0": y0,
                "x1": tx1,
                "y1": y1,
                "body_cx": body_cx,
            }
        )
    return frames, cuts


def process_all():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(SUBSOIL_OUT), exist_ok=True)
    os.makedirs(os.path.dirname(PREVIEW_OUT), exist_ok=True)

    # Generate 32x32 Ground_Subsoil.png matching bottom 10 rows of Ground_DirtStone.png
    subsoil = Image.new("RGBA", (32, 32), (59, 39, 28, 255))
    subsoil.save(SUBSOIL_OUT)
    print(f"Saved {SUBSOIL_OUT}: {subsoil.size}")

    preview_rows = []
    for src_name, out_name, n_frames, ref_h, v_mode, pocket_mode in SPECS:
        src_path = os.path.join(SRC_PRIMARY, src_name)
        if not os.path.exists(src_path):
            src_path = os.path.join(SRC_FALLBACK, src_name)
        if not os.path.exists(src_path):
            raise FileNotFoundError(f"Missing source sheet: {src_name}")

        keyed = key_sheet(src_name, src_path, pocket_mode)
        frames, cuts = split_frames(keyed, n_frames)

        base_scale = TARGET_BODY_H / ref_h
        sheet_max_bot = max(f["y1"] for f in frames)

        sheet = Image.new("RGBA", (CELL_W * n_frames, CELL_H), (0, 0, 0, 0))
        for i, fr in enumerate(frames):
            im = fr["img"]
            scale = base_scale
            nw = int(round(im.width * scale))
            nh = int(round(im.height * scale))
            if nw > CELL_W - 16 or nh > CELL_H - 16:
                clamp_s = min((CELL_W - 16) / im.width, (CELL_H - 16) / im.height)
                print(f"  WARN {out_name} frame {i}: clamped scale {scale:.3f} -> {clamp_s:.3f} ({nw}x{nh})")
                scale = clamp_s
                nw = int(round(im.width * scale))
                nh = int(round(im.height * scale))

            rs = im.resize((nw, nh), Image.Resampling.LANCZOS)

            # Horizontal centering by body_cx
            scaled_cx = fr["body_cx"] * scale
            rel_x = int(round(CELL_W * 0.5 - scaled_cx))
            rel_x = max(8, min(CELL_W - nw - 8, rel_x))
            px = i * CELL_W + rel_x

            # Vertical baseline
            if v_mode == "bounce":
                lift = int(round((sheet_max_bot - fr["y1"]) * scale))
                py = max(4, CELL_H - nh - lift)
            else:
                py = CELL_H - nh

            sheet.alpha_composite(rs, (px, py))

        out_path = os.path.join(OUT_DIR, out_name)
        sheet.save(out_path)
        preview_rows.append((out_name, n_frames, sheet))
        print(f"{out_name}: {sheet.size}, base_scale={base_scale:.3f}, cuts={cuts}")

    # Render contact-sheet preview
    pw = 2400
    row_h = 340
    ph = row_h * len(preview_rows)
    prev = Image.new("RGBA", (pw, ph), (34, 40, 48, 255))
    draw = ImageDraw.Draw(prev)
    for cy in range(0, ph, 24):
        for cx in range(0, pw, 24):
            if ((cx // 24) + (cy // 24)) % 2 == 0:
                draw.rectangle([cx, cy, cx + 23, cy + 23], fill=(44, 52, 62, 255))

    for r_idx, (name, nf, sh) in enumerate(preview_rows):
        sc = min((pw - 40) / sh.width, (row_h - 28) / sh.height)
        rw = int(round(sh.width * sc))
        rh = int(round(sh.height * sc))
        rs = sh.resize((rw, rh), Image.Resampling.LANCZOS)
        ox = 20
        oy = r_idx * row_h + (row_h - 14 - rh)
        prev.alpha_composite(rs, (ox, oy))
        cw = rw / nf
        for k in range(1, nf):
            lx = int(round(ox + k * cw))
            draw.line([(lx, oy), (lx, oy + rh)], fill=(235, 70, 70, 170), width=2)
        draw.line([(ox, oy + rh - 1), (ox + rw, oy + rh - 1)], fill=(255, 220, 60, 210), width=2)
        draw.text((ox + 6, r_idx * row_h + 4), name, fill=(240, 245, 255, 240))

    prev.save(PREVIEW_OUT)
    print(f"Saved preview: {PREVIEW_OUT}")


if __name__ == "__main__":
    process_all()
