using System.Collections;
using UnityEngine;

/// <summary>
/// Sét đánh đỉnh bão (Màn 3): chu kỳ 5.5s, hiện tia ngắm 1.25s (khóa vị trí sau 0.3s đầu,
/// tự bắt mặt đất/bệ dưới chân người chơi) rồi đánh tia sét gây 15 dmg trong radius = 0.9u. Tắt hoàn toàn bên trong Zone_Boss.
/// </summary>
public class StormStrike : MonoBehaviour
{
    [System.Serializable]
    public struct StormZone
    {
        public float minX;
        public float maxX;
        public float fallbackGroundY;
    }

    [Header("Vùng hoạt động (ngoài Boss Arena)")]
    public float activeMinX = 56.0f;
    public float activeMaxX = 70.0f;
    public float groundY = 0f;
    public StormZone[] stormZones;
    public LayerMask groundLayer;
    public EncounterZone bossZone;

    [Header("Chu kỳ & Sát thương")]
    public float idleTime = 4.0f;
    public float trackTime = 0.30f;
    public float lockWarnTime = 0.95f;
    public float strikeDuration = 0.25f;
    public float strikeRadius = 0.9f;
    public int damage = 15;
    public LayerMask playerLayer;
    public Sprite softDotSprite;

    public bool IsSuppressedByBoss => bossZone != null && bossZone.isBossArena && IsPlayerInBossArena();
    public bool IsTelegraphing { get; private set; }
    public Vector3 CurrentTargetPos { get; private set; }

    static Material sharedLineMat;

    Transform playerTf;
    GameObject warnMarker;
    SpriteRenderer warnSr;
    LineRenderer aimLine;
    LineRenderer groundRing;

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerTf = p.transform;
        if (groundLayer == 0)
            groundLayer = LayerMask.GetMask("Ground");
        BuildVisuals();
        StartCoroutine(StrikeCycleRoutine());
    }

    void OnDestroy()
    {
        if (warnMarker != null) Destroy(warnMarker);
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

    void BuildVisuals()
    {
        warnMarker = new GameObject("StormStrike_Visual");
        warnMarker.transform.SetParent(transform, false);

        if (softDotSprite != null)
        {
            warnSr = warnMarker.AddComponent<SpriteRenderer>();
            warnSr.sprite = softDotSprite;
            warnSr.sortingLayerName = "Default";
            warnSr.sortingOrder = 8;
            warnSr.enabled = false;
        }

        aimLine = warnMarker.AddComponent<LineRenderer>();
        aimLine.positionCount = 2;
        aimLine.sortingLayerName = "Default";
        aimLine.sortingOrder = 9;
        Material mat = GetSharedLineMaterial();
        if (mat != null) aimLine.sharedMaterial = mat;
        aimLine.enabled = false;

        GameObject ringGo = new GameObject("StormStrike_RuneRing");
        ringGo.transform.SetParent(warnMarker.transform, false);
        groundRing = ringGo.AddComponent<LineRenderer>();
        groundRing.useWorldSpace = true;
        groundRing.loop = true;
        groundRing.positionCount = 24;
        groundRing.startWidth = 0.07f;
        groundRing.endWidth = 0.07f;
        groundRing.sortingLayerName = "Default";
        groundRing.sortingOrder = 9;
        if (mat != null) groundRing.sharedMaterial = mat;
        groundRing.enabled = false;
    }

    bool IsPlayerInBossArena()
    {
        if (playerTf == null || bossZone == null) return false;
        return playerTf.position.x >= bossZone.transform.position.x - 14f;
    }

    bool TryResolveActiveZone(out float minX, out float maxX, out float fallbackY)
    {
        minX = activeMinX;
        maxX = activeMaxX;
        fallbackY = groundY;
        if (playerTf == null) return false;

        float px = playerTf.position.x;
        if (stormZones != null && stormZones.Length > 0)
        {
            for (int i = 0; i < stormZones.Length; i++)
            {
                if (px >= stormZones[i].minX && px <= stormZones[i].maxX)
                {
                    minX = stormZones[i].minX;
                    maxX = stormZones[i].maxX;
                    fallbackY = stormZones[i].fallbackGroundY;
                    return true;
                }
            }
            return false;
        }

        return px >= activeMinX && px <= activeMaxX;
    }

    float ResolveSurfaceY(float x, float fallbackY)
    {
        float safeFallback = playerTf != null ? Mathf.Max(fallbackY, playerTf.position.y - 1.5f) : fallbackY;
        if (groundLayer == 0 || playerTf == null) return safeFallback;
        float startY = playerTf.position.y + 0.5f;
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, startY), Vector2.down, 14f, groundLayer);
        float bestY = float.MinValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;
            if (col == null || col.isTrigger) continue;
            if (hits[i].point.y > bestY)
            {
                bestY = hits[i].point.y;
                found = true;
            }
        }
        return found ? bestY : safeFallback;
    }

    IEnumerator StrikeCycleRoutine()
    {
        while (true)
        {
            IsTelegraphing = false;
            HideVisuals();
            yield return new WaitForSeconds(idleTime);

            if (IsSuppressedByBoss || !TryResolveActiveZone(out float zoneMinX, out float zoneMaxX, out float zoneFallbackY))
                continue;

            IsTelegraphing = true;
            float t = 0f;
            float targetX = Mathf.Clamp(playerTf.position.x, zoneMinX + 0.5f, zoneMaxX - 0.5f);
            float targetY = ResolveSurfaceY(targetX, zoneFallbackY);

            while (t < trackTime + lockWarnTime)
            {
                if (IsSuppressedByBoss)
                {
                    HideVisuals();
                    IsTelegraphing = false;
                    break;
                }

                t += Time.deltaTime;
                if (t <= trackTime && playerTf != null)
                {
                    targetX = Mathf.Clamp(playerTf.position.x, zoneMinX + 0.5f, zoneMaxX - 0.5f);
                    targetY = ResolveSurfaceY(targetX, zoneFallbackY);
                }

                CurrentTargetPos = new Vector3(targetX, targetY, 0f);
                ShowTelegraph(CurrentTargetPos, t / (trackTime + lockWarnTime));
                yield return null;
            }

            if (!IsTelegraphing) continue;
            IsTelegraphing = false;

            yield return ExecuteStrike(CurrentTargetPos);
        }
    }

    void ShowTelegraph(Vector3 pos, float p)
    {
        float blink = (p > 0.55f && Mathf.FloorToInt(p * 18f) % 2 == 1) ? 0.45f : 1f;
        if (warnSr != null)
        {
            warnSr.enabled = true;
            warnSr.transform.position = pos + Vector3.up * 0.08f;
            float sc = Mathf.Lerp(1.1f, strikeRadius * 2.1f, p);
            warnSr.transform.localScale = new Vector3(sc, 0.38f, 1f);
            warnSr.color = new Color(0.62f, 0.88f, 1f, (0.35f + 0.45f * p) * blink);
        }
        if (aimLine != null)
        {
            aimLine.enabled = true;
            aimLine.positionCount = 2;
            aimLine.startWidth = 0.06f;
            aimLine.endWidth = 0.06f;
            Color lc = new Color(0.75f, 0.92f, 1f, (0.30f + 0.50f * p) * blink);
            aimLine.startColor = lc;
            aimLine.endColor = lc;
            aimLine.SetPosition(0, pos + Vector3.up * 15f);
            aimLine.SetPosition(1, pos);
        }
        if (groundRing != null)
        {
            groundRing.enabled = true;
            float rx = Mathf.Lerp(strikeRadius * 1.45f, strikeRadius * 0.92f, p);
            float ry = rx * 0.30f;
            Color rc = new Color(0.62f, 0.92f, 1f, (0.45f + 0.50f * p) * blink);
            groundRing.startColor = rc;
            groundRing.endColor = rc;
            for (int i = 0; i < 24; i++)
            {
                float ang = (i / 24f) * Mathf.PI * 2f;
                groundRing.SetPosition(i, pos + new Vector3(Mathf.Cos(ang) * rx, 0.08f + Mathf.Sin(ang) * ry, 0f));
            }
        }
    }

    void ApplyJaggedBolt(Vector3 pos)
    {
        if (aimLine == null) return;
        const int verts = 7;
        aimLine.enabled = true;
        aimLine.positionCount = verts;
        aimLine.startWidth = 0.36f;
        aimLine.endWidth = 0.22f;
        aimLine.startColor = new Color(0.95f, 0.99f, 1f, 1f);
        aimLine.endColor = new Color(0.55f, 0.85f, 1f, 0.95f);

        Vector3 top = pos + Vector3.up * 15f;
        aimLine.SetPosition(0, top);
        for (int i = 1; i < verts - 1; i++)
        {
            float t = i / (float)(verts - 1);
            Vector3 p = Vector3.Lerp(top, pos, t);
            float jitter = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.28f, 0.60f);
            aimLine.SetPosition(i, new Vector3(p.x + jitter, p.y, 0f));
        }
        aimLine.SetPosition(verts - 1, pos);
    }

    IEnumerator ExecuteStrike(Vector3 pos)
    {
        if (groundRing != null) groundRing.enabled = false;
        ApplyJaggedBolt(pos);

        if (warnSr != null)
        {
            warnSr.enabled = true;
            warnSr.transform.position = pos + Vector3.up * 0.15f;
            warnSr.transform.localScale = new Vector3(strikeRadius * 2.4f, 0.65f, 1f);
            warnSr.color = new Color(0.92f, 0.98f, 1f, 0.92f);
        }

        AudioManager.Play("special");
        FxLibrary.Play("slam", pos, 1.0f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.14f, 0.16f);

        Collider2D[] hits = Physics2D.OverlapCircleAll(pos + Vector3.up * 0.6f, strikeRadius, playerLayer);
        for (int i = 0; i < hits.Length; i++)
        {
            Health h = hits[i].GetComponentInParent<Health>();
            if (h != null && !h.IsDead)
            {
                int dmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, h.armor);
                if (h.TakeDamage(dmg, new Vector2(0f, 4.5f), DamageKind.Hazard))
                {
                    PlayerStatusTracker tracker = h.GetComponent<PlayerStatusTracker>();
                    if (tracker != null)
                        tracker.ApplyStormShock(1.3f, 0.75f);
                }
                break;
            }
        }

        float halfDur = strikeDuration * 0.5f;
        yield return new WaitForSeconds(halfDur);
        ApplyJaggedBolt(pos);
        yield return new WaitForSeconds(Mathf.Max(0.02f, strikeDuration - halfDur));
        HideVisuals();
    }

    void HideVisuals()
    {
        if (warnSr != null) warnSr.enabled = false;
        if (aimLine != null) aimLine.enabled = false;
        if (groundRing != null) groundRing.enabled = false;
    }
}
