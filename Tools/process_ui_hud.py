import os
import shutil
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

HUD_SRC_PRIMARY = r"D:\Unity\Lab\HonSuViet\Assets\Art\UI\UI_HUD_Sheet.png"
HUD_SRC_FALLBACK = r"C:\Users\Administrator\Desktop\Model_Game\Map\UI_HUD_Sheet.png.png"
PORTRAIT_SRC_PRIMARY = r"D:\Unity\Lab\HonSuViet\Assets\Art\UI\UI_SonTinh_Portrait.png"
PORTRAIT_SRC_FALLBACK = r"C:\Users\Administrator\Desktop\Model_Game\Map\UI_SonTinh_Portrait.png"

SLICED_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\UI\Sliced"
FONTS_OUT = r"D:\Unity\Lab\HonSuViet\Assets\Art\UI\Fonts"
WIN_FONT_SRC = r"C:\Windows\Fonts\segoeuib.ttf"
PREVIEW_OUT = r"C:\Users\Administrator\.gemini\antigravity\brain\a5ee2026-a766-439b-a3e8-048bd439b35d\scratch\ui_hud_preview.png"


def pick_existing(primary: str, fallback: str) -> str:
    if os.path.exists(primary):
        return primary
    if os.path.exists(fallback):
        return fallback
    raise FileNotFoundError(f"Neither {primary} nor {fallback} exists.")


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


def outer_flood_key(path: str):
    arr = np.array(Image.open(path).convert("RGBA"))
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    bg = detect_bg(rgb)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    cand = (diff <= 18) & (chroma <= 14)
    # Remove bottom-right star watermark (last 220x220 corner where chroma <= 22)
    wm = (np.arange(h)[:, None] >= h - 220) & (np.arange(w)[None, :] >= w - 220) & (chroma <= 22)
    cand |= wm

    vis = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if cand[y, x] and not vis[y, x]:
                vis[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if cand[y, x] and not vis[y, x]:
                vis[y, x] = True
                q.append((y, x))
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

    fg = ~vis & ~wm
    out = arr.copy()
    out[~fg, 3] = 0

    bg_dil = dilate4(vis | wm)
    fringe = fg & bg_dil & (diff <= 28) & (chroma <= 18)
    out[fringe, 3] = 0
    return out, fg, bg


def find_major_components(mask: np.ndarray, min_area_full: int = 4000):
    # Downsample 2x for fast connected-component bounding boxes, then refine at full res
    m2 = mask[::2, ::2]
    h2, w2 = m2.shape
    lab = np.zeros((h2, w2), dtype=np.int32)
    cur = 0
    boxes = []
    ys, xs = np.nonzero(m2)
    for y, x in zip(ys, xs):
        if lab[y, x] != 0:
            continue
        cur += 1
        q = deque([(int(y), int(x))])
        lab[y, x] = cur
        miny = maxy = y
        minx = maxx = x
        cnt = 0
        while q:
            cy, cx = q.popleft()
            cnt += 1
            if cy < miny:
                miny = cy
            if cy > maxy:
                maxy = cy
            if cx < minx:
                minx = cx
            if cx > maxx:
                maxx = cx
            if cy > 0 and m2[cy - 1, cx] and lab[cy - 1, cx] == 0:
                lab[cy - 1, cx] = cur
                q.append((cy - 1, cx))
            if cy + 1 < h2 and m2[cy + 1, cx] and lab[cy + 1, cx] == 0:
                lab[cy + 1, cx] = cur
                q.append((cy + 1, cx))
            if cx > 0 and m2[cy, cx - 1] and lab[cy, cx - 1] == 0:
                lab[cy, cx - 1] = cur
                q.append((cy, cx - 1))
            if cx + 1 < w2 and m2[cy, cx + 1] and lab[cy, cx + 1] == 0:
                lab[cy, cx + 1] = cur
                q.append((cy, cx + 1))
        if cnt * 4 >= min_area_full:
            boxes.append((max(0, minx * 2 - 2), max(0, miny * 2 - 2), min(mask.shape[1] - 1, maxx * 2 + 2), min(mask.shape[0] - 1, maxy * 2 + 2)))
    return boxes


def tight_crop_padded(rgba_sub: np.ndarray, pad: int = 2) -> Image.Image:
    a = rgba_sub[:, :, 3] > 0
    ys = np.flatnonzero(np.any(a, axis=1))
    xs = np.flatnonzero(np.any(a, axis=0))
    crop = rgba_sub[int(ys[0]) : int(ys[-1]) + 1, int(xs[0]) : int(xs[-1]) + 1]
    im = Image.fromarray(crop, "RGBA")
    if pad <= 0:
        return im
    canvas = Image.new("RGBA", (im.width + 2 * pad, im.height + 2 * pad), (0, 0, 0, 0))
    canvas.alpha_composite(im, (pad, pad))
    return canvas


def process_hud_sheet():
    src = pick_existing(HUD_SRC_PRIMARY, HUD_SRC_FALLBACK)
    out, fg, bg = outer_flood_key(src)
    alpha = out[:, :, 3] > 0
    boxes = find_major_components(alpha, min_area_full=20000)
    if len(boxes) != 6:
        raise RuntimeError(f"Expected 6 HUD components, got {len(boxes)}: {boxes}")

    # Sort: left column (cx < w/3) top->bottom, then right column top->bottom
    w = out.shape[1]
    boxes.sort(key=lambda b: (0 if (b[0] + b[2]) * 0.5 < w * 0.4 else 1, b[1]))

    names = [
        "UI_PortraitFrame.png",
        "UI_StagePlaque.png",
        "UI_HealthFrame.png",
        "UI_HealthFill.png",
        "UI_EnergyFrame.png",
        "UI_EnergyFill.png",
    ]
    results = []
    for name, (x0, y0, x1, y1) in zip(names, boxes):
        sub = out[y0 : y1 + 1, x0 : x1 + 1].copy()
        im = tight_crop_padded(sub, pad=2)
        im.save(os.path.join(SLICED_OUT, name))
        results.append((name, im))
        print(f"{name}: {im.size}")
    return results


def process_portrait():
    src = pick_existing(PORTRAIT_SRC_PRIMARY, PORTRAIT_SRC_FALLBACK)
    out, fg, bg = outer_flood_key(src)
    # Clear the enclosed background-gray pocket trapped behind the headband ribbon near x=[1130..1240], y=[590..700]
    h, w, _ = out.shape
    rgb = out[:, :, :3].astype(np.int16)
    diff = np.max(np.abs(rgb - bg[None, None, :]), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)
    yy = np.arange(h)[:, None]
    xx = np.arange(w)[None, :]
    zone = (xx >= 1130) & (xx <= 1240) & (yy >= 590) & (yy <= 700)
    pocket = (out[:, :, 3] > 0) & zone & (diff <= 16) & (chroma <= 12)
    if np.any(pocket):
        out[pocket, 3] = 0
        p_dil = dilate4(pocket)
        fringe = (out[:, :, 3] > 0) & zone & p_dil & (diff <= 26) & (chroma <= 18)
        out[fringe, 3] = 0

    alpha = out[:, :, 3] > 0
    boxes = find_major_components(alpha, min_area_full=100000)
    if len(boxes) != 1:
        raise RuntimeError(f"Expected 1 main portrait component, got {len(boxes)}: {boxes}")
    x0, y0, x1, y1 = boxes[0]
    im = tight_crop_padded(out[y0 : y1 + 1, x0 : x1 + 1].copy(), pad=2)
    im.save(os.path.join(SLICED_OUT, "UI_SonTinh_Portrait.png"))
    print(f"UI_SonTinh_Portrait.png: {im.size}")
    return im


def generate_circle_mask():
    hi = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    draw = ImageDraw.Draw(hi)
    draw.ellipse([16, 16, 1007, 1007], fill=(255, 255, 255, 255))
    mask = hi.resize((256, 256), Image.Resampling.LANCZOS)
    mask.save(os.path.join(SLICED_OUT, "UI_CircleMask.png"))
    print(f"UI_CircleMask.png: {mask.size}")
    return mask


def copy_font():
    os.makedirs(FONTS_OUT, exist_ok=True)
    dst = os.path.join(FONTS_OUT, "SegoeUI_Bold.ttf")
    shutil.copy2(WIN_FONT_SRC, dst)
    print(f"Copied font: {dst}")


def save_preview(hud_items, portrait_im):
    pw, ph = 1800, 960
    prev = Image.new("RGBA", (pw, ph), (32, 38, 46, 255))
    draw = ImageDraw.Draw(prev)
    for cy in range(0, ph, 24):
        for cx in range(0, pw, 24):
            if ((cx // 24) + (cy // 24)) % 2 == 0:
                draw.rectangle([cx, cy, cx + 23, cy + 23], fill=(42, 50, 60, 255))

    # Left: PortraitFrame, StagePlaque, SonTinh_Portrait
    items = dict(hud_items)
    pf = items["UI_PortraitFrame.png"].resize((320, 326), Image.Resampling.LANCZOS)
    sp = items["UI_StagePlaque.png"].resize((360, 154), Image.Resampling.LANCZOS)
    prev.alpha_composite(pf, (60, 60))
    prev.alpha_composite(sp, (40, 440))

    # Right top->bottom: HealthFrame, HealthFill, EnergyFrame, EnergyFill
    ry = 60
    for k in ["UI_HealthFrame.png", "UI_HealthFill.png", "UI_EnergyFrame.png", "UI_EnergyFill.png"]:
        im = items[k]
        sc = min(720.0 / im.width, 130.0 / im.height)
        rs = im.resize((int(im.width * sc), int(im.height * sc)), Image.Resampling.LANCZOS)
        prev.alpha_composite(rs, (460, ry))
        ry += 155

    # Far right: Portrait
    psc = min(520.0 / portrait_im.width, 640.0 / portrait_im.height)
    prs = portrait_im.resize((int(portrait_im.width * psc), int(portrait_im.height * psc)), Image.Resampling.LANCZOS)
    prev.alpha_composite(prs, (1240, 120))

    os.makedirs(os.path.dirname(PREVIEW_OUT), exist_ok=True)
    prev.save(PREVIEW_OUT)
    print(f"Saved preview: {PREVIEW_OUT}")


if __name__ == "__main__":
    os.makedirs(SLICED_OUT, exist_ok=True)
    hud_items = process_hud_sheet()
    portrait_im = process_portrait()
    generate_circle_mask()
    copy_font()
    save_preview(hud_items, portrait_im)

