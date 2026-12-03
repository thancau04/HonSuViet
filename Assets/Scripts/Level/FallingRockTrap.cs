using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nhũ Đá / Tảng Đá Rơi Phục Kích:
/// Chiếu bóng mờ xuống sàn bên dưới; khi Sơn Tinh đi vào vùng quét ngang sẽ rung cảnh báo 0.55s
/// rồi rơi tăng tốc, gây 15 dmg + CHOÁNG ĐÁ (0.90s) cho Sơn Tinh hoặc 25 dmg lên quái bên dưới.
/// </summary>
public class FallingRockTrap : MonoBehaviour, IRespawnResettable
{
    public enum RockState { Armed, Telegraph, Falling, Broken }

    [Header("Hiển thị & Bóng")]
    public SpriteRenderer rockRenderer;
    public SpriteRenderer shadowRenderer;
    public float radius = 0.72f;

    [Header("Kích hoạt & Vật lý")]
    public float triggerRadiusX = 1.6f;
    public float triggerMaxDepth = 12.0f;
    public float telegraphTime = 0.55f;
    public float fallGravity = 3.8f;
    public float respawnDelay = 4.5f;

    [Header("Sát thương & Trạng thái")]
    public int playerDamage = 15;
    public int enemyDamage = 25;
    public bool friendlyFireToEnemies = true;
    public float dazeDuration = 0.90f;
    public float dazeSpeedMultiplier = 0.72f;
    public LayerMask groundLayer;
    public LayerMask playerLayer;
    public LayerMask enemyLayer;

    public RockState CurrentState { get; private set; } = RockState.Armed;

    Vector3 anchorWorldPos;
    Vector3 rockBaseLocalPos;
    Transform playerTf;
    Coroutine activeCo;
    readonly HashSet<Health> hitTargets = new HashSet<Health>();

    void Awake()
    {
        anchorWorldPos = transform.position;
        if (rockRenderer == null)
            rockRenderer = GetComponentInChildren<SpriteRenderer>();
        if (rockRenderer != null)
            rockBaseLocalPos = rockRenderer.transform.localPosition;
        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");
        if (playerLayer == 0) playerLayer = LayerMask.GetMask("Player");
        if (enemyLayer == 0) enemyLayer = LayerMask.GetMask("Enemy");
    }

    void Start()
    {
        anchorWorldPos = transform.position;
        ResolvePlayer();
        UpdateShadow();
    }

    void Update()
    {
        if (CurrentState != RockState.Armed) return;
        if (Time.timeScale <= 0f) return;

        if (playerTf == null) ResolvePlayer();
        if (playerTf == null) return;

        float dx = Mathf.Abs(playerTf.position.x - anchorWorldPos.x);
        float dy = playerTf.position.y - anchorWorldPos.y;
        if (dx <= triggerRadiusX && dy <= 0.25f && dy >= -triggerMaxDepth)
            TriggerFall();
    }

    public void TriggerFall()
    {
        if (CurrentState != RockState.Armed) return;
        if (activeCo != null) StopCoroutine(activeCo);
        activeCo = StartCoroutine(FallSequenceRoutine());
    }

    IEnumerator FallSequenceRoutine()
    {
        CurrentState = RockState.Telegraph;
        hitTargets.Clear();
        UpdateShadow();
        FxLibrary.Play("dust", anchorWorldPos + Vector3.down * 0.4f, 0.75f);

        float t = 0f;
        float nextDust = 0.18f;
        float dur = Mathf.Max(0.1f, telegraphTime);
        while (t < dur)
        {
            t += Time.deltaTime;
            if (rockRenderer != null)
                rockRenderer.transform.localPosition = rockBaseLocalPos + new Vector3(Mathf.Sin(t * 72f) * 0.07f, Mathf.Cos(t * 53f) * 0.03f, 0f);
            if (t >= nextDust)
            {
                nextDust += 0.20f;
                FxLibrary.Play("dust", anchorWorldPos + Vector3.down * 0.5f, 0.55f);
            }
            yield return null;
        }

        if (rockRenderer != null)
            rockRenderer.transform.localPosition = rockBaseLocalPos;

        CurrentState = RockState.Falling;
        float velY = 0f;
        float g = Mathf.Max(0.5f, fallGravity) * 9.81f;
        float maxFallDist = triggerMaxDepth + 6f;

        while (CurrentState == RockState.Falling)
        {
            float dt = Time.deltaTime;
            velY -= g * dt;
            float step = Mathf.Abs(velY * dt);

            CheckEntityHits();
            if (CheckGroundImpact(step, out Vector3 impactPos))
            {
                transform.position = impactPos;
                Shatter(impactPos);
                break;
            }

            transform.position += new Vector3(0f, velY * dt, 0f);
            UpdateShadow();

            if (anchorWorldPos.y - transform.position.y >= maxFallDist)
            {
                Shatter(transform.position);
                break;
            }
            yield return null;
        }

        if (respawnDelay > 0f)
        {
            yield return new WaitForSeconds(respawnDelay);
            ResetRockImmediate();
        }
        activeCo = null;
    }

    void CheckEntityHits()
    {
        LayerMask mask = playerLayer | (friendlyFireToEnemies ? enemyLayer : 0);
        if (mask == 0) return;

        Collider2D[] cols = Physics2D.OverlapCircleAll(transform.position, radius, mask);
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
                float pushX = h.transform.position.x >= transform.position.x ? 3.0f : -3.0f;
                if (h.TakeDamage(dmg, new Vector2(pushX, 2.5f), DamageKind.Hazard))
                {
                    PlayerStatusTracker tracker = h.GetComponent<PlayerStatusTracker>();
                    if (tracker != null)
                        tracker.ApplyStoneDaze(dazeDuration, dazeSpeedMultiplier);
                }
            }
            else if (friendlyFireToEnemies)
            {
                int dmg = DamageUtil.CalcDamage(enemyDamage, 1f, false, 1f, h.armor);
                h.TakeDamage(dmg, new Vector2(0f, 3.0f), DamageKind.Hazard);
            }
        }
    }

    bool CheckGroundImpact(float step, out Vector3 impactPos)
    {
        impactPos = transform.position;
        if (groundLayer == 0) return false;

        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, Vector2.down, radius + step + 0.05f, groundLayer);
        float closest = float.MaxValue;
        bool hitFound = false;
        float hitY = 0f;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;
            if (col == null || col.isTrigger) continue;
            if (col.GetComponent<PlatformEffector2D>() != null) continue;
            if (anchorWorldPos.y - hits[i].point.y < 0.35f) continue;
            if (hits[i].distance < closest)
            {
                closest = hits[i].distance;
                hitY = hits[i].point.y;
                hitFound = true;
            }
        }

        if (hitFound)
            impactPos = new Vector3(anchorWorldPos.x, hitY + radius * 0.4f, 0f);
        return hitFound;
    }

    void Shatter(Vector3 pos)
    {
        CurrentState = RockState.Broken;
        if (rockRenderer != null) rockRenderer.enabled = false;
        if (shadowRenderer != null) shadowRenderer.enabled = false;
        AudioManager.Play("slam");
        FxLibrary.Play("dust", pos, 1.35f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.12f, 0.14f);
    }

    void UpdateShadow()
    {
        if (shadowRenderer == null) return;
        if (CurrentState == RockState.Broken || groundLayer == 0)
        {
            shadowRenderer.enabled = false;
            return;
        }

        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, Vector2.down, triggerMaxDepth + 4f, groundLayer);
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

        shadowRenderer.enabled = found;
        if (found)
        {
            shadowRenderer.transform.position = new Vector3(anchorWorldPos.x, bestY + 0.05f, 0f);
            float dist = Mathf.Max(0f, transform.position.y - bestY);
            float t = 1f - Mathf.Clamp01(dist / triggerMaxDepth);
            float sx = Mathf.Lerp(0.75f, 1.35f, t);
            shadowRenderer.transform.localScale = new Vector3(sx, 0.32f, 1f);
            Color c = shadowRenderer.color;
            c.a = Mathf.Lerp(0.28f, 0.72f, t);
            shadowRenderer.color = c;
        }
    }

    void ResolvePlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) p = GameObject.Find("SonTinh");
        if (p != null) playerTf = p.transform;
    }

    void ResetRockImmediate()
    {
        transform.position = anchorWorldPos;
        CurrentState = RockState.Armed;
        hitTargets.Clear();
        if (rockRenderer != null)
        {
            rockRenderer.transform.localPosition = rockBaseLocalPos;
            rockRenderer.enabled = true;
        }
        UpdateShadow();
    }

    public void ResetForRespawn()
    {
        if (activeCo != null)
        {
            StopCoroutine(activeCo);
            activeCo = null;
        }
        ResetRockImmediate();
    }
}

