using System;
using System.Collections.Generic;
using UnityEngine;

public enum RelicId
{
    ExtraDash = 0,
    DoubleTrapDamage = 1,
    ExtraItemSlot = 2
}

public class RelicManager : MonoBehaviour
{
    public static RelicManager Instance { get; private set; }

    readonly HashSet<RelicId> owned = new();

    public event Action OnChanged;

    public int MaxItemSlots => Has(RelicId.ExtraItemSlot) ? 3 : 2;
    public float TrapDamageMultiplier => Has(RelicId.DoubleTrapDamage) ? 2f : 1f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    public bool Collect(RelicId id)
    {
        if (!owned.Add(id)) return false;
        OnChanged?.Invoke();
        return true;
    }

    public bool Has(RelicId id) => owned.Contains(id);

    public void ClearRun()
    {
        if (owned.Count == 0) return;
        owned.Clear();
        OnChanged?.Invoke();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
