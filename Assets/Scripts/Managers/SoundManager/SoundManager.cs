using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

[Serializable]
public class NamedClip
{
    public string name;
    public AudioClip clip;
}

public class SoundManager : MonoBehaviour
{
    public const float AmbienceResyncThreshold = 0.02f;

    public static float GetSyncedAmbienceTime(float elapsed, float clipLength)
    {
        if (clipLength <= 0f) return 0f;
        float t = elapsed % clipLength;
        if (t < 0f) t += clipLength;
        return t;
    }

    public static bool NeedsAmbienceResync(float sourceTime, float targetTime, float threshold)
    {
        return Mathf.Abs(sourceTime - targetTime) > threshold;
    }

    public static bool TryGetNamedClip(Dictionary<string, AudioClip> map, string name, out AudioClip clip)
    {
        if (map != null && name != null && map.TryGetValue(name, out clip) && clip != null)
            return true;
        clip = null;
        return false;
    }

    public static SoundManager Instance { get; private set; }

    private void Awake()
    {
        // If there is an instance, and it's not me, delete myself.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            DontDestroyOnLoad(gameObject);
            Instance = this;
            BuildSfxLookup();
        }
    }

    [Header("Mixer")]
    [SerializeField] private AudioMixer mixer;

    [Header("SFX")]
    [SerializeField] private NamedClip[] sfx;
    [SerializeField] private AudioSource[] sfxSources;
    private readonly Dictionary<string, AudioClip> sfxByName = new();
    private int currentSource = 0;

    [Header("Music")]
    [SerializeField] private AudioClip[] music;
    [SerializeField] private AudioSource musicSource;
    private int currentMusic = -1;
    private float timer = 0f;

    [Header("Ambience")]
    [SerializeField] private AudioClip ambienceClip;
    [SerializeField] private AudioSource ambienceSource;
    private bool ambienceStarted;
    private bool ambiencePaused;

    private void BuildSfxLookup()
    {
        sfxByName.Clear();
        if (sfx == null) return;

        foreach (var entry in sfx)
        {
            if (entry == null || string.IsNullOrEmpty(entry.name) || entry.clip == null) continue;
            sfxByName[entry.name] = entry.clip;
        }
    }

    public void Play(string name, float volume, bool randPan = false)
    {
        if (!TryGetNamedClip(sfxByName, name, out AudioClip clip))
        {
            Debug.LogWarning($"SoundManager: unknown or empty SFX '{name}'");
            return;
        }
        if (sfxSources == null || sfxSources.Length == 0) return;

        var source = sfxSources[currentSource];
        source.clip = clip;
        source.volume = volume;
        if (randPan)
            source.panStereo = UnityEngine.Random.Range(-0.3f, 0.3f);
        else
            source.panStereo = 0f;
        source.Play();
        currentSource = (currentSource + 1) % sfxSources.Length;
    }

    public void StartLevelAudio()
    {
        PlayNextMusicTrack(force: true);

        if (ambienceSource != null && ambienceClip != null)
        {
            ambienceSource.clip = ambienceClip;
            ambienceSource.loop = true;
            ambienceSource.time = 0f;
            ambienceSource.Play();
            ambienceStarted = true;
            ambiencePaused = false;
        }
    }

    public void StopLevelAudio()
    {
        if (musicSource != null) musicSource.Stop();
        timer = 0f;
        currentMusic = -1;

        if (ambienceSource != null) ambienceSource.Stop();
        ambienceStarted = false;
        ambiencePaused = false;
    }

    public void SyncAmbience(float elapsed)
    {
        if (!ambienceStarted || ambiencePaused || ambienceSource == null || ambienceClip == null) return;

        float target = GetSyncedAmbienceTime(elapsed, ambienceClip.length);
        if (NeedsAmbienceResync(ambienceSource.time, target, AmbienceResyncThreshold))
            ambienceSource.time = target;
    }

    public void PauseAmbience()
    {
        if (!ambienceStarted || ambienceSource == null || ambiencePaused) return;
        ambienceSource.Pause();
        ambiencePaused = true;
    }

    public void UnPauseAmbience()
    {
        if (!ambienceStarted || ambienceSource == null || !ambiencePaused) return;
        ambienceSource.UnPause();
        ambiencePaused = false;
    }

    public void SetParameter(string parameterName, float value)
    {
        mixer.SetFloat(parameterName, Mathf.Log10(value) * 20);
    }

    private void Update()
    {
        if (music == null || music.Length <= 0 || musicSource == null) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
            PlayNextMusicTrack(force: false);
    }

    private void PlayNextMusicTrack(bool force)
    {
        if (music == null || music.Length == 0 || musicSource == null) return;

        int randMusic = UnityEngine.Random.Range(0, music.Length);
        if (!force && music.Length > 1 && randMusic == currentMusic)
            randMusic = (randMusic + 1) % music.Length;

        currentMusic = randMusic;
        musicSource.clip = music[currentMusic];
        musicSource.Play();
        timer = music[currentMusic].length + 10f;
    }
}
