# Ending Sequence Design

**Date:** 2026-07-25  
**Status:** Approved for implementation

## Goal

Complete a run by finding a **BossKey** in a Special room, unlocking a portal in an End room, fighting a **final boss** in a dedicated scene (loadout preserved), and showing a **Win** GUI that returns to the Main Menu.

## Constraints & decisions

| Topic | Decision |
|---|---|
| Key placement | BossKey in a separate **Special** room |
| End room | Locked portal only (no key inside) |
| Key type | New `ItemId.BossKey` (regular `Key` still opens `LockedDoor`) |
| Boss time | Fresh scene-local `Timekeeper`; sand still banks the same way |
| Boss start | Short intro delay → activate boss + start Timekeeper (no 3-2-1 countdown UI) |
| Boss AI | New `BossBehavior` SO + `BossController` FSM on `EnemyHandler` |
| Animations | Real Animator triggers + anim events; placeholder clips for v1 |
| Win exit | Win page → Main Menu; clear run loadout |
| Boss timeout | Existing Timekeeper timeout behavior (gong / stop); lose screen later, reusable |
| Room wiring | **Owner (human):** Special/End prefabs, quotas, room pools, arena layout |
| Code systems | **Owner (implementation):** items, portal, scene load, boss, win UI hooks |

## Out of scope

- Lose / game-over GUI (planned later; timeout can hook into it)
- Authoring final boss art (placeholders only)
- Wiring Special/End rooms into Dungeon / LevelGenTest pools and quotas
- Multi-phase boss HP bars, cutscenes, dialogue

## Player flow

```
Dungeon run
  → Find Special room → pick up BossKey
  → Find End room → use BossKey near BossPortal
  → Preserve-loadout load → BossArena scene
  → Intro delay → boss active + Timekeeper.BeginRun
  → Defeat boss → Win GUI
  → Main Menu (clear loadout, stop level audio)
```

## Architecture

```
Menu / new run
  → GameManager.StartNewRun()
      → ClearRunLoadout()
      → EnterLevel(dungeon)   // or default starting level

ItemInventory (BossKey use)
  → ItemEvents.BossKeyUsed
  → BossPortal (IUnlockable, radius check)
      → GameManager.EnterBossScene()
          → EnterLevel(boss) shared load path
          → boss-specific start (no countdown; BossArenaStarter owns fight start)

BossArena scene
  → BossArenaStarter (intro delay)
      → activate boss
      → Timekeeper.Reset + BeginRun
      → SoundManager.StartLevelAudio()

Boss (EnemyHandler + BossBehavior + BossController)
  → range pick: Smash / Dash / Shoot
  → Animator triggers + anim events for damage / projectile spawn
  → Die → Timekeeper.Stop → GUIManager.SetPage("Win")

Win page Main Menu button
  → ReturnToMenu (clears loadout)
```

Persist across the portal transition (DDOL on `GameManager`): `RelicManager`, `ItemInventory`, `sandCount`.  
Do **not** persist: dungeon layout, dungeon `Timekeeper`, player GameObject (respawn in boss scene).

## Dungeon: BossKey & portal

### BossKey

- Add `ItemId.BossKey`.
- Extend `ItemEvents` with `BossKeyUsed` and handle it in `Raise`.
- Pickup: reuse `Pickup` with `itemId = BossKey` (prefab or variant for Special room).
- HUD: add icon entry in `ItemInventoryHUD` item icon list.

### BossPortal

- New `MonoBehaviour` implementing `IUnlockable`, patterned on `LockedDoor`.
- Subscribe to `ItemEvents.BossKeyUsed` (not `KeyUsed`).
- Radius check (~1.5f); on success set `attempt.Success = true`, `Unlock()`.
- `Unlock()`: mark unlocked, optional visual change / unlock SFX, then call `GameManager.EnterBossScene()`.

### Room content (human-owned)

- Special room: place BossKey pickup; `roomType = Special`.
- End room: place `BossPortal`; `roomType = End`; prefer `maxDoors = 1`, high `minGraphDepth`, occurrence `[1,1]`.
- Scene quotas/pools: wire when ready; systems must work once prefabs exist.

## Scene transition

### Problem

Today `EnterLevel` owns both **run-start side effects** (`StartNewRun` / clear loadout) and **level entry** (transition, load scene, GUI, countdown). That couples “go to a level” with “wipe the run,” so the boss portal cannot reuse it.

### Solution — invert responsibilities

| API | Responsibility |
|---|---|
| `StartNewRun()` | Run-start only: `ClearRunLoadout()`, then enter the **correct starting level** (e.g. call `EnterLevel` for the dungeon). Menu “Play” hooks this. |
| `EnterLevel(...)` | Level entry only: transition anim/SFX, load scene (prefer **scene name** over brittle `levelIndex + 2`), set `"Game GUI"`. Does **not** clear loadout. Optional/post-load start policy can differ by caller (dungeon countdown vs boss intro). |
| `EnterBossScene()` | Thin boss-specific entry: resolve boss scene, call into the shared `EnterLevel` load path, and **skip** `LevelStartCountdown` so `BossArenaStarter` owns fight start + `StartLevelAudio`. |

So: portal → `EnterBossScene` → shared enter-level load **without** going through `StartNewRun`. Starting a run from the menu → `StartNewRun` → `EnterLevel(dungeon)`.

Build settings: append boss scene after Dungeon. Prefer scene-name loads so dungeon and boss do not depend on index math.

## Boss arena

### Scene contents (minimal for systems)

- Player spawn + `Player` prefab instance.
- Scene-local `Timekeeper` with its own `initialTime` (tunable in inspector).
- Boss prefab at spawn point (inactive or gated until intro ends).
- `BossArenaStarter` component orchestrating intro → fight start.
- Arena collision bounds (human can flesh out art).

### BossArenaStarter

- Serialized `introDelaySeconds` (default ~1.5–2s).
- After delay: enable/activate boss, `Timekeeper.Reset()` + `BeginRun()`, then `SoundManager.StartLevelAudio()`.
- No countdown number UI.

### Sand

- Existing Timekeeper deposit trigger behavior unchanged; `GameManager.sandCount` still applies when the player banks.

## Boss combat

### Components

| Piece | Role |
|---|---|
| `EnemyHandler` | HP, movement host, facing, projectile fire helpers, death |
| `BossBehavior` (`EnemyBehavior` SO) | Tunables: ranges, cooldowns, smash/dash/projectile stats; `Move` / shoot policy during non-attack chase |
| `BossController` | FSM: Chase → choose attack by distance → Windup/Attack → Recovery → Chase |
| Animator | Triggers `Smash`, `Dash`, `Shoot` (and idle/move as needed) |

Disable or avoid default continuous melee latch for the boss while smash is the close-range attack (boss should not permanently latch like regular melee).

### Range → move

| Band | Condition | Move |
|---|---|---|
| Close | `distance <= closeRange` | **Smash** — circle AoE around boss; damage applied on anim event |
| Mid | `closeRange < distance <= midRange` | **Dash** — windup, then dash toward player; contact damage while dashing |
| Long | `distance > midRange` | **Shoot** — fire configured projectile toward player (anim event or aligned with existing `EnemyHandler` shoot path) |

One attack at a time; respect per-move and/or global recovery cooldowns. Tunables live on the SO / controller for designer iteration.

### Animations (v1)

- Placeholder clips (scale / tint / flash) driven by triggers.
- Smash damage and projectile spawn prefer **animation events** calling methods on the boss controller/handler.
- Swapping final art = replace clips; keep trigger and event names stable.

### Death

On boss `Die` / destroy:

1. `Timekeeper.Stop()` and `SoundManager.StopLevelAudio()`.
2. Disable player input so the Win screen is clean.
3. `GUIManager.SetPage("Win")`.

Hook via existing death path (`OnEnemyDestroyed` or extend `EnemyHandler.Die` for a boss flag / event) — prefer a small explicit `event Action Died` or boss-specific callback so Win logic does not sit inside generic enemy death forever.

## Win GUI

- Add a `GUIManager` page named `"Win"` (same Page pattern as Main Menu / Game GUI).
- Content: win copy + Main Menu button.
- Button calls `ReturnToMenu()`.

**Decision:** Extend `ReturnToMenu` to call `ClearRunLoadout()` before loading the menu scene, so any exit to Main Menu ends the run (Win button and existing menu exit share one path).

## Error handling & edge cases

| Case | Behavior |
|---|---|
| BossKey used far from portal | No consume (`Success` stays false) |
| Portal already unlocked | Ignore further BossKey uses |
| Boss scene missing from build | Log error; do not soft-lock without feedback |
| Player dies / times out in boss | Existing timeout only for v1; lose UI later |
| Multiple BossKeys | Only one needed; extras unused until another portal exists |

## Testing (lightweight)

- Edit/play mode: BossKey raises event; portal unlocks only in radius and consumes item.
- `EnterBossScene` preserves inventory/relics/sand; does not call `StartNewRun`.
- Boss picks smash / dash / shoot by distance (unit or playmode smoke).
- Boss death → Win page; Main Menu clears loadout.

## File touch list (expected)

| Area | Likely files |
|---|---|
| Items | `ItemEvents.cs`, `ItemInventory` / HUD icons, BossKey pickup prefab |
| Portal | New `BossPortal.cs` |
| Managers | `GameManager.cs`, `GUIManager` pages (scene/prefab), Win UI |
| Boss | `BossBehavior.cs`, `BossController.cs`, boss prefab, animator + placeholder clips |
| Arena | New `BossArena` scene, `BossArenaStarter.cs` |
| Spec/plan | This doc; implementation plan under `docs/superpowers/plans/` |

Human-owned (not required for code completeness): Special/End hall prefabs, Dungeon quota wiring.
