using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[System.Serializable]
public class Level
{
    // public int levelSceneIndex;
    public string levelName;
    public string tips;
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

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
            EnsureRunLoadoutManagers();
        }
    }

    void EnsureRunLoadoutManagers()
    {
        if (GetComponent<RelicManager>() == null)
            gameObject.AddComponent<RelicManager>();
        if (GetComponent<ItemInventory>() == null)
            gameObject.AddComponent<ItemInventory>();
    }

    public void ClearRunLoadout()
    {
        RelicManager.Instance?.ClearRun();
        ItemInventory.Instance?.ClearRun();
        sandCount = 0;
        UpdateSandCountText();
    }

    public void StartNewRun()
    {
        ClearRunLoadout();
    }

    [Header("Transitions")]
    [SerializeField] private Animator transitionAnim;

    [Header("Audio")]
    [SerializeField] private Slider[] musicSliders;
    [SerializeField] private Slider[] sfxSliders;


    [Header("Sand GUI")]
    [SerializeField] private TMP_Text sandCountText;
    [NonSerialized] public int sandCount = 0;

    [Header("Level Start")]
    [SerializeField] private float levelStartCountdownSeconds = 3f;

    // Universal random number generator for the game, seeded from the system clock.
    public System.Random random = new(Environment.TickCount);

    private void Start()
    {
        if (SceneManager.GetActiveScene().buildIndex == 0)
        {
            SceneManager.LoadSceneAsync(1);
            PlayTransitionSound(false);
        }
        sandCountText.text = sandCount.ToString();
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void PlayTransitionSound(bool enter)
    {
        SoundManager.Instance.Play(enter ? "transition_in" : "transition_out", 0.5f, true);
    }

    private void InitializeAllButtonSounds()
    {
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            b.onClick.AddListener(() => SoundManager.Instance.Play("ui_click", 0.6f, true));
        }
    }

    private void InitializeVolumeSliders()
    {
        foreach (Slider s in musicSliders)
        {
            s.onValueChanged.AddListener(SetMusicVolume);
        }
        foreach (Slider s in sfxSliders)
        {
            s.onValueChanged.AddListener(SetSFXVolume);
        }
    }

    public void EnterLevel(int levelIndex)
    {
        StartCoroutine(_EnterLevel(levelIndex));
    }

    // Temporary stub for BossPortal (Task 3 replaces with real boss transition).
    public void EnterBossScene()
    {
        Debug.Log("EnterBossScene stub");
    }

    private IEnumerator _EnterLevel(int levelIndex)
    {
        StartNewRun();
        transitionAnim.SetTrigger("Start");
        PlayTransitionSound(true);
        yield return new WaitForSeconds(0.5f); // allow half second transition time

        SceneManager.LoadScene(levelIndex + 2); // the offset is pretty important
        GUIManager.Instance.SetPage("Game GUI");

        transitionAnim.SetTrigger("End");
        PlayTransitionSound(false);

        // Let scene Start() finish (including level generation hitch) before audio/timer.
        yield return null;
        yield return StartCoroutine(LevelStartCountdown());
    }

    private IEnumerator LevelStartCountdown()
    {
        var timekeeper = FindFirstObjectByType<Timekeeper>();
        int seconds = Mathf.Max(0, Mathf.CeilToInt(levelStartCountdownSeconds));

        for (int n = seconds; n > 0; n--)
        {
            timekeeper?.SetDisplayText(n.ToString());
            yield return new WaitForSeconds(1f);
        }

        timekeeper?.SetDisplayText("GO");
        yield return new WaitForSeconds(0.35f);

        timekeeper?.Reset();
        timekeeper?.BeginRun();
        SoundManager.Instance.StartLevelAudio();
    }

    public void ReturnToMenu()
    {
        SoundManager.Instance.StopLevelAudio();
        SceneManager.LoadScene(1);
        GUIManager.Instance.SetPage("Main Menu");
    }

    public void SetMusicVolume(float value)
    {
        SoundManager.Instance.SetParameter("MusicVolume", value);
        foreach (Slider s in musicSliders)
        {
            s.value = value;
        }
    }

    public void SetSFXVolume(float value)
    {
        SoundManager.Instance.SetParameter("SFXVolume", value);
        foreach (Slider s in sfxSliders)
        {
            s.value = value;
        }
    }

    public void UpdateSandCountText()
    {
        if (sandCountText != null)
            sandCountText.text = sandCount.ToString();
    }

    public void AddSand(int amount)
    {
        sandCount += amount;
        UpdateSandCountText();
    }
}