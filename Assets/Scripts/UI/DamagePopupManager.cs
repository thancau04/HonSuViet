using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý Object Pool cho DamagePopup và chống chồng số khi nhiều đòn nổ cùng lúc.
/// </summary>
public class DamagePopupManager : MonoBehaviour
{
    public static DamagePopupManager Instance { get; private set; }

    public DamagePopup prefab;
    public int initialPoolSize = 24;

    struct RecentSpawn
    {
        public Vector3 origin;
        public float time;
    }

    static readonly Color ColorNormal = new Color(1.000f, 0.973f, 0.906f, 1f);     // #FFF8E7
    static readonly Color ColorCrit = new Color(1.000f, 0.824f, 0.247f, 1f);       // #FFD23F
    static readonly Color ColorDeflect = new Color(0.302f, 1.000f, 0.792f, 1f);    // #4DFFCA
    static readonly Color ColorSpecial = new Color(1.000f, 0.620f, 0.173f, 1f);    // #FF9E2C
    static readonly Color ColorPlayerHurt = new Color(1.000f, 0.294f, 0.294f, 1f); // #FF4B4B
    static readonly Color ColorHeal = new Color(0.298f, 1.000f, 0.478f, 1f);       // #4CFF7A

    readonly Queue<DamagePopup> pool = new Queue<DamagePopup>();
    readonly List<RecentSpawn> recentSpawns = new List<RecentSpawn>(16);
    Transform poolRoot;
    int flipCounter;

    public int ActiveCount { get; private set; }
    public int TotalSpawned { get; private set; }

    void Awake()
    {
        Instance = this;
        var go = new GameObject("PopupPool");
        go.transform.SetParent(transform, false);
        poolRoot = go.transform;

        if (prefab != null)
        {
            for (int i = 0; i < initialPoolSize; i++)
                pool.Enqueue(CreateInstance());
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static void SpawnDamage(Vector3 worldPos, int amount, DamageKind kind, bool isPlayerTarget)
    {
        if (Instance == null || amount <= 0 || kind == DamageKind.SilentKill) return;

        if (isPlayerTarget)
        {
            Instance.SpawnInternal(worldPos, $"-{amount}", ColorPlayerHurt, 1.10f, PopupStyle.PlayerHurt);
            return;
        }

        switch (kind)
        {
            case DamageKind.Crit:
                Instance.SpawnInternal(worldPos, $"{amount}!", ColorCrit, 1.35f, PopupStyle.Crit);
                break;
            case DamageKind.Deflected:
                Instance.SpawnInternal(worldPos, $"PHẢN {amount}", ColorDeflect, 1.25f, PopupStyle.Deflect);
                break;
            case DamageKind.Special:
                Instance.SpawnInternal(worldPos, $"{amount}!", ColorSpecial, 1.30f, PopupStyle.Special);
                break;
            default:
                Instance.SpawnInternal(worldPos, $"{amount}", ColorNormal, 1.00f, PopupStyle.Normal);
                break;
        }
    }

    public static void SpawnHeal(Vector3 worldPos, int amount)
    {
        if (Instance == null || amount <= 0) return;
        Instance.SpawnInternal(worldPos, $"+{amount}", ColorHeal, 1.15f, PopupStyle.Heal);
    }

    public static void SpawnStatus(Vector3 worldPos, string text, Color color, float scale = 1.15f)
    {
        if (Instance == null || string.IsNullOrEmpty(text)) return;
        Instance.SpawnInternal(worldPos, text, color, scale, PopupStyle.Status);
    }

    void SpawnInternal(Vector3 worldPos, string text, Color color, float scale, PopupStyle style)
    {
        if (prefab == null) return;

        float now = Time.unscaledTime;
        int overlapCount = 0;
        for (int i = recentSpawns.Count - 1; i >= 0; i--)
        {
            if (now - recentSpawns[i].time > 0.15f)
            {
                recentSpawns.RemoveAt(i);
                continue;
            }
            if ((recentSpawns[i].origin - worldPos).sqrMagnitude <= 0.85f * 0.85f)
                overlapCount++;
        }

        recentSpawns.Add(new RecentSpawn { origin = worldPos, time = now });

        float sideSign = (flipCounter++ % 2 == 0) ? 1f : -1f;
        float jitterX = overlapCount == 0 ? 0f : ((overlapCount % 2 == 1 ? 1f : -1f) * 0.35f);
        float stackY = overlapCount * 0.32f;
        Vector3 spawnPos = worldPos + new Vector3(jitterX, stackY, 0f);

        DamagePopup popup = pool.Count > 0 ? pool.Dequeue() : CreateInstance();
        ActiveCount++;
        TotalSpawned++;
        popup.Show(text, color, scale, style, spawnPos, sideSign, ReturnToPool);
    }

    DamagePopup CreateInstance()
    {
        DamagePopup p = Instantiate(prefab, poolRoot);
        p.gameObject.SetActive(false);
        return p;
    }

    void ReturnToPool(DamagePopup p)
    {
        ActiveCount = Mathf.Max(0, ActiveCount - 1);
        if (p != null)
            pool.Enqueue(p);
    }
}

