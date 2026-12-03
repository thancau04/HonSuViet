using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gà Chín Cựa: Xuất hiện trên cao, khóa mục tiêu tầm cao/xa (ưu tiên Cá Phun Nước trên bệ),
/// lao chéo 18 u/s gây 1.5x sát thương trực tiếp rồi nổ sóng âm Tiếng Gáy Bình Minh (bán kính 3.2 u):
/// gây 1.0x sát thương lan, Choáng 0.9s (hoặc Rạn Nứt 2.5s lên Boss), phản toàn bộ WaterShot và đập BreakableShrine.
/// </summary>
public class SummonGaChinCua : SummonBehaviorBase
{
    public Transform visual;
    public SpriteRenderer spriteRenderer;

    [Header("Không kích & Sóng âm")]
    public float scanRangeX = 11.0f;
    public float scanMinOffsetY = -4.5f;
    public float scanMaxOffsetY = 6.0f;
    public float diveSpeed = 18.0f;
    public float maxDiveTime = 0.65f;
    public float impactRadius = 3.2f;
    public float stunDuration = 0.9f;
    public float bossVulnerableDuration = 2.5f;
    public float bossVulnerableMul = 1.25f;
    public float fallbackForwardX = 5.5f;
    public float fadeInTime = 0.06f;
    public float fadeOutTime = 0.16f;
    public float dustInterval = 0.07f;

    int dir = 1;
    int directDamage = 15;
    int splashDamage = 10;
    int energyOnHit = 5;
    PlayerEnergy playerEnergy;
    Health playerHealth;
    LayerMask enemyLayer;
    LayerMask groundLayer;

    Health primaryTarget;
    Transform primaryInteractable;
    Vector3 targetPoint;
    float baseScaleX = 1f;
    float elapsed;
    float dustTimer;
    float fadeOutElapsed;
    bool fadingOut;
    bool impacted;
    bool initialized;

    public Health PrimaryTarget => primaryTarget;
    public Vector3 ImpactPosition { get; private set; }
    public bool HasImpacted => impacted;

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visual == null && spriteRenderer != null)
            visual = spriteRenderer.transform;
        if (visual != null)
            baseScaleX = Mathf.Max(0.01f, Mathf.Abs(visual.localScale.x));
    }

    public override void InitSummon(SummonContext ctx)
    {
        dir = ctx.facingDir >= 0 ? 1 : -1;
        directDamage = Mathf.Max(1, ctx.damage);
        float skillMul = (ctx.skillData != null && ctx.skillData.damageMultiplier > 0.01f)
            ? ctx.skillData.damageMultiplier
            : 1.5f;
        splashDamage = Mathf.Max(1, Mathf.RoundToInt(directDamage / skillMul));
        energyOnHit = Mathf.Max(0, ctx.energyPerHit);
        playerEnergy = ctx.playerEnergy;
        playerHealth = ctx.playerHealth != null
            ? ctx.playerHealth
            : (playerEnergy != null ? playerEnergy.GetComponent<Health>() : null);
        enemyLayer = ctx.enemyLayer;
        groundLayer = ctx.groundLayer;

        Vector3 playerPos = playerHealth != null ? playerHealth.transform.position : transform.position;
        transform.position = new Vector3(playerPos.x - dir * 0.6f, playerPos.y + 2.8f, 0f);

        primaryInteractable = null;
        primaryTarget = FindPriorityTarget(playerPos);
        if (primaryTarget != null)
            targetPoint = primaryTarget.transform.position;
        else if (primaryInteractable != null)
            targetPoint = primaryInteractable.position;
        else
            targetPoint = ComputeFallbackPoint(playerPos);

        if (visual != null)
        {
            visual.localScale = new Vector3(dir * baseScaleX, visual.localScale.y, 1f);
            UpdateDiveTilt(targetPoint);
        }

        initialized = true;
        elapsed = 0f;
        dustTimer = 0f;
        fadeOutElapsed = 0f;
        fadingOut = false;
        impacted = false;
        SetAlpha(0f);
    }

    Health FindPriorityTarget(Vector3 playerPos)
    {
        if (enemyLayer == 0) return null;

        float minX = dir > 0 ? playerPos.x - 0.5f : playerPos.x - scanRangeX;
        float maxX = dir > 0 ? playerPos.x + scanRangeX : playerPos.x + 0.5f;
        float minY = playerPos.y + Mathf.Min(scanMinOffsetY, -4.5f);
        float maxY = playerPos.y + scanMaxOffsetY;

        Vector2 center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        Vector2 size = new Vector2(maxX - minX, maxY - minY);
        Collider2D[] cols = Physics2D.OverlapBoxAll(center, size, 0f, enemyLayer);

        Health bestElevated = null;
        float bestElevatedScore = float.MinValue;
        Health bestRegular = null;
        float bestRegularForward = float.MinValue;
        Health bestBoss = null;
        float bestBossDist = float.MaxValue;
        DeflectTargetSwitch bestBell = null;
        float bestBellDist = float.MaxValue;

        var seen = new HashSet<Health>();
        var seenBells = new HashSet<DeflectTargetSwitch>();
        foreach (Collider2D col in cols)
        {
            if (col == null) continue;
            DeflectTargetSwitch bell = col.GetComponentInParent<DeflectTargetSwitch>();
            if (bell != null && !bell.IsActivated && seenBells.Add(bell))
            {
                Vector3 bp = bell.transform.position;
                float bForward = (bp.x - playerPos.x) * dir;
                if (bForward >= -0.5f && bForward <= scanRangeX && bp.y >= minY && bp.y <= maxY)
                {
                    float bd = Vector2.Distance(playerPos, bp);
                    if (bd < bestBellDist)
                    {
                        bestBellDist = bd;
                        bestBell = bell;
                    }
                }
            }

            Health h = col.GetComponentInParent<Health>();
            if (h == null || h == playerHealth || h.IsDead || !seen.Add(h)) continue;

            EnemyBase eb = h.GetComponent<EnemyBase>();
            if (eb == null) continue;

            Vector3 ep = h.transform.position;
            float forwardDist = (ep.x - playerPos.x) * dir;
            if (forwardDist < -0.5f || forwardDist > scanRangeX) continue;
            if (ep.y < minY || ep.y > maxY) continue;

            bool isCa = eb is CaPhunNuoc;
            bool isElevated = ep.y > playerPos.y + 0.8f;
            bool isBoss = eb.data != null && eb.data.hyperArmor;

            if (isCa || (!isBoss && isElevated))
            {
                float score = (isCa ? 100f : 0f) + (isElevated ? 20f : 0f) + forwardDist;
                if (score > bestElevatedScore)
                {
                    bestElevatedScore = score;
                    bestElevated = h;
                }
            }
            else if (!isBoss)
            {
                if (forwardDist > bestRegularForward)
                {
                    bestRegularForward = forwardDist;
                    bestRegular = h;
                }
            }
            else
            {
                float d = Vector2.Distance(playerPos, ep);
                if (d < bestBossDist)
                {
                    bestBossDist = d;
                    bestBoss = h;
                }
            }
        }

        if (bestElevated != null) return bestElevated;
        if (bestRegular != null) return bestRegular;
        if (bestBell != null)
        {
            primaryInteractable = bestBell.transform;
            return null;
        }
        return bestBoss;
    }

    Vector3 ComputeFallbackPoint(Vector3 playerPos)
    {
        float startX = playerPos.x;
        float desiredX = startX + dir * fallbackForwardX;
        float clampedX = desiredX;

        if (groundLayer != 0)
        {
            Vector2 origin = new Vector2(startX, playerPos.y + 0.4f);
            float rayLen = fallbackForwardX + 0.8f;
            RaycastHit2D[] wallHits = Physics2D.RaycastAll(origin, Vector2.right * dir, rayLen, groundLayer);
            float closest = float.MaxValue;
            float wallX = desiredX;
            bool hitWall = false;
            foreach (RaycastHit2D h in wallHits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.collider.GetComponent<PlatformEffector2D>() != null) continue;
                if (h.distance < closest)
                {
                    closest = h.distance;
                    wallX = h.point.x;
                    hitWall = true;
                }
            }
            if (hitWall)
            {
                float safeX = wallX - dir * 0.6f;
                clampedX = dir > 0 ? Mathf.Clamp(safeX, startX, desiredX) : Mathf.Clamp(safeX, desiredX, startX);
            }
        }

        float groundY = playerPos.y - 0.9f;
        if (groundLayer != 0)
        {
            Vector2 vOrigin = new Vector2(clampedX, playerPos.y + 3.0f);
            RaycastHit2D[] downHits = Physics2D.RaycastAll(vOrigin, Vector2.down, 10f, groundLayer);
            float closest = float.MaxValue;
            foreach (RaycastHit2D h in downHits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.distance < closest)
                {
                    closest = h.distance;
                    groundY = h.point.y + 0.45f;
                }
            }
        }

        return new Vector3(clampedX, groundY, 0f);
    }

    void Update()
    {
        if (!initialized || Time.timeScale <= 0f) return;

        float dt = Time.deltaTime;
        if (fadingOut)
        {
            fadeOutElapsed += dt;
            float a = 1f - Mathf.Clamp01(fadeOutElapsed / Mathf.Max(0.01f, fadeOutTime));
            SetAlpha(a);
            if (fadeOutElapsed >= fadeOutTime)
                Destroy(gameObject);
            return;
        }

        elapsed += dt;
        SetAlpha(Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInTime)));

        if (primaryTarget != null && !primaryTarget.IsDead)
            targetPoint = primaryTarget.transform.position;

        dustTimer += dt;
        if (dustTimer >= dustInterval)
        {
            dustTimer -= dustInterval;
            FxLibrary.Play("dust", transform.position, 0.75f);
        }

        Vector3 toTarget = targetPoint - transform.position;
        float dist = toTarget.magnitude;
        float step = diveSpeed * dt;

        if (dist > 0.01f)
            UpdateDiveTilt(targetPoint);

        if (CheckWallAhead(toTarget.normalized, Mathf.Min(step, dist), out Vector3 wallHitPos))
        {
            transform.position = wallHitPos;
            TriggerImpact(wallHitPos);
            return;
        }

        if (dist <= Mathf.Max(0.55f, step) || elapsed >= maxDiveTime)
        {
            Vector3 impactPos = dist <= Mathf.Max(0.55f, step) ? targetPoint : transform.position;
            transform.position = impactPos;
            TriggerImpact(impactPos);
            return;
        }

        transform.position += toTarget.normalized * step;
    }

    bool CheckWallAhead(Vector3 moveDir, float step, out Vector3 stopPos)
    {
        stopPos = transform.position;
        if (groundLayer == 0 || step <= 0.001f) return false;

        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, moveDir, step + 0.35f, groundLayer);
        float closest = float.MaxValue;
        bool blocked = false;
        Vector2 hitPt = Vector2.zero;
        foreach (RaycastHit2D h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponent<PlatformEffector2D>() != null) continue;
            if (h.distance < closest)
            {
                closest = h.distance;
                hitPt = h.point;
                blocked = true;
            }
        }

        if (blocked)
            stopPos = (Vector3)hitPt - moveDir * 0.3f;
        return blocked;
    }

    void TriggerImpact(Vector3 impactPos)
    {
        if (impacted) return;
        impacted = true;
        ImpactPosition = impactPos;

        var hitTargets = new HashSet<Health>();
        var hitShrines = new HashSet<BreakableShrine>();
        var hitInteractables = new HashSet<IWorldInteractableHit>();

        if (primaryInteractable != null)
        {
            IWorldInteractableHit pInt = primaryInteractable.GetComponent<IWorldInteractableHit>();
            if (pInt != null && Vector2.Distance(primaryInteractable.position, impactPos) <= impactRadius + 0.5f)
            {
                hitInteractables.Add(pInt);
                pInt.OnWorldHit(WorldHitSource.SummonGa, impactPos, playerEnergy, playerHealth);
            }
        }

        if (primaryTarget != null && !primaryTarget.IsDead &&
            Vector2.Distance(primaryTarget.transform.position, impactPos) <= impactRadius)
        {
            hitTargets.Add(primaryTarget);
            ApplyGaHit(primaryTarget, directDamage, impactPos);
        }

        if (enemyLayer != 0)
        {
            Collider2D[] cols = Physics2D.OverlapCircleAll(impactPos, impactRadius, enemyLayer);
            foreach (Collider2D col in cols)
            {
                if (col == null) continue;

                WaterShot shot = col.GetComponentInParent<WaterShot>();
                if (shot != null)
                {
                    shot.Deflect(dir, playerEnergy);
                    continue;
                }

                BreakableShrine shrine = col.GetComponentInParent<BreakableShrine>();
                if (shrine != null)
                {
                    if (hitShrines.Add(shrine))
                        shrine.TakeHit(transform, playerEnergy, playerHealth);
                    continue;
                }

                IWorldInteractableHit interactable = col.GetComponentInParent<IWorldInteractableHit>();
                if (interactable != null)
                {
                    if (hitInteractables.Add(interactable))
                        interactable.OnWorldHit(WorldHitSource.SummonGa, impactPos, playerEnergy, playerHealth);
                    continue;
                }

                Health target = col.GetComponentInParent<Health>();
                if (target == null || target == playerHealth || target.IsDead) continue;
                if (!hitTargets.Add(target)) continue;

                ApplyGaHit(target, splashDamage, impactPos);
            }
        }

        SpawnSonicRing(impactPos, impactRadius);
        FxLibrary.Play("roar", impactPos, 1.0f);
        FxLibrary.Play("deflect", impactPos, 1.1f);
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.18f, 0.16f);

        fadingOut = true;
        fadeOutElapsed = 0f;
        if (visual != null)
            visual.localRotation = Quaternion.identity;
    }

    void ApplyGaHit(Health target, int rawDamage, Vector3 impactPos)
    {
        int finalDmg = DamageUtil.CalcDamage(rawDamage, 1f, false, 1f, target.armor);
        float dx = target.transform.position.x - impactPos.x;
        float pushDir = Mathf.Abs(dx) > 0.08f ? Mathf.Sign(dx) : dir;
        if (target.TakeDamage(finalDmg, new Vector2(pushDir * 4.5f, 3.5f), DamageKind.Special))
        {
            if (ComboTracker.Instance != null)
                ComboTracker.Instance.RegisterHit();
            if (playerEnergy != null && energyOnHit > 0)
                playerEnergy.AddWithCombo(energyOnHit);

            EnemyBase eb = target.GetComponent<EnemyBase>();
            if (eb != null && !target.IsDead)
            {
                if (eb.ApplyStun(stunDuration))
                {
                    DamagePopupManager.SpawnStatus(
                        target.transform.position + Vector3.up * 1.6f,
                        "CHOÁNG!",
                        new Color(1f, 0.824f, 0.247f, 1f),
                        1.05f);
                }
                else if (eb.data != null && eb.data.hyperArmor)
                {
                    target.ApplyVulnerable(bossVulnerableDuration, bossVulnerableMul);
                    DamagePopupManager.SpawnStatus(
                        target.transform.position + Vector3.up * 2.3f,
                        "RẠN NỨT! +25%",
                        new Color(1f, 0.620f, 0.173f, 1f),
                        1.15f);
                }
            }
        }
    }

    void UpdateDiveTilt(Vector3 targetPos)
    {
        if (visual == null) return;
        Vector2 delta = (Vector2)(targetPos - transform.position);
        if (delta.sqrMagnitude < 0.01f) return;
        float ang = Mathf.Atan2(delta.y, Mathf.Max(0.25f, Mathf.Abs(delta.x))) * Mathf.Rad2Deg;
        ang = Mathf.Clamp(ang, -35f, 20f);
        visual.localRotation = Quaternion.Euler(0f, 0f, dir > 0 ? ang : -ang);
    }

    void SpawnSonicRing(Vector3 origin, float targetRadius)
    {
        GameObject ringGo = new GameObject("GaChinCua_SonicRing");
        ringGo.transform.position = origin;
        SonicRingEffect fx = ringGo.AddComponent<SonicRingEffect>();
        fx.Play(0.5f, targetRadius, 0.25f);
    }

    void SetAlpha(float a)
    {
        if (spriteRenderer == null) return;
        Color c = spriteRenderer.color;
        c.a = a;
        spriteRenderer.color = c;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.82f, 0.25f, 0.85f);
        Gizmos.DrawWireSphere(transform.position, impactRadius);
    }

    class SonicRingEffect : MonoBehaviour
    {
        LineRenderer lr;
        float startR;
        float endR;
        float dur;
        float elapsed;

        public void Play(float r0, float r1, float duration)
        {
            startR = r0;
            endR = r1;
            dur = Mathf.Max(0.05f, duration);

            lr = gameObject.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 36;
            lr.startWidth = 0.16f;
            lr.endWidth = 0.16f;
            lr.sortingLayerName = "Default";
            lr.sortingOrder = 6;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh != null)
                lr.material = new Material(sh);
            UpdateRing(0f);
        }

        void Update()
        {
            if (lr == null || Time.timeScale <= 0f) return;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / dur);
            UpdateRing(p);
            if (elapsed >= dur)
                Destroy(gameObject);
        }

        void UpdateRing(float p)
        {
            float r = Mathf.Lerp(startR, endR, p);
            Color c = Color.Lerp(new Color(1f, 0.824f, 0.247f, 0.95f), new Color(0.302f, 1f, 0.792f, 0f), p);
            lr.startColor = c;
            lr.endColor = c;
            for (int i = 0; i < 36; i++)
            {
                float ang = (i / 36f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f));
            }
        }
    }
}

