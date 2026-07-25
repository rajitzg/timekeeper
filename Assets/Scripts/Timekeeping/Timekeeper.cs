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

    private void Awake()
    {
        Remaining = initialTime;
        Elapsed = 0f;
        IsRunning = false;
    }

    void OnEnable() => ItemEvents.TimeFreezeUsed += OnTimeFreezeUsed;
    void OnDisable() => ItemEvents.TimeFreezeUsed -= OnTimeFreezeUsed;

    public void Start()
    {
        IsRunning = true;
        player.OnPlayerHit += DrainTime;
    }

    public void Stop()
    {
        IsRunning = false;
        player.OnPlayerHit -= DrainTime;
    }

    public void Reset()
    {
        Remaining = initialTime;
        Elapsed = 0f;
    }

    public void AddTime(float time)
    {
        Remaining += time;
    }

    public void DrainTime(float time)
    {
        Remaining -= time;
    }

    public void SetTime(float time)
    {
        Remaining = time;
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
            freezeTimer -= Time.deltaTime;
            return;
        }

        if (IsRunning)
        {
            Remaining -= Time.deltaTime;
            Elapsed += Time.deltaTime;
            if (Remaining <= 0f)
            {
                TimedOut?.Invoke();
            }
            timeText.text = Remaining.ToString("F0");
        }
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
