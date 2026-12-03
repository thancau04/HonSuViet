using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Kỹ năng Dời Núi của Sơn Tinh: tiêu toàn bộ 100 Linh Khí, triệu hồi khối núi
/// trồi lên ở phía trước mặt theo hướng nhìn, gây sát thương 3x, hất tung và phản đạn.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(Health), typeof(PlayerEnergy))]
[RequireComponent(typeof(PlayerCombat))]
public class PlayerSpecial : MonoBehaviour
{
    public PlayerStats stats;
    public LayerMask enemyLayer;
    public LayerMask groundLayer;

    [Header("Dời Núi")]
    public float radius = 3f;
    public float castOffsetX = 2.85f;
    public float baseBoxWidth = 3.6f;
    public float baseBoxHeight = 4.2f;
    public float damageMultiplier = 3f;
    public float impactDelay = 0.18f;
    public float invincibleTime = 0.55f;
    public float lockTime = 0.45f;
    public float knockbackForce = 10f;
    public float knockbackHorizontalForce = 8.5f;
    public float knockbackUpForce = 7.5f;
    public float wallPaddingMax = 1.25f;
    public float groundRayStartOffsetY = 1.2f;
    public float groundRayDistance = 12f;

    [Header("Nội tại Khống Chế & Khiên Đá")]
    public float stunDuration = 1.4f;
    public float bossVulnerableDuration = 3.5f;
    public float bossVulnerableMul = 1.25f;
    public float stoneShieldDuration = 2.0f;

    [FormerlySerializedAs("fxPrefab")]
    public GameObject specialVfxPrefab;
    public Animator animator;

    public event Action OnCast;
    public event Action OnImpact;

    static readonly int HashSpecial = Animator.StringToHash("Special");

    PlayerController player;
    PlayerCombat combat;
    PlayerEnergy energy;
    PlayerModifiers modifiers;
    Health health;
    GameControls controls;

    float BonusRadius => modifiers != null ? modifiers.bonusSpecialRadius : 0f;
    public float EffectiveRadius => radius + BonusRadius;
    public float EffectiveWidth => baseBoxWidth + BonusRadius * 1.1f;
    public float EffectiveHeight => baseBoxHeight + BonusRadius * 0.6f;
    public float EffectiveOffsetX => castOffsetX + (EffectiveWidth - baseBoxWidth) * 0.35f;
    public Vector3 LastSummonPos { get; private set; }

    void Awake()
    {
        player = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
        energy = GetComponent<PlayerEnergy>();
        modifiers = GetComponent<PlayerModifiers>();
        health = GetComponent<Health>();
        controls = new GameControls();
        if (animator == null && player != null)
            animator = player.animator != null ? player.animator : GetComponentInChildren<Animator>();
    }

    void OnEnable() => controls.Player.Enable();
    void OnDisable() => controls.Player.Disable();

    void Update()
    {
        if (Time.timeScale <= 0f || health.IsDead || player.IsDashing || player.ActionLocked || RelicUnlockModal.IsAnyOpen) return;
        if (controls.Player.Special.WasPressedThisFrame() && energy.IsFull)
        {
            bool fromMouse = controls.Player.Special.activeControl?.device is Mouse;
            if (!(fromMouse && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
                StartCoroutine(Cast());
        }
    }

    /// <summary>Cho phép kích hoạt kỹ năng bằng script/test khi Linh Khí đầy.</summary>
    public bool TryCast()
    {
        if (health.IsDead || player.IsDashing || player.ActionLocked || !energy.IsFull)
            return false;
        StartCoroutine(Cast());
        return true;
    }

    IEnumerator Cast()
    {
        if (!energy.TrySpend(energy.maxEnergy)) yield break;

        int castFacing = player != null ? player.FacingDir : 1;
        OnCast?.Invoke();
        combat.CancelAttack();
        player.ActionLocked = true;
        player.CanTurn = false;
        health.SetInvincible(invincibleTime);

        if (animator != null)
            animator.SetTrigger(HashSpecial);

        if (impactDelay > 0f)
            yield return new WaitForSeconds(impactDelay);

        if (health.IsDead)
        {
            player.ActionLocked = false;
            player.CanTurn = true;
            yield break;
        }

        float effW = EffectiveWidth;
        float effH = EffectiveHeight;
        float effOff = EffectiveOffsetX;
        Vector3 summonPos = ResolveSummonPoint(castFacing, effW, effOff);
        LastSummonPos = summonPos;

        OnImpact?.Invoke();
        if (stoneShieldDuration > 0f)
            health.ApplyStoneShield(stoneShieldDuration);
        HitEnemies(summonPos, castFacing, effW, effH);

        if (specialVfxPrefab != null)
        {
            GameObject fx = Instantiate(specialVfxPrefab, summonPos, Quaternion.identity);
            Vector3 scaleMul = new Vector3(
                baseBoxWidth > 0.01f ? effW / baseBoxWidth : 1f,
                baseBoxHeight > 0.01f ? effH / baseBoxHeight : 1f,
                1f);
            fx.transform.localScale = Vector3.Scale(fx.transform.localScale, scaleMul);
        }
        else
        {
            StartCoroutine(SpawnShockwaveRing(summonPos, effW * 0.5f));
        }

        FxLibrary.Play("slam", summonPos, 1.4f);
        FxLibrary.Play("dust", summonPos, 1.6f);

        if (FeedbackManager.Instance != null)
        {
            FeedbackManager.Instance.HitStop(0.08f);
            FeedbackManager.Instance.Shake(0.32f, 0.28f);
        }

        float remainLock = Mathf.Max(0f, lockTime - impactDelay);
        if (remainLock > 0f)
            yield return new WaitForSeconds(remainLock);

        player.ActionLocked = false;
        player.CanTurn = true;
    }

    /// <summary>Tính điểm chân núi phía trước: kẹp theo tường/rào đấu trường và bám xuống mặt đất/bệ.</summary>
    public Vector3 ResolveSummonPoint(int facingDir, float effWidth, float effOffsetX)
    {
        float dir = facingDir >= 0 ? 1f : -1f;
        float startX = transform.position.x;
        float desiredX = startX + dir * effOffsetX;
        float summonX = desiredX;

        LayerMask gMask = ResolveGroundMask();
        if (gMask != 0)
        {
            float rayLen = effOffsetX + effWidth * 0.5f;
            Vector2 hOrigin = new Vector2(startX, transform.position.y + 0.4f);
            RaycastHit2D[] wallHits = Physics2D.RaycastAll(hOrigin, Vector2.right * dir, rayLen, gMask);

            float closestDist = float.MaxValue;
            RaycastHit2D wallHit = default;
            bool hitWall = false;
            foreach (RaycastHit2D h in wallHits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.collider.GetComponent<PlatformEffector2D>() != null) continue;
                if (h.collider.attachedRigidbody != null && h.collider.attachedRigidbody.gameObject == gameObject) continue;
                if (h.distance < closestDist)
                {
                    closestDist = h.distance;
                    wallHit = h;
                    hitWall = true;
                }
            }

            if (hitWall)
            {
                float pad = Mathf.Min(effWidth * 0.5f, wallPaddingMax);
                float clampedX = wallHit.point.x - dir * pad;
                summonX = dir > 0f
                    ? Mathf.Clamp(clampedX, startX, desiredX)
                    : Mathf.Clamp(clampedX, desiredX, startX);
            }
        }

        float footY = player != null && player.groundCheck != null
            ? player.groundCheck.position.y
            : transform.position.y - 0.85f;
        float summonY = footY;

        if (gMask != 0)
        {
            Vector2 vOrigin = new Vector2(summonX, footY + groundRayStartOffsetY);
            RaycastHit2D[] downHits = Physics2D.RaycastAll(vOrigin, Vector2.down, groundRayDistance, gMask);
            float closestDist = float.MaxValue;
            foreach (RaycastHit2D h in downHits)
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.distance < closestDist)
                {
                    closestDist = h.distance;
                    summonY = h.point.y;
                }
            }
        }

        return new Vector3(summonX, summonY, 0f);
    }

    LayerMask ResolveGroundMask()
    {
        if (groundLayer != 0) return groundLayer;
        if (player != null && player.groundLayer != 0) return player.groundLayer;
        return LayerMask.GetMask("Ground");
    }

    void HitEnemies(Vector3 summonPos, int castFacing, float effW, float effH)
    {
        if (stats == null) return;

        Vector2 boxCenter = new Vector2(summonPos.x, summonPos.y + effH * 0.5f);
        Vector2 boxSize = new Vector2(effW, effH);
        Collider2D[] cols = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f, enemyLayer);

        var done = new HashSet<Health>();
        var doneShrines = new HashSet<BreakableShrine>();
        var doneInteractables = new HashSet<IWorldInteractableHit>();
        foreach (Collider2D col in cols)
        {
            WaterShot shot = col.GetComponentInParent<WaterShot>();
            if (shot != null)
            {
                shot.Deflect(castFacing, energy);
                continue;
            }

            BreakableShrine shrine = col.GetComponentInParent<BreakableShrine>();
            if (shrine != null)
            {
                if (doneShrines.Add(shrine))
                    shrine.TakeHit(transform, energy, health);
                continue;
            }

            IWorldInteractableHit interactable = col.GetComponentInParent<IWorldInteractableHit>();
            if (interactable != null)
            {
                if (doneInteractables.Add(interactable))
                    interactable.OnWorldHit(WorldHitSource.SpecialDoiNui, summonPos, energy, health);
                continue;
            }

            Health target = col.GetComponentInParent<Health>();
            if (target == null || target == health || target.IsDead || !done.Add(target)) continue;

            float dx = target.transform.position.x - summonPos.x;
            float pushDir = Mathf.Abs(dx) > 0.08f ? Mathf.Sign(dx) : castFacing;
            int totalBase = stats.baseDamage + stats.bonusDamage + (modifiers != null ? modifiers.bonusDamage : 0);
            int dmg = DamageUtil.CalcDamage(totalBase, damageMultiplier, false, 1f, target.armor);
            if (target.TakeDamage(dmg, new Vector2(pushDir * knockbackHorizontalForce, knockbackUpForce), DamageKind.Special))
            {
                if (ComboTracker.Instance != null) ComboTracker.Instance.RegisterHit();
                EnemyBase eb = target.GetComponent<EnemyBase>();
                if (eb != null && !target.IsDead)
                {
                    if (eb.ApplyStun(stunDuration))
                    {
                        DamagePopupManager.SpawnStatus(target.transform.position + Vector3.up * 1.6f, "CHOÁNG!", new Color(1f, 0.824f, 0.247f, 1f), 1.15f);
                    }
                    else if (eb.data != null && eb.data.hyperArmor)
                    {
                        target.ApplyVulnerable(bossVulnerableDuration, bossVulnerableMul);
                        DamagePopupManager.SpawnStatus(target.transform.position + Vector3.up * 2.3f, "RẠN NỨT! +25%", new Color(1f, 0.620f, 0.173f, 1f), 1.20f);
                    }
                }
            }
        }
    }

    IEnumerator SpawnShockwaveRing(Vector3 origin, float targetRadius)
    {
        var ringGo = new GameObject("DoiNui_Shockwave");
        ringGo.transform.position = origin + Vector3.up * 0.5f;
        var lr = ringGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 36;
        lr.startWidth = 0.16f;
        lr.endWidth = 0.16f;
        lr.sortingOrder = 10;
        lr.material = new Material(Shader.Find("Sprites/Default"));

        float dur = 0.28f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / dur);
            float r = Mathf.Lerp(0.4f, targetRadius, p);
            Color c = Color.Lerp(new Color(1f, 0.85f, 0.25f, 0.95f), new Color(0.25f, 0.95f, 1f, 0f), p);
            lr.startColor = c;
            lr.endColor = c;
            for (int i = 0; i < 36; i++)
            {
                float ang = (i / 36f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f));
            }
            yield return null;
        }
        Destroy(ringGo);
    }

    void OnDrawGizmosSelected()
    {
        int dir = player != null ? player.FacingDir : 1;
        float effW = EffectiveWidth;
        float effH = EffectiveHeight;
        float footY = player != null && player.groundCheck != null
            ? player.groundCheck.position.y
            : transform.position.y - 0.85f;
        Vector3 center = new Vector3(transform.position.x + dir * EffectiveOffsetX, footY + effH * 0.5f, 0f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(center, new Vector3(effW, effH, 0f));
    }
}
