import numpy as np
from PIL import Image
from pathlib import Path

SRC = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af\ground_tile_cross_section_1795587870474.jpg")
OUT = Path(r"D:\Unity\Lab\HonSuViet\Assets\Art\Background\Ground_DirtStone.png")
TEST_OUT = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\532eff7c-0f6a-4d36-958b-fb159d1422af\scratch\ground_tile_test.png")


def find_min_cost_seam(strip_a: np.ndarray, strip_b: np.ndarray) -> np.ndarray:
    """Find a vertical minimum-error cut x[y] through an overlap strip [H, W, 3] using DP."""
    h, w, _ = strip_a.shape
    diff = np.abs(strip_a.astype(np.float32) - strip_b.astype(np.float32)).sum(axis=2)
    # Slight penalty against jagged jumps and staying very close to borders
    dp = np.zeros((h, w), dtype=np.float32)
    back = np.zeros((h, w), dtype=np.int32)
    dp[0] = diff[0]
    for y in range(1, h):
        for x in range(w):
            x0 = max(0, x - 2)
            x1 = min(w, x + 3)
            seg = dp[y - 1, x0:x1] + np.abs(np.arange(x0, x1) - x) * 6.0
            best_rel = int(np.argmin(seg))
            dp[y, x] = diff[y, x] + seg[best_rel]
            back[y, x] = x0 + best_rel
    path = np.zeros(h, dtype=np.int32)
    path[h - 1] = int(np.argmin(dp[h - 1]))
    for y in range(h - 2, -1, -1):
        path[y] = back[y + 1, path[y + 1]]
    return path


def main():
    img = np.array(Image.open(SRC).convert("RGB"))
    # Crop vertically to remove white above grass tips and white gaps at bottom
    y_top, y_bot = 194, 688
    crop = img[y_top:y_bot]  # (494, 1376, 3)

    # Search for best overlap window (xl around left interior, xr around right interior)
    ov = 72
    best_score = 1e18
    best_pair = None
    for xl in range(140, 340, 4):
        for xr in range(980, 1180, 4):
            if xr - xl < 760:
                continue
            diff = np.abs(crop[:, xl:xl + ov].astype(np.float32) - crop[:, xr:xr + ov].astype(np.float32)).mean()
            if diff < best_score:
                best_score = diff
                best_pair = (xl, xr)

    xl, xr = best_pair
    print(f"Chosen overlap pair: xl={xl}, xr={xr}, width={xr - xl}, mean_diff={best_score:.2f}")

    # Quilt using minimum-cost DP cut through the overlap band [xl..xl+ov] vs [xr..xr+ov]
    # Output tile spans [xl + ov // 2 .. xr + ov // 2] conceptually, stitched seamlessly at seam col 0:
    # We'll place left side starting from xr (which turns into start after DP cut from right->left)
    strip_r = crop[:, xr:xr + ov]
    strip_l = crop[:, xl:xl + ov]
    seam_x = find_min_cost_seam(strip_r, strip_l)

    tile_w = xr - xl
    tile = np.zeros((crop.shape[0], tile_w, 3), dtype=np.uint8)
    # Interior [ov .. tile_w] comes directly from crop[:, xl + ov : xr + ov] ? Wait:
    # Let's index carefully:
    # Periodic signal: segment S = crop[:, xl : xr + ov], period = xr - xl = tile_w.
    # So column i in [0, ov) overlaps with column i + tile_w (= xr + i)!
    # We stitch strip_r (ending at xr + ov) into strip_l (starting at xl):
    # For each row y, pixels [0 .. seam_x[y]) use strip_r[y], and [seam_x[y] .. ov) use strip_l[y]
    # with a very narrow 3px anti-aliased feather right on the seam!
    merged_ov = np.zeros((crop.shape[0], ov, 3), dtype=np.float32)
    sr_f = strip_r.astype(np.float32)
    sl_f = strip_l.astype(np.float32)
    for y in range(crop.shape[0]):
        sx = int(seam_x[y])
        for x in range(ov):
            d = x - sx
            if d <= -2:
                w_l = 0.0
            elif d >= 2:
                w_l = 1.0
            else:
                w_l = (d + 2) / 4.0
            merged_ov[y, x] = sr_f[y, x] * (1.0 - w_l) + sl_f[y, x] * w_l

    tile[:, :ov] = np.clip(np.round(merged_ov), 0, 255).astype(np.uint8)
    tile[:, ov:] = crop[:, xl + ov:xr]

    # Shift horizontally by tile_w // 3 so the stitched seam sits visibly away from 0 during preview,
    # or check raw tile directly (since tile[:, 0] meets tile[:, tile_w-1] continuously!)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    TEST_OUT.parent.mkdir(parents=True, exist_ok=True)
    # Save RGBA (fully opaque) PNG cleanly
    Image.fromarray(tile, mode="RGB").convert("RGBA").save(OUT)

    # Create 2x side-by-side preview + mark original wrap seam
    tiled_2x = np.concatenate([tile, tile], axis=1)
    Image.fromarray(tiled_2x, mode="RGB").save(TEST_OUT)
    print(f"Saved Ground_DirtStone.png: {tile.shape[1]}x{tile.shape[0]} -> {OUT}")


if __name__ == "__main__":
    main()

