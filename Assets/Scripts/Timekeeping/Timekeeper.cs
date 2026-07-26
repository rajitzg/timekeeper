using System;
using TMPro;
using UnityEngine;

public class Timekeeper : MonoBehaviour
{

    [SerializeField] private float initialTime = 100f;
    [SerializeField] private PlayerHandler player;

    [SerializeField] private TMP_Text timeText;

    public float Remaining { get; private set; }
    public float Elapsed { get; private set; }
    public bool IsRunning { get; private set; }
    public event Action TimedOut;

    float freezeTimer;
    bool wasFrozen;

    private void Awake()
    {
        Remaining = initialTime;
        Elapsed = 0f;
        IsRunning = false;
    }

    void OnEnable() => ItemEvents.TimeFreezeUsed += OnTimeFreezeUsed;
    void OnDisable() => ItemEvents.TimeFreezeUsed -= OnTimeFreezeUsed;

    /// <summary>Starts the run clock. Does not run automatically — call after level intro/countdown.</summary>
    public void BeginRun()
    {
        if (IsRunning) return;
        IsRunning = true;
        if (player != null)
            player.OnPlayerHit += DrainTime;
        RefreshTimeText();
    }

    public void Stop()
    {
        IsRunning = false;
        if (player != null)
            player.OnPlayerHit -= DrainTime;
        SoundManager.Instance?.PauseAmbience();
    }

    public void Reset()
    {
        Remaining = initialTime;
        Elapsed = 0f;
        RefreshTimeText();
    }

    public void SetDisplayText(string text)
    {
        if (timeText != null)
            timeText.text = text;
    }

    public void AddTime(float time)
    {
        Remaining += time;
        RefreshTimeText();
    }

    public void DrainTime(float time)
    {
        Remaining -= time;
        RefreshTimeText();
    }

    public void SetTime(float time)
    {
        Remaining = time;
        RefreshTimeText();
    }

    public void Freeze(float durationSeconds)
    {
        freezeTimer = Mathf.Max(freezeTimer, durationSeconds);
    }

    void OnTimeFreezeUsed(ItemUseAttempt attempt)
    {
        Freeze(3f);
        attempt.Success = true;
    }

    private void Update()
    {
        if (freezeTimer > 0f)
        {
            if (!wasFrozen)
            {
                SoundManager.Instance?.PauseAmbience();
                wasFrozen = true;
            }
            freezeTimer -= Time.deltaTime;
            if (freezeTimer > 0f)
                return;

            SoundManager.Instance?.UnPauseAmbience();
            wasFrozen = false;
        }

        if (IsRunning)
        {
            Remaining -= Time.deltaTime;
            Elapsed += Time.deltaTime;
            SoundManager.Instance?.SyncAmbience(Elapsed);
            if (Remaining <= 0f)
            {
                TimedOut?.Invoke();
                SoundManager.Instance?.Play("Gong", 1f, false);
                Stop();
            }
            RefreshTimeText();
        }
    }

    void RefreshTimeText()
    {
        if (timeText == null) return;
        // Ceil so the displayed second changes on whole Elapsed seconds
        // (Remaining = initial - Elapsed). "F0" rounds at .5 and looks half a beat off traps.
        int display = Mathf.Max(0, Mathf.CeilToInt(Remaining));
        timeText.text = display.ToString();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            AddTime(GameManager.Instance.sandCount);
            GameManager.Instance.sandCount = 0;
            GameManager.Instance.UpdateSandCountText();
        }
    }
}
