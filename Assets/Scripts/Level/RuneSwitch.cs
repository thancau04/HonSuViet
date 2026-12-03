using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Trụ Ấn Đông Sơn cho SealGate & TimedSprintGate: dùng Prop_DongSon_Pillar_Sheet (0 tắt / 1 sáng ngọc),
/// nhận mọi đòn đánh/kỹ năng/đạn phản/Linh Thú, vẽ dây dẫn linh khí thường trực và bắn tia năng lượng tới cổng liên kết.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class RuneSwitch : MonoBehaviour, IWorldInteractableHit
{
    [Header("Hiển thị")]
    public SpriteRenderer spriteRenderer;
    public Sprite inactiveSprite;
    public Sprite activeSprite;
    public Light2D pointLight;
    public Color inactiveLightColor = new Color(0.95f, 0.25f, 0.20f, 1f);
    public Color activeLightColor = new Color(0.25f, 1f, 0.72f, 1f);

    [Header("Liên kết & Dây Dẫn")]
    public Transform beamTarget;
    public Transform conduitTarget;
    public float conduitFloorY = 0.08f;
    public bool allowReset = false;
    public Sprite softDotSprite;

    [Header("Kích hoạt bổ sung")]
    public GameObject[] objectsToEnable;

    public bool IsActivated { get; private set; }
    public event Action<RuneSwitch> Activated;

    static Material sharedLineMat;
    static Sprite fallbackDotSprite;
    static readonly Color ConduitLockedColor = new Color(0.95f, 0.62f, 0.22f, 0.42f);
    static readonly Color ConduitActiveColor = new Color(0.28f, 1f, 0.78f, 0.88f);

    LineRenderer conduitLine;
    readonly System.Collections.Generic.List<SpriteRenderer> conduitDots = new System.Collections.Generic.List<SpriteRenderer>();
    bool conduitHidden;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.size = new Vector2(1.1f, 2.2f);
            col.offset = new Vector2(0f, 1.1f);
        }
    }

    void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        ApplyVisual(false);
    }

    void Start()
    {
        BuildConduitLine();
    }

    void Update()
    {
        if (conduitLine != null && !conduitHidden && IsActivated)
        {
            float pulse = 0.72f + 0.22f * Mathf.Sin(Time.time * 4.5f);
            Color c = new Color(ConduitActiveColor.r, ConduitActiveColor.g, ConduitActiveColor.b, pulse);
            conduitLine.startColor = c;
            conduitLine.endColor = c;
            for (int i = 0; i < conduitDots.Count; i++)
            {
                if (conduitDots[i] != null)
                    conduitDots[i].color = c;
            }
        }
    }

    static Material GetSharedLineMaterial()
    {
        if (sharedLineMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh != null) sharedLineMat = new Material(sh);
        }
        return sharedLineMat;
    }

    Sprite ResolveDotSprite()
    {
        if (softDotSprite != null) return softDotSprite;
        if (fallbackDotSprite == null)
        {
            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[256];
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float dx = (x - 7.5f) / 7.5f;
                    float dy = (y - 7.5f) / 7.5f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    cols[y * 16 + x] = new Color(1f, 1f, 1f, d * d);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            fallbackDotSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        }
        return fallbackDotSprite;
    }

    void BuildConduitLine()
    {
        if (allowReset) return;
        Transform target = conduitTarget != null ? conduitTarget : beamTarget;
        if (target == null) return;

        GameObject go = new GameObject("ConduitLine");
        go.transform.SetParent(transform, false);
        conduitLine = go.AddComponent<LineRenderer>();
        conduitLine.useWorldSpace = true;
        conduitLine.sortingLayerName = "Default";
        conduitLine.sortingOrder = -1;
        conduitLine.startWidth = 0.06f;
        conduitLine.endWidth = 0.06f;
        conduitLine.numCornerVertices = 2;
        Material mat = GetSharedLineMaterial();
        if (mat != null) conduitLine.sharedMaterial = mat;

        Vector3 startPos = transform.position + Vector3.up * 0.22f;
        Vector3 endPos = conduitTarget != null
            ? conduitTarget.position
            : target.position + Vector3.up * 1.4f;

        if (Mathf.Abs(startPos.y - conduitFloorY) <= 0.35f)
        {
            conduitLine.positionCount = 3;
            conduitLine.SetPosition(0, new Vector3(startPos.x, conduitFloorY, 0f));
            conduitLine.SetPosition(1, new Vector3(endPos.x, conduitFloorY, 0f));
            conduitLine.SetPosition(2, endPos);
        }
        else
        {
            float dropX = startPos.x + (endPos.x >= startPos.x ? 1.55f : -1.55f);
            conduitLine.positionCount = 5;
            conduitLine.SetPosition(0, startPos);
            conduitLine.SetPosition(1, new Vector3(dropX, startPos.y, 0f));
            conduitLine.SetPosition(2, new Vector3(dropX, conduitFloorY, 0f));
            conduitLine.SetPosition(3, new Vector3(endPos.x, conduitFloorY, 0f));
            conduitLine.SetPosition(4, endPos);
        }

        Sprite dotSp = ResolveDotSprite();
        int count = conduitLine.positionCount;
        for (int i = 1; i < count - 1; i++)
        {
            GameObject dotGo = new GameObject($"ConduitDot_{i}");
            dotGo.transform.SetParent(go.transform, false);
            dotGo.transform.position = conduitLine.GetPosition(i);
            dotGo.transform.localScale = new Vector3(0.30f, 0.30f, 1f);
            SpriteRenderer sr = dotGo.AddComponent<SpriteRenderer>();
            sr.sprite = dotSp;
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 0;
            conduitDots.Add(sr);
        }

        UpdateConduitColor(IsActivated);
    }

    void UpdateConduitColor(bool active)
    {
        if (conduitLine == null) return;
        Color c = active ? ConduitActiveColor : ConduitLockedColor;
        conduitLine.startColor = c;
        conduitLine.endColor = c;
        for (int i = 0; i < conduitDots.Count; i++)
        {
            if (conduitDots[i] != null)
                conduitDots[i].color = c;
        }
    }

    public void HideConduit()
    {
        conduitHidden = true;
        if (conduitLine != null)
            conduitLine.enabled = false;
        for (int i = 0; i < conduitDots.Count; i++)
        {
            if (conduitDots[i] != null)
                conduitDots[i].enabled = false;
        }
    }

    public bool OnWorldHit(WorldHitSource source, Vector3 hitPos, PlayerEnergy energy, Health playerHealth)
    {
        return Activate();
    }

    public bool Activate()
    {
        if (IsActivated) return false;
        IsActivated = true;
        ApplyVisual(true);
        UpdateConduitColor(true);

        if (objectsToEnable != null)
        {
            for (int i = 0; i < objectsToEnable.Length; i++)
            {
                GameObject obj = objectsToEnable[i];
                if (obj == null) continue;
                obj.SetActive(true);
                FxLibrary.Play("upgrade", obj.transform.position, 1.15f);
            }
        }

        AudioManager.Play("upgrade_pick");
        FxLibrary.Play("upgrade", transform.position + Vector3.up * 1.4f, 1.1f);

        Transform target = conduitTarget != null ? conduitTarget : beamTarget;
        if (target != null)
        {
            Vector3 toPos = conduitTarget != null ? conduitTarget.position : target.position + Vector3.up * 1.5f;
            StartCoroutine(BeamRoutine(transform.position + Vector3.up * 1.6f, toPos));
        }

        Activated?.Invoke(this);
        return true;
    }

    public void ResetSwitch()
    {
        if (!allowReset) return;
        IsActivated = false;
        ApplyVisual(false);
        UpdateConduitColor(false);
    }

    void ApplyVisual(bool active)
    {
        if (spriteRenderer != null)
        {
            Sprite sp = active ? activeSprite : inactiveSprite;
            if (sp != null) spriteRenderer.sprite = sp;
        }
        if (pointLight != null)
        {
            pointLight.color = active ? activeLightColor : inactiveLightColor;
            pointLight.intensity = active ? 1.8f : 1.0f;
        }
    }

    IEnumerator BeamRoutine(Vector3 from, Vector3 to)
    {
        GameObject go = new GameObject("RuneBeam");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.startWidth = 0.14f;
        lr.endWidth = 0.08f;
        lr.sortingLayerName = "Default";
        lr.sortingOrder = 10;
        Material mat = GetSharedLineMaterial();
        if (mat != null) lr.sharedMaterial = mat;

        float dur = 0.35f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            Color c = Color.Lerp(new Color(0.30f, 1f, 0.75f, 0.95f), new Color(1f, 0.85f, 0.30f, 0f), p);
            lr.startColor = c;
            lr.endColor = c;
            lr.SetPosition(0, from);
            lr.SetPosition(1, Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, p)));
            yield return null;
        }
        Destroy(go);
    }
}
