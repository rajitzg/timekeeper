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
RelicPickup ──► RelicManager (HashSet<RelicId>, query helpers)
ItemPickup  ──► ItemInventory (slot buffer, selected index, TryUse)

PlayerHandler ──cycle/use──► ItemInventory
PlayerHandler ──query──► RelicManager (dash charges)
TrapBase     ──query──► RelicManager (damage multiplier)
ItemInventory ──query──► RelicManager (MaxItemSlots)
```

### Why this split

- **Relics** are passive: systems query at use-time (`Has` / multipliers). Survives scene loads without re-applying mutations to every trap/player instance.
- **Items** are active: inventory owns the buffer; `PlayerHandler` is only the input front door (cycle + use).
- Keeping inventory out of `PlayerHandler` avoids mixing movement/combat with capacity, persistence, and consume rules. Capacity already depends on a relic.

## RelicManager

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

**Pickup:** `RelicPickup` (mirror `SandPickup`) calls `Collect`. Destroy the pickup only when `Collect` returns true (newly owned). If already owned, leave it in the world (v1; feedback can come later).

## ItemInventory

**State:**

- Slot buffer with max physical size 3; **effective capacity** = `RelicManager.MaxItemSlots`
- `SelectedIndex` indexes into the buffer; Cycle moves to the next **occupied** slot (wrap). If inventory is empty, Cycle is a no-op and Use fails.

**API (conceptual):**

- `bool TryAdd(ItemId id)` — false if at effective capacity; raises `OnChanged`
- `void CycleSelected()` — advances selection among occupied slots
- `bool TryUseSelected(ItemUseContext ctx)` — resolves behavior, calls `Use`; consumes on **successful** use per item rules
- `void ClearRun()`
- Read accessors for UI (slots, selected index)

**When ExtraItemSlot is collected mid-run:** capacity becomes 3 immediately; existing items stay; new third slot is empty and usable for `TryAdd`.

**When would capacity shrink?** Not in v1 (relics are not removed mid-run except `ClearRun`).

## Item use model

**`ItemUseContext`** carries refs the behavior needs, e.g.:

- `PlayerHandler` / player transform
- `Timekeeper` (for time freeze)
- Optional interaction target resolution (overlap / nearest locked door) done inside the behavior

**Behavior registry:** `switch (ItemId)` or small map to methods / `IItemBehavior`. Not ScriptableObjects.

**Consume policy:**

- Successful use → consume (remove from selected slot, fix selection)
- Failed use (e.g. Key with no nearby door) → keep item

**Initial `ItemId` examples:**

- `Key` — unlock nearby locked door on Use; fail if none
- `TimeFreeze` — pause/slow time via `Timekeeper` (or equivalent); succeeds and consumes

Exact freeze semantics (pause `Timekeeper.IsRunning`, scale, duration) can be decided at implementation; inventory wiring stays the same.

## System integration

### PlayerHandler

- Dash: charge count = `1 + (Has(ExtraDash) ? 1 : 0)`; spend a charge on dash; restore charges when cooldown completes (simple v1)
- Input: Cycle Item → `ItemInventory.CycleSelected()`; Use Item → build context → `TryUseSelected`
- Does **not** store the item buffer

### TrapBase

- In `TryHit`, final damage = `damage * RelicManager.Instance.TrapDamageMultiplier`
- Applies equally to Player and Enemy tags (“everyone”)

### Pickups & rooms

- `RelicPickup` / `ItemPickup` on player trigger
- Item pickup: only destroy if `TryAdd` succeeds; otherwise remain in world
- Special rooms: place pickups in `RoomType.Special` prefabs (authored). Random unused-relic rolls are out of scope for v1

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

- `Assets/Scripts/Relics/RelicId.cs`, `RelicManager.cs`, `RelicPickup.cs`
- `Assets/Scripts/Items/ItemId.cs`, `ItemInventory.cs`, `ItemPickup.cs`, `ItemUseContext.cs`, item behaviors
- Touches: `PlayerHandler.cs`, `TrapBase.cs`, `GameManager.cs` (clear run), input actions for Cycle/Use
- Prefabs: relic/item pickups in special room prefabs as needed

## Success criteria

- Collecting a relic once persists across level loads for the run and never duplicates
- Extra dash and double trap damage work via queries, not one-shot mutations of every trap
- Inventory holds up to 2 items, 3 with ExtraItemSlot; cycle + use works; failed uses don’t consume
- New run clears relics and items
