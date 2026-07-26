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

    public static float GetSyncedAmbienceTime(float elapsed, float beatLength)
    {
        if (beatLength <= 0f) return 0f;
        float t = elapsed % beatLength;
        if (t < 0f) t += beatLength;
        return t;
    }

    public static float CircularTimeDelta(float sourceTime, float targetTime, float beatLength)
    {
        if (beatLength <= 0f) return 0f;
        float d = Mathf.Abs(sourceTime - targetTime);
        return Mathf.Min(d, beatLength - d);
    }

    public static bool NeedsAmbienceResync(float sourceTime, float targetTime, float threshold, float beatLength = 0f)
    {
        if (beatLength > 0f)
            return CircularTimeDelta(sourceTime, targetTime, beatLength) > threshold;
        return Mathf.Abs(sourceTime - targetTime) > threshold;
    }

    /// <summary>
    /// Copies the first <paramref name="beatLength"/> seconds into a new clip so loop length
    /// matches the game beat. Source must be loadable via GetData (Decompress On Load).
    /// </summary>
    public static AudioClip TrimClipToBeatLength(AudioClip source, float beatLength)
    {
        if (source == null || beatLength <= 0f) return source;
        if (source.length <= beatLength + 0.0005f) return source;

        int channels = source.channels;
        int frequency = source.frequency;
        int sampleFrames = Mathf.Min(source.samples, Mathf.RoundToInt(beatLength * frequency));
        if (sampleFrames <= 0) return source;

        float[] data = new float[sampleFrames * channels];
        if (!source.GetData(data, 0))
        {
            Debug.LogWarning(
                $"SoundManager: could not read samples from '{source.name}'. " +
                "Set Load Type to Decompress On Load to auto-trim.");
            return source;
        }

        var trimmed = AudioClip.Create(
            $"{source.name}_beat{beatLength:0.##}s",
            sampleFrames,
            channels,
            frequency,
            false);
        trimmed.SetData(data, 0);
        return trimmed;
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
    [Tooltip("Logical loop length used for sync (and trim). Should match trap beat, e.g. 2.")]
    [SerializeField] private float ambienceBeatLength = 2f;
    [Tooltip("Seconds into the clip where the audible tick sits. Aligns heard tick with Elapsed beats.")]
    [SerializeField] private float ambiencePhaseOffset = 0f;
    [SerializeField] private bool trimAmbienceToBeatLength = true;
    private AudioClip runtimeAmbienceClip;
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
            ReleaseRuntimeAmbienceClip();
            runtimeAmbienceClip = trimAmbienceToBeatLength
                ? TrimClipToBeatLength(ambienceClip, ambienceBeatLength)
                : ambienceClip;

            ambienceSource.clip = runtimeAmbienceClip;
            ambienceSource.loop = true;
            ambienceSource.time = GetSyncedAmbienceTime(ambiencePhaseOffset, EffectiveAmbienceBeatLength);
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
        ReleaseRuntimeAmbienceClip();
    }

    float EffectiveAmbienceBeatLength
    {
        get
        {
            if (runtimeAmbienceClip != null) return runtimeAmbienceClip.length;
            return ambienceBeatLength > 0f ? ambienceBeatLength : ambienceClip != null ? ambienceClip.length : 0f;
        }
    }

    void ReleaseRuntimeAmbienceClip()
    {
        if (runtimeAmbienceClip != null && runtimeAmbienceClip != ambienceClip)
            Destroy(runtimeAmbienceClip);
        runtimeAmbienceClip = null;
    }

    public void SyncAmbience(float elapsed)
    {
        if (!ambienceStarted || ambiencePaused || ambienceSource == null || ambienceClip == null) return;

        float beatLength = EffectiveAmbienceBeatLength;
        // Phase offset: audible tick is late in the file; shift playhead so beat 0 hears that tick.
        float target = GetSyncedAmbienceTime(elapsed + ambiencePhaseOffset, beatLength);
        if (NeedsAmbienceResync(ambienceSource.time, target, AmbienceResyncThreshold, beatLength))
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
