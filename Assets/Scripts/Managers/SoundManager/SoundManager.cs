using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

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
        }
    }

    [Header("Mixer")]
    [SerializeField] private AudioMixer mixer;

    [Header("SFX")]
    [SerializeField] private AudioClip[] sfx;
    [SerializeField] private AudioSource[] sfxSources;
    private int currentSource = 0;

    [Header("Music")]
    [SerializeField] private AudioClip[] music;
    [SerializeField] private AudioSource musicSource;
    private int currentMusic = -1;
    private float timer = 0f;

    public void Play(int index, float volume, bool randPan = false)
    {
        sfxSources[currentSource].clip = sfx[index];
        sfxSources[currentSource].volume = volume;
        sfxSources[currentSource].Play();
        if (randPan)
        {
            sfxSources[currentSource].panStereo = Random.Range(-0.3f, 0.3f);
        }
        currentSource = (currentSource + 1) % (sfxSources.Length);
    }

    public void SetParameter(string parameterName, float value)
    {
        mixer.SetFloat(parameterName, Mathf.Log10(value) * 20);
    }

    private void Update()
    {
        if (music.Length <= 0)
        {
            return;
        }

        timer -= Time.deltaTime;
        if (timer <= 0)
        {
            int randMusic = Random.Range(0, music.Length);
            if (randMusic == currentMusic)
            {
                randMusic = (randMusic + 1) % music.Length;
            }
            currentMusic = randMusic;
            musicSource.clip = music[currentMusic];
            timer = music[currentMusic].length + 10f;
        }
    }
}
