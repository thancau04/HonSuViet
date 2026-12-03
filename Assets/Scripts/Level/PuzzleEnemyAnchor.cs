using System.Collections;
using UnityEngine;

/// <summary>
/// Neo quái giải đố (Màn 2): nếu quái bị tiêu diệt trước khi Chuông Đồng kích hoạt,
/// tự động hồi sinh tại vị trí neo sau respawnDelay (2.5s) kèm xoáy nước; dừng vĩnh viễn khi Chuông vang.
/// </summary>
public class PuzzleEnemyAnchor : MonoBehaviour
{
    public EnemyBase enemyPrefab;
    public DeflectTargetSwitch stopWhenBellActivated;
    public GameObject spawnVortexPrefab;
    public float respawnDelay = 2.5f;
    public float overrideAttackRange = 11.5f;
    public bool holdPosition = true;
    public EnemyBase initialEnemy;

    EnemyBase currentEnemy;
    Coroutine respawnCo;

    void Start()
    {
        if (initialEnemy != null)
            BindEnemy(initialEnemy);
        else if (stopWhenBellActivated == null || !stopWhenBellActivated.IsActivated)
            SpawnNow(withVortex: false);
    }

    void OnDestroy()
    {
        if (currentEnemy != null)
            currentEnemy.Died -= OnAnchorEnemyDied;
    }

    void BindEnemy(EnemyBase enemy)
    {
        if (enemy == null) return;
        currentEnemy = enemy;
        currentEnemy.Died += OnAnchorEnemyDied;

        CaPhunNuoc ca = currentEnemy as CaPhunNuoc;
        if (ca != null)
        {
            ca.overrideAttackRange = overrideAttackRange;
            ca.holdPosition = holdPosition;
        }
    }

    void OnAnchorEnemyDied(EnemyBase dead)
    {
        if (dead != null)
            dead.Died -= OnAnchorEnemyDied;
        if (currentEnemy == dead)
            currentEnemy = null;

        if (stopWhenBellActivated != null && stopWhenBellActivated.IsActivated)
            return;

        if (respawnCo != null) StopCoroutine(respawnCo);
        respawnCo = StartCoroutine(RespawnRoutine());
    }

    IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0.2f, respawnDelay));
        if (stopWhenBellActivated != null && stopWhenBellActivated.IsActivated)
        {
            respawnCo = null;
            yield break;
        }
        yield return SpawnWithVortexRoutine();
        respawnCo = null;
    }

    IEnumerator SpawnWithVortexRoutine()
    {
        if (spawnVortexPrefab != null)
        {
            GameObject vfx = Instantiate(spawnVortexPrefab, transform.position, Quaternion.identity, transform.root);
            WaterSpawnVortex vortex = vfx.GetComponent<WaterSpawnVortex>();
            if (vortex != null) vortex.Play(0.60f);
            yield return new WaitForSeconds(0.60f);
        }

        if (stopWhenBellActivated != null && stopWhenBellActivated.IsActivated)
            yield break;

        FxLibrary.Play("splash", transform.position, 1.0f);
        SpawnNow(withVortex: true);
    }

    void SpawnNow(bool withVortex)
    {
        if (enemyPrefab == null) return;
        EnemyBase spawned = Instantiate(enemyPrefab, transform.position, Quaternion.identity, transform.root);
        if (LevelManager.Instance != null)
            spawned.healthMultiplier = LevelManager.Instance.EnemyHealthMultiplier;
        BindEnemy(spawned);
        if (withVortex)
            spawned.BeginSpawnEntry(0.15f, 0.20f);
    }
}

