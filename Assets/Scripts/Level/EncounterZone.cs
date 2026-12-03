using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Vùng chạm trán: khóa camera + bật rào chắn khi Player đi vào,
/// sinh lần lượt các đợt quái cố định hoặc ngẫu nhiên theo ngân sách, mở khóa khi diệt hết.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class EncounterZone : MonoBehaviour
{
    [Serializable] public class EnemyCount { public EnemyBase prefab; public int count = 1; }
    [Serializable] public class EnemyOption { public EnemyBase prefab; public int cost = 1; }

    [Serializable]
    public class WaveDefinition
    {
        public EnemyCount[] fixedEnemies;
        public int budgetMin = 0;
        public int budgetMax = 0;
        public EnemyOption[] pool;
    }

    public WaveDefinition[] waves;
    public Transform[] spawnPoints;
    public Transform[] rangedSpawnPoints;
    public GameObject[] barriers;
    public float spawnDelay = 0.4f;
    public float waveDelay = 1.0f;
    public bool grantsUpgrade = true;
    public bool isBossArena = false;

    [Header("Hiệu ứng xuất hiện quái")]
    public GameObject spawnVortexPrefab;
    public float spawnVortexDuration = 0.60f;
    public float spawnPopDuration = 0.15f;
    public float spawnGraceIdleTime = 0.20f;

    const float EntryMinInset = 1.20f;
    const float SafeClampThreshold = 1.30f;
    const float SafeClampTarget = 1.35f;

    public event Action Cleared;
    public bool IsCleared { get; private set; }

    bool started;
    int groundSpawnCursor;
    int rangedSpawnCursor;
    int pendingSpawns;
    readonly List<EnemyBase> alive = new List<EnemyBase>();

    void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other) => TryTriggerEncounter(other);
    void OnTriggerStay2D(Collider2D other) => TryTriggerEncounter(other);

    void TryTriggerEncounter(Collider2D other)
    {
        if (started || IsCleared) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Player")) return;

        Transform playerTf = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
        if (TryGetBarrierBoundsX(out float leftBarrierX, out float rightBarrierX))
        {
            float px = playerTf.position.x;
            if (px < leftBarrierX + EntryMinInset || px > rightBarrierX - EntryMinInset)
                return;
        }

        started = true;
        StartCoroutine(RunEncounter(playerTf));
    }

    bool TryGetBarrierBoundsX(out float leftBarrierX, out float rightBarrierX)
    {
        leftBarrierX = float.MaxValue;
        rightBarrierX = float.MinValue;
        if (barriers == null || barriers.Length < 2) return false;

        int validCount = 0;
        for (int i = 0; i < barriers.Length; i++)
        {
            GameObject b = barriers[i];
            if (b == null) continue;
            BoxCollider2D col = b.GetComponent<BoxCollider2D>();
            float bx = b.transform.position.x + (col != null ? col.offset.x * b.transform.lossyScale.x : 0f);
            if (bx < leftBarrierX) leftBarrierX = bx;
            if (bx > rightBarrierX) rightBarrierX = bx;
            validCount++;
        }

        return validCount >= 2 && (rightBarrierX - leftBarrierX) > 0.5f;
    }

    void EnsurePlayerInsideBarriers(Transform playerTf)
    {
        if (playerTf == null) return;
        if (!TryGetBarrierBoundsX(out float leftBarrierX, out float rightBarrierX)) return;

        float minSafe = leftBarrierX + SafeClampTarget;
        float maxSafe = rightBarrierX - SafeClampTarget;
        if (minSafe > maxSafe) return;

        float px = playerTf.position.x;
        bool tooFarLeft = px < leftBarrierX + SafeClampThreshold;
        bool tooFarRight = px > rightBarrierX - SafeClampThreshold;
        if (!tooFarLeft && !tooFarRight) return;

        float clampedX = Mathf.Clamp(px, minSafe, maxSafe);
        playerTf.position = new Vector3(clampedX, playerTf.position.y, playerTf.position.z);

        Rigidbody2D rb = playerTf.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            Vector2 v = rb.linearVelocity;
            if (tooFarLeft && v.x < 0f) v.x = 0f;
            if (tooFarRight && v.x > 0f) v.x = 0f;
            rb.linearVelocity = v;
        }
    }

    IEnumerator RunEncounter(Transform playerTf)
    {
        EnsurePlayerInsideBarriers(playerTf);
        SetBarriers(true);
        EnsurePlayerInsideBarriers(playerTf);
        if (isBossArena)
            AudioManager.PlayMusic("music_boss");
        if (CameraController.Instance != null)
            CameraController.Instance.LockAt(transform.position.x);

        if (waves != null)
        {
            for (int i = 0; i < waves.Length; i++)
            {
                yield return SpawnWave(waves[i]);
                while (alive.Count > 0 || pendingSpawns > 0) yield return null;
                if (i < waves.Length - 1) yield return new WaitForSeconds(waveDelay);
            }
        }

        SetBarriers(false);
        if (CameraController.Instance != null)
            CameraController.Instance.Unlock();
        IsCleared = true;
        Cleared?.Invoke();
    }

    IEnumerator SpawnWave(WaveDefinition wave)
    {
        if (wave == null || spawnPoints == null || spawnPoints.Length == 0) yield break;

        if (wave.fixedEnemies != null)
        {
            foreach (EnemyCount ec in wave.fixedEnemies)
            {
                if (ec == null || ec.prefab == null) continue;
                for (int n = 0; n < ec.count; n++)
                {
                    Spawn(ec.prefab);
                    yield return new WaitForSeconds(spawnDelay);
                }
            }
        }

        if (wave.budgetMax > 0 && wave.pool != null && wave.pool.Length > 0)
        {
            int minB = Mathf.Max(0, wave.budgetMin);
            int maxB = Mathf.Max(minB, wave.budgetMax);
            int budget = Random.Range(minB, maxB + 1);
            var affordable = new List<EnemyOption>();
            while (true)
            {
                affordable.Clear();
                foreach (EnemyOption o in wave.pool)
                {
                    if (o != null && o.prefab != null && o.cost > 0 && o.cost <= budget)
                        affordable.Add(o);
                }
                if (affordable.Count == 0) break;
                EnemyOption pick = affordable[Random.Range(0, affordable.Count)];
                budget -= pick.cost;
                Spawn(pick.prefab);
                yield return new WaitForSeconds(spawnDelay);
            }
        }
    }

    void Spawn(EnemyBase prefab)
    {
        Transform sp;
        if (prefab is CaPhunNuoc && rangedSpawnPoints != null && rangedSpawnPoints.Length > 0)
        {
            sp = rangedSpawnPoints[rangedSpawnCursor % rangedSpawnPoints.Length];
            rangedSpawnCursor++;
        }
        else
        {
            sp = spawnPoints[groundSpawnCursor % spawnPoints.Length];
            groundSpawnCursor++;
        }

        if (isBossArena && prefab is ThuyTinh)
        {
            SpawnImmediate(prefab, sp.position, false);
            return;
        }

        pendingSpawns++;
        StartCoroutine(SpawnWithVortex(prefab, sp.position));
    }

    IEnumerator SpawnWithVortex(EnemyBase prefab, Vector3 pos)
    {
        if (spawnVortexPrefab != null && spawnVortexDuration > 0.05f)
        {
            GameObject vfx = Instantiate(spawnVortexPrefab, pos, Quaternion.identity, transform.root);
            var vortex = vfx.GetComponent<WaterSpawnVortex>();
            if (vortex != null) vortex.Play(spawnVortexDuration);
            yield return new WaitForSeconds(spawnVortexDuration);
        }

        FxLibrary.Play("splash", pos, 1.0f);
        SpawnImmediate(prefab, pos, true);
        pendingSpawns = Mathf.Max(0, pendingSpawns - 1);
    }

    void SpawnImmediate(EnemyBase prefab, Vector3 pos, bool withEntry)
    {
        EnemyBase e = Instantiate(prefab, pos, Quaternion.identity, transform.root);
        if (LevelManager.Instance != null)
            e.healthMultiplier = LevelManager.Instance.EnemyHealthMultiplier;
        alive.Add(e);
        e.Died += OnEnemyDied;
        if (withEntry)
            e.BeginSpawnEntry(spawnPopDuration, spawnGraceIdleTime);
    }

    void OnEnemyDied(EnemyBase e)
    {
        e.Died -= OnEnemyDied;
        alive.Remove(e);
    }

    void SetBarriers(bool on)
    {
        if (barriers == null || barriers.Length == 0) return;
        if (Application.isPlaying)
            AudioManager.Play("barrier");
        foreach (GameObject b in barriers)
            if (b != null) b.SetActive(on);
    }

    /// <summary>
    /// Khi hồi sinh tại Bia Lưu Điểm: chỉ reset đấu trường chưa hoàn thành để đánh lại công bằng;
    /// đấu trường đã dọn sạch (IsCleared == true) được giữ nguyên để không cấp trùng thẻ nâng cấp.
    /// </summary>
    public void ResetForRespawn()
    {
        if (IsCleared) return;

        StopAllCoroutines();
        SetBarriers(false);

        for (int i = alive.Count - 1; i >= 0; i--)
        {
            EnemyBase e = alive[i];
            if (e != null)
            {
                e.Died -= OnEnemyDied;
                Destroy(e.gameObject);
            }
        }
        alive.Clear();

        started = false;
        pendingSpawns = 0;
        groundSpawnCursor = 0;
        rangedSpawnCursor = 0;

        if (isBossArena && BossHealthBar.Instance != null)
            BossHealthBar.Instance.Unbind();
    }
}

