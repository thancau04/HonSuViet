using System.Collections;
using UnityEngine;

/// <summary>
/// Boss Thủy Tinh (2 giai đoạn): Phase 1 có Đập Kích (Slam), Loạt 3 Giáo Nước (Volley, phản đạn được) và Sóng Nước (Wave).
/// Phase 2 (<= 50% HP) gầm bất tử 1.6s, tăng tốc 1.3x, bắn 5 giáo nhanh hơn và kích hoạt Nước Dâng.
/// </summary>
public class ThuyTinh : EnemyBase
{
    [Header("Phase & Tham chiếu")]
    public float phase2Threshold = 0.5f;
    public float roarDuration = 1.6f;
    public float phase2SpeedMultiplier = 1.3f;
    public Transform telegraphZone;

    [Header("Đòn 1: Đập Kích (Slam)")]
    public float slamRange = 3.2f;
    public float slamTelegraphP1 = 0.50f;
    public float slamTelegraphP2 = 0.38f;
    public float slamImpactDelay = 0.25f;
    public float slamRecovery = 0.22f;

    [Header("Đòn 2: Loạt Giáo Nước (Volley)")]
    [UnityEngine.Serialization.FormerlySerializedAs("waterShotPrefab")]
    public WaterShot spearPrefab;
    public int phase1VolleyCount = 3;
    public int phase2VolleyCount = 5;
    public float volleyInterval = 0.34f;
    public float phase2VolleyIntervalMul = 0.8f;
    public float volleySpeed = 10.5f;
    public int spearDamage = 12;
    public float[] volleyHeights = { -0.75f, 1.75f };

    [Header("Đòn 3: Sóng Nước (Wave)")]
    public WaveShot waveShotPrefab;
    public float waveFeetOffset = -1.5f;
    public float waveSpeed = 9.5f;
    public float waveRange = 22f;
    public int waveDamage = 14;

    public bool IsPhase2 { get; private set; }

    protected override float DeathHoldTime => 1.0f;

    static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
    static readonly int HashSlam = Animator.StringToHash("Slam");
    static readonly int HashCast = Animator.StringToHash("Cast");
    static readonly int HashRoar = Animator.StringToHash("Roar");
    static readonly int HashDeath = Animator.StringToHash("Death");

    WaterRise waterRise;
    bool pendingPhase2;
    int consecutiveSlams;
    int rangedToggle;
    Coroutine vulnCo;

    protected override void Start()
    {
        // Khóa hệ số máu Boss luôn là 1.0 để giữ chuẩn 600 HP dù đứng ở Màn 3
        healthMultiplier = 1f;
        base.Start();

        ShowZone(false);
        waterRise = FindAnyObjectByType<WaterRise>();

        if (health != null)
            health.OnVulnerableApplied += HandleVulnerableApplied;

        if (BossHealthBar.Instance != null)
            BossHealthBar.Instance.Bind(health, data != null ? data.displayName : "Thủy Tinh");
    }

    void OnDisable()
    {
        if (health != null)
            health.OnVulnerableApplied -= HandleVulnerableApplied;
        if (animator != null)
            animator.speed = 1f;
    }

    protected override void UpdateChase()
    {
        if (!PlayerAlive)
        {
            inAggro = false;
            if (animator != null) animator.SetBool(HashIsMoving, false);
            return;
        }

        if (!IsPhase2 && health != null && health.CurrentHealth <= Mathf.RoundToInt(health.maxHealth * phase2Threshold))
        {
            pendingPhase2 = true;
            if (animator != null) animator.SetBool(HashIsMoving, false);
            ChangeState(EnemyState.Attack);
            return;
        }

        inAggro = Mathf.Abs(DX) <= data.aggroRange;
        if (!inAggro)
        {
            if (animator != null) animator.SetBool(HashIsMoving, false);
            return;
        }

        FaceTarget();

        if (animator != null)
            animator.SetBool(HashIsMoving, Mathf.Abs(rb.linearVelocity.x) > 0.1f);

        // Chờ hết idle tối thiểu rồi vào đòn (Slam nếu gần, Volley/Wave luân phiên nếu xa)
        if (StateTime >= 0.45f)
            ChangeState(EnemyState.Attack);
    }

    protected override void FixedChase()
    {
        float mul = IsPhase2 ? phase2SpeedMultiplier : 1f;
        float vx = (inAggro && GroundAhead(facing) && Mathf.Abs(DX) > slamRange * 0.85f)
            ? facing * data.moveSpeed * mul
            : 0f;
        MoveX(vx);
    }

    protected override IEnumerator AttackRoutine()
    {
        Stop();
        if (animator != null)
            animator.SetBool(HashIsMoving, false);

        if (pendingPhase2)
        {
            yield return RoarRoutine();
            yield break;
        }

        FaceTarget();

        bool closeEnoughForSlam = Mathf.Abs(DX) <= slamRange && Mathf.Abs(DY) <= 2.2f;
        if (closeEnoughForSlam && consecutiveSlams < 2)
        {
            consecutiveSlams++;
            yield return SlamRoutine();
            yield break;
        }

        consecutiveSlams = 0;
        rangedToggle++;
        if (rangedToggle % 2 == 1)
            yield return VolleyRoutine();
        else
            yield return WaveRoutine();
    }

    IEnumerator RoarRoutine()
    {
        pendingPhase2 = false;
        IsPhase2 = true;
        Stop();
        FaceTarget();

        if (health != null)
            health.SetInvincible(roarDuration);

        if (animator != null)
        {
            animator.speed = 0.40f; // kéo clip Roar 0.625s vừa khớp ~1.56s gầm chuyển giai đoạn
            animator.SetTrigger(HashRoar);
        }

        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.65f, 0.24f);

        AudioManager.Play("boss_roar");
        FxLibrary.Play("roar", transform.position + Vector3.up * 0.5f, 2f);

        if (waterRise != null)
            waterRise.Activate();

        yield return new WaitForSeconds(roarDuration);

        if (animator != null)
            animator.speed = 1f;
    }

    IEnumerator SlamRoutine()
    {
        float warnDur = IsPhase2 ? slamTelegraphP2 : slamTelegraphP1;
        ShowZone(true);
        yield return new WaitForSeconds(warnDur);

        FaceTarget();
        if (animator != null)
            animator.SetTrigger(HashSlam);

        // Chờ tới frame 3-4 lúc mũi kích đập đất
        yield return new WaitForSeconds(slamImpactDelay);
        ShowZone(false);

        AudioManager.Play("boss_slam");
        FxLibrary.Play("slam", new Vector3(transform.position.x + facing * 1.6f, transform.position.y - 1.4f, 0f), 1.5f);

        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.22f, 0.25f);

        bool hit = false;
        float t = 0f;
        float activeDur = data != null ? Mathf.Max(0.05f, data.hitActiveTime) : 0.15f;
        while (t < activeDur)
        {
            if (!hit) hit = TryHitPlayer();
            t += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(slamRecovery);
    }

    IEnumerator VolleyRoutine()
    {
        int count = IsPhase2 ? phase2VolleyCount : phase1VolleyCount;
        float interval = IsPhase2 ? volleyInterval * phase2VolleyIntervalMul : volleyInterval;

        for (int i = 0; i < count; i++)
        {
            if (State == EnemyState.Dead) yield break;

            FaceTarget();
            if (animator != null)
                animator.SetTrigger(HashCast);

            yield return new WaitForSeconds(0.12f);

            if (spearPrefab != null)
            {
                float hOffset = volleyHeights != null && volleyHeights.Length > 0
                    ? volleyHeights[i % volleyHeights.Length]
                    : -0.75f;
                Vector3 spawnPos = new Vector3(
                    transform.position.x + facing * 1.35f,
                    transform.position.y + hOffset,
                    0f);
                WaterShot shot = Instantiate(spearPrefab, spawnPos, Quaternion.identity);
                shot.Init(spearDamage, new Vector2(facing, 0f), volleySpeed, playerLayer, groundLayer, 5f);
            }

            float waitLeft = Mathf.Max(0.05f, interval - 0.12f);
            yield return new WaitForSeconds(waitLeft);
        }
    }

    IEnumerator WaveRoutine()
    {
        FaceTarget();
        if (animator != null)
            animator.SetTrigger(HashCast);

        yield return new WaitForSeconds(0.18f);

        if (waveShotPrefab != null)
        {
            Vector3 spawnPos = new Vector3(
                transform.position.x + facing * 1.4f,
                transform.position.y + waveFeetOffset,
                0f);
            WaveShot wave = Instantiate(waveShotPrefab, spawnPos, Quaternion.identity);
            wave.Init(facing, waveDamage, waveSpeed, waveRange, playerLayer, groundLayer, 7f);
        }

        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.Shake(0.12f, 0.14f);

        yield return new WaitForSeconds(0.28f);
    }

    protected override void OnDeathCleanup()
    {
        ShowZone(false);
        if (vulnCo != null) { StopCoroutine(vulnCo); vulnCo = null; }
        if (sprite != null) sprite.color = baseColor;
        if (waterRise != null)
            waterRise.StopAndRecede();
        if (animator != null)
        {
            animator.speed = 1f;
            animator.SetTrigger(HashDeath);
        }
        if (FeedbackManager.Instance != null)
            FeedbackManager.Instance.StartSlowMotion(0.25f, 0.85f);
        if (CameraController.Instance != null)
            CameraController.Instance.ZoomPulse(-0.8f, 0.85f);
        StartCoroutine(BossDeathBurstRoutine());
    }

    void HandleVulnerableApplied(float duration, float mul)
    {
        if (vulnCo != null) StopCoroutine(vulnCo);
        vulnCo = StartCoroutine(VulnerableVisualRoutine(duration));
    }

    IEnumerator VulnerableVisualRoutine(float duration)
    {
        Color crackTint = new Color(1f, 0.74f, 0.36f, 1f);
        float nextSpark = 0f;
        while (State != EnemyState.Dead && health != null && health.IsVulnerable)
        {
            if (sprite != null)
            {
                float pulse = 0.28f + 0.22f * Mathf.Sin(Time.time * 10f);
                sprite.color = Color.Lerp(baseColor, crackTint, pulse);
            }
            if (Time.time >= nextSpark)
            {
                nextSpark = Time.time + 0.55f;
                FxLibrary.Play("hit", transform.position + new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(0f, 1.2f), 0f), 0.7f);
            }
            yield return null;
        }
        if (State != EnemyState.Dead && sprite != null)
            sprite.color = baseColor;
        vulnCo = null;
    }

    IEnumerator BossDeathBurstRoutine()
    {
        Vector3[] offsets =
        {
            new Vector3(-0.7f, 0.4f, 0f),
            new Vector3(0.8f, 0.9f, 0f),
            new Vector3(0.0f, 0.2f, 0f),
        };
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 p = transform.position + offsets[i];
            FxLibrary.Play(i % 2 == 0 ? "death" : "splash", p, 1.35f);
            yield return new WaitForSecondsRealtime(0.22f);
        }
    }

    void ShowZone(bool show)
    {
        if (telegraphZone == null) return;
        telegraphZone.gameObject.SetActive(show);
        if (!show || data == null) return;

        telegraphZone.localPosition = new Vector3(data.hitboxOffset.x * facing, data.hitboxOffset.y, 0f);
        telegraphZone.localScale = new Vector3(data.hitboxSize.x, data.hitboxSize.y, 1f);
    }
}
