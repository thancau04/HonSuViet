using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý & phát hiệu ứng hạt (ParticleSystem) theo tên ID trong scene, tự hủy sau khi phát xong.
/// </summary>
public class FxLibrary : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string id;
        public ParticleSystem prefab;
    }

    public Entry[] entries;

    static FxLibrary instance;
    readonly Dictionary<string, ParticleSystem> map = new Dictionary<string, ParticleSystem>();

    void Awake()
    {
        instance = this;
        RebuildMap();
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public void RebuildMap()
    {
        map.Clear();
        if (entries == null) return;
        foreach (Entry e in entries)
        {
            if (e != null && e.prefab != null && !string.IsNullOrEmpty(e.id))
                map[e.id] = e.prefab;
        }
    }

    public static void Play(string id, Vector3 position, float scale = 1f)
    {
        if (instance == null || string.IsNullOrEmpty(id)) return;
        if (!instance.map.TryGetValue(id, out ParticleSystem prefab) || prefab == null) return;

        ParticleSystem fx = Instantiate(prefab, position, Quaternion.identity);
        fx.transform.localScale = Vector3.one * scale;
        fx.Play();
        var main = fx.main;
        Destroy(fx.gameObject, main.duration + main.startLifetime.constantMax + 0.5f);
    }
}

