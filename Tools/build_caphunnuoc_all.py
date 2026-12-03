import math
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SRC = Path(r"C:\Users\Administrator\Desktop\Model_Game\CaBanNuoc\CaPhunNuoc.png")
OUT_DIR = Path(r"C:\Users\Administrator\Desktop\Model_Game\CaBanNuoc")
ART_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af")

SHEET_W = 3600
SHEET_H = 1536
FLOOR_Y = 1380
SCALE = 0.44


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


def convert_model_to_rgba(src_path: Path) -> np.ndarray:
    """Convert CaPhunNuoc.png to clean transparent RGBA (skip if already transparent) and return working crop."""
    im = Image.open(src_path).convert("RGBA")
    arr = np.array(im)
    h, w, _ = arr.shape

    corners_opaque = np.median(arr[[5, 5, h - 6, h - 6], [5, w - 6, 5, w - 6], 3]) > 200
    if corners_opaque:
        rgb = arr[:, :, :3]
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
        Image.fromarray(rgba, mode="RGBA").save(src_path)
        print(f"Converted {src_path} to transparent RGBA ({w}x{h})")
    else:
        rgba = arr
        print(f"{src_path} is already transparent RGBA ({w}x{h})")

    # Save dark-slate visual verification of main RGBA cutout
    bg_chk = Image.new("RGBA", (w // 2, h // 2), (42, 48, 46, 255))
    sm_chk = Image.fromarray(rgba, mode="RGBA").resize((w // 2, h // 2), Image.Resampling.LANCZOS)
    Image.alpha_composite(bg_chk, sm_chk).convert("RGB").save(ART_DIR / "caphunnuoc_model_rgba_check.png")

    # Tight working crop with padding [y=40..1480, x=760..2000] -> 1240 x 1440
    return rgba[40:1480, 760:2000]


def sample_bilinear(rgba: np.ndarray, dx: np.ndarray, dy: np.ndarray) -> np.ndarray:
    """Inverse-map RGBA image by displacement fields (src = dst + offset)."""
    h, w, _ = rgba.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    src_x = np.clip(xx + dx, 0.0, w - 1.001)
    src_y = np.clip(yy + dy, 0.0, h - 1.001)

    x0 = np.floor(src_x).astype(np.int32)
    y0 = np.floor(src_y).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    wx = (src_x - x0)[:, :, None]
    wy = (src_y - y0)[:, :, None]

    warped = (
        rgba[y0, x0].astype(np.float32) * (1 - wx) * (1 - wy)
        + rgba[y0, x1].astype(np.float32) * wx * (1 - wy)
        + rgba[y1, x0].astype(np.float32) * (1 - wx) * wy
        + rgba[y1, x1].astype(np.float32) * wx * wy
    )
    return np.clip(np.round(warped), 0, 255).astype(np.uint8)


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_walk_frame(crop: np.ndarray, idx: int) -> Image.Image:
    """6-frame hunched waddling walk cycle."""
    h, w, _ = crop.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    phase = 2.0 * math.pi * idx / 6.0

    # Bob: Down dips (frames 1 & 4), Passing lifts slightly (frames 2 & 5)
    bob = -math.cos(2.0 * phase) * 24.0
    lean = (0.35 + 0.25 * math.sin(phase)) * 32.0

    torso_w = smoothstep(1050.0, 480.0, yy)
    dy = bob * smoothstep(1380.0, 960.0, yy)
    dx = -lean * torso_w  # lean forward to right (inverse warp subtracts from src_x)

    # Alternating legs below hip (y > 960): viewer's left leg (x < 600) vs right leg (x > 640)
    leg_y = smoothstep(950.0, 1340.0, yy)
    left_leg = leg_y * (1.0 - smoothstep(540.0, 660.0, xx))
    right_leg = leg_y * smoothstep(590.0, 720.0, xx)

    stride_l = math.sin(phase)
    stride_r = -math.sin(phase)
    lift_l = max(0.0, math.cos(phase))
    lift_r = max(0.0, -math.cos(phase))

    dx -= left_leg * stride_l * 65.0
    dx -= right_leg * stride_r * 65.0
    dy += left_leg * lift_l * 62.0
    dy += right_leg * lift_r * 62.0

    # Alternating arm swing
    arm_l = smoothstep(600.0, 920.0, yy) * (1.0 - smoothstep(320.0, 440.0, xx))
    arm_r = smoothstep(600.0, 920.0, yy) * smoothstep(810.0, 930.0, xx)
    dx -= arm_l * stride_r * 45.0
    dx -= arm_r * stride_l * 45.0

    # Gentle loincloth & dorsal fin sway
    loin = smoothstep(880.0, 1180.0, yy) * smoothstep(460.0, 560.0, xx) * (1.0 - smoothstep(680.0, 790.0, xx))
    dx -= loin * math.sin(2.0 * phase) * 20.0

    warped = sample_bilinear(crop, dx, dy)
    return Image.fromarray(warped, mode="RGBA")


def make_attack_frame(crop: np.ndarray, idx: int) -> Image.Image:
    """5-frame Telegraph & Water-Spit Attack."""
    h, w, _ = crop.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # Pose specs: (lean_forward_px, drop_y_px, cheek_puff_amount, arm_back_px)
    specs = [
        (-42.0, -14.0, 0.14, 48.0),   # Frame 0: Inhale / lean back
        (-68.0, -24.0, 0.24, 65.0),   # Frame 1: Max Puff / Telegraph Peak
        (88.0, 26.0, -0.08, -32.0),   # Frame 2: Snap Forward / Spit Fire
        (38.0, 12.0, -0.10, 12.0),    # Frame 3: Recoil / Follow-through
        (0.0, 0.0, 0.0, 0.0),         # Frame 4: Recovery
    ]
    lean, drop_y, puff, arm_back = specs[idx]

    upper_w = smoothstep(1340.0, 450.0, yy)
    dx = -lean * upper_w
    dy = -drop_y * smoothstep(1370.0, 750.0, yy)

    # Pull arms slightly backward during telegraph
    arm_l = smoothstep(600.0, 960.0, yy) * (1.0 - smoothstep(320.0, 440.0, xx))
    arm_r = smoothstep(600.0, 960.0, yy) * smoothstep(810.0, 930.0, xx)
    dx += (arm_l + arm_r) * arm_back

    # Swell cheeks & bristle dorsal fin on peak
    eye_protect = smoothstep(480.0, 535.0, yy)
    if puff != 0.0:
        for cx_c, cy_c in ((715.0, 560.0), (1035.0, 535.0)):
            rx = xx - cx_c
            ry = yy - cy_c
            falloff = np.exp(-(rx * rx + ry * ry) / (2.0 * 105.0 * 105.0)) * eye_protect
            dx -= rx * puff * falloff
            dy -= ry * puff * falloff

    if idx == 1:
        # Dorsal fin bristles straighter/taller
        fin = smoothstep(430.0, 150.0, yy)
        dy += fin * 35.0

    warped = sample_bilinear(crop, dx, dy)
    img = Image.fromarray(warped, mode="RGBA")
    draw = ImageDraw.Draw(img)

    # Compact cel-shaded cyan water VFX near mouth (shifted by lean)
    mx = int(970 + lean * 0.9)
    my = int(535 + drop_y * 0.65)
    INK = (42, 24, 18, 255)
    CYAN_DARK = (14, 168, 224, 240)
    CYAN_BRIGHT = (105, 240, 255, 245)
    WHITE = (242, 255, 255, 255)

    if idx == 1:
        # Glowing cyan water pressure around clamped lips + intense eye flare
        draw.ellipse([mx - 36, my - 24, mx + 22, my + 24], fill=(60, 232, 255, 130))
        draw.ellipse([mx - 20, my - 12, mx + 12, my + 12], fill=(220, 255, 255, 210))
        # Eye flash sparks
        for ex, ey in ((785, 445), (892, 438)):
            ex_s, ey_s = ex + lean * 0.7, ey + drop_y * 0.65
            draw.polygon([(ex_s - 34, ey_s), (ex_s, ey_s - 6), (ex_s + 38, ey_s), (ex_s, ey_s + 6)], fill=WHITE)
    elif idx == 2:
        # Compact pressurized cyan muzzle burst & spray droplets strictly in front of mouth (stays inside cell!)
        burst = [
            (mx - 10, my - 8),
            (mx + 62, my - 64),
            (mx + 148, my - 42),
            (mx + 106, my - 12),
            (mx + 185, my + 2),
            (mx + 115, my + 26),
            (mx + 150, my + 56),
            (mx + 56, my + 58),
            (mx - 8, my + 12),
        ]
        draw.polygon(burst, fill=CYAN_DARK, outline=INK, width=5)
        inner = [
            (mx - 2, my - 4),
            (mx + 56, my - 36),
            (mx + 118, my - 22),
            (mx + 92, my - 4),
            (mx + 146, my + 2),
            (mx + 88, my + 18),
            (mx + 52, my + 32),
        ]
        draw.polygon(inner, fill=CYAN_BRIGHT)
        draw.polygon([(mx + 10, my - 2), (mx + 85, my - 10), (mx + 110, my + 2), (mx + 75, my + 10)], fill=WHITE)
        for dx_o, dy_o, dr in [(168, -62, 11), (195, -18, 12), (174, 38, 10), (132, 72, 9)]:
            px, py = mx + dx_o, my + dy_o
            draw.ellipse([px - dr - 3, py - dr - 3, px + dr + 3, py + dr + 3], fill=INK)
            draw.ellipse([px - dr, py - dr, px + dr, py + dr], fill=CYAN_BRIGHT)
    elif idx == 3:
        # Tiny fading cyan droplets during recoil
        for dx_o, dy_o, dr in [(36, 12, 9), (74, 36, 7), (52, -16, 6), (92, 62, 5)]:
            px, py = mx + dx_o, my + dy_o
            draw.ellipse([px - dr - 2, py - dr - 2, px + dr + 2, py + dr + 2], fill=INK)
            draw.ellipse([px - dr, py - dr, px + dr, py + dr], fill=CYAN_BRIGHT)

    return img


def make_hurt_frame(crop: np.ndarray, idx: int) -> Image.Image:
    """4-frame Hurt / Knockback sequence."""
    h, w, _ = crop.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    specs = [
        (-86.0, -24.0, 54.0),   # Frame 0: Sharp impact hit jolt back
        (-105.0, 12.0, 88.0),   # Frame 1: Sliding stagger back on heels
        (-40.0, 42.0, 20.0),    # Frame 2: Low brace
        (0.0, 0.0, 0.0),        # Frame 3: Recovery
    ]
    back_shift, drop_y, arm_fling = specs[idx]
    upper_w = smoothstep(1360.0, 420.0, yy)
    dx = -back_shift * upper_w
    dy = -drop_y * smoothstep(1370.0, 620.0, yy)

    if arm_fling != 0.0:
        arm_l = smoothstep(560.0, 980.0, yy) * (1.0 - smoothstep(320.0, 440.0, xx))
        arm_r = smoothstep(560.0, 980.0, yy) * smoothstep(800.0, 930.0, xx)
        dx += arm_l * arm_fling
        dx -= arm_r * arm_fling * 0.75
        dy += (arm_l + arm_r) * (arm_fling * 0.45)

    warped = sample_bilinear(crop, dx, dy)
    img = Image.fromarray(warped, mode="RGBA")
    draw = ImageDraw.Draw(img)
    INK = (42, 24, 18, 255)

    if idx == 0:
        # Cyan chest droplets splashing forward from impact hit
        for px, py, r in [(845, 625, 10), (885, 590, 8), (875, 665, 7), (915, 628, 6)]:
            draw.ellipse([px - r - 3, py - r - 3, px + r + 3, py + r + 3], fill=INK)
            draw.ellipse([px - r, py - r, px + r, py + r], fill=(95, 235, 255, 240))
    elif idx == 1:
        # Compact cel-shaded skid dust puffs near heels at floor level
        for px, py, rx, ry in [(345, 1365, 36, 18), (395, 1378, 24, 14), (845, 1358, 30, 16)]:
            draw.ellipse([px - rx, py - ry, px + rx, py + ry], fill=(212, 206, 186, 225), outline=INK, width=4)
    elif idx == 2:
        # Crisp bracing skid lines near planted back foot
        for x0, y0, x1, y1 in [(335, 1365, 295, 1345), (345, 1385, 302, 1382)]:
            draw.line([(x0, y0), (x1, y1)], fill=INK, width=5)

    return img


def make_death_frame(crop: np.ndarray, idx: int) -> Image.Image:
    """5-frame Death -> dissolve into sea water & foam."""
    h, w, _ = crop.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    INK = (42, 24, 18, 255)
    WATER_DARK = (26, 168, 212, 235)
    WATER_BRIGHT = (105, 238, 255, 240)
    FOAM = (242, 254, 255, 245)

    if idx == 0:
        # Recoil stagger + glowing cyan cracks across scaly torso
        upper_w = smoothstep(1360.0, 420.0, yy)
        dx = 68.0 * upper_w
        dy = -32.0 * smoothstep(1370.0, 620.0, yy)
        warped = sample_bilinear(crop, dx, dy)
        # Dim yellow eyes slightly
        rgb_w = warped[:, :, :3].astype(np.float32)
        is_yellow = (rgb_w[:, :, 0] > 180) & (rgb_w[:, :, 1] > 170) & (rgb_w[:, :, 2] < 100)
        warped[is_yellow, :3] = (rgb_w[is_yellow] * 0.55).astype(np.uint8)
        img = Image.fromarray(warped, mode="RGBA")
        draw = ImageDraw.Draw(img)
        cracks = [
            [(560, 650), (610, 695), (585, 745), (635, 790)],
            [(710, 680), (665, 730), (695, 775)],
            [(620, 600), (650, 645)],
        ]
        for pts in cracks:
            draw.line(pts, fill=(40, 238, 255, 245), width=8, joint="curve")
            draw.line(pts, fill=FOAM, width=3, joint="curve")
        return img

    if idx == 1:
        # Collapse onto knees leaning forward + bursting cyan mist & bubbles
        upper_w = smoothstep(1380.0, 520.0, yy)
        dx = -55.0 * upper_w
        dy = -165.0 * smoothstep(1400.0, 460.0, yy)
        warped = sample_bilinear(crop, dx, dy)
        img = Image.fromarray(warped, mode="RGBA")
        draw = ImageDraw.Draw(img)
        for bx, by, br in [(475, 580, 24), (745, 520, 28), (525, 480, 18), (820, 680, 22), (420, 740, 20)]:
            draw.ellipse([bx - br, by - br, bx + br, by + br], fill=WATER_BRIGHT, outline=INK, width=4)
        for bx, by, br in [(560, 420, 12), (690, 445, 14), (795, 585, 11), (445, 645, 10)]:
            draw.ellipse([bx - br, by - br, bx + br, by + br], fill=FOAM, outline=INK, width=3)
        return img

    if idx == 2:
        # Dissolving body rapidly breaking apart into organic cyan water waves & foam puddle on ground
        upper_w = smoothstep(1380.0, 520.0, yy)
        dx = -35.0 * upper_w + np.sin(yy * 0.045) * 30.0 * smoothstep(1380.0, 600.0, yy)
        dy = -260.0 * smoothstep(1400.0, 460.0, yy)
        warped = sample_bilinear(crop, dx, dy)
        # Organic wavy melt fade (stronger melt near top/sides, solid cyan base)
        melt_wave = 0.55 + 0.30 * np.sin(xx * 0.024 + np.sin(yy * 0.03) * 2.0) + 0.20 * np.cos(yy * 0.055)
        keep_a = warped[:, :, 3].astype(np.float32) * np.clip(0.88 - smoothstep(1300.0, 420.0, yy) * 0.62, 0.12, 0.92) * np.clip(melt_wave, 0.25, 1.0)
        warped[:, :, 0] = np.clip(warped[:, :, 0] * 0.35 + 40, 0, 255).astype(np.uint8)
        warped[:, :, 1] = np.clip(warped[:, :, 1] * 0.72 + 85, 0, 255).astype(np.uint8)
        warped[:, :, 2] = np.clip(warped[:, :, 2] * 0.90 + 65, 0, 255).astype(np.uint8)
        warped[:, :, 3] = keep_a.astype(np.uint8)
        img = Image.fromarray(warped, mode="RGBA")
        draw = ImageDraw.Draw(img)
        draw.ellipse([360, 1295, 920, 1410], fill=WATER_DARK, outline=INK, width=5)
        draw.ellipse([410, 1315, 860, 1392], fill=WATER_BRIGHT)
        for fx, fy, fr in [(420, 1320, 26), (510, 1290, 32), (630, 1300, 34), (745, 1310, 28), (835, 1330, 22), (595, 1020, 16), (685, 880, 14), (495, 920, 12)]:
            draw.ellipse([fx - fr, fy - fr, fx + fr, fy + fr], fill=FOAM, outline=INK, width=4)
        return img

    if idx == 3:
        # Body completely gone: organic cel-shaded curved turquoise-cyan water splash & sea foam
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        draw = ImageDraw.Draw(img)
        splash_poly = [
            (375, 1385), (345, 1300), (320, 1185), (385, 1225), (425, 1120),
            (465, 1015), (510, 1135), (565, 965), (610, 1085), (665, 945),
            (705, 1110), (775, 1030), (805, 1175), (875, 1140), (885, 1265),
            (920, 1255), (890, 1385), (630, 1408)
        ]
        draw.polygon(splash_poly, fill=WATER_DARK, outline=INK, width=6)
        inner_splash = [
            (415, 1375), (455, 1185), (500, 1245), (570, 1065), (620, 1210),
            (668, 1045), (710, 1235), (775, 1145), (825, 1275), (855, 1375)
        ]
        draw.polygon(inner_splash, fill=WATER_BRIGHT)
        for fx, fy, fr in [(400, 1345, 28), (480, 1310, 38), (595, 1325, 44), (720, 1305, 38), (830, 1340, 30), (565, 955, 18), (665, 935, 18), (465, 1005, 16)]:
            draw.ellipse([fx - fr, fy - fr, fx + fr, fy + fr], fill=FOAM, outline=INK, width=4)
        for bx, by, br in [(520, 845, 15), (655, 800, 16), (785, 905, 13), (445, 920, 12)]:
            draw.ellipse([bx - br, by - br, bx + br, by + br], fill=WATER_BRIGHT, outline=INK, width=4)
        return img

    # Frame 4: Final fading white sea-foam bubbles & small ripples above ground
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    for rx0, ry0, rx1, ry1 in [(470, 1368, 790, 1396), (540, 1375, 720, 1392)]:
        draw.arc([rx0, ry0, rx1, ry1], start=10, end=170, fill=(140, 240, 255, 220), width=4)
    for bx, by, br in [(535, 1180, 18), (645, 1055, 16), (725, 1140, 14), (585, 935, 11), (675, 1265, 12), (510, 1295, 9)]:
        draw.ellipse([bx - br, by - br, bx + br, by + br], fill=FOAM, outline=INK, width=3)
    return img


def pack_sheet(name: str, frames: list[Image.Image], preview_dur: int, crop_ref_x: int, crop_ref_y: int) -> None:
    """Place frames into uniform cells inside 3600x1536 RGBA sheet and save GIF & strip previews."""
    n = len(frames)
    cell_w = SHEET_W // n
    cell_h = SHEET_H
    assert cell_w * n == SHEET_W

    sheet = Image.new("RGBA", (SHEET_W, SHEET_H), (0, 0, 0, 0))
    nw = int(round(frames[0].width * SCALE))
    nh = int(round(frames[0].height * SCALE))
    px = cell_w // 2 - int(round(crop_ref_x * SCALE))
    py = FLOOR_Y - int(round(crop_ref_y * SCALE))

    assert px >= 0 and px + nw <= cell_w, f"{name} horizontal overflow: px={px}, nw={nw}, cell_w={cell_w}"
    assert py >= 0 and py + nh <= cell_h, f"{name} vertical overflow: py={py}, nh={nh}, cell_h={cell_h}"

    gif_frames = []
    strip = Image.new("RGB", (240 * n, int(240 * cell_h / cell_w)), (42, 48, 46))
    sh_s = strip.height

    for i, fr in enumerate(frames):
        scaled = fr.resize((nw, nh), Image.Resampling.LANCZOS)
        cell = Image.new("RGBA", (cell_w, cell_h), (0, 0, 0, 0))
        cell.paste(scaled, (px, py), scaled)
        sheet.paste(cell, (i * cell_w, 0), cell)

        gw, gh = 360, int(round(360 * cell_h / cell_w))
        bg = Image.new("RGBA", (gw, gh), (42, 48, 46, 255))
        sm = cell.resize((gw, gh), Image.Resampling.LANCZOS)
        bg = Image.alpha_composite(bg, sm).convert("RGB")
        gif_frames.append(bg.quantize(colors=256, method=Image.Quantize.MEDIANCUT))

        st_sm = cell.resize((240, sh_s), Image.Resampling.LANCZOS)
        strip.paste(st_sm, (i * 240, 0), st_sm)

    sheet_path = OUT_DIR / f"CaPhunNuoc_{name}.png"
    gif_path = OUT_DIR / f"CaPhunNuoc_{name}_preview.gif"
    sheet.save(sheet_path)
    gif_frames[0].save(gif_path, save_all=True, append_images=gif_frames[1:], duration=preview_dur, loop=0)
    strip.save(ART_DIR / f"caphunnuoc_{name.lower()}_strip.png")
    print(f"Saved {sheet_path} ({sheet.size}, {n} frames @ {cell_w}x{cell_h})")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    ART_DIR.mkdir(parents=True, exist_ok=True)

    crop = convert_model_to_rgba(SRC)

    # Measure stable torso X center & planted foot Y on neutral reference crop
    alpha0 = crop[:, :, 3] > 20
    ys0, xs0 = np.where(alpha0)
    band = (ys0 >= crop.shape[0] * 0.45) & (ys0 <= crop.shape[0] * 0.95)
    ref_x = int(round(np.median(xs0[band])))
    ref_y = int(ys0.max())

    walk_frames = [make_walk_frame(crop, i) for i in range(6)]
    attack_frames = [make_attack_frame(crop, i) for i in range(5)]
    hurt_frames = [make_hurt_frame(crop, i) for i in range(4)]
    death_frames = [make_death_frame(crop, i) for i in range(5)]

    pack_sheet("Walk", walk_frames, 110, ref_x, ref_y)
    pack_sheet("Attack", attack_frames, 140, ref_x, ref_y)
    pack_sheet("Hurt", hurt_frames, 95, ref_x, ref_y)
    pack_sheet("Death", death_frames, 145, ref_x, ref_y)


if __name__ == "__main__":
    main()
