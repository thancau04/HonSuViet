using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Singleton quản lý âm thanh xuyên suốt các scene (BGM crossfade unscaledTime + SFX anti-spam cooldown).
/// </summary>
public class AudioManager : MonoBehaviour
{
    [Serializable]
    public class Sound
    {
        public string id;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchVariance = 0.05f;
    }

    [Serializable]
    public class Track
    {
        public string id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.55f;
    }

    public static AudioManager Instance { get; private set; }

    public Sound[] sounds;
    public Track[] tracks;
    public AudioSource musicSource;
    public AudioSource sfxSource;
    public float fadeTime = 0.8f;
    public float minRepeatInterval = 0.05f;

    public float MusicVolume { get; private set; } = 0.7f;
    public float SfxVolume { get; private set; } = 0.8f;
    public string CurrentTrackId => currentTrack;

    readonly Dictionary<string, Sound> soundMap = new Dictionary<string, Sound>();
    readonly Dictionary<string, Track> trackMap = new Dictionary<string, Track>();
    readonly Dictionary<string, float> lastPlayTime = new Dictionary<string, float>();
    string currentTrack = "";
    float trackVolume = 1f;
    Coroutine musicCo;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        RebuildMaps();
        MusicVolume = PlayerPrefs.GetFloat("vol_music", 0.7f);
        SfxVolume = PlayerPrefs.GetFloat("vol_sfx", 0.8f);
        if (musicSource != null)
        {
            musicSource.loop = true;
            musicSource.playOnAwake = false;
        }
        if (sfxSource != null)
            sfxSource.playOnAwake = false;
    }

    public void RebuildMaps()
    {
        soundMap.Clear();
        if (sounds != null)
        {
            foreach (Sound s in sounds)
            {
                if (s != null && !string.IsNullOrEmpty(s.id))
                    soundMap[s.id] = s;
            }
        }

        trackMap.Clear();
        if (tracks != null)
        {
            foreach (Track t in tracks)
            {
                if (t != null && !string.IsNullOrEmpty(t.id))
                    trackMap[t.id] = t;
            }
        }
    }

    public static void Play(string id)
    {
        if (Instance != null) Instance.PlaySfx(id);
    }

    public static bool HasSound(string id)
    {
        if (Instance == null || string.IsNullOrEmpty(id)) return false;
        if (!Instance.soundMap.TryGetValue(id, out Sound s) || s.clips == null || s.clips.Length == 0)
            return false;
        foreach (AudioClip c in s.clips)
        {
            if (c != null) return true;
        }
        return false;
    }

    public static void PlayMusic(string id)
    {
        if (Instance != null) Instance.SwitchTrack(id);
    }

    void PlaySfx(string id)
    {
        if (string.IsNullOrEmpty(id) || sfxSource == null) return;
        if (!soundMap.TryGetValue(id, out Sound s) || s.clips == null || s.clips.Length == 0) return;

        float now = Time.unscaledTime;
        if (minRepeatInterval > 0f && lastPlayTime.TryGetValue(id, out float prev) && now - prev < minRepeatInterval)
            return;

        AudioClip clip = s.clips[Random.Range(0, s.clips.Length)];
        if (clip == null) return;

        lastPlayTime[id] = now;
        sfxSource.pitch = s.pitchVariance > 0f ? 1f + Random.Range(-s.pitchVariance, s.pitchVariance) : 1f;
        sfxSource.PlayOneShot(clip, s.volume * SfxVolume);
    }

    void SwitchTrack(string id)
    {
        string target = id ?? "";
        if (target == currentTrack) return;
        currentTrack = target;

        if (musicSource == null) return;

        Track next = null;
        if (!string.IsNullOrEmpty(target))
            trackMap.TryGetValue(target, out next);

        if (musicCo != null) StopCoroutine(musicCo);
        musicCo = StartCoroutine(Crossfade(next));
    }

    IEnumerator Crossfade(Track next)
    {
        float dur = Mathf.Max(0.05f, fadeTime);
        float t = 0f;
        float startVol = musicSource.volume;

        if (musicSource.isPlaying && startVol > 0.001f)
        {
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                musicSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(t / dur));
                yield return null;
            }
        }

        musicSource.Stop();
        musicSource.volume = 0f;

        if (next == null || next.clip == null)
        {
            trackVolume = 0f;
            musicCo = null;
            yield break;
        }

        trackVolume = next.volume;
        musicSource.clip = next.clip;
        musicSource.loop = true;
        musicSource.Play();

        t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(0f, trackVolume * MusicVolume, Mathf.Clamp01(t / dur));
            yield return null;
        }

        musicSource.volume = trackVolume * MusicVolume;
        musicCo = null;
    }

    public void SetMusicVolume(float v)
    {
        MusicVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat("vol_music", MusicVolume);
        if (musicCo == null && musicSource != null)
            musicSource.volume = trackVolume * MusicVolume;
    }

    public void SetSfxVolume(float v)
    {
        SfxVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat("vol_sfx", SfxVolume);
    }
}

