using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Đá Lăn Đổ Dốc: cảnh báo 0.75s trên đỉnh dốc rồi lăn xuống theo rollDir = ±1.
/// Điều khiển bằng raycast + trọng lực rơi tự do khi vượt mép bậc 90° nên không bao giờ kẹt góc bậc thang.
/// Trúng Sơn Tinh gây 16 dmg + CHOÁNG ĐÁ (0.90s); nghiền Enemy gây 25 dmg.
/// </summary>
public class RollingBoulderTrap : MonoBehaviour, IRespawnResettable
{
    public enum BoulderState { Idle, Telegraph, Rolling, Cooldown }

    [Header("Hiển thị & Kích thước")]
    public SpriteRenderer visualRenderer;
    public float radius = 0.78f;

    [Header("Chuyển động & Chu kỳ")]
    [Tooltip("1 = lăn sang phải, -1 = lăn sang trái")]
    public int rollDir = 1;
    public float rollSpeed = 7.5f;
    public float fallGravity = 28.0f;
    public float maxRollDistance = 26.0f;
    public float telegraphTime = 0.75f;
    public float respawnInterval = 5.5f;
    public bool triggerOnPlayerProximity = false;
    public float triggerRangeX = 11.0f;

    [Header("Sát thương & Trạng thái")]
    public int playerDamage = 16;
    public int enemyDamage = 25;
    public float dazeDuration = 0.90f;
    public float dazeSpeedMultiplier = 0.72f;
    public LayerMask groundLayer;
    public LayerMask playerLayer;
    public LayerMask enemyLayer;

    public BoulderState CurrentState { get; private set; } = BoulderState.Idle;

    Vector3 startWorldPos;
    Vector3 visualBaseLocalPos;
    Transform playerTf;
    Coroutine cycleCo;
    readonly HashSet<Health> hitTargets = new HashSet<Health>();

    void Awake()
    {
        startWorldPos = transform.position;
        if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null) visualBaseLocalPos = visualRenderer.transform.localPosition;
        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");
        if (playerLayer == 0) playerLayer = LayerMask.GetMask("Player");
        if (enemyLayer == 0) enemyLayer = LayerMask.GetMask("Enemy");
    }

    void OnEnable()
    {
        startWorldPos = transform.position;
        if (!triggerOnPlayerProximity)
            cycleCo = StartCoroutine(AutoCycleRoutine());
    }

    void OnDisable()
    {
        if (cycleCo != null)
        {
            StopCoroutine(cycleCo);
            cycleCo = null;
        }
    }

    void Update()
    {
        if (!triggerOnPlayerProximity || CurrentState != BoulderState.Idle) return;
        if (Time.timeScale <= 0f) return;

        if (playerTf == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("SonTinh");
            if (p != null) playerTf = p.transform;
        }
        if (playerTf == null) return;

        float dx = (playerTf.position.x - startWorldPos.x) * (rollDir >= 0 ? 1 : -1);
        float dy = Mathf.Abs(playerTf.position.y - startWorldPos.y);
        if (dx >= -1.5f && dx <= triggerRangeX && dy <= 5.5f)
            TriggerRollOnce();
    }

    public void TriggerRollOnce()
    {
        if (CurrentState == BoulderState.Telegraph || CurrentState == BoulderState.Rolling) return;
        if (cycleCo != null) StopCoroutine(cycleCo);
        cycleCo = StartCoroutine(RollPassRoutine(loopAfter: !triggerOnPlayerProximity));
    }

    IEnumerator AutoCycleRoutine()
    {
        while (true)
        {
            yield return RollPassRoutine(loopAfter: true);
        }
    }

    IEnumerator RollPassRoutine(bool loopAfter)
    {
        transform.position = startWorldPos;
        hitTargets.Clear();
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            visualRenderer.transform.localRotation = Quaternion.identity;
            visualRenderer.enabled = true;
        }

        // 1. Telegraph rung bụi trên đỉnh dốc
        CurrentState = BoulderState.Telegraph;
        FxLibrary.Play("dust", startWorldPos + Vector3.down * (radius * 0.6f), 0.9f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.16f, 0.08f);

        float t = 0f;
        float tele = Mathf.Max(0.1f, telegraphTime);
        while (t < tele)
        {
            t += Time.deltaTime;
            if (visualRenderer != null)
                visualRenderer.transform.localPosition = visualBaseLocalPos + new Vector3(Mathf.Sin(t * 64f) * 0.06f, 0f, 0f);
            yield return null;
        }
        if (visualRenderer != null)
            visualRenderer.transform.localPosition = visualBaseLocalPos;

        // 2. Lăn xuống dốc & rơi mượt qua các bậc 90°
        CurrentState = BoulderState.Rolling;
        int dir = rollDir >= 0 ? 1 : -1;
        float verticalVel = 0f;
        float angleDeg = 0f;
        float dustTimer = 0f;

        while (CurrentState == BoulderState.Rolling)
        {
            float dt = Time.deltaTime;
            float dx = dir * rollSpeed * dt;

            if (CheckWallOrWaterPit(dir, Mathf.Abs(dx)))
            {
                Shatter();
                break;
            }

            Vector3 nextPos = transform.position + new Vector3(dx, 0f, 0f);
            if (ProbeGroundBelow(nextPos, out float floorY) && verticalVel <= 0f && (nextPos.y - radius) <= floorY + 0.25f)
            {
                nextPos.y = floorY + radius;
                verticalVel = 0f;
                dustTimer += dt;
                if (dustTimer >= 0.14f)
                {
                    dustTimer = 0f;
                    FxLibrary.Play("dust", new Vector3(nextPos.x, floorY + 0.1f, 0f), 0.7f);
                }
            }
            else
            {
                verticalVel -= fallGravity * dt;
                nextPos.y += verticalVel * dt;
                if (ProbeGroundBelow(nextPos, out float landingY) && verticalVel < 0f && (nextPos.y - radius) <= landingY)
                {
                    nextPos.y = landingY + radius;
                    verticalVel = 0f;
                    FxLibrary.Play("dust", new Vector3(nextPos.x, landingY + 0.1f, 0f), 1.0f);
                }
            }

            transform.position = nextPos;
            angleDeg -= dir * (Mathf.Abs(dx) / Mathf.Max(0.1f, radius)) * Mathf.Rad2Deg;
            if (visualRenderer != null)
                visualRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            CheckEntityHits(dir);

            float traveledX = Mathf.Abs(transform.position.x - startWorldPos.x);
            float droppedY = startWorldPos.y - transform.position.y;
            if (traveledX >= maxRollDistance || droppedY >= 16f)
            {
                Shatter();
                break;
            }

            yield return null;
        }

        // 3. Nghỉ trước đợt tiếp theo
        CurrentState = BoulderState.Cooldown;
        float wait = Mathf.Max(0.5f, respawnInterval);
        yield return new WaitForSeconds(wait);

        transform.position = startWorldPos;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localRotation = Quaternion.identity;
            visualRenderer.enabled = true;
        }
        CurrentState = BoulderState.Idle;
        if (!loopAfter) cycleCo = null;
    }

    bool ProbeGroundBelow(Vector3 pos, out float floorY)
    {
        floorY = 0f;
        if (groundLayer == 0) return false;
        Vector2 origin = new Vector2(pos.x, pos.y + 0.1f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, Vector2.down, radius + 0.40f, groundLayer);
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
        floorY = bestY;
        return found;
    }

    bool CheckWallOrWaterPit(int dir, float step)
    {
        if (groundLayer != 0)
        {
            Vector2 origin = new Vector2(transform.position.x, transform.position.y + 0.05f);
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, Vector2.right * dir, radius + step + 0.08f, groundLayer);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (col.GetComponent<PlatformEffector2D>() != null) continue;
                if (col.bounds.max.y > transform.position.y - radius + 0.35f)
                    return true;
            }
        }

        Collider2D[] overlaps = Physics2D.OverlapCircleAll(transform.position, radius * 0.75f);
        for (int i = 0; i < overlaps.Length; i++)
        {
            if (overlaps[i] != null && overlaps[i].GetComponent<WaterPit>() != null)
                return true;
        }
        return false;
    }

    void CheckEntityHits(int dir)
    {
        LayerMask mask = playerLayer | enemyLayer;
        if (mask == 0) return;

        Collider2D[] cols = Physics2D.OverlapCircleAll(transform.position, radius * 0.88f, mask);
        for (int i = 0; i < cols.Length; i++)
        {
            Collider2D col = cols[i];
            if (col == null) continue;

            Health h = col.GetComponentInParent<Health>();
            if (h == null || h.IsDead || !hitTargets.Add(h)) continue;

            bool isPlayer = ((1 << col.gameObject.layer) & playerLayer) != 0;
            if (isPlayer)
            {
                int dmg = DamageUtil.CalcDamage(playerDamage, 1f, false, 1f, h.armor);
                if (h.TakeDamage(dmg, new Vector2(dir * 5.5f, 4.0f), DamageKind.Hazard))
                {
                    PlayerStatusTracker tracker = h.GetComponent<PlayerStatusTracker>();
                    if (tracker != null)
                        tracker.ApplyStoneDaze(dazeDuration, dazeSpeedMultiplier);
                }
            }
            else
            {
                int dmg = DamageUtil.CalcDamage(enemyDamage, 1f, false, 1f, h.armor);
                h.TakeDamage(dmg, new Vector2(dir * 6.5f, 4.2f), DamageKind.Hazard);
            }
        }
    }

    void Shatter()
    {
        CurrentState = BoulderState.Cooldown;
        if (visualRenderer != null) visualRenderer.enabled = false;
        AudioManager.Play("slam");
        FxLibrary.Play("dust", transform.position, 1.35f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.12f, 0.14f);
    }

    public void ResetForRespawn()
    {
        if (cycleCo != null)
        {
            StopCoroutine(cycleCo);
            cycleCo = null;
        }
        transform.position = startWorldPos;
        hitTargets.Clear();
        CurrentState = BoulderState.Idle;
        if (visualRenderer != null)
        {
            visualRenderer.transform.localPosition = visualBaseLocalPos;
            visualRenderer.transform.localRotation = Quaternion.identity;
            visualRenderer.enabled = true;
        }
        if (gameObject.activeInHierarchy && !triggerOnPlayerProximity)
            cycleCo = StartCoroutine(AutoCycleRoutine());
    }
}

