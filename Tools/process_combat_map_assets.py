import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

SRC_DIR = r"C:\Users\Administrator\Desktop\Model_Game\Map"
ENV_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\Environment"
FX_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\Effects"
PREVIEW_OUT = r"C:\Users\Administrator\.gemini\antigravity\brain\a5ee2026-a766-439b-a3e8-048bd439b35d\scratch\combat_map_assets_preview.png"

SPECS = [
    ("Shrine_TanVien_Sheet.png", os.path.join(ENV_OUT, "Shrine_TanVien_Sheet.png"), 3, 900, 1080, "bottom"),
    ("Platform_Crumble_Sheet.png", os.path.join(ENV_OUT, "Platform_Crumble_Sheet.png"), 3, 920, 700, "top"),
    ("FX_CrabWave_Sheet.png", os.path.join(FX_OUT, "FX_CrabWave_Sheet.png"), 4, 900, 280, "bottom"),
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


def outer_flood_key(path: str) -> np.ndarray:
    arr = np.array(Image.open(path).convert("RGBA"))
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)
    min_rgb = np.min(rgb, axis=2)

    cand = (diff <= 18) & (chroma <= 14)
    yy = np.arange(h)[:, None]
    xx = np.arange(w)[None, :]
    # Bottom-right 180x180 bright neutral-gray/white diamond star watermark ONLY
    wm = (yy >= h - 180) & (xx >= w - 180) & (chroma <= 22) & (min_rgb >= bg[0] + 10)
    cand |= wm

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
    return out


def split_by_valleys(rgba: np.ndarray, n_frames: int):
    alpha = rgba[:, :, 3] > 0
    w = alpha.shape[1]
    col = alpha.sum(axis=0)
    cuts = [0]
    half_win = max(40, int(0.35 * w / n_frames))
    for i in range(1, n_frames):
        ideal = int(round(i * w / n_frames))
        c0 = max(cuts[-1] + 40, ideal - half_win)
        c1 = min(w - 40, ideal + half_win)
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
        frames.append({"img": Image.fromarray(crop, "RGBA"), "y0": y0, "y1": y1})
    return frames, cuts


def main():
    os.makedirs(ENV_OUT, exist_ok=True)
    os.makedirs(FX_OUT, exist_ok=True)
    os.makedirs(os.path.dirname(PREVIEW_OUT), exist_ok=True)

    previews = []
    for src_name, out_path, n_frames, cell_w, cell_h, align in SPECS:
        src_path = os.path.join(SRC_DIR, src_name)
        if not os.path.exists(src_path):
            src_path = out_path
        keyed = outer_flood_key(src_path)
        frames, cuts = split_by_valleys(keyed, n_frames)

        max_w = max(f["img"].width for f in frames)
        max_h = max(f["img"].height for f in frames)
        scale = min((cell_w - 16) / max_w, (cell_h - 16) / max_h, 1.0)

        sheet = Image.new("RGBA", (cell_w * n_frames, cell_h), (0, 0, 0, 0))
        for i, fr in enumerate(frames):
            im = fr["img"]
            nw = int(round(im.width * scale))
            nh = int(round(im.height * scale))
            if abs(scale - 1.0) > 1e-3:
                im = im.resize((nw, nh), Image.Resampling.LANCZOS)
            px = i * cell_w + (cell_w - nw) // 2
            py = 0 if align == "top" else (cell_h - nh)
            sheet.alpha_composite(im, (px, py))

        sheet.save(out_path)
        previews.append((src_name, n_frames, align, sheet))
        print(f"{src_name} -> {out_path}: {sheet.size}, scale={scale:.3f}, cuts={cuts}")

    pw = 2200
    row_h = 440
    ph = row_h * len(previews)
    prev = Image.new("RGBA", (pw, ph), (32, 38, 46, 255))
    draw = ImageDraw.Draw(prev)
    for cy in range(0, ph, 24):
        for cx in range(0, pw, 24):
            if ((cx // 24) + (cy // 24)) % 2 == 0:
                draw.rectangle([cx, cy, cx + 23, cy + 23], fill=(42, 50, 60, 255))

    for idx, (name, nf, align, sh) in enumerate(previews):
        sc = min((pw - 40) / sh.width, (row_h - 40) / sh.height)
        rw, rh = int(round(sh.width * sc)), int(round(sh.height * sc))
        rs = sh.resize((rw, rh), Image.Resampling.LANCZOS)
        ox = 20
        oy = idx * row_h + 28
        prev.alpha_composite(rs, (ox, oy))
        cw = rw / nf
        for k in range(1, nf):
            lx = int(round(ox + k * cw))
            draw.line([(lx, oy), (lx, oy + rh)], fill=(235, 70, 70, 180), width=2)
        base_y = oy if align == "top" else (oy + rh - 1)
        draw.line([(ox, base_y), (ox + rw, base_y)], fill=(255, 220, 60, 220), width=2)
        draw.text((ox, idx * row_h + 6), f"{name} (align={align})", fill=(240, 245, 255, 240))

    prev.save(PREVIEW_OUT)
    print(f"Saved preview: {PREVIEW_OUT}")


if __name__ == "__main__":
    main()

