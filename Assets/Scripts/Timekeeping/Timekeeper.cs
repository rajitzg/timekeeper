using UnityEngine;
using System;

public class Timekeeper : MonoBehaviour
{

    [SerializeField] private float initialTime = 100f;

    public float Remaining { get; private set; }
    public float Elapsed { get; private set; }
    public bool IsRunning { get; private set; }
    public event Action TimedOut;

    private float scalar = 1f;

    private void Awake()
    {
        Remaining = initialTime;
        Elapsed = 0f;
        IsRunning = false;
    }

    public void Start()
    {
        IsRunning = true;
    }

    public void Stop()
    {
        IsRunning = false;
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

    public void DrainTime(float scalar)
    {
        this.scalar = scalar;
    }

    public void SetTime(float time)
    {
        Remaining = time;
    }

    private void Update()
    {
        if (IsRunning)
        {
            Remaining -= Time.deltaTime * scalar;
            Elapsed += Time.deltaTime;
            if (Remaining <= 0f)
            {
                TimedOut?.Invoke();
            }
        }
    }
}