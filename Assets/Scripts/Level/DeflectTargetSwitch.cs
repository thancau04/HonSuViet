using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Chuông Đồng Đông Sơn tầm cao (Prop_DongSon_Bell_Sheet, Pivot TopCenter):
/// kích hoạt bằng đạn phản WaterShot, Gà Chín Cựa, Dời Núi hoặc đánh nhảy tới để hạ cầu tắt / kích sáng Trụ Ấn.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class DeflectTargetSwitch : MonoBehaviour, IWorldInteractableHit
{
    [Header("Hiển thị")]
    public SpriteRenderer spriteRenderer;
    public Sprite idleSprite;
    public Sprite ringSprite;
    public Light2D bellLight;

    [Header("Hành động khi kích hoạt")]
    public GameObject[] objectsToEnable;
    public GameObject[] objectsToDisable;
    public RuneSwitch linkedRuneSwitch;

    public bool IsActivated { get; private set; }

    static Material sharedWaveMat;

    void Reset()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.size = new Vector2(1.5f, 1.8f);
            col.offset = new Vector2(0f, -0.9f);
        }
    }

    void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col != null) col.isTrigger = true;
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null && idleSprite != null)
            spriteRenderer.sprite = idleSprite;
        if (bellLight != null)
            bellLight.intensity = 0.8f;
    }

    public bool OnWorldHit(WorldHitSource source, Vector3 hitPos, PlayerEnergy energy, Health playerHealth)
    {
        if (IsActivated) return false;
        IsActivated = true;

        if (spriteRenderer != null && ringSprite != null)
            spriteRenderer.sprite = ringSprite;
        if (bellLight != null)
        {
            bellLight.color = new Color(1f, 0.88f, 0.35f, 1f);
            bellLight.intensity = 2.0f;
        }

        if (objectsToEnable != null)
        {
            for (int i = 0; i < objectsToEnable.Length; i++)
            {
                if (objectsToEnable[i] != null)
                    objectsToEnable[i].SetActive(true);
            }
        }
        if (objectsToDisable != null)
        {
            for (int i = 0; i < objectsToDisable.Length; i++)
            {
                if (objectsToDisable[i] != null)
                    objectsToDisable[i].SetActive(false);
            }
        }

        if (linkedRuneSwitch != null)
            linkedRuneSwitch.Activate();

        AudioManager.Play("upgrade_pick");
        FxLibrary.Play("upgrade", transform.position + Vector3.down * 0.9f, 1.3f);
        StartCoroutine(SpawnGoldWave(transform.position + Vector3.down * 0.9f));
        DamagePopupManager.SpawnStatus(transform.position + Vector3.up * 0.3f, "CHUÔNG VANG!", new Color(1f, 0.824f, 0.247f, 1f), 1.2f);
        return true;
    }

    IEnumerator SpawnGoldWave(Vector3 origin)
    {
        GameObject go = new GameObject("BellGoldWave");
        go.transform.position = origin;
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 32;
        lr.startWidth = 0.14f;
        lr.endWidth = 0.14f;
        lr.sortingLayerName = "Default";
        lr.sortingOrder = 10;
        if (sharedWaveMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh != null) sharedWaveMat = new Material(sh);
        }
        if (sharedWaveMat != null) lr.sharedMaterial = sharedWaveMat;

        float dur = 0.32f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            float r = Mathf.Lerp(0.4f, 3.2f, p);
            Color c = Color.Lerp(new Color(1f, 0.85f, 0.25f, 0.95f), new Color(1f, 0.95f, 0.6f, 0f), p);
            lr.startColor = c;
            lr.endColor = c;
            for (int i = 0; i < 32; i++)
            {
                float a = (i / 32f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            yield return null;
        }
        Destroy(go);
    }
}

