using System;
using UnityEngine;

public class ItemInventory : MonoBehaviour
{
    public static ItemInventory Instance { get; private set; }

    public const int AbsoluteMaxSlots = 3;

    readonly ItemId?[] slots = new ItemId?[AbsoluteMaxSlots];
    int selectedIndex;
    int capacity = 2;

    public event Action OnChanged;

    public int Capacity => capacity;
    public int SelectedIndex => selectedIndex;

    public int Count
    {
        get
        {
            int n = 0;
            for (int i = 0; i < capacity; i++)
                if (slots[i].HasValue) n++;
            return n;
        }
    }

    public ItemId? SelectedItem =>
        selectedIndex >= 0 && selectedIndex < capacity ? slots[selectedIndex] : null;

    public ItemId? GetSlot(int index) =>
        index >= 0 && index < capacity ? slots[index] : null;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    void Start()
    {
        if (RelicManager.Instance != null)
            RelicManager.Instance.OnChanged += SyncCapacityFromRelics;
        SyncCapacityFromRelics();
    }

    void OnDestroy()
    {
        if (RelicManager.Instance != null)
            RelicManager.Instance.OnChanged -= SyncCapacityFromRelics;

        if (Instance == this)
            Instance = null;
    }

    void SyncCapacityFromRelics()
    {
        capacity = RelicManager.Instance != null ? RelicManager.Instance.MaxItemSlots : 2;
        if (selectedIndex >= capacity)
            selectedIndex = FirstOccupiedIndex();
        OnChanged?.Invoke();
    }

    public bool TryAdd(ItemId id)
    {
        SyncCapacityFromRelics();
        for (int i = 0; i < capacity; i++)
        {
            if (slots[i].HasValue) continue;
            slots[i] = id;
            if (Count == 1) selectedIndex = i;
            OnChanged?.Invoke();
            return true;
        }
        return false;
    }

    public void CycleSelected()
    {
        if (Count == 0) return;
        int start = selectedIndex;
        for (int step = 1; step <= capacity; step++)
        {
            int i = (start + step) % capacity;
            if (!slots[i].HasValue) continue;
            selectedIndex = i;
            OnChanged?.Invoke();
            return;
        }
    }

    public bool TryUseSelected(Transform user)
    {
        if (!SelectedItem.HasValue) return false;
        ItemId id = SelectedItem.Value;
        var attempt = new ItemUseAttempt { User = user, Success = false };
        ItemEvents.Raise(id, attempt);
        if (!attempt.Success) return false;
        slots[selectedIndex] = null;
        selectedIndex = FirstOccupiedIndex();
        OnChanged?.Invoke();
        return true;
    }

    public void ClearRun()
    {
        for (int i = 0; i < AbsoluteMaxSlots; i++) slots[i] = null;
        selectedIndex = 0;
        OnChanged?.Invoke();
    }

    int FirstOccupiedIndex()
    {
        for (int i = 0; i < capacity; i++)
            if (slots[i].HasValue) return i;
        return 0;
    }
}
