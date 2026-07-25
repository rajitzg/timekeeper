# Sound Manager — Level Audio & Named SFX Design

**Date:** 2026-07-25  
**Status:** Approved for implementation

## Goal

Play **music** and a **looping clock-tick ambience** when entering a level, keep the tick **phase-locked to `Timekeeper.Elapsed`** (so traps stay musically aligned), and play one-shot SFX by **name** instead of array index.

## Constraints & decisions

| Topic | Decision |
|---|---|
| Layering | Separate `AudioSource`s: music, ambience (tick), SFX pool |
| When level audio starts | On level enter (`GameManager._EnterLevel`) |
| When level audio stops | When leaving the level / returning to menu |
| Tick sync | Looping bed + resync `ambienceSource.time` from `Timekeeper.Elapsed` |
| Time freeze | Pause ambience only; music keeps playing |
| Named SFX | Serializable `{ name, clip }` list on `SoundManager` → runtime dictionary |
| Authority clock | `Timekeeper` remains authority for traps and tick phase |
| Out of scope | Crossfades, per-level playlists, spatial SFX, AudioMixer bus redesign, DSP-driven gameplay |

## Unity audio mental model (for implementers / first-time setup)

1. **`AudioClip`** — the asset (file). Does not play by itself.
2. **`AudioSource`** — a “speaker.” One source plays one clip at a time. Overlapping loops need separate sources.
3. **`AudioMixer`** — volume buses. Existing Music / SFX parameters stay; ambience routes with music (or a dedicated Ambience group if already present).

## Architecture

```
GameManager._EnterLevel
  → SoundManager.StartLevelAudio()     // music + looping tick
Timekeeper (running, not frozen)
  → SoundManager.SyncAmbience(Elapsed)
Timekeeper (enter / leave freeze)
  → PauseAmbience() / UnPauseAmbience()
Leave level / return to menu
  → SoundManager.StopLevelAudio()

Call sites
  → SoundManager.Play("ui_click", volume, randPan)
```

Expand the existing `SoundManager` singleton (`DontDestroyOnLoad`). Do not split into multiple audio manager types for v1.

## SoundManager

### Inspector

- Mixer (existing)
- Named SFX list: `List<NamedClip>` where `NamedClip` has `string name`, `AudioClip clip`
- SFX `AudioSource[]` pool (existing round-robin)
- Music `AudioClip[]` + `musicSource` (existing)
- Ambience: single `AudioClip ambienceClip` + `AudioSource ambienceSource` (loop enabled)

### API

| Method | Behavior |
|---|---|
| `Play(string name, float volume, bool randPan = false)` | Resolve clip by name; play on next SFX source; `Debug.LogWarning` if unknown |
| `StartLevelAudio()` | Start music (actually call `Play()` — current code sets clip/timer but never plays); start ambience loop at time `0` |
| `StopLevelAudio()` | Stop music + ambience |
| `SyncAmbience(float elapsed)` | If ambience playing and not paused, when `\|source.time - (elapsed % length)\|` exceeds ~0.02s, set `source.time = elapsed % length` |
| `PauseAmbience()` / `UnPauseAmbience()` | Freeze support |

Index-based `Play(int, …)` may be removed once call sites migrate, or kept briefly as obsolete — prefer migration in the same change.

### Music

Keep random track selection behavior, but ensure the chosen clip is assigned **and** `musicSource.Play()` is called. Gap timer between tracks may remain.

## GameManager integration

- After loading the level in `_EnterLevel`, call `SoundManager.Instance.StartLevelAudio()`.
- Provide a clear path to `StopLevelAudio()` when returning to menu (add `ReturnToMenu` / hook existing UI navigation if no path exists yet).
- Migrate existing magic indices:
  - `8` → `"ui_click"`
  - `9` → `"transition_in"`
  - `10` → `"transition_out"`

Inspector must assign those names to the corresponding clips on the SoundManager object.

## Timekeeper integration

- While `IsRunning` and not in freeze: call `SyncAmbience(Elapsed)` each `Update`.
- When freeze begins: `PauseAmbience()`.
- When freeze ends: `UnPauseAmbience()` (next sync uses current `Elapsed`).
- Do not pause or stop music on freeze.

## Clip authoring notes

- Clock loop should be **seamless** and length should match one logical beat (or a clean multiple). Import/loop without a click at the seam.
- Existing tick asset: `Assets/Audio/Sound Effects/dragon-studio-slow-cinematic-clock-ticking-357979.mp3` (trim/loop in Editor as needed).
- Music clips live under `Assets/Audio/Music/` (assign on SoundManager).

## Edge cases

- Missing SFX name → warn, no throw.
- Null/empty music or ambience → skip that layer.
- `Sync` / `Pause` while ambience not started → no-op.
- Resync only above threshold to avoid crackle from writing `time` every frame.

## Testing

**Automated (preferred):** pure helpers for  
- `elapsed % clipLength` sync target  
- name→clip dictionary lookup / miss behavior  

**Manual:**

1. Enter level → music + tick both audible.
2. Observe trap cycles vs tick for ~30s → stay aligned.
3. Time freeze → tick pauses, music continues, traps pause.
4. UI click / transitions → named SFX fire.
5. Return to menu → level audio stops.

## Non-goals

- Driving trap timing from the audio DSP clock.
- Replacing trap `(Elapsed + offset) % period` math with a shared beat API (they already share `Elapsed`).
- Full mixer UI redesign.
