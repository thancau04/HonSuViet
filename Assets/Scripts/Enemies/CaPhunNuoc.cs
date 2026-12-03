using System.Collections;
using UnityEngine;

/// <summary>
/// Cá Phun Nước (quái đánh xa hệ Thủy):
/// giữ khoảng cách 5-7m, lùi lại nếu Player vào gần (&lt; 4m),
/// tụ lực phun đạn nước WaterShot bay thẳng theo trục ngang.
/// </summary>
public class CaPhunNuoc : EnemyBase
{
    [Header("Đạn tia nước")]
    public WaterShot projectilePrefab;
    public Transform firePoint;

    [Header("Override giải đố")]
    public float overrideAttackRange = 0f;
    public bool holdPosition = false;

    bool CanRetreat() => GroundAhead(-facing) && !WallAhead(-facing, 0.9f);

    protected override void UpdateChase()
    {
        if (!PlayerAlive)
        {
            inAggro = false;
            return;
        }

        float dx = DX;
        float dy = DY;
        float aggroDist = overrideAttackRange > 0f
            ? Mathf.Max(data.aggroRange, overrideAttackRange + 1.5f)
            : data.aggroRange;
        inAggro = Mathf.Abs(dx) <= aggroDist;
        if (!inAggro) return;

        FaceTarget();

        float absDx = Mathf.Abs(dx);
        if (!holdPosition && absDx < data.retreatRange && Mathf.Abs(dy) <= 2f && CanRetreat())
        {
            ChangeState(EnemyState.Retreat);
            return;
        }

        float attackDist = overrideAttackRange > 0f ? overrideAttackRange : data.preferredRangeMax;
        if (absDx <= attackDist && Mathf.Abs(dy) <= 4.5f)
            ChangeState(EnemyState.Attack);
    }

    protected override void FixedChase()
    {
        if (holdPosition)
        {
            Stop();
            return;
        }
        base.FixedChase();
    }

    protected override void UpdateRetreat()
    {
        if (!PlayerAlive)
        {
            ChangeState(EnemyState.Chase);
            return;
        }

        FaceTarget();

        float absDx = Mathf.Abs(DX);
        if (!CanRetreat() || absDx >= data.preferredRangeMin || StateTime >= 1.2f)
        {
            if (absDx <= data.preferredRangeMax && Mathf.Abs(DY) <= 4.5f)
                ChangeState(EnemyState.Attack);
            else
                ChangeState(EnemyState.Chase);
        }
    }

    protected override void FixedRetreat()
    {
        MoveX(CanRetreat() ? -facing * data.moveSpeed : 0f);
    }

    protected override IEnumerator AttackRoutine()
    {
        Stop();
        FaceTarget();

        Color glowTint = animator != null ? new Color(0.75f, 1f, 1f, 1f) : Color.cyan;
        float elapsed = 0f;
        float telegraph = Mathf.Max(0.05f, data.telegraphTime);
        while (elapsed < telegraph)
        {
            elapsed += Time.deltaTime;
            sprite.color = Color.Lerp(baseColor, glowTint, Mathf.Clamp01(elapsed / telegraph));
            yield return null;
        }

        sprite.color = baseColor;
        FaceTarget();
        Fire();

        // Hậu chiêu ngắn để khớp Animation phun & thu miệng
        yield return new WaitForSeconds(0.25f);
        attackCo = null;
        ChangeState(EnemyState.Cooldown);
    }

    void Fire()
    {
        if (projectilePrefab == null) return;
        Vector3 spawnPos = firePoint != null
            ? firePoint.position
            : transform.position + new Vector3(facing * 0.58f, 0.02f, 0f);

        Vector2 toPlayer = new Vector2(DX, DY) - (Vector2)(spawnPos - transform.position);
        float maxTan = Mathf.Tan(35f * Mathf.Deg2Rad);
        float aimX = Mathf.Max(0.5f, Mathf.Abs(toPlayer.x));
        float aimY = Mathf.Clamp(toPlayer.y, -aimX * maxTan, aimX * maxTan);
        Vector2 dir = new Vector2(facing * aimX, aimY).normalized;

        var shot = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        shot.Init(data.damage, dir, data.projectileSpeed, playerLayer, groundLayer, data.knockbackForce);
    }
}
