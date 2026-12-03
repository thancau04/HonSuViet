"""
BƯỚC 2: Xử lý 3 ảnh nền trong Assets/Art/Background/:
- Kiểm tra & loại bỏ watermark góc dưới phải nếu có.
- Tự đo màu nền xám thực tế (~#808080) từ góc ảnh và xóa thành kênh alpha trong suốt (RGBA),
  bảo toàn nét viền dark-brown và làm mịn khử răng cưa ranh giới ngoài.
- Tự động tách các đối tượng rời nhau bằng connected components / bounding box thành PNG riêng
  vào Assets/Art/Background/Props/.
"""

import os
from collections import deque
import numpy as np
from PIL import Image

BASE_DIR = r"D:\Unity\Lab\HonSuViet\Assets\Art\Background"
PROPS_DIR = os.path.join(BASE_DIR, "Props")
os.makedirs(PROPS_DIR, exist_ok=True)


def estimate_gray_background(rgb_arr: np.ndarray) -> np.ndarray:
    """Đo màu nền xám thực tế từ 4 góc ảnh để tránh sai số nén JPG quanh #808080."""
    h, w, _ = rgb_arr.shape
    patches = [
        rgb_arr[0:24, 0:24],
        rgb_arr[0:24, w - 24:w],
        rgb_arr[h - 24:h, 0:24],
        rgb_arr[h - 24:h, w - 24:w],
    ]
    samples = np.concatenate([p.reshape(-1, 3) for p in patches], axis=0)
    return np.median(samples, axis=0).astype(np.int16)


def remove_bottom_right_watermark(arr: np.ndarray, bg_med: np.ndarray, bg_gray_tolerance: int = 24) -> np.ndarray:
    """Kiểm tra góc dưới phải trên sheet nền xám; nếu có watermark rời rạc thì xóa sạch về màu nền."""
    h, w, _ = arr.shape
    if np.max(np.abs(bg_med - 128)) < bg_gray_tolerance:
        roi = arr[max(0, h - 52):h, max(0, w - 150):w, :3].astype(np.int16)
        edge_dist = np.max(np.abs(roi - bg_med), axis=2)
        if np.any(edge_dist > 14):
            border_top = np.max(np.abs(arr[h - 54:h - 50, w - 152:w, :3].astype(np.int16) - bg_med))
            border_left = np.max(np.abs(arr[h - 52:h, w - 154:w - 150, :3].astype(np.int16) - bg_med))
            if border_top < bg_gray_tolerance and border_left < bg_gray_tolerance:
                arr[h - 52:h, w - 150:w, :3] = bg_med.astype(np.uint8)
    return arr


def dilate_bool(m: np.ndarray, radius: int) -> np.ndarray:
    res = m.copy()
    for _ in range(radius):
        res = res | \
            np.pad(res[:-1, :], ((1, 0), (0, 0)), mode="constant") | \
            np.pad(res[1:, :], ((0, 1), (0, 0)), mode="constant") | \
            np.pad(res[:, :-1], ((0, 0), (1, 0)), mode="constant") | \
            np.pad(res[:, 1:], ((0, 0), (0, 1)), mode="constant")
    return res


def extract_sheet_to_props(
    sheet_path: str,
    prefix: str,
    named_order=None,
    expected_count: int = 0,
    min_major_area: int = 2500,
    bg_tol: int = 18,
):
    """Xóa nền xám #808080 bằng flood-fill + khử lỗ xám khép kín, tách prop theo bounding box."""
    img = Image.open(sheet_path).convert("RGBA")
    arr = np.array(img, dtype=np.uint8)
    bg_med = estimate_gray_background(arr[:, :, :3])
    arr = remove_bottom_right_watermark(arr, bg_med, bg_gray_tolerance=bg_tol + 6)
    h, w, _ = arr.shape

    rgb = arr[:, :, :3].astype(np.int16)
    max_diff_bg = np.max(np.abs(rgb - bg_med), axis=2)
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    # 1) Nền xám liên thông từ 4 mép ảnh
    is_gray_outer = (max_diff_bg <= bg_tol) & (chroma <= 16)
    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_gray_outer[y, x] and not visited[y, x]:
                visited[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_gray_outer[y, x] and not visited[y, x]:
                visited[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_gray_outer[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    # 2) Lỗ xám khép kín giữa các khe cành/lá/rễ (nằm trong tolerance nền xám, chroma thấp để không chạm vỏ cây nâu)
    inner_gray = (~visited) & (max_diff_bg <= bg_tol) & (chroma <= 12)
    bg_mask = visited | inner_gray
    fg_mask = ~bg_mask

    # Khử viền xám nhẹ 1px tại ranh giới tiếp xúc nền
    dil_bg = dilate_bool(bg_mask, 1)
    aa_edge = fg_mask & dil_bg & (max_diff_bg <= bg_tol + 16) & (chroma <= 20)
    alpha = np.where(bg_mask, 0, np.where(aa_edge, 140, 255)).astype(np.uint8)
    arr[:, :, 3] = alpha

    # 3) Gom cụm prop chính (dilation 3px giữ trọn các đầu rễ/ngọn lá mảnh trong cùng 1 đối tượng)
    comp_mask = alpha > 16
    grouped = dilate_bool(comp_mask, 3)

    vis_cc = np.zeros((h, w), dtype=bool)
    major_boxes = []
    ys, xs = np.where(comp_mask)
    for sy, sx in zip(ys, xs):
        if vis_cc[sy, sx]:
            continue
        q = deque([(sy, sx)])
        vis_cc[sy, sx] = True
        min_y, max_y, min_x, max_x = sy, sy, sx, sx
        pix_count = 0
        while q:
            cy, cx = q.popleft()
            if comp_mask[cy, cx]:
                pix_count += 1
                if cy < min_y: min_y = cy
                if cy > max_y: max_y = cy
                if cx < min_x: min_x = cx
                if cx > max_x: max_x = cx
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    if dy == 0 and dx == 0:
                        continue
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < h and 0 <= nx < w and not vis_cc[ny, nx] and grouped[ny, nx]:
                        vis_cc[ny, nx] = True
                        q.append((ny, nx))
        if pix_count >= min_major_area:
            major_boxes.append([min_x, min_y, max_x + 1, max_y + 1, pix_count])

    # Xác định các component chính trước khi cắt: sắp xếp theo hàng (y // (0.55*h) hoặc 0.35*h) rồi trái -> phải
    row_band = int(h * 0.55) if named_order else int(h * 0.32)
    major_boxes.sort(key=lambda b: (b[1] // row_band, b[0]))

    if expected_count and len(major_boxes) != expected_count:
        raise RuntimeError(f"{os.path.basename(sheet_path)}: expected {expected_count} props, found {len(major_boxes)}: {major_boxes}")

    # Xóa các file cloud cũ thừa (nếu số lượng cloud thay đổi)
    if prefix == "Cloud":
        for fname in os.listdir(PROPS_DIR):
            if fname.startswith("Cloud_") and fname.endswith(".png"):
                os.remove(os.path.join(PROPS_DIR, fname))

    saved = []
    for idx, (x0, y0, x1, y1, count) in enumerate(major_boxes):
        pad = 4
        cx0 = max(0, x0 - pad)
        cy0 = max(0, y0 - pad)
        cx1 = min(w, x1 + pad)
        cy1 = min(h, y1 + pad)
        crop = arr[cy0:cy1, cx0:cx1].copy()
        name = named_order[idx] if (named_order and idx < len(named_order)) else f"{prefix}_{idx + 1}.png"
        out_path = os.path.join(PROPS_DIR, name)
        Image.fromarray(crop, "RGBA").save(out_path, "PNG")
        saved.append((name, (cx1 - cx0, cy1 - cy0), count))
    return saved


def process_all():
    sky_path = os.path.join(BASE_DIR, "BG_SkyMountain.png")
    clouds_path = os.path.join(BASE_DIR, "BG_Clouds_Sheet.png")
    foliage_path = os.path.join(BASE_DIR, "BG_Foliage_Sheet.png")

    if os.path.exists(sky_path):
        im_sky = Image.open(sky_path).convert("RGBA")
        im_sky.save(sky_path, "PNG")
        print("Verified BG_SkyMountain:", im_sky.size)

    if os.path.exists(clouds_path):
        clouds = extract_sheet_to_props(clouds_path, "Cloud", expected_count=5, min_major_area=2500, bg_tol=18)
        print("Extracted Clouds:", clouds)

    if os.path.exists(foliage_path):
        foliage = extract_sheet_to_props(
            foliage_path,
            "Foliage",
            named_order=["BanyanTree.png", "Bamboo.png", "Grass_Tuft.png", "Grass_Strip.png"],
            expected_count=4,
            min_major_area=2500,
            bg_tol=18,
        )
        print("Extracted Foliage:", foliage)


if __name__ == "__main__":
    process_all()
