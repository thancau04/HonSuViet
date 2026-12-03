using UnityEngine;

/// <summary>
/// Tự động lặp ngang vô tận (seamless mirror-tile) và tạo hiệu ứng parallax cho background 2D theo Main Camera.
/// </summary>
[DefaultExecutionOrder(10)]
public class ParallaxBackground : MonoBehaviour
{
    [Header("Tham chiếu & Tốc độ")]
    public Transform cameraTransform;
    [Range(0f, 1f)]
    [Tooltip("0 = đứng yên theo thế giới, 1 = bám sát camera như nền chân trời rất xa.")]
    public float followCameraFactor = 0.78f;
    [Range(0f, 1f)]
    public float followCameraYFactor = 0f;
    public float referenceCameraY = 2.5f;

    [Header("Lặp ngang")]
    public bool mirrorAlternateTiles = true;

    SpriteRenderer[] tiles;
    Transform[] rootTiles;
    float[] baseScaleX;
    float tileWidth;
    float anchorY;

    void Awake()
    {
        InitTiles();
    }

    void Start()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        UpdatePositions();
    }

    void LateUpdate()
    {
        UpdatePositions();
    }

    /// <summary>
    /// Khởi tạo danh sách tile trực tiếp (child cấp 1) và đo bề rộng thế giới của mỗi tile.
    /// </summary>
    public void InitTiles()
    {
        int count = transform.childCount;
        rootTiles = new Transform[count];
        tiles = new SpriteRenderer[count];
        baseScaleX = new float[count];
        anchorY = transform.position.y;
        tileWidth = 0f;

        for (int i = 0; i < count; i++)
        {
            Transform child = transform.GetChild(i);
            rootTiles[i] = child;
            baseScaleX[i] = Mathf.Abs(child.localScale.x);
            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null) sr = child.GetComponentInChildren<SpriteRenderer>();
            tiles[i] = sr;
            if (tileWidth <= 0.001f && sr != null && sr.sprite != null)
                tileWidth = sr.sprite.bounds.size.x * Mathf.Abs(sr.transform.lossyScale.x);
        }
    }

    /// <summary>
    /// Cập nhật vị trí các tile quanh camera theo parallax ngang và lật đối xứng cả cây/tre con đi kèm.
    /// </summary>
    public void UpdatePositions()
    {
        if (rootTiles == null || rootTiles.Length == 0) InitTiles();
        if (rootTiles == null || rootTiles.Length == 0 || tileWidth <= 0.001f) return;

        Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
        if (cam == null) return;

        float camX = cam.position.x;
        float baseOffset = camX * followCameraFactor;
        int centerIndex = Mathf.RoundToInt((camX - baseOffset) / tileWidth);
        int halfCount = rootTiles.Length / 2;

        for (int i = 0; i < rootTiles.Length; i++)
        {
            Transform tileTf = rootTiles[i];
            if (tileTf == null) continue;

            int idx = centerIndex + (i - halfCount);
            Vector3 pos = tileTf.position;
            pos.x = baseOffset + idx * tileWidth;
            pos.y = anchorY + (cam.position.y - referenceCameraY) * followCameraYFactor;
            tileTf.position = pos;

            if (mirrorAlternateTiles)
            {
                bool flip = (idx & 1) != 0;
                Vector3 sc = tileTf.localScale;
                sc.x = flip ? -baseScaleX[i] : baseScaleX[i];
                tileTf.localScale = sc;
                if (tiles[i] != null) tiles[i].flipX = false;
            }
        }
    }
}

