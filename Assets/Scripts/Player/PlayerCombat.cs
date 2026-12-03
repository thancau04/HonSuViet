using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[Serializable]
public class AttackStep
{
    public float damageMultiplier = 1f;
    public float startup = 0.08f;
    public float active = 0.08f;
    public float recovery = 0.14f;
    public Vector2 hitboxSize = new Vector2(1.6f, 1.2f);
    public Vector2 hitboxOffset = new Vector2(1.0f, 0f);   // x tính theo hướng nhìn
    public float knockbackForce = 3f;
}

[RequireComponent(typeof(PlayerController), typeof(Health))]
public class PlayerCombat : MonoBehaviour
{
    public PlayerStats stats;
    public LayerMask enemyLayer;

    [Header("Combo")]
    public AttackStep[] steps =
    {
        new AttackStep { damageMultiplier = 1.0f, startup = 0.08f, active = 0.08f, recovery = 0.14f,
                         hitboxSize = new Vector2(1.85f, 1.38f), hitboxOffset = new Vector2(1.12f, -0.08f), knockbackForce = 3f },
        new AttackStep { damageMultiplier = 1.0f, startup = 0.08f, active = 0.08f, recovery = 0.14f,
                         hitboxSize = new Vector2(1.85f, 1.38f), hitboxOffset = new Vector2(1.12f, -0.08f), knockbackForce = 3f },
        new AttackStep { damageMultiplier = 1.6f, startup = 0.12f, active = 0.10f, recovery = 0.23f,
                         hitboxSize = new Vector2(2.50f, 1.60f), hitboxOffset = new Vector2(1.35f, -0.08f), knockbackForce = 7f },
    };
    public float comboWindow = 0.4f;     // bấm tiếp trong thời gian này sau khi đòn kết thúc thì nối combo
    public float inputBuffer = 0.25f;    // nhớ phím đánh bấm sớm trong lúc hồi phục
    [Range(0f, 1f)] public float moveWhileAttacking = 0.2f;

    [Header("Chém Lướt (Dash-Strike)")]
    public float dashStrikeDamageMul = 1.3f;
    public float dashStrikeHitboxMul = 1.25f;
    public float dashStrikeBoostSpeed = 6.5f;

    [Header("Animation")]
    public Animator animator;

    public event Action<int> OnAttackStarted;   // chỉ số đòn 0, 1, 2 (gắn animation sau)

    static readonly int HashIsAttacking = Animator.StringToHash("IsAttacking");
    static readonly int HashAttackIndex = Animator.StringToHash("AttackIndex");
    static readonly int HashAttack = Animator.StringToHash("Attack");

    PlayerController player;
    Health health;
    PlayerEnergy energy;
    PlayerModifiers modifiers;
    GameControls controls;
    readonly HashSet<Health> hitTargets = new HashSet<Health>();
    readonly HashSet<BreakableShrine> hitShrines = new HashSet<BreakableShrine>();
    readonly HashSet<IWorldInteractableHit> hitInteractables = new HashSet<IWorldInteractableHit>();
    Coroutine attackCo;
    bool isAttacking;
    int comboIndex;
    float bufferUntil, lastAttackEnd = -100f;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        health = GetComponent<Health>();
        energy = GetComponent<PlayerEnergy>();
        modifiers = GetComponent<PlayerModifiers>();
        controls = new GameControls();
        if (animator == null)
            animator = player != null && player.animator != null ? player.animator : GetComponentInChildren<Animator>();
    }

    void OnEnable()
    {
        controls.Player.Enable();
        player.OnDash += CancelAttack;      // lướt hủy hồi phục của đòn đánh
        health.OnDeath += CancelAttack;
    }

    void OnDisable()
    {
        controls.Player.Disable();
        player.OnDash -= CancelAttack;
        health.OnDeath -= CancelAttack;
    }

    void Update()
    {
        if (Time.timeScale <= 0f || health.IsDead || RelicUnlockModal.IsAnyOpen) return;

        if (controls.Player.Attack.WasPressedThisFrame())
        {
            bool fromMouse = controls.Player.Attack.activeControl?.device is Mouse;
            if (!(fromMouse && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
                bufferUntil = Time.time + inputBuffer;
        }

        if (!isAttacking && !player.IsDashing && !player.ActionLocked && Time.time <= bufferUntil)
        {
            bufferUntil = 0f;
            bool isDashStrike = player.CanDashStrike;
            if (isDashStrike)
            {
                player.ConsumeDashStrike();
                comboIndex = 0;
            }
            else
            {
                bool continuing = Time.time - lastAttackEnd <= comboWindow;
                comboIndex = continuing ? (comboIndex + 1) % steps.Length : 0;
            }
            attackCo = StartCoroutine(AttackRoutine(steps[comboIndex], isDashStrike));
        }
    }

    IEnumerator AttackRoutine(AttackStep s, bool isDashStrike)
    {
        isAttacking = true;
        player.MoveMultiplier = moveWhileAttacking;
        player.CanTurn = false;
        hitTargets.Clear();     // mỗi kẻ thù chỉ bị một đòn gây sát thương một lần
        hitShrines.Clear();
        hitInteractables.Clear();
        if (animator != null)
        {
            animator.SetInteger(HashAttackIndex, comboIndex);
            animator.SetBool(HashIsAttacking, true);
            animator.SetTrigger(HashAttack);
        }
        OnAttackStarted?.Invoke(comboIndex);

        if (isDashStrike)
        {
            player.ApplyForwardImpulse(dashStrikeBoostSpeed);
            Vector3 footPos = player.groundCheck != null ? player.groundCheck.position : transform.position;
            FxLibrary.Play("dust", footPos, 1.25f);
        }

        yield return new WaitForSeconds(s.startup);

        float t = 0f;
        while (t < s.active)
        {
            DoHit(s, isDashStrike);
            t += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(s.recovery);
        EndAttack();
    }

    void DoHit(AttackStep s, bool isDashStrike)
    {
        Vector2 hitSize = s.hitboxSize * (isDashStrike ? dashStrikeHitboxMul : 1f);
        Vector2 center = (Vector2)transform.position
                       + new Vector2(s.hitboxOffset.x * player.FacingDir, s.hitboxOffset.y);
        Collider2D[] cols = Physics2D.OverlapBoxAll(center, hitSize, 0f, enemyLayer);

        bool newHit = false;
        foreach (Collider2D col in cols)
        {
            WaterShot shot = col.GetComponentInParent<WaterShot>();
            if (shot != null)
            {
                if (shot.Deflect(player.FacingDir, energy))
                    newHit = true;
                continue;
            }

            BreakableShrine shrine = col.GetComponentInParent<BreakableShrine>();
            if (shrine != null)
            {
                if (hitShrines.Add(shrine) && shrine.TakeHit(transform, energy, health))
                    newHit = true;
                continue;
            }

            IWorldInteractableHit interactable = col.GetComponentInParent<IWorldInteractableHit>();
            if (interactable != null)
            {
                if (hitInteractables.Add(interactable) && interactable.OnWorldHit(WorldHitSource.BasicAttack, col.bounds.center, energy, health))
                    newHit = true;
                continue;
            }

            Health target = col.GetComponentInParent<Health>();
            if (target == null || target.IsDead || !hitTargets.Add(target)) continue;

            float totalCrit = Mathf.Clamp01(stats.critChance + (modifiers != null ? modifiers.EffectiveBonusCritChance : 0f));
            bool crit = UnityEngine.Random.value < totalCrit;
            int totalBase = stats.baseDamage + stats.bonusDamage + (modifiers != null ? modifiers.bonusDamage : 0);
            float comboMul = s.damageMultiplier * (isDashStrike ? dashStrikeDamageMul : 1f);
            int dmg = DamageUtil.CalcDamage(totalBase, comboMul, crit, stats.critMultiplier, target.armor);
            Vector2 knock = new Vector2(player.FacingDir * s.knockbackForce, 0.6f);
            if (target.TakeDamage(dmg, knock, crit ? DamageKind.Crit : DamageKind.Normal))
            {
                newHit = true;
                if (ComboTracker.Instance != null) ComboTracker.Instance.RegisterHit();
                int gain = energy != null ? energy.gainOnHit + (modifiers != null ? modifiers.bonusEnergyGain : 0) : 0;
                if (energy != null && gain > 0) energy.AddWithCombo(gain);   // tích Linh Khí mỗi đòn trúng
            }
        }

        if (newHit && FeedbackManager.Instance != null)
        {
            FeedbackManager.Instance.HitStop(0.05f);
            FeedbackManager.Instance.Shake(0.08f, 0.1f);
        }
    }

    public void CancelAttack()
    {
        if (!isAttacking) return;
        if (attackCo != null) StopCoroutine(attackCo);
        EndAttack();
    }

    void EndAttack()
    {
        isAttacking = false;
        lastAttackEnd = Time.time;
        player.MoveMultiplier = 1f;
        player.CanTurn = true;
        if (animator != null)
        {
            animator.SetBool(HashIsAttacking, false);
            animator.ResetTrigger(HashAttack);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (steps == null) return;
        int dir = player != null ? player.FacingDir : 1;
        Gizmos.color = Color.red;
        foreach (AttackStep s in steps)
            Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(s.hitboxOffset.x * dir, s.hitboxOffset.y),
                                s.hitboxSize);
    }
}