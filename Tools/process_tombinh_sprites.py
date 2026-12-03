import json
from pathlib import Path
from collections import deque
import numpy as np
from PIL import Image

SRC_DIR = Path(r"C:\Users\Administrator\Desktop\Model_Game\TomBinh")
OUT_DIR = Path(r"D:\Unity\Lab\HonSuViet\Assets\Sprites\TomBinh")
SCRATCH_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af\scratch\tombinh_preview")

CELL_W = 1088
CELL_H = 1248
FLOOR_Y = 1144  # 104px bottom margin -> pivot.y = 104 / 1248 = 0.08333333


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


def remove_gray_background(rgb: np.ndarray, wm_rect: tuple[int, int, int, int] | None = None) -> tuple[np.ndarray, np.ndarray]:
    """Return clean RGBA image and foreground mask, removing outer and enclosed gray pockets."""
    h, w, _ = rgb.shape
    work = rgb.copy()
    bg = np.median(work[[5, 5, h - 6, h - 6], [5, w - 6, 5, w - 6]], axis=0).astype(np.float32)

    if wm_rect is not None:
        wy0, wy1, wx0, wx1 = wm_rect
        work[wy0:wy1, wx0:wx1] = bg.astype(np.uint8)

    diff = np.abs(work.astype(np.float32) - bg).max(axis=2)
    chroma = work.max(axis=2).astype(np.int16) - work.min(axis=2).astype(np.int16)

    close_bg = diff < 20.0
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

    candidate_hole = (~outer_bg) & (diff < 14.0) & (chroma < 12)
    if candidate_hole.any():
        h_lab = fast_cc(candidate_hole)
        vals, counts = np.unique(h_lab[h_lab > 0], return_counts=True)
        big_holes = {int(v) for v, c in zip(vals, counts) if c >= 45}
        if big_holes:
            outer_bg |= np.isin(h_lab, list(big_holes))

    fg = ~outer_bg
    pad_bg = np.pad(outer_bg, 1, mode="constant", constant_values=True)
    touch_bg = (pad_bg[:-2, 1:-1] | pad_bg[2:, 1:-1] | pad_bg[1:-1, :-2] | pad_bg[1:-1, 2:]) & fg

    alpha = np.where(fg, 255.0, 0.0)
    rgb_out = work.astype(np.float32)

    edge_soft = touch_bg & (diff < 42.0)
    if edge_soft.any():
        t = np.clip((diff[edge_soft] - 12.0) / 28.0, 0.0, 1.0)
        alpha[edge_soft] = t * 255.0
        a_safe = np.maximum(t[:, None], 0.20)
        unpre = (rgb_out[edge_soft] - (1.0 - a_safe) * bg[None, :]) / a_safe
        rgb_out[edge_soft] = np.clip(unpre, 0.0, 255.0)

    rgba = np.dstack([np.clip(rgb_out, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8)
    rgba[~fg, 3] = 0
    return rgba, fg


def apply_custom_crossing_cleanup(name: str, frame_rgbas: list[np.ndarray], src_rgba: np.ndarray):
    """Apply precision contour splits on the 5 antenna-vs-spear crossings measured on seams_ruler.png."""
    if name == "Idle":
        # Seam Idle_2_3: Frame 2 spear tip ends under Frame 3 antenna; clear Frame 3 left antenna wing [2350..2415] from Frame 2
        f2 = frame_rgbas[2]
        f3 = frame_rgbas[3]
        for y in range(355, 415):
            if y < 382:
                f2[y, 2350:2415, 3] = 0
            elif y <= 399:
                u = (399 - y) / 17.0
                sl = int(round(2389 + u * 5))
                sr = int(round(2402 - u * 4))
                f2[y, 2350:sl, 3] = 0
                f2[y, sr:2415, 3] = 0
            else:
                f2[y, 2350:2384, 3] = 0
                f2[y, 2403:2415, 3] = 0

        for y in range(375, 415):
            for x in range(2384, 2406):
                if y >= 400:
                    f3[y, x, 3] = 0
                elif y >= 392 and x >= 2388 and x <= 2401:
                    r, g, b, a = f3[y, x]
                    if a > 0 and (int(r) - int(b)) > 48:
                        f3[y, x] = np.array([128, 60, 48, 255], dtype=np.uint8)

    elif name == "Walk":
        # Walk_1_2: x in [1220..1260], y in [290..350]
        # Frame 1 spear right border tracks vertically around x <= 1236 (barb sticks to 1241 around y=318..336)
        # Frame 2 antenna sits purely right of spear (x >= 1236 above y=317, x >= 1242 around barb)
        f1 = frame_rgbas[1]
        f2 = frame_rgbas[2]
        # Frame 1: erase protruding right antenna segments inside [290..350, 1234..1295]
        for y in range(290, 355):
            x_lim = 1241 if 316 <= y <= 338 else 1234
            f1[y, x_lim:1300, 3] = 0
        # Frame 2: erase ALL Frame 1 spear shadow/outline left of antenna boundary inside [270..385, 1170..1260]
        for y in range(270, 385):
            if 296 <= y <= 338:
                x_min = 1243 if 316 <= y <= 336 else 1236
                f2[y, 1170:x_min, 3] = 0
            else:
                f2[y, 1170:1255, 3] = 0

        # Walk_2_3: x in [1710..1810], y in [280..390]
        # Frame 2 spear stays <= 1762 (except upper tip <= 1756, bone <= 1763); Frame 3 antenna sits >= 1762
        f2 = frame_rgbas[2]
        f3 = frame_rgbas[3]
        for y in range(280, 390):
            x_lim = 1764 if y >= 355 else (1758 if 308 <= y <= 325 else 1756)
            f2[y, x_lim:1825, 3] = 0
        for y in range(280, 390):
            if 308 <= y <= 360:
                x_min = 1760 if y <= 326 else 1757
                f3[y, 1710:x_min, 3] = 0
            else:
                f3[y, 1710:1772, 3] = 0

        # Walk_3_4: Frame 3 angled coral spear crosses Frame 4 curved diagonal antenna in [2350..2425, 285..385]
        f3 = frame_rgbas[3]
        f4 = frame_rgbas[4]
        for y in range(275, 392):
            u = (380.0 - y) / 94.0
            cx_spear = 2376.0 + u * 32.0
            hw = 17.0 * (1.0 - 0.65 * max(0.0, u))
            sl = int(round(cx_spear - hw))
            sr = int(round(cx_spear + hw))
            f3[y, 2245:sl, 3] = 0
            f3[y, sr:2445, 3] = 0
            # On f4, erase ONLY narrow coral spear core [sl..sr] & below-antenna tip (y > 350 and coral)
            f4[y, sl : sr + 1, 3] = 0
            for x in range(2335, 2425):
                if f4[y, x, 3] > 0:
                    r, _, b, _ = f4[y, x]
                    if (int(r) - int(b)) > 42 and y > 345:
                        f4[y, x, 3] = 0
        f4[366:395, 2345:2425, 3] = 0

        # Cleanly reconstruct the ~18px occluded segment of Frame 4's upper brown antenna behind Frame 3's coral spear
        # using original border pixels outside the spear [x=2412, y=288] -> [x=2364, y=346]
        from PIL import ImageDraw
        patch_f4 = Image.fromarray(f4, mode="RGBA")
        draw = ImageDraw.Draw(patch_f4)
        # Quadratic Bezier points across the spear gap: (2415, 286) -> (2392, 319) -> (2366, 344)
        p0, p1, p2 = (2415.0, 286.0), (2392.0, 319.0), (2366.0, 344.0)
        pts = []
        for step in range(41):
            t = step / 40.0
            bx = (1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t ** 2 * p2[0]
            by = (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t ** 2 * p2[1]
            pts.append((bx, by))
        # Dark-brown outer ink (~10px) then cel-shaded maroon interior (~5px)
        draw.line(pts, fill=(46, 22, 18, 255), width=10, joint="curve")
        draw.line(pts, fill=(144, 66, 50, 255), width=5, joint="curve")
        # Thin upper highlight ridge (~2px)
        pts_hi = [(x - 1, y - 1) for x, y in pts]
        draw.line(pts_hi, fill=(186, 86, 62, 255), width=2, joint="curve")
        f4[:] = np.array(patch_f4)

        # Walk_4_5: x in [2810..2930], y in [290..390]
        # Frame 4 spear stays <= 2869 (tip at 2862, barb at 2868 y=312..325, main right edge <= 2863 below y=340)
        f4 = frame_rgbas[4]
        f5 = frame_rgbas[5]
        for y in range(290, 390):
            x_lim = 2870 if y <= 332 else 2864
            f4[y, x_lim:2935, 3] = 0
        for y in range(290, 390):
            x_min = 2872 if y <= 332 else 2866
            f5[y, 2810:x_min, 3] = 0


def segment_sheet(name: str, expected_n: int, crossings: list[dict], scale_factor: float, is_death: bool = False):
    rgb = np.array(Image.open(SRC_DIR / f"{name}.png").convert("RGB"))
    h, w, _ = rgb.shape
    wm_rect = (1140, h, 2940, w) if name == "Death" else ((h - 100, h, w - 100, w) if name == "Attack" else None)
    rgba, fg = remove_gray_background(rgb, wm_rect=wm_rect)

    fg_cut = fg.copy()
    for cr in crossings:
        y0, y1, x0, x1 = cr["cut"]
        fg_cut[y0:y1, x0:x1] = False

    lab = fast_cc(fg_cut)
    vals, counts = np.unique(lab[lab > 0], return_counts=True)
    big_ids = [int(v) for v, c in zip(vals, counts) if c > 5000]

    bodies = []
    for bid in big_ids:
        ys, xs = np.where(lab == bid)
        bodies.append((float(xs.mean()), bid))
    bodies.sort(key=lambda t: t[0])

    expected_bodies = expected_n - 1 if is_death else expected_n
    assert len(bodies) == expected_bodies, f"{name}: expected {expected_bodies} main bodies, got {len(bodies)}"

    frame_masks = [np.zeros((h, w), dtype=bool) for _ in range(expected_n)]
    for i, (_, bid) in enumerate(bodies):
        frame_masks[i] = (lab == bid)

    body_centroids = []
    for i in range(expected_bodies):
        ys, xs = np.where(frame_masks[i])
        body_centroids.append(np.stack([ys[::15], xs[::15]], axis=1).astype(np.float32))

    small_ids = [int(v) for v, c in zip(vals, counts) if c <= 5000]
    death_split_x = int(np.where(frame_masks[3])[1].max()) + 20 if is_death else w + 1

    for sid in small_ids:
        mask_s = (lab == sid)
        sys, sxs = np.where(mask_s)
        cy, cx = float(sys.mean()), float(sxs.mean())

        if is_death and cx >= death_split_x:
            frame_masks[4] |= mask_s
            continue

        # Explicit check for detached antenna left wings in Walk_3_4 (x in [2245..2385], y in [295..385]) -> belongs to Frame 4!
        if name == "Walk" and 2245 <= cx <= 2385 and 295 <= cy <= 385:
            frame_masks[4] |= mask_s
            continue

        # Ignore tiny isolated specks completely outside crossing areas that were severed right inside cut
        assigned_cross = False
        for cr in crossings:
            by0, by1, bx0, bx1 = cr["cut"]
            if by0 - 40 <= cy <= by1 + 40 and bx0 - 90 <= cx <= bx1 + 25:
                r_m = float(rgba[mask_s, 0].mean())
                b_m = float(rgba[mask_s, 2].mean())
                if cx < bx0 and (r_m - b_m) < 48:
                    frame_masks[cr["right_idx"]] |= mask_s
                    assigned_cross = True
                    break
        if assigned_cross:
            continue

        best_idx = 0
        best_d2 = 1e18
        pts = np.stack([sys[::max(1, len(sys) // 8)], sxs[::max(1, len(sxs) // 8)]], axis=1).astype(np.float32)
        for bi, bpts in enumerate(body_centroids):
            d2 = ((pts[:, None, :] - bpts[None, :, :]) ** 2).sum(axis=2).min()
            if d2 < best_d2:
                best_d2 = d2
                best_idx = bi
        if best_d2 <= 220.0 ** 2:
            frame_masks[best_idx] |= mask_s

    frame_rgbas = []
    for i in range(expected_n):
        f_img = np.zeros_like(rgba)
        m = frame_masks[i]
        f_img[m] = rgba[m]
        frame_rgbas.append(f_img)

    # Restore crossing cut pixels cleanly back into the paired frames before applying contour separation
    if name == "Idle":
        y0, y1, x0, x1 = 370, 415, 2385, 2410
        frame_rgbas[2][y0:y1, x0:x1] = rgba[y0:y1, x0:x1]
        frame_rgbas[3][y0:y1, x0:x1] = rgba[y0:y1, x0:x1]
    elif name == "Walk":
        for cr in crossings:
            y0, y1, x0, x1 = cr["cut"]
            frame_rgbas[cr["left_idx"]][y0:y1, x0:x1] = rgba[y0:y1, x0:x1]
            frame_rgbas[cr["right_idx"]][y0:y1, x0:x1] = rgba[y0:y1, x0:x1]

    apply_custom_crossing_cleanup(name, frame_rgbas, rgba)

    sheet = Image.new("RGBA", (CELL_W * expected_n, CELL_H), (0, 0, 0, 0))
    aligned_meta = []
    for i, f_img in enumerate(frame_rgbas):
        alpha = f_img[:, :, 3] > 15
        ys, xs = np.where(alpha)
        x0, x1 = int(xs.min()), int(xs.max())
        y0, y1 = int(ys.min()), int(ys.max())
        sub_pil = Image.fromarray(f_img[y0 : y1 + 1, x0 : x1 + 1], mode="RGBA")
        nw = max(1, int(round(sub_pil.width * scale_factor)))
        nh = max(1, int(round(sub_pil.height * scale_factor)))
        scaled = sub_pil.resize((nw, nh), Image.Resampling.LANCZOS)

        sa = np.array(scaled)[:, :, 3] > 20
        sys_s, sxs_s = np.where(sa)
        if name == "Death" and i >= 3:
            anchor_x = int(round(np.median(sxs_s)))
            foot_y_local = int(sys_s.max())
        else:
            band = (sys_s >= nh * 0.45) & (sys_s <= nh * 0.94)
            anchor_x = int(round(np.median(sxs_s[band]))) if band.any() else int(round(np.median(sxs_s)))
            row_counts = sa.sum(axis=1)
            heavy_rows = np.where(row_counts >= 14)[0]
            foot_y_local = int(heavy_rows.max()) if len(heavy_rows) else int(sys_s.max())
            if name == "Attack" and i in (2, 3):
                anchor_x -= 35

        px = CELL_W // 2 - anchor_x
        py = FLOOR_Y - foot_y_local
        assert px >= 0 and px + nw <= CELL_W, f"{name}[{i}] X overflow: px={px}, nw={nw}, cell={CELL_W}"
        assert py >= 0 and py + nh <= CELL_H, f"{name}[{i}] Y overflow: py={py}, nh={nh}, cell={CELL_H}"

        sheet.paste(scaled, (i * CELL_W + px, py), scaled)
        aligned_meta.append({"frame": i, "scaled_size": (nw, nh), "paste": (px, py)})

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = OUT_DIR / f"TomBinh_{name}.png"
    sheet.save(out_path)
    print(f"Saved {out_path} ({sheet.size[0]}x{sheet.size[1]}), frames={expected_n}, scale={scale_factor:.3f}")
    return out_path, aligned_meta


def make_previews():
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    configs = [
        ("Idle", 4, [{"cut": (370, 415, 2385, 2410), "left_idx": 2, "right_idx": 3}], 1.000, False, 150),
        ("Walk", 6, [
            {"cut": (290, 365, 1230, 1248), "left_idx": 1, "right_idx": 2},
            {"cut": (305, 365, 1748, 1770), "left_idx": 2, "right_idx": 3},
            {"cut": (270, 385, 2360, 2420), "left_idx": 3, "right_idx": 4},
            {"cut": (315, 365, 2860, 2878), "left_idx": 4, "right_idx": 5},
        ], 1.073, False, 110),
        ("Attack", 5, [], 1.150, False, 120),
        ("Hurt", 4, [], 1.022, False, 85),
        ("Death", 5, [], 1.099, True, 135),
    ]
    summary = {}
    for name, n, cr, sc, is_d, dur in configs:
        p, meta = segment_sheet(name, n, cr, sc, is_death=is_d)
        summary[name] = meta
        im = Image.open(p)
        frames = [im.crop((i * CELL_W, 0, (i + 1) * CELL_W, CELL_H)) for i in range(n)]
        gif_frames = []
        for fr in frames:
            bg = Image.new("RGBA", (CELL_W // 2, CELL_H // 2), (48, 56, 52, 255))
            sm = fr.resize((CELL_W // 2, CELL_H // 2), Image.Resampling.LANCZOS)
            bg.paste(sm, (0, 0), sm)
            gif_frames.append(bg.convert("P", palette=Image.Palette.ADAPTIVE))
        gif_frames[0].save(SCRATCH_DIR / f"TomBinh_{name}.gif", save_all=True, append_images=gif_frames[1:], duration=dur, loop=0)

        grid = Image.new("RGB", ((CELL_W // 4) * n, CELL_H // 4), (48, 56, 52))
        for idx, fr in enumerate(frames):
            q = fr.resize((CELL_W // 4, CELL_H // 4), Image.Resampling.LANCZOS)
            grid.paste(q, (idx * (CELL_W // 4), 0), q)
        grid.save(SCRATCH_DIR / f"TomBinh_{name}_sheet.png")

    (SCRATCH_DIR / "meta.json").write_text(json.dumps(summary, indent=2))
    print("All 5 TomBinh sprite sheets & previews regenerated cleanly.")


if __name__ == "__main__":
    make_previews()
