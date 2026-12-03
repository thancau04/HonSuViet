import math
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

SRC = Path(r"C:\Users\Administrator\Desktop\Model_Game\CaBanNuoc\CaPhunNuoc.png")
OUT_DIR = Path(r"C:\Users\Administrator\Desktop\Model_Game\CaBanNuoc")
ART_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af")

NUM_FRAMES = 4
CELL_W = 960
CELL_H = 1088
FLOOR_Y = 1004


def fast_cc(mask: np.ndarray) -> np.ndarray:
    """Fast 8-connected component labeling via horizontal run-length union-find."""
    h, w = mask.shape
    parent = [0]
    padded = np.pad(mask.astype(np.int8), ((0, 0), (1, 1)))
    diffs = np.diff(padded, axis=1)
    starts_all = np.where(diffs == 1)
    ends_all = np.where(diffs == -1)

    row_starts = [[] for _ in range(h)]
    row_ends = [[] for _ in range(h)]
    row_ids = [[] for _ in range(h)]
    for (r, s), (_, e) in zip(zip(*starts_all), zip(*ends_all)):
        rid = len(parent)
        parent.append(rid)
        row_starts[r].append(s)
        row_ends[r].append(e)
        row_ids[r].append(rid)

    def find(x: int) -> int:
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    def union(a: int, b: int) -> None:
        ra, rb = find(a), find(b)
        if ra != rb:
            if ra < rb:
                parent[rb] = ra
            else:
                parent[ra] = rb

    for r in range(1, h):
        s0, e0, id0 = row_starts[r - 1], row_ends[r - 1], row_ids[r - 1]
        s1, e1, id1 = row_starts[r], row_ends[r], row_ids[r]
        if not s0 or not s1:
            continue
        i = j = 0
        n0, n1 = len(s0), len(s1)
        while i < n0 and j < n1:
            if s1[j] <= e0[i] and s0[i] <= e1[j]:
                union(id0[i], id1[j])
            if e0[i] < e1[j]:
                i += 1
            else:
                j += 1

    lab = np.zeros((h, w), dtype=np.int32)
    root_map = {}
    nxt = 0
    for r in range(h):
        for s, e, rid in zip(row_starts[r], row_ends[r], row_ids[r]):
            rt = find(rid)
            if rt not in root_map:
                nxt += 1
                root_map[rt] = nxt
            lab[r, s:e] = root_map[rt]
    return lab


def extract_clean_caphunnuoc(src_path: Path) -> np.ndarray:
    """Remove neutral gray background cleanly and crop with generous padding."""
    rgb = np.array(Image.open(src_path).convert("RGB"))
    h, w, _ = rgb.shape
    bg = np.median(rgb[[5, 5, h - 6, h - 6], [5, w - 6, 5, w - 6]], axis=0).astype(np.float32)
    diff = np.abs(rgb.astype(np.float32) - bg).max(axis=2)
    chroma = rgb.max(axis=2).astype(np.int16) - rgb.min(axis=2).astype(np.int16)

    close_bg = diff < 18.0
    outer_bg = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if close_bg[0, x] and not outer_bg[0, x]:
            outer_bg[0, x] = True
            q.append((0, x))
        if close_bg[h - 1, x] and not outer_bg[h - 1, x]:
            outer_bg[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if close_bg[y, 0] and not outer_bg[y, 0]:
            outer_bg[y, 0] = True
            q.append((y, 0))
        if close_bg[y, w - 1] and not outer_bg[y, w - 1]:
            outer_bg[y, w - 1] = True
            q.append((y, w - 1))
    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not outer_bg[ny, nx] and close_bg[ny, nx]:
                outer_bg[ny, nx] = True
                q.append((ny, nx))

    cand = (~outer_bg) & (diff < 13.0) & (chroma < 10)
    if cand.any():
        hl = fast_cc(cand)
        vals, counts = np.unique(hl[hl > 0], return_counts=True)
        holes = [int(v) for v, c in zip(vals, counts) if c >= 40]
        if holes:
            outer_bg |= np.isin(hl, holes)

    fg = ~outer_bg
    pad_bg = np.pad(outer_bg, 1, mode="constant", constant_values=True)
    touch_bg = (pad_bg[:-2, 1:-1] | pad_bg[2:, 1:-1] | pad_bg[1:-1, :-2] | pad_bg[1:-1, 2:]) & fg

    alpha = np.where(fg, 255.0, 0.0)
    rgb_f = rgb.astype(np.float32)
    soft = touch_bg & (diff < 40.0)
    if soft.any():
        t = np.clip((diff[soft] - 10.0) / 28.0, 0.0, 1.0)
        alpha[soft] = t * 255.0
        a_s = np.maximum(t[:, None], 0.22)
        rgb_f[soft] = np.clip((rgb_f[soft] - (1.0 - a_s) * bg[None, :]) / a_s, 0, 255)

    rgba = np.dstack([np.clip(rgb_f, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8)
    rgba[~fg, 3] = 0

    # Crop tightly around fg bbox [798..1959, 87..1443] -> x=[760..2000], y=[40..1480] (1240 x 1440)
    return rgba[40:1480, 760:2000]


def deform_idle_frame(crop_rgba: np.ndarray, frame_idx: int) -> Image.Image:
    """Create 1 frame of CaPhunNuoc Idle: grounded feet, breathing torso, cheek water-sac puff, dorsal fin sway & mouth droplets."""
    phase = 2.0 * math.pi * frame_idx / NUM_FRAMES
    breath = math.sin(phase)
    puff = 0.5 * (1.0 + math.sin(phase))

    h, w, _ = crop_rgba.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # 1. Grounded vertical breathing lift (feet at y ~ 1403 remain completely locked!)
    upper_w = np.clip((1220.0 - yy) / 680.0, 0.0, 1.0)
    upper_w = upper_w * upper_w * (3.0 - 2.0 * upper_w)
    dy = breath * 22.0 * upper_w

    # 2. Puffed white cheek sacs swelling outward cleanly (protect eyes above y=490)
    eye_protect = np.clip((yy - 490.0) / 55.0, 0.0, 1.0)
    dx = np.zeros_like(xx)
    for cx_c, cy_c in ((715.0, 560.0), (1035.0, 535.0)):
        rx = xx - cx_c
        ry = yy - cy_c
        r2 = rx * rx + ry * ry
        falloff = np.exp(-r2 / (2.0 * 100.0 * 100.0)) * eye_protect
        # Inverse warp: subtract outward offset from src_x/src_y to expand cheek radially outward!
        expand = puff * 0.085 * falloff
        dx -= rx * expand
        dy -= ry * expand

    # 3. Subtle dorsal fin wave at top (y < 430) & subtle shoulder breadth expansion on inhale
    fin_w = np.clip((430.0 - yy) / 240.0, 0.0, 1.0)
    dx += math.sin(phase - 0.5) * 9.0 * fin_w * np.sin((430.0 - yy) * 0.015)

    shoulder_w = np.clip(1.0 - np.abs(yy - 690.0) / 260.0, 0.0, 1.0)
    dx -= (xx - 640.0) * 0.014 * breath * shoulder_w

    src_x = np.clip(xx + dx, 0.0, w - 1.001)
    src_y = np.clip(yy + dy, 0.0, h - 1.001)

    x0 = np.floor(src_x).astype(np.int32)
    y0 = np.floor(src_y).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    wx = (src_x - x0)[:, :, None]
    wy = (src_y - y0)[:, :, None]

    warped = (
        crop_rgba[y0, x0].astype(np.float32) * (1 - wx) * (1 - wy)
        + crop_rgba[y0, x1].astype(np.float32) * wx * (1 - wy)
        + crop_rgba[y1, x0].astype(np.float32) * (1 - wx) * wy
        + crop_rgba[y1, x1].astype(np.float32) * wx * wy
    )
    frame_pil = Image.fromarray(np.clip(np.round(warped), 0, 255).astype(np.uint8), mode="RGBA")

    # 4. Crisp cel-shaded water droplets near open mouth (~ (955, 540) in cropped coords) during peak/exhale
    if frame_idx in (1, 2, 3):
        draw = ImageDraw.Draw(frame_pil)
        drops = []
        if frame_idx == 1:
            drops = [(980, 560, 11), (1005, 588, 7)]
        elif frame_idx == 2:
            drops = [(998, 595, 12), (1028, 632, 8), (968, 562, 6)]
        elif frame_idx == 3:
            drops = [(1012, 635, 9), (1044, 672, 6)]
        for mx, my, mr in drops:
            # Dark-brown ink outline + bright aqua-cyan droplet + tiny white specular dot
            draw.ellipse([mx - mr - 3, my - mr - 3, mx + mr + 3, my + mr + 3], fill=(42, 24, 18, 245))
            draw.ellipse([mx - mr, my - mr, mx + mr, my + mr], fill=(115, 228, 248, 235))
            hs = max(2, mr // 3)
            draw.ellipse([mx - mr // 2, my - mr // 2, mx - mr // 2 + hs, my - mr // 2 + hs], fill=(240, 255, 255, 255))

    return frame_pil


def build_all():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    ART_DIR.mkdir(parents=True, exist_ok=True)
    crop_rgba = extract_clean_caphunnuoc(SRC)

    scale = 0.68
    sheet = Image.new("RGBA", (CELL_W * NUM_FRAMES, CELL_H), (0, 0, 0, 0))
    gif_frames = []

    # Measure stable X-center of feet/legs on frame 0 so horizontal alignment stays consistent
    base_fr = deform_idle_frame(crop_rgba, 0)
    nw = int(round(base_fr.width * scale))
    nh = int(round(base_fr.height * scale))
    base_scaled = base_fr.resize((nw, nh), Image.Resampling.LANCZOS)
    bs_alpha = np.array(base_scaled)[:, :, 3] > 20
    bys, bxs = np.where(bs_alpha)
    band = (bys >= nh * 0.45) & (bys <= nh * 0.95)
    anchor_x = int(round(np.median(bxs[band]))) if band.any() else int(round(np.median(bxs)))
    foot_y = int(bys.max())

    px = CELL_W // 2 - anchor_x
    py = FLOOR_Y - foot_y
    assert px >= 0 and px + nw <= CELL_W, f"X overflow: px={px}, nw={nw}"
    assert py >= 0 and py + nh <= CELL_H, f"Y overflow: py={py}, nh={nh}"

    for f in range(NUM_FRAMES):
        fr = deform_idle_frame(crop_rgba, f).resize((nw, nh), Image.Resampling.LANCZOS)
        cell = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
        cell.paste(fr, (px, py), fr)
        sheet.paste(cell, (f * CELL_W, 0), cell)

        gw, gh = 480, 544
        bg = Image.new("RGBA", (gw, gh), (42, 48, 46, 255))
        sm = cell.resize((gw, gh), Image.Resampling.LANCZOS)
        bg = Image.alpha_composite(bg, sm).convert("RGB")
        gif_frames.append(bg.quantize(colors=256, method=Image.Quantize.MEDIANCUT))

    sheet_path = OUT_DIR / "CaPhunNuoc_Idle.png"
    gif_path = OUT_DIR / "CaPhunNuoc_Idle_preview.gif"
    art_gif = ART_DIR / "caphunnuoc_idle_preview.gif"
    art_strip = ART_DIR / "caphunnuoc_idle_strip.png"

    sheet.save(sheet_path)
    gif_frames[0].save(gif_path, save_all=True, append_images=gif_frames[1:], duration=160, loop=0)
    gif_frames[0].save(art_gif, save_all=True, append_images=gif_frames[1:], duration=160, loop=0)

    strip = Image.new("RGB", (240 * NUM_FRAMES, 272), (42, 48, 46))
    for i in range(NUM_FRAMES):
        sub = sheet.crop((i * CELL_W, 0, (i + 1) * CELL_W, CELL_H)).resize((240, 272), Image.Resampling.LANCZOS)
        strip.paste(sub, (i * 240, 0), sub)
    strip.save(art_strip)

    print(f"Saved:\n  {sheet_path} ({sheet.size})\n  {gif_path}")


if __name__ == "__main__":
    build_all()

