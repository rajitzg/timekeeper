# Relics & Items Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship run-persistent unique relics (passive queries) and a limited item inventory (cycle + use) wired into player dash, traps, pickups, and run reset.

**Architecture:** `RelicManager` and `ItemInventory` are `DontDestroyOnLoad` singletons that own their state directly. Systems query relics at use-time. Using an item raises static `ItemEvents` attempts; local systems (doors, `Timekeeper`) subscribe and set `Success` if they handled it — inventory consumes only when `Success` is true. All world pickups (sand, relic, item) share one `Pickup` component.

**Tech Stack:** Unity 2D, C#, Input System, existing singleton manager pattern (`GameManager`).

**Spec:** `docs/superpowers/specs/2026-07-24-relics-and-items-design.md`

## Global Constraints

- Relics: whole run, unique per `RelicId`, enum + code effects (no ScriptableObjects)
- Items: persist across levels, default 2 slots / 3 with `ExtraItemSlot`, cycle then use
- Consume items only when an item-use event reports `Success`
- Generic `Pickup`: destroy on successful collect only (sand always succeeds; relic only if newly owned; item only if inventory accepts)
- No mid-run disk save; no random relic pools; no hotkey-per-slot in v1
- Match existing singleton `Awake` / `DontDestroyOnLoad` style from `GameManager`
- No separate `*State` classes — logic lives on the managers
- No `ITimeFreezeTarget` — `Timekeeper` subscribes to the freeze item event and calls its own `Freeze`
- `IUnlockable` + `LockedDoor` live under LevelGen
- Keep enums in the same file as their primary logic (`RelicId` with `RelicManager`, `ItemId` with `ItemEvents`, `PickupKind` with `Pickup`) — no standalone enum files

---

## File structure

| Path | Responsibility |
|---|---|
| `Assets/Scripts/RunLoadout/CountDown.RunLoadout.asmdef` | Relics/items/events (`autoReferenced: true`) |
| `Assets/Scripts/RunLoadout/RelicManager.cs` | `RelicId` enum + singleton (ownership, helpers, `OnChanged`) |
| `Assets/Scripts/RunLoadout/ItemEvents.cs` | `ItemId` enum + static use-attempt events + `ItemUseAttempt` |
| `Assets/Scripts/RunLoadout/ItemInventory.cs` | Singleton: slots, cycle, use → events → consume |
| `Assets/Scripts/Pickups/Pickup.cs` | `PickupKind` enum + generic world pickup |
| Delete: `Assets/Scripts/Timekeeping/SandPickup.cs` | Replaced by `Pickup` |
| `Assets/Scripts/LevelGen/IUnlockable.cs` | Unlock interface |
| `Assets/Scripts/LevelGen/LockedDoor.cs` | Subscribes to key use; unlocks if in range |
| Modify `Assets/Scripts/LevelGen/CountDown.LevelGeneration.asmdef` | Reference `CountDown.RunLoadout` |
| Modify `Assets/Scripts/Trap/TrapBase.cs` | Trap damage multiplier |
| Modify `Assets/Scripts/Player/PlayerHandler.cs` | Dash charges + cycle/use |
| Modify `Assets/Scripts/Timekeeping/Timekeeper.cs` | Freeze + subscribe |
| Modify `Assets/Scripts/Managers/GameManager.cs` | `StartNewRun` / clear loadout |
| Modify `Assets/Scripts/Enemy/EnemyHandler.cs` | Sand drop prefab uses `Pickup` |
| Modify `Assets/GameObjects/Player/Player Controls.inputactions` | CycleItem + UseItem |
| Prefabs using `SandPickup` | Swap component to `Pickup` (kind = Sand) |

**Why `Pickup` is not in RunLoadout:** it must call `GameManager.AddSand` (Assembly-CSharp). RunLoadout stays for managers/events so LevelGen can reference `ItemEvents`.

---

### Task 1: RelicManager (`RelicId` in same file)

**Files:**
- Create: `Assets/Scripts/RunLoadout/CountDown.RunLoadout.asmdef`
- Create: `Assets/Scripts/RunLoadout/RelicManager.cs`

- [ ] **Step 1: Create asmdef**

```json
{
    "name": "CountDown.RunLoadout",
    "rootNamespace": "",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: Implement RelicManager.cs** (enum in the same file)

```csharp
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
            Destroy(gameObject);
            return;
        }

        DontDestroyOnLoad(gameObject);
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
}
```

- [ ] **Step 3: Bootstrap** — add `RelicManager` on the persistent managers object.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/RunLoadout
git commit -m "Add RelicManager singleton."
```

---

### Task 2: Wire TrapBase double damage

**Files:**
- Modify: `Assets/Scripts/Trap/TrapBase.cs`

- [ ] **Step 1:**

```csharp
void TryHit(Collider2D other)
{
    if (!hitThisCycle.Add(other)) return;
    float finalDamage = damage;
    if (RelicManager.Instance != null)
        finalDamage *= RelicManager.Instance.TrapDamageMultiplier;

    if (other.CompareTag("Player"))
        other.GetComponent<PlayerHandler>().TakeDamage(finalDamage);
    else if (other.CompareTag("Enemy"))
        other.GetComponent<EnemyHandler>().TakeDamage(finalDamage);
}
```

- [ ] **Step 2: Manual verify** with `DoubleTrapDamage`.

- [ ] **Step 3: Commit**

```bash
git add Assets/Scripts/Trap/TrapBase.cs
git commit -m "Apply relic trap damage multiplier in TrapBase."
```

---

### Task 3: Extra dash charges in PlayerHandler

**Files:**
- Modify: `Assets/Scripts/Player/PlayerHandler.cs`

- [ ] **Step 1: Charge-based dash**

```csharp
int dashCharges;

int MaxDashCharges =>
    RelicManager.Instance != null && RelicManager.Instance.Has(RelicId.ExtraDash) ? 2 : 1;

void RefillDashCharges() => dashCharges = MaxDashCharges;
```

- `Start`: `RefillDashCharges()`
- Dash when `!isDashing && dashCharges > 0`
- `Dash`: `dashCharges--`
- `EndDash`: if `dashCharges <= 0`, start cooldown
- When cooldown finishes: `RefillDashCharges()`

- [ ] **Step 2: Manual verify**

- [ ] **Step 3: Commit**

```bash
git add Assets/Scripts/Player/PlayerHandler.cs
git commit -m "Add relic-backed dash charges to PlayerHandler."
```

---

### Task 4: ItemEvents + ItemInventory

**Files:**
- Create: `Assets/Scripts/RunLoadout/ItemEvents.cs` (`ItemId` + events in this file)
- Create: `Assets/Scripts/RunLoadout/ItemInventory.cs`

- [ ] **Step 1: ItemEvents.cs** (`ItemId` in the same file — shared by inventory, events, and `Pickup`)

```csharp
using System;
using UnityEngine;

public enum ItemId
{
    Key = 0,
    TimeFreeze = 1
}

public sealed class ItemUseAttempt
{
    public Transform User;
    public bool Success;
}

public static class ItemEvents
{
    public static event Action<ItemUseAttempt> KeyUsed;
    public static event Action<ItemUseAttempt> TimeFreezeUsed;

    public static void Raise(ItemId id, ItemUseAttempt attempt)
    {
        switch (id)
        {
            case ItemId.Key:
                KeyUsed?.Invoke(attempt);
                break;
            case ItemId.TimeFreeze:
                TimeFreezeUsed?.Invoke(attempt);
                break;
        }
    }
}
```

- [ ] **Step 2: ItemInventory**

```csharp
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

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        DontDestroyOnLoad(gameObject);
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
```

- [ ] **Step 3: Bootstrap** — add `ItemInventory` beside `RelicManager`.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/RunLoadout
git commit -m "Add ItemInventory and ItemEvents."
```

---

### Task 5: LevelGen unlockables + Timekeeper freeze

**Files:**
- Create: `Assets/Scripts/LevelGen/IUnlockable.cs`
- Create: `Assets/Scripts/LevelGen/LockedDoor.cs`
- Modify: `Assets/Scripts/LevelGen/CountDown.LevelGeneration.asmdef`
- Modify: `Assets/Scripts/Timekeeping/Timekeeper.cs`

- [ ] **Step 1: LevelGen asmdef**

```json
"references": [
    "Unity.Cinemachine",
    "CountDown.RunLoadout"
]
```

- [ ] **Step 2: IUnlockable + LockedDoor**

```csharp
public interface IUnlockable
{
    bool IsLocked { get; }
    void Unlock();
}
```

```csharp
using UnityEngine;

public class LockedDoor : MonoBehaviour, IUnlockable
{
    [SerializeField] float useRadius = 1.5f;
    [SerializeField] Collider2D doorCollider;
    [SerializeField] GameObject visualRoot;

    public bool IsLocked { get; private set; } = true;

    void OnEnable() => ItemEvents.KeyUsed += OnKeyUsed;
    void OnDisable() => ItemEvents.KeyUsed -= OnKeyUsed;

    void OnKeyUsed(ItemUseAttempt attempt)
    {
        if (attempt.Success || !IsLocked || attempt.User == null) return;
        if (Vector2.Distance(attempt.User.position, transform.position) > useRadius) return;
        Unlock();
        attempt.Success = true;
    }

    public void Unlock()
    {
        if (!IsLocked) return;
        IsLocked = false;
        if (doorCollider != null) doorCollider.enabled = false;
        if (visualRoot != null) visualRoot.SetActive(false);
        else gameObject.SetActive(false);
    }
}
```

- [ ] **Step 3: Timekeeper Freeze + subscribe**

```csharp
float freezeTimer;

void OnEnable() => ItemEvents.TimeFreezeUsed += OnTimeFreezeUsed;
void OnDisable() => ItemEvents.TimeFreezeUsed -= OnTimeFreezeUsed;

void OnTimeFreezeUsed(ItemUseAttempt attempt)
{
    Freeze(3f);
    attempt.Success = true;
}

public void Freeze(float durationSeconds)
{
    freezeTimer = Mathf.Max(freezeTimer, durationSeconds);
}
```

In `Update`, if `freezeTimer > 0`, tick it down and return without advancing `Remaining`/`Elapsed`. Preserve existing `Start`/`Stop`/`OnPlayerHit` logic.

- [ ] **Step 4: Manual verify** Key in/out of range; TimeFreeze pauses countdown.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/LevelGen/IUnlockable.cs Assets/Scripts/LevelGen/LockedDoor.cs Assets/Scripts/LevelGen/CountDown.LevelGeneration.asmdef Assets/Scripts/Timekeeping/Timekeeper.cs
git commit -m "Handle key and time-freeze via ItemEvents subscribers."
```

---

### Task 6: Generic Pickup (replace SandPickup)

**Files:**
- Create: `Assets/Scripts/Pickups/Pickup.cs`
- Delete: `Assets/Scripts/Timekeeping/SandPickup.cs` (+ `.meta`)
- Modify: sand drop prefab(s) — remove `SandPickup`, add `Pickup` with `kind = Sand`, same `sandAmount`
- Modify: `Assets/Scripts/Enemy/EnemyHandler.cs` only if it referenced the `SandPickup` type (prefab reference can stay; component type on prefab changes)

**Interfaces:**
- Consumes: `GameManager.AddSand`, `RelicManager.Collect`, `ItemInventory.TryAdd`
- Produces: one authored component for all pickup kinds

- [ ] **Step 1: Implement Pickup.cs** (`PickupKind` in the same file)

```csharp
using UnityEngine;

public enum PickupKind
{
    Sand = 0,
    Relic = 1,
    Item = 2
}

public class Pickup : MonoBehaviour
{
    [SerializeField] PickupKind kind;
    [SerializeField] int sandAmount = 1;
    [SerializeField] RelicId relicId;
    [SerializeField] ItemId itemId;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        bool collected = kind switch
        {
            PickupKind.Sand => TryCollectSand(),
            PickupKind.Relic => RelicManager.Instance != null && RelicManager.Instance.Collect(relicId),
            PickupKind.Item => ItemInventory.Instance != null && ItemInventory.Instance.TryAdd(itemId),
            _ => false
        };

        if (collected)
            Destroy(gameObject);
    }

    bool TryCollectSand()
    {
        if (GameManager.Instance == null) return false;
        GameManager.Instance.AddSand(sandAmount);
        return true;
    }
}
```

Optional Inspector nicety (not required): use `[SerializeField]` only; unused fields for other kinds are harmless. Can add a custom editor later.

- [ ] **Step 2: Migrate sand prefabs**

For each prefab that had `SandPickup`:
1. Note `amount`
2. Remove `SandPickup`
3. Add `Pickup`, set `kind = Sand`, `sandAmount =` previous amount
4. Keep trigger collider / visuals

- [ ] **Step 3: Delete `SandPickup.cs`**

- [ ] **Step 4: Playtest** — enemy sand drops still collect; relic/item pickups work with destroy-on-success rules.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Pickups/Pickup.cs
git add Assets/Scripts/Timekeeping/SandPickup.cs # deletion
git add <sand-prefab-paths>
git commit -m "Replace SandPickup with generic Pickup for sand, relics, and items."
```

---

### Task 7: Player input — CycleItem + UseItem

**Files:**
- Modify: `Assets/GameObjects/Player/Player Controls.inputactions`
- Regenerate: `Assets/Scripts/Player/Player Controls.cs`
- Modify: `Assets/Scripts/Player/PlayerHandler.cs`

- [ ] **Step 1:** Add `CycleItem` (e.g. `Q`) and `UseItem` (e.g. `E`); regenerate C# wrapper.

- [ ] **Step 2:**

```csharp
if (playerControls.Player.CycleItem.WasPressedThisFrame())
    ItemInventory.Instance?.CycleSelected();

if (playerControls.Player.UseItem.WasPressedThisFrame())
    ItemInventory.Instance?.TryUseSelected(transform);
```

- [ ] **Step 3: Manual verify**

- [ ] **Step 4: Commit**

```bash
git add "Assets/GameObjects/Player/Player Controls.inputactions" "Assets/Scripts/Player/Player Controls.cs" Assets/Scripts/Player/PlayerHandler.cs
git commit -m "Wire cycle/use item input through PlayerHandler."
```

---

### Task 8: Run clear in GameManager

**Files:**
- Modify: `Assets/Scripts/Managers/GameManager.cs`

- [ ] **Step 1:**

```csharp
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
```

Call `StartNewRun()` from main-menu play / retry only — not on every scene load.

- [ ] **Step 2: Manual verify**

- [ ] **Step 3: Commit**

```bash
git add Assets/Scripts/Managers/GameManager.cs
git commit -m "Clear relics and items when starting a new run."
```

---

### Task 9: Special-room placement (authored)

- [ ] **Step 1:** On a `RoomType.Special` prefab, add trigger objects with `Pickup` (`Relic` / `Item` kinds).
- [ ] **Step 2:** Optionally place a `LockedDoor` for Key testing.
- [ ] **Step 3:** Playtest.
- [ ] **Step 4: Commit prefabs**

```bash
git add <prefab-paths>
git commit -m "Place generic pickups and locked doors for playtest."
```

---

## Spec coverage checklist

| Spec requirement | Task |
|---|---|
| Unique run relics + ClearRun | 1, 8 |
| MaxItemSlots / TrapDamageMultiplier | 1–2, 4 |
| Generic pickup destroy-on-success | 6 |
| Item slots 2/3, cycle, use | 4, 7 |
| Consume only on successful use | 4–5 |
| Extra dash | 3 |
| Double trap damage | 2 |
| Key + TimeFreeze via subscribers | 5 |
| Sand via same Pickup | 6 |
| Persist across levels | 1, 4, 8 |
| Clear on new run only | 8 |
| Special room authored pickups | 9 |
