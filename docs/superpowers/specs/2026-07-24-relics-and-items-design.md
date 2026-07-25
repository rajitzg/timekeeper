# Relics & Items System Design

**Date:** 2026-07-24  
**Status:** Draft for review

## Goal

Add run-persistent **relics** (passive, unique) and **items** (active, limited inventory slots, used via button). Relics can also expand item capacity. Wire into existing player, trap, and pickup patterns without ScriptableObject effect definitions.

## Constraints & decisions

| Topic | Decision |
|---|---|
| Relic lifetime | Whole run (until death / new run) |
| Relic ownership | Multiple allowed; each `RelicId` unique (no duplicates) |
| Relic definitions | Enum IDs + code-owned effects (not ScriptableObjects) |
| Item lifetime | Persist across levels within a run |
| Item slots | Default 2; relic can raise to 3 |
| Item selection | Cycle selected slot, then one Use action |
| Item definitions | Enum IDs + code-owned `Use` behavior |
| Persistence | In-memory via `DontDestroyOnLoad` managers; no mid-run disk save in v1 |

## Architecture

Two run-scoped singletons (same lifetime pattern as `GameManager`):

```
Pickup(Sand|Relic|Item) ──► GameManager / RelicManager / ItemInventory

PlayerHandler ──cycle/use──► ItemInventory ──raise──► ItemEvents
LockedDoor / Timekeeper ──subscribe──► ItemEvents (set Success)
PlayerHandler / TrapBase ──query──► RelicManager
ItemInventory ──query──► RelicManager (MaxItemSlots)
```

### Why this split

- **Relics** are passive: systems query at use-time (`Has` / multipliers). Survives scene loads without re-applying mutations to every trap/player instance.
- **Items** are active: inventory owns the buffer; `PlayerHandler` is only the input front door (cycle + use).
- Keeping inventory out of `PlayerHandler` avoids mixing movement/combat with capacity, persistence, and consume rules. Capacity already depends on a relic.

## RelicManager

Owns relic state directly (no separate state class). Same singleton / `DontDestroyOnLoad` pattern as `GameManager`.

**API (conceptual):**

- `bool Collect(RelicId id)` — adds if not owned; returns whether newly collected; raises `OnChanged`
- `bool Has(RelicId id)`
- `void ClearRun()`
- Helpers:
  - `int MaxItemSlots => Has(ExtraItemSlot) ? 3 : 2`
  - `float TrapDamageMultiplier => Has(DoubleTrapDamage) ? 2f : 1f`

**Initial `RelicId` values (examples):**

- `ExtraDash` — player gains an extra dash charge
- `DoubleTrapDamage` — traps deal double damage to everyone
- `ExtraItemSlot` — item capacity 2 → 3

**Pickup:** handled by the shared `Pickup` component (`PickupKind.Relic`) — see Pickups below.

## ItemInventory

Owns the slot buffer directly (no separate state class). Same singleton / `DontDestroyOnLoad` pattern as `GameManager`.

**State:**

- Slot buffer with max physical size 3; **effective capacity** = `RelicManager.MaxItemSlots`
- `SelectedIndex` indexes into the buffer; Cycle moves to the next **occupied** slot (wrap). If inventory is empty, Cycle is a no-op and Use fails.

**API (conceptual):**

- `bool TryAdd(ItemId id)` — false if at effective capacity; raises `OnChanged`
- `void CycleSelected()` — advances selection among occupied slots
- `bool TryUseSelected(Transform user)` — raises `ItemEvents` for the selected id; consumes only if a subscriber sets `attempt.Success`
- `void ClearRun()`
- Read accessors for UI (slots, selected index)

**When ExtraItemSlot is collected mid-run:** capacity becomes 3 immediately; existing items stay; new third slot is empty and usable for `TryAdd`.

**When would capacity shrink?** Not in v1 (relics are not removed mid-run except `ClearRun`).

## Item use model

**Static events** (`ItemEvents`) — inventory does not contain per-item gameplay logic. On use it builds an `ItemUseAttempt` (`User`, `Success`) and raises the matching event (`KeyUsed`, `TimeFreezeUsed`). Local systems subscribe and handle their own reaction:

- `LockedDoor` (LevelGen, implements `IUnlockable`) — on `KeyUsed`, unlock if in range and set `Success`
- `Timekeeper` — on `TimeFreezeUsed`, call its own `Freeze(duration)` and set `Success` (no freeze interface; this effect is unique to Timekeeper)

**Consume policy:**

- `attempt.Success == true` → consume (remove from selected slot, fix selection)
- No subscriber succeeded (e.g. Key with no door in range) → keep item

**Initial `ItemId` examples:**

- `Key` — handled by nearby `LockedDoor` subscribers
- `TimeFreeze` — handled by `Timekeeper` (pauses countdown / `Elapsed` advance for a duration)

## System integration

### PlayerHandler

- Dash: charge count = `1 + (Has(ExtraDash) ? 1 : 0)`; spend a charge on dash; restore charges when cooldown completes (simple v1)
- Input: Cycle Item → `ItemInventory.CycleSelected()`; Use Item → `TryUseSelected(transform)`
- Does **not** store the item buffer

### TrapBase

- In `TryHit`, final damage = `damage * RelicManager.Instance.TrapDamageMultiplier`
- Applies equally to Player and Enemy tags (“everyone”)

### Pickups & rooms

One generic `Pickup` MonoBehaviour (replaces `SandPickup` / separate relic-item pickups):

- `PickupKind`: `Sand` | `Relic` | `Item`
- Serialized payload fields: `sandAmount`, `relicId`, `itemId` (only the active kind is used)
- On player trigger: route to `GameManager.AddSand` / `RelicManager.Collect` / `ItemInventory.TryAdd`
- Destroy only when collect succeeds (sand always succeeds if `GameManager` exists; relic only if newly owned; item only if inventory has room)
- Lives in Assembly-CSharp (`Assets/Scripts/Pickups/`) so it can call `GameManager`
- Special rooms: author `Pickup` on `RoomType.Special` prefabs. Random unused-relic rolls are out of scope for v1

### Run lifecycle

- Both managers: singleton + `DontDestroyOnLoad`
- Call `ClearRun()` on both when a run ends / a new run starts (same place sand / run state resets — likely `GameManager`)
- Level/scene transitions do **not** clear relics or items

### UI

- `OnChanged` events on both managers for later GUI
- Not required to ship gameplay wiring

## Out of scope (v1)

- ScriptableObject relic/item catalogs
- Mid-run save/load to disk
- Relic choice UI / random pool in special rooms
- Hotkey-per-slot item use
- Removing or swapping relics mid-run
- Full door prefab/system beyond what Key `Use` needs to target

## File sketch (implementation later)

- `Assets/Scripts/RunLoadout/` — `RelicManager.cs` (includes `RelicId`), `ItemEvents.cs` (includes `ItemId`), `ItemInventory.cs` (+ asmdef so LevelGen can reference events)
- `Assets/Scripts/Pickups/Pickup.cs` — includes `PickupKind`; sand / relic / item (delete `SandPickup`)
- `Assets/Scripts/LevelGen/IUnlockable.cs`, `LockedDoor.cs`
- Touches: `PlayerHandler.cs`, `TrapBase.cs`, `Timekeeper.cs`, `GameManager.cs`, sand prefabs / `EnemyHandler` drop prefab, input actions for Cycle/Use
- Prefabs: `Pickup` on special rooms + migrated sand drops

## Success criteria

- Collecting a relic once persists across level loads for the run and never duplicates
- Extra dash and double trap damage work via queries, not one-shot mutations of every trap
- Inventory holds up to 2 items, 3 with ExtraItemSlot; cycle + use works; failed uses don’t consume
- New run clears relics and items
