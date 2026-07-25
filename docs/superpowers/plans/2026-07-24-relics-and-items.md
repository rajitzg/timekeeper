# Relics & Items Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship run-persistent unique relics (passive queries) and a limited item inventory (cycle + use) wired into player dash, traps, pickups, and run reset.

**Architecture:** Pure state types (`RelicRunState`, `ItemInventoryState`) hold run data and are unit-tested. Thin `DontDestroyOnLoad` MonoBehaviour singletons (`RelicManager`, `ItemInventory`) expose them. Systems query relics at use-time; `PlayerHandler` only cycles/uses items. Item behaviors depend on small interfaces (`IUnlockable`, `ITimeFreezeTarget`) so the loadout assembly stays free of circular refs.

**Tech Stack:** Unity 2D, C#, Input System, NUnit EditMode tests, existing singleton manager pattern (`GameManager`).

**Spec:** `docs/superpowers/specs/2026-07-24-relics-and-items-design.md`

## Global Constraints

- Relics: whole run, unique per `RelicId`, enum + code effects (no ScriptableObjects)
- Items: persist across levels, default 2 slots / 3 with `ExtraItemSlot`, cycle then use
- Consume items only on successful use
- Relic pickup destroys only when newly collected; item pickup destroys only when `TryAdd` succeeds
- No mid-run disk save; no random relic pools; no hotkey-per-slot in v1
- Match existing singleton `Awake` / `DontDestroyOnLoad` style from `GameManager`

---

## File structure

| Path | Responsibility |
|---|---|
| `Assets/Scripts/RunLoadout/CountDown.RunLoadout.asmdef` | Runtime assembly for relics/items (autoReferenced) |
| `Assets/Scripts/RunLoadout/RelicId.cs` | Relic enum |
| `Assets/Scripts/RunLoadout/RelicRunState.cs` | Pure relic ownership + helpers |
| `Assets/Scripts/RunLoadout/RelicManager.cs` | Singleton wrapper + `OnChanged` |
| `Assets/Scripts/RunLoadout/RelicPickup.cs` | World pickup |
| `Assets/Scripts/RunLoadout/ItemId.cs` | Item enum |
| `Assets/Scripts/RunLoadout/ItemInventoryState.cs` | Pure slots / cycle / add / consume |
| `Assets/Scripts/RunLoadout/ItemUseContext.cs` | Refs passed into `Use` |
| `Assets/Scripts/RunLoadout/ItemBehaviors.cs` | `TryUse(ItemId, context)` switch |
| `Assets/Scripts/RunLoadout/ItemInventory.cs` | Singleton wrapper |
| `Assets/Scripts/RunLoadout/ItemPickup.cs` | World pickup |
| `Assets/Scripts/RunLoadout/IUnlockable.cs` | Door unlock interface |
| `Assets/Scripts/RunLoadout/LockedDoor.cs` | Minimal locked door |
| `Assets/Scripts/RunLoadout/ITimeFreezeTarget.cs` | Time freeze interface |
| `Assets/Tests/EditMode/RunLoadout/CountDown.RunLoadout.Tests.asmdef` | EditMode tests for pure state |
| `Assets/Tests/EditMode/RunLoadout/RelicRunStateTests.cs` | Relic state tests |
| `Assets/Tests/EditMode/RunLoadout/ItemInventoryStateTests.cs` | Inventory state tests |
| Modify `Assets/Scripts/Trap/TrapBase.cs` | Apply trap damage multiplier |
| Modify `Assets/Scripts/Player/PlayerHandler.cs` | Dash charges + cycle/use input |
| Modify `Assets/Scripts/Timekeeping/Timekeeper.cs` | Implement `ITimeFreezeTarget` |
| Modify `Assets/Scripts/Managers/GameManager.cs` | `ClearRunLoadout()` / call on new run |
| Modify `Assets/GameObjects/Player/Player Controls.inputactions` | Add CycleItem + UseItem |

---

### Task 1: RelicRunState (pure logic + tests)

**Files:**
- Create: `Assets/Scripts/RunLoadout/CountDown.RunLoadout.asmdef`
- Create: `Assets/Scripts/RunLoadout/RelicId.cs`
- Create: `Assets/Scripts/RunLoadout/RelicRunState.cs`
- Create: `Assets/Tests/EditMode/RunLoadout/CountDown.RunLoadout.Tests.asmdef`
- Create: `Assets/Tests/EditMode/RunLoadout/RelicRunStateTests.cs`

**Interfaces:**
- Consumes: nothing
- Produces: `enum RelicId { ExtraDash, DoubleTrapDamage, ExtraItemSlot }`; `class RelicRunState` with `bool Collect(RelicId)`, `bool Has(RelicId)`, `void Clear()`, `int MaxItemSlots`, `float TrapDamageMultiplier`, and `event Action OnChanged`

- [ ] **Step 1: Create runtime asmdef**

`Assets/Scripts/RunLoadout/CountDown.RunLoadout.asmdef`:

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

- [ ] **Step 2: Create test asmdef**

`Assets/Tests/EditMode/RunLoadout/CountDown.RunLoadout.Tests.asmdef`:

```json
{
    "name": "CountDown.RunLoadout.Tests",
    "rootNamespace": "",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "CountDown.RunLoadout"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 3: Write failing tests**

`Assets/Tests/EditMode/RunLoadout/RelicRunStateTests.cs`:

```csharp
using NUnit.Framework;

public class RelicRunStateTests
{
    [Test]
    public void Collect_NewRelic_ReturnsTrueAndHasIt()
    {
        var state = new RelicRunState();
        Assert.IsTrue(state.Collect(RelicId.ExtraDash));
        Assert.IsTrue(state.Has(RelicId.ExtraDash));
    }

    [Test]
    public void Collect_Duplicate_ReturnsFalse()
    {
        var state = new RelicRunState();
        state.Collect(RelicId.ExtraDash);
        Assert.IsFalse(state.Collect(RelicId.ExtraDash));
    }

    [Test]
    public void MaxItemSlots_DefaultTwo_ExtraSlotThree()
    {
        var state = new RelicRunState();
        Assert.AreEqual(2, state.MaxItemSlots);
        state.Collect(RelicId.ExtraItemSlot);
        Assert.AreEqual(3, state.MaxItemSlots);
    }

    [Test]
    public void TrapDamageMultiplier_DefaultOne_DoubleWhenOwned()
    {
        var state = new RelicRunState();
        Assert.AreEqual(1f, state.TrapDamageMultiplier);
        state.Collect(RelicId.DoubleTrapDamage);
        Assert.AreEqual(2f, state.TrapDamageMultiplier);
    }

    [Test]
    public void Clear_RemovesAll()
    {
        var state = new RelicRunState();
        state.Collect(RelicId.ExtraDash);
        state.Clear();
        Assert.IsFalse(state.Has(RelicId.ExtraDash));
        Assert.AreEqual(2, state.MaxItemSlots);
    }
}
```

- [ ] **Step 4: Run tests — expect fail (types missing)**

In Unity: **Window → General → Test Runner → EditMode**, run `RelicRunStateTests`.  
Expected: compile errors or failures because `RelicRunState` / `RelicId` do not exist.

- [ ] **Step 5: Implement enum + state**

`RelicId.cs`:

```csharp
public enum RelicId
{
    ExtraDash = 0,
    DoubleTrapDamage = 1,
    ExtraItemSlot = 2
}
```

`RelicRunState.cs`:

```csharp
using System;
using System.Collections.Generic;

public class RelicRunState
{
    readonly HashSet<RelicId> owned = new();

    public event Action OnChanged;

    public bool Collect(RelicId id)
    {
        if (!owned.Add(id)) return false;
        OnChanged?.Invoke();
        return true;
    }

    public bool Has(RelicId id) => owned.Contains(id);

    public void Clear()
    {
        if (owned.Count == 0) return;
        owned.Clear();
        OnChanged?.Invoke();
    }

    public int MaxItemSlots => Has(RelicId.ExtraItemSlot) ? 3 : 2;

    public float TrapDamageMultiplier => Has(RelicId.DoubleTrapDamage) ? 2f : 1f;
}
```

- [ ] **Step 6: Re-run tests — expect pass**

- [ ] **Step 7: Commit**

```bash
git add Assets/Scripts/RunLoadout Assets/Tests/EditMode/RunLoadout
git commit -m "Add RelicRunState with EditMode tests."
```

---

### Task 2: RelicManager + RelicPickup

**Files:**
- Create: `Assets/Scripts/RunLoadout/RelicManager.cs`
- Create: `Assets/Scripts/RunLoadout/RelicPickup.cs`
- Modify: scene/prefab setup (manual) — add empty GameObject with `RelicManager` beside other managers if not spawned in code

**Interfaces:**
- Consumes: `RelicRunState`
- Produces: `RelicManager.Instance` with `Collect`, `Has`, `ClearRun`, `MaxItemSlots`, `TrapDamageMultiplier`, `OnChanged`; `RelicPickup` with `[SerializeField] RelicId relicId`

- [ ] **Step 1: Implement RelicManager**

```csharp
using System;
using UnityEngine;

public class RelicManager : MonoBehaviour
{
    public static RelicManager Instance { get; private set; }

    readonly RelicRunState state = new();

    public event Action OnChanged
    {
        add => state.OnChanged += value;
        remove => state.OnChanged -= value;
    }

    public int MaxItemSlots => state.MaxItemSlots;
    public float TrapDamageMultiplier => state.TrapDamageMultiplier;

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

    public bool Collect(RelicId id) => state.Collect(id);
    public bool Has(RelicId id) => state.Has(id);
    public void ClearRun() => state.Clear();
}
```

- [ ] **Step 2: Implement RelicPickup**

```csharp
using UnityEngine;

public class RelicPickup : MonoBehaviour
{
    [SerializeField] RelicId relicId;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (RelicManager.Instance == null) return;
        if (!RelicManager.Instance.Collect(relicId)) return;
        Destroy(gameObject);
    }
}
```

- [ ] **Step 3: Manual smoke check**

1. Add `RelicManager` to a DontDestroy bootstrap object (same place as `GameManager` / `EffectManager`).
2. Drop a `RelicPickup` with a trigger collider in a test scene.
3. Play: first touch collects; second identical pickup left in world if already owned.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/RunLoadout/RelicManager.cs Assets/Scripts/RunLoadout/RelicPickup.cs
git commit -m "Add RelicManager singleton and RelicPickup."
```

---

### Task 3: Wire TrapBase double damage

**Files:**
- Modify: `Assets/Scripts/Trap/TrapBase.cs` (`TryHit`)

**Interfaces:**
- Consumes: `RelicManager.TrapDamageMultiplier`
- Produces: traps deal `damage * multiplier` to Player and Enemy

- [ ] **Step 1: Update TryHit**

Replace damage application with:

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

- [ ] **Step 2: Manual verify**

Collect `DoubleTrapDamage`, stand in a trap: player time drain / enemy damage should double vs baseline.

- [ ] **Step 3: Commit**

```bash
git add Assets/Scripts/Trap/TrapBase.cs
git commit -m "Apply relic trap damage multiplier in TrapBase."
```

---

### Task 4: Extra dash charges in PlayerHandler

**Files:**
- Modify: `Assets/Scripts/Player/PlayerHandler.cs`

**Interfaces:**
- Consumes: `RelicManager.Has(RelicId.ExtraDash)`
- Produces: max dash charges = 1 or 2; spend on dash; restore all when cooldown finishes

- [ ] **Step 1: Replace single-cooldown gate with charges**

Add fields and helpers (keep existing dash speed/cooldown/animator flow):

```csharp
int dashCharges;
int MaxDashCharges =>
    RelicManager.Instance != null && RelicManager.Instance.Has(RelicId.ExtraDash) ? 2 : 1;

void RefillDashCharges() => dashCharges = MaxDashCharges;
```

In `Awake` or first `Update` before dashing: if charges uninitialized, call `RefillDashCharges()` (or set in `Start`).

Dash press condition becomes: `!isDashing && dashCharges > 0` (remove the old `dashCooldownTimer <= 0` gate for starting a dash).

At start of `Dash`: `dashCharges--;`

In `EndDash` (animation event, existing):

```csharp
void EndDash()
{
    isDashing = false;
    if (dashCharges <= 0)
        dashCooldownTimer = dashCooldown;
}
```

In `Update`, when cooldown hits 0 after ticking:

```csharp
if (dashCooldownTimer > 0f)
{
    dashCooldownTimer -= Time.deltaTime;
    if (dashCooldownTimer <= 0f)
        RefillDashCharges();
}
```

Ensure: with ExtraDash, player can dash twice before cooldown; after cooldown both charges return.

- [ ] **Step 2: Manual verify**

Without relic: one dash then wait. With `ExtraDash`: two dashes, then cooldown, then two again.

- [ ] **Step 3: Commit**

```bash
git add Assets/Scripts/Player/PlayerHandler.cs
git commit -m "Add relic-backed dash charges to PlayerHandler."
```

---

### Task 5: ItemInventoryState (pure logic + tests)

**Files:**
- Create: `Assets/Scripts/RunLoadout/ItemId.cs`
- Create: `Assets/Scripts/RunLoadout/ItemInventoryState.cs`
- Create: `Assets/Tests/EditMode/RunLoadout/ItemInventoryStateTests.cs`

**Interfaces:**
- Consumes: capacity `int` passed in (from `RelicRunState.MaxItemSlots`)
- Produces: `ItemInventoryState` with `TryAdd`, `CycleSelected`, `TryConsumeSelected`, slot accessors; `enum ItemId { Key, TimeFreeze }`

- [ ] **Step 1: Write failing tests**

```csharp
using NUnit.Framework;

public class ItemInventoryStateTests
{
    [Test]
    public void TryAdd_RespectsCapacity()
    {
        var inv = new ItemInventoryState(maxSlots: 3);
        Assert.IsTrue(inv.TryAdd(ItemId.Key));
        Assert.IsTrue(inv.TryAdd(ItemId.TimeFreeze));
        Assert.IsFalse(inv.TryAdd(ItemId.Key)); // capacity 2 effective
        Assert.AreEqual(2, inv.Count);
    }

    // Note: pass capacity via constructor or SetCapacity each call.
    // Use SetCapacity(2) before third add in the real API below.

    [Test]
    public void TryAdd_AllowsThirdSlotWhenCapacityThree()
    {
        var inv = new ItemInventoryState(3);
        inv.SetCapacity(2);
        inv.TryAdd(ItemId.Key);
        inv.TryAdd(ItemId.TimeFreeze);
        Assert.IsFalse(inv.TryAdd(ItemId.Key));
        inv.SetCapacity(3);
        Assert.IsTrue(inv.TryAdd(ItemId.Key));
    }

    [Test]
    public void CycleSelected_SkipsEmptyAndWraps()
    {
        var inv = new ItemInventoryState(3);
        inv.SetCapacity(3);
        inv.TryAdd(ItemId.Key);
        inv.TryAdd(ItemId.TimeFreeze);
        Assert.AreEqual(ItemId.Key, inv.SelectedItem);
        inv.CycleSelected();
        Assert.AreEqual(ItemId.TimeFreeze, inv.SelectedItem);
        inv.CycleSelected();
        Assert.AreEqual(ItemId.Key, inv.SelectedItem);
    }

    [Test]
    public void TryConsumeSelected_RemovesAndFixesSelection()
    {
        var inv = new ItemInventoryState(3);
        inv.SetCapacity(2);
        inv.TryAdd(ItemId.Key);
        inv.TryAdd(ItemId.TimeFreeze);
        inv.CycleSelected(); // TimeFreeze
        Assert.IsTrue(inv.TryConsumeSelected(out ItemId used));
        Assert.AreEqual(ItemId.TimeFreeze, used);
        Assert.AreEqual(1, inv.Count);
        Assert.AreEqual(ItemId.Key, inv.SelectedItem);
    }

    [Test]
    public void Cycle_Empty_NoOp()
    {
        var inv = new ItemInventoryState(3);
        inv.SetCapacity(2);
        inv.CycleSelected();
        Assert.IsFalse(inv.TryConsumeSelected(out _));
    }
}
```

Fix the first test to use `SetCapacity(2)` explicitly (do not rely on a wrong comment). Final first test body:

```csharp
var inv = new ItemInventoryState(3);
inv.SetCapacity(2);
Assert.IsTrue(inv.TryAdd(ItemId.Key));
Assert.IsTrue(inv.TryAdd(ItemId.TimeFreeze));
Assert.IsFalse(inv.TryAdd(ItemId.Key));
Assert.AreEqual(2, inv.Count);
```

- [ ] **Step 2: Run tests — expect fail**

- [ ] **Step 3: Implement**

`ItemId.cs`:

```csharp
public enum ItemId
{
    Key = 0,
    TimeFreeze = 1
}
```

`ItemInventoryState.cs`:

```csharp
using System;

public class ItemInventoryState
{
    public const int AbsoluteMaxSlots = 3;

    readonly ItemId?[] slots = new ItemId?[AbsoluteMaxSlots];
    int capacity = 2;
    int selectedIndex;

    public event Action OnChanged;

    public ItemInventoryState(int absoluteMax = AbsoluteMaxSlots)
    {
        // absoluteMax reserved for future; buffer always AbsoluteMaxSlots
    }

    public int Capacity => capacity;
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

    public int SelectedIndex => selectedIndex;

    public ItemId? SelectedItem =>
        selectedIndex >= 0 && selectedIndex < capacity ? slots[selectedIndex] : null;

    public ItemId? GetSlot(int index) =>
        index >= 0 && index < capacity ? slots[index] : null;

    public void SetCapacity(int newCapacity)
    {
        capacity = Math.Clamp(newCapacity, 1, AbsoluteMaxSlots);
        if (selectedIndex >= capacity) selectedIndex = FirstOccupiedIndex();
        OnChanged?.Invoke();
    }

    public void Clear()
    {
        for (int i = 0; i < AbsoluteMaxSlots; i++) slots[i] = null;
        selectedIndex = 0;
        OnChanged?.Invoke();
    }

    public bool TryAdd(ItemId id)
    {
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
            if (slots[i].HasValue)
            {
                selectedIndex = i;
                OnChanged?.Invoke();
                return;
            }
        }
    }

    public bool TryConsumeSelected(out ItemId id)
    {
        id = default;
        if (!SelectedItem.HasValue) return false;
        id = SelectedItem.Value;
        slots[selectedIndex] = null;
        selectedIndex = FirstOccupiedIndex();
        OnChanged?.Invoke();
        return true;
    }

    int FirstOccupiedIndex()
    {
        for (int i = 0; i < capacity; i++)
            if (slots[i].HasValue) return i;
        return 0;
    }
}
```

- [ ] **Step 4: Re-run tests — expect pass**

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/RunLoadout/ItemId.cs Assets/Scripts/RunLoadout/ItemInventoryState.cs Assets/Tests/EditMode/RunLoadout/ItemInventoryStateTests.cs
git commit -m "Add ItemInventoryState with EditMode tests."
```

---

### Task 6: Item behaviors, doors, time freeze

**Files:**
- Create: `Assets/Scripts/RunLoadout/IUnlockable.cs`
- Create: `Assets/Scripts/RunLoadout/LockedDoor.cs`
- Create: `Assets/Scripts/RunLoadout/ITimeFreezeTarget.cs`
- Create: `Assets/Scripts/RunLoadout/ItemUseContext.cs`
- Create: `Assets/Scripts/RunLoadout/ItemBehaviors.cs`
- Modify: `Assets/Scripts/Timekeeping/Timekeeper.cs` — implement `ITimeFreezeTarget`

**Interfaces:**
- Consumes: physics overlap for doors; `ITimeFreezeTarget.Freeze(float)`
- Produces: `ItemBehaviors.TryUse(ItemId, ItemUseContext) -> bool` (true = success, caller consumes)

- [ ] **Step 1: Interfaces + context**

```csharp
public interface IUnlockable
{
    bool IsLocked { get; }
    void Unlock();
}

public interface ITimeFreezeTarget
{
    void Freeze(float durationSeconds);
}

public sealed class ItemUseContext
{
    public Transform User;
    public ITimeFreezeTarget TimeFreezeTarget;
    public float KeySearchRadius = 1.5f;
}
```

- [ ] **Step 2: LockedDoor**

```csharp
using UnityEngine;

public class LockedDoor : MonoBehaviour, IUnlockable
{
    [SerializeField] Collider2D doorCollider;
    [SerializeField] GameObject visualRoot;

    public bool IsLocked { get; private set; } = true;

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

- [ ] **Step 3: ItemBehaviors**

```csharp
using UnityEngine;

public static class ItemBehaviors
{
    public static bool TryUse(ItemId id, ItemUseContext ctx)
    {
        switch (id)
        {
            case ItemId.Key: return TryUseKey(ctx);
            case ItemId.TimeFreeze: return TryUseTimeFreeze(ctx);
            default: return false;
        }
    }

    static bool TryUseKey(ItemUseContext ctx)
    {
        if (ctx.User == null) return false;
        Collider2D[] hits = Physics2D.OverlapCircleAll(ctx.User.position, ctx.KeySearchRadius);
        IUnlockable best = null;
        float bestDist = float.MaxValue;
        foreach (Collider2D hit in hits)
        {
            var unlockable = hit.GetComponentInParent<IUnlockable>();
            if (unlockable == null || !unlockable.IsLocked) continue;
            float d = Vector2.Distance(ctx.User.position, hit.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = unlockable;
            }
        }
        if (best == null) return false;
        best.Unlock();
        return true;
    }

    static bool TryUseTimeFreeze(ItemUseContext ctx)
    {
        if (ctx.TimeFreezeTarget == null) return false;
        ctx.TimeFreezeTarget.Freeze(3f);
        return true;
    }
}
```

- [ ] **Step 4: Timekeeper.Freeze**

Add to `Timekeeper` (implements `ITimeFreezeTarget`):

```csharp
public class Timekeeper : MonoBehaviour, ITimeFreezeTarget
{
    // existing fields...
    float freezeTimer;

    public void Freeze(float durationSeconds)
    {
        freezeTimer = Mathf.Max(freezeTimer, durationSeconds);
    }

    void Update()
    {
        if (freezeTimer > 0f)
        {
            freezeTimer -= Time.deltaTime;
            // still update UI text if desired; do not advance Remaining/Elapsed
            return;
        }

        if (IsRunning)
        {
            Remaining -= Time.deltaTime;
            Elapsed += Time.deltaTime;
            if (Remaining <= 0f)
                TimedOut?.Invoke();
            timeText.text = Remaining.ToString("F0");
        }
    }
}
```

Keep existing `Start`/`Stop`/`DrainTime` behavior. During freeze, traps that key off `Elapsed` also pause (intentional for v1).

- [ ] **Step 5: Manual smoke**

Place `LockedDoor` near player, give Key via temporary inventory call or pickup (next task), Use succeeds only in range. TimeFreeze stops countdown for 3s.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/RunLoadout/IUnlockable.cs Assets/Scripts/RunLoadout/LockedDoor.cs Assets/Scripts/RunLoadout/ITimeFreezeTarget.cs Assets/Scripts/RunLoadout/ItemUseContext.cs Assets/Scripts/RunLoadout/ItemBehaviors.cs Assets/Scripts/Timekeeping/Timekeeper.cs
git commit -m "Add item use behaviors, LockedDoor, and Timekeeper freeze."
```

---

### Task 7: ItemInventory singleton + ItemPickup

**Files:**
- Create: `Assets/Scripts/RunLoadout/ItemInventory.cs`
- Create: `Assets/Scripts/RunLoadout/ItemPickup.cs`

**Interfaces:**
- Consumes: `RelicManager.MaxItemSlots`, `ItemBehaviors.TryUse`
- Produces: `ItemInventory.Instance` with `TryAdd`, `CycleSelected`, `TryUseSelected`, `ClearRun`, `OnChanged`

- [ ] **Step 1: Implement ItemInventory**

```csharp
using System;
using UnityEngine;

public class ItemInventory : MonoBehaviour
{
    public static ItemInventory Instance { get; private set; }

    readonly ItemInventoryState state = new();

    public event Action OnChanged
    {
        add => state.OnChanged += value;
        remove => state.OnChanged -= value;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        DontDestroyOnLoad(gameObject);
        Instance = this;
        SyncCapacityFromRelics();
    }

    void OnEnable()
    {
        if (RelicManager.Instance != null)
            RelicManager.Instance.OnChanged += SyncCapacityFromRelics;
    }

    void OnDisable()
    {
        if (RelicManager.Instance != null)
            RelicManager.Instance.OnChanged -= SyncCapacityFromRelics;
    }

    void SyncCapacityFromRelics()
    {
        int cap = RelicManager.Instance != null ? RelicManager.Instance.MaxItemSlots : 2;
        state.SetCapacity(cap);
    }

    public bool TryAdd(ItemId id)
    {
        SyncCapacityFromRelics();
        return state.TryAdd(id);
    }

    public void CycleSelected() => state.CycleSelected();

    public bool TryUseSelected(ItemUseContext ctx)
    {
        if (!state.SelectedItem.HasValue) return false;
        ItemId id = state.SelectedItem.Value;
        if (!ItemBehaviors.TryUse(id, ctx)) return false;
        return state.TryConsumeSelected(out _);
    }

    public void ClearRun() => state.Clear();

    public ItemInventoryState State => state; // for UI later
}
```

Subscribe to relics safely: also call `SyncCapacityFromRelics` at start of `TryAdd` (already) and after `RelicManager` exists. In `RelicManager.Collect`, inventory listens via `OnChanged`.

If `ItemInventory` awakens before `RelicManager`, `OnEnable` may miss subscribe — add in `Start`:

```csharp
void Start()
{
    if (RelicManager.Instance != null)
        RelicManager.Instance.OnChanged += SyncCapacityFromRelics;
    SyncCapacityFromRelics();
}
```

And unsubscribe in `OnDestroy` instead of only `OnDisable` if using `Start` subscription (avoid double-subscribe). Prefer single subscription in `Start` + unsubscribe `OnDestroy`.

- [ ] **Step 2: ItemPickup**

```csharp
using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    [SerializeField] ItemId itemId;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (ItemInventory.Instance == null) return;
        if (!ItemInventory.Instance.TryAdd(itemId)) return;
        Destroy(gameObject);
    }
}
```

- [ ] **Step 3: Bootstrap**

Add `ItemInventory` component next to `RelicManager` on the persistent managers object.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/RunLoadout/ItemInventory.cs Assets/Scripts/RunLoadout/ItemPickup.cs
git commit -m "Add ItemInventory singleton and ItemPickup."
```

---

### Task 8: Player input — CycleItem + UseItem

**Files:**
- Modify: `Assets/GameObjects/Player/Player Controls.inputactions` (add actions under Player map)
- Regenerate: `Assets/Scripts/Player/Player Controls.cs` (Unity Input System generate)
- Modify: `Assets/Scripts/Player/PlayerHandler.cs`

**Interfaces:**
- Consumes: `ItemInventory.CycleSelected`, `TryUseSelected`
- Produces: player can cycle and use selected item in play mode

- [ ] **Step 1: Add input actions**

In `Player Controls.inputactions` Player map, add:

- `CycleItem` — Button — binding e.g. keyboard `Q` (and gamepad if desired)
- `UseItem` — Button — binding e.g. keyboard `E`

Then click **Generate C# Class** on the asset (or enable auto-generate) so `PlayerControls.Player.CycleItem` / `UseItem` exist.

- [ ] **Step 2: Wire PlayerHandler Update**

```csharp
if (playerControls.Player.CycleItem.WasPressedThisFrame())
    ItemInventory.Instance?.CycleSelected();

if (playerControls.Player.UseItem.WasPressedThisFrame())
{
    var ctx = new ItemUseContext
    {
        User = transform,
        TimeFreezeTarget = FindFirstObjectByType<Timekeeper>()
    };
    ItemInventory.Instance?.TryUseSelected(ctx);
}
```

Cache `Timekeeper` in `Awake`/`Start` if you prefer not to find each use.

- [ ] **Step 3: Manual verify**

Pick up two items, `Q` cycles, `E` uses; Key fails away from door; TimeFreeze works; ExtraItemSlot allows third pickup.

- [ ] **Step 4: Commit**

```bash
git add "Assets/GameObjects/Player/Player Controls.inputactions" "Assets/Scripts/Player/Player Controls.cs" Assets/Scripts/Player/PlayerHandler.cs
git commit -m "Wire cycle/use item input through PlayerHandler."
```

---

### Task 9: Run clear in GameManager

**Files:**
- Modify: `Assets/Scripts/Managers/GameManager.cs`

**Interfaces:**
- Consumes: `RelicManager.ClearRun`, `ItemInventory.ClearRun`
- Produces: `ClearRunLoadout()` called when entering a fresh run

- [ ] **Step 1: Add clear helper**

```csharp
public void ClearRunLoadout()
{
    RelicManager.Instance?.ClearRun();
    ItemInventory.Instance?.ClearRun();
    sandCount = 0;
    UpdateSandCountText();
}
```

- [ ] **Step 2: Call it from the existing “enter level / start run” path**

Inside `_EnterLevel` (after load or before), call `ClearRunLoadout()` when starting a **new** run. If `_EnterLevel` is also used for mid-run floor transitions later, only clear when intentionally starting fresh — for v1, call at the beginning of `_EnterLevel` if that method means “new run” in this project. If floors will share one run, add a separate `StartNewRun()` used by main menu / retry instead, and do **not** clear on every scene load.

**v1 decision (explicit):** Add `StartNewRun()` that calls `ClearRunLoadout()`, and invoke it from main-menu play / retry. Do **not** clear inside generic scene loads.

```csharp
public void StartNewRun()
{
    ClearRunLoadout();
}
```

Wire the existing play button / enter-level entry that begins a run to call `StartNewRun()` once before loading.

- [ ] **Step 3: Manual verify**

Collect relic + item → `StartNewRun()` → both empty; scene change without `StartNewRun` keeps them.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/Managers/GameManager.cs
git commit -m "Clear relics and items when starting a new run."
```

---

### Task 10: Special-room placement (authored)

**Files:**
- Prefabs / special room scenes under your existing room prefab folders (paths vary by project assets)

**Interfaces:**
- Consumes: `RelicPickup`, `ItemPickup`
- Produces: at least one special room prefab containing a relic and/or item pickup for playtest

- [ ] **Step 1:** Pick a `RoomType.Special` room prefab used by level gen.

- [ ] **Step 2:** Add child GameObjects with trigger `Collider2D`, `RelicPickup` / `ItemPickup`, and a simple sprite.

- [ ] **Step 3:** Play a generated level, enter special room, confirm pickup + effect.

- [ ] **Step 4: Commit prefab/scene changes**

```bash
git add <special-room-prefab-paths>
git commit -m "Place relic and item pickups in special room prefabs."
```

---

## Spec coverage checklist

| Spec requirement | Task |
|---|---|
| Relic enum + unique collect + ClearRun | 1–2, 9 |
| Query helpers MaxItemSlots / TrapDamageMultiplier | 1–3 |
| RelicPickup destroy only on new collect | 2 |
| Item slots 2/3, cycle occupied, use selected | 5, 7–8 |
| Consume only on successful use | 6–7 |
| ItemPickup stays if full | 7 |
| Extra dash via PlayerHandler | 4 |
| Double trap damage everyone | 3 |
| Key + TimeFreeze behaviors | 6 |
| Persist across levels (DDOL managers) | 2, 7 |
| Clear on new run only | 9 |
| Special room authored pickups | 10 |
| No SO catalogs / no random pools / no hotkeys | honored (out of scope) |

## Self-review notes

- Types aligned: `RelicRunState` / `ItemInventoryState` → manager wrappers → `ItemBehaviors.TryUse` → consume.
- `ITimeFreezeTarget` / `IUnlockable` avoid RunLoadout ↔ Assembly-CSharp cycles.
- Tests live under nested `EditMode/RunLoadout` asmdef so they do not join LevelGeneration tests.
- Time freeze pauses `Elapsed` (traps pause too) — acceptable v1; document if design changes later.
