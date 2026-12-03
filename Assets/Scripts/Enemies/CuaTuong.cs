using System.Collections;
using UnityEngine;

/// <summary>
/// Cua Tướng (quái nặng): đi chậm, máu cao, không bị đánh khựng khi đang ra đòn.
/// Hiện vùng báo hiệu đỏ 0.8s trước mặt rồi mới bổ càng gây sát thương nặng.
/// </summary>
public class CuaTuong : EnemyBase
{
    [Header("Cua Tướng")]
    public Transform telegraphZone;
    public float recoverTime = 0.3f;

    [Header("Sóng đất")]
    public CrabWave wavePrefab;
    public float waveRange = 4.5f;
    public float waveSpeed = 7.5f;
    public int waveDamage = 12;

    protected override void Start()
    {
        base.Start();
        ShowZone(false);
    }

    protected override void UpdateChase()
    {
        if (!PlayerAlive)
        {
            inAggro = false;
            return;
        }

        inAggro = Mathf.Abs(DX) <= data.aggroRange;
        if (!inAggro) return;

        FaceTarget();

        if (Mathf.Abs(DX) <= data.attackRange && Mathf.Abs(DY) <= 1.5f)
            ChangeState(EnemyState.Attack);
    }

    protected override IEnumerator AttackRoutine()
    {
        Stop();
        FaceTarget();

        ShowZone(true);
        yield return new WaitForSeconds(data.telegraphTime);
        ShowZone(false);

        if (wavePrefab != null)
        {
            Vector3 spawnPos = new Vector3(transform.position.x + facing * 1.1f, transform.position.y - 0.5f, 0f);
            CrabWave wave = Instantiate(wavePrefab, spawnPos, Quaternion.identity);
            wave.Init(facing, waveDamage, waveSpeed, waveRange, playerLayer, groundLayer);
        }

        bool hit = false;
        float t = 0f;
        float activeDur = Mathf.Max(0.05f, data.hitActiveTime);
        while (t < activeDur)
        {
            if (!hit) hit = TryHitPlayer();
            t += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(recoverTime);
    }

    protected override void OnInterrupted()
    {
        ShowZone(false);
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

