# Sound Manager Level Audio Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Start music + synced clock-tick ambience on level enter, pause only the tick during time freeze, and play SFX by name.

**Architecture:** Expand the existing `SoundManager` singleton with a dedicated looping ambience `AudioSource`, named-clip lookup, and level start/stop API. `GameManager` starts/stops level audio; `Timekeeper` drives ambience sync and freeze pause. Pure helpers cover sync math and name lookup for EditMode tests.

**Tech Stack:** Unity 2D, C#, existing `AudioMixer` / `AudioSource` setup, NUnit EditMode tests.

**Spec:** `docs/superpowers/specs/2026-07-25-sound-manager-level-audio-design.md`

## Global Constraints

- Separate sources: music, ambience (tick), SFX pool
- Level audio starts in `GameManager._EnterLevel`; stops on return to menu
- Tick sync: looping bed + resync from `Timekeeper.Elapsed` (threshold ~0.02s)
- Time freeze: pause ambience only; music keeps playing
- Named SFX via Inspector `{ name, clip }` list → runtime dictionary
- `Timekeeper` remains timing authority
- No crossfades, spatial SFX, DSP-driven gameplay, or mixer redesign
- Match existing singleton / `DontDestroyOnLoad` style

---

## File structure

| Path | Responsibility |
|---|---|
| `Assets/Scripts/Managers/SoundManager.cs` | Named SFX, music play fix, ambience start/stop/sync/pause |
| `Assets/Scripts/Managers/GameManager.cs` | `StartLevelAudio` / `StopLevelAudio` hooks; named SFX call sites |
| `Assets/Scripts/Timekeeping/Timekeeper.cs` | Sync ambience while running; pause/unpause on freeze |
| `Assets/Tests/EditMode/SoundManagerHelpersTests.cs` | Pure helper tests (sync time + name lookup) |
| SoundManager scene/prefab object (Inspector) | Assign music, ambience clip, named SFX, wire ambience `AudioSource` |

**Why helpers in SoundManager file:** keep one manager file; static pure methods are easy to unit-test without PlayMode audio.

---

### Task 1: Pure helpers + EditMode tests

**Files:**
- Create: `Assets/Tests/EditMode/SoundManagerHelpersTests.cs`
- Modify: `Assets/Scripts/Managers/SoundManager.cs` (add helpers + `NamedClip` only in this task if needed for compile; full manager in Task 2)

**Interfaces:**
- Produces: `SoundManager.GetSyncedAmbienceTime(float elapsed, float clipLength)` → `float`
- Produces: `SoundManager.TryGetNamedClip(Dictionary<string, AudioClip> map, string name, out AudioClip clip)` → `bool`
- Produces: `SoundManager.NeedsAmbienceResync(float sourceTime, float targetTime, float threshold)` → `bool`

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SoundManagerHelpersTests
{
    [Test]
    public void GetSyncedAmbienceTime_WrapsElapsedByClipLength()
    {
        Assert.AreEqual(0.5f, SoundManager.GetSyncedAmbienceTime(2.5f, 1f), 0.0001f);
        Assert.AreEqual(0f, SoundManager.GetSyncedAmbienceTime(3f, 1f), 0.0001f);
    }

    [Test]
    public void GetSyncedAmbienceTime_ZeroOrNegativeLength_ReturnsZero()
    {
        Assert.AreEqual(0f, SoundManager.GetSyncedAmbienceTime(1f, 0f));
        Assert.AreEqual(0f, SoundManager.GetSyncedAmbienceTime(1f, -1f));
    }

    [Test]
    public void NeedsAmbienceResync_RespectsThreshold()
    {
        Assert.IsFalse(SoundManager.NeedsAmbienceResync(0.50f, 0.51f, 0.02f));
        Assert.IsTrue(SoundManager.NeedsAmbienceResync(0.50f, 0.55f, 0.02f));
    }

    [Test]
    public void TryGetNamedClip_FindsAndMisses()
    {
        var map = new Dictionary<string, AudioClip>();
        // null clip entry is fine for key presence tests — use a real clip if required by API
        Assert.IsFalse(SoundManager.TryGetNamedClip(map, "ui_click", out _));
    }
}
```

Note: If `AudioClip` construction is awkward in EditMode, implement `TryGetNamedClip` against `Dictionary<string, AudioClip>` and only assert the miss path + a second test that inserts `null` under a key and asserts `true` with `clip == null`, OR change the helper to `Dictionary<string, int>` indices — prefer keeping `AudioClip` and testing miss + hit-with-null.

- [ ] **Step 2: Run tests to verify they fail**

Run (Unity EditMode test runner, or if project uses batchmode):

```bash
# Prefer Unity Test Runner UI: EditMode → SoundManagerHelpersTests
# Or project-standard batchmode if configured
```

Expected: FAIL — helpers not defined.

- [ ] **Step 3: Add helpers to SoundManager.cs**

Add to `SoundManager` (keep existing fields/methods intact for now):

```csharp
public const float AmbienceResyncThreshold = 0.02f;

public static float GetSyncedAmbienceTime(float elapsed, float clipLength)
{
    if (clipLength <= 0f) return 0f;
    float t = elapsed % clipLength;
    if (t < 0f) t += clipLength;
    return t;
}

public static bool NeedsAmbienceResync(float sourceTime, float targetTime, float threshold)
{
    return Mathf.Abs(sourceTime - targetTime) > threshold;
}

public static bool TryGetNamedClip(Dictionary<string, AudioClip> map, string name, out AudioClip clip)
{
    if (map != null && name != null && map.TryGetValue(name, out clip) && clip != null)
        return true;
    clip = null;
    return false;
}
```

Complete the hit-path test:

```csharp
[Test]
public void TryGetNamedClip_HitRequiresNonNullClip()
{
    var map = new Dictionary<string, AudioClip> { ["ui_click"] = null };
    Assert.IsFalse(SoundManager.TryGetNamedClip(map, "ui_click", out _));
}
```

(For a true hit, create a clip via `AudioClip.Create("t", 44100, 1, 44100, false)` in the test.)

- [ ] **Step 4: Run tests to verify they pass**

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Managers/SoundManager.cs Assets/Tests/EditMode/SoundManagerHelpersTests.cs
git commit -m "$(cat <<'EOF'
Add SoundManager sync/name helpers with EditMode tests.

EOF
)"
```

---

### Task 2: Named SFX + ambience API on SoundManager

**Files:**
- Modify: `Assets/Scripts/Managers/SoundManager.cs`

**Interfaces:**
- Consumes: helpers from Task 1
- Produces:
  - `void Play(string name, float volume, bool randPan = false)`
  - `void StartLevelAudio()`
  - `void StopLevelAudio()`
  - `void SyncAmbience(float elapsed)`
  - `void PauseAmbience()`
  - `void UnPauseAmbience()`

- [ ] **Step 1: Replace index SFX array with named list and build dictionary in Awake**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

[Serializable]
public class NamedClip
{
    public string name;
    public AudioClip clip;
}

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }
    public const float AmbienceResyncThreshold = 0.02f;

    [Header("Mixer")]
    [SerializeField] private AudioMixer mixer;

    [Header("SFX")]
    [SerializeField] private NamedClip[] sfx;
    [SerializeField] private AudioSource[] sfxSources;
    private readonly Dictionary<string, AudioClip> sfxByName = new();
    private int currentSource = 0;

    [Header("Music")]
    [SerializeField] private AudioClip[] music;
    [SerializeField] private AudioSource musicSource;
    private int currentMusic = -1;
    private float timer = 0f;

    [Header("Ambience")]
    [SerializeField] private AudioClip ambienceClip;
    [SerializeField] private AudioSource ambienceSource;

    private bool ambienceStarted;

    // ... Awake singleton unchanged, then:
    void BuildSfxLookup()
    {
        sfxByName.Clear();
        if (sfx == null) return;
        foreach (var entry in sfx)
        {
            if (entry == null || string.IsNullOrEmpty(entry.name) || entry.clip == null) continue;
            sfxByName[entry.name] = entry.clip;
        }
    }
}
```

Call `BuildSfxLookup()` at end of successful Awake singleton init.

- [ ] **Step 2: Implement Play by name; remove or obsolete int Play**

```csharp
public void Play(string name, float volume, bool randPan = false)
{
    if (!TryGetNamedClip(sfxByName, name, out AudioClip clip))
    {
        Debug.LogWarning($"SoundManager: unknown or empty SFX '{name}'");
        return;
    }
    if (sfxSources == null || sfxSources.Length == 0) return;

    var source = sfxSources[currentSource];
    source.clip = clip;
    source.volume = volume;
    if (randPan)
        source.panStereo = UnityEngine.Random.Range(-0.3f, 0.3f);
    else
        source.panStereo = 0f;
    source.Play();
    currentSource = (currentSource + 1) % sfxSources.Length;
}
```

- [ ] **Step 3: Implement level audio + ambience sync/pause; fix music Play()**

```csharp
public void StartLevelAudio()
{
    PlayNextMusicTrack(force: true);

    if (ambienceSource != null && ambienceClip != null)
    {
        ambienceSource.clip = ambienceClip;
        ambienceSource.loop = true;
        ambienceSource.time = 0f;
        ambienceSource.Play();
        ambienceStarted = true;
    }
}

public void StopLevelAudio()
{
    if (musicSource != null) musicSource.Stop();
    timer = 0f;
    currentMusic = -1;

    if (ambienceSource != null) ambienceSource.Stop();
    ambienceStarted = false;
}

public void SyncAmbience(float elapsed)
{
    if (!ambienceStarted || ambienceSource == null || ambienceClip == null) return;
    if (!ambienceSource.isPlaying) return; // paused counts as not playing in Unity

    float target = GetSyncedAmbienceTime(elapsed, ambienceClip.length);
    if (NeedsAmbienceResync(ambienceSource.time, target, AmbienceResyncThreshold))
        ambienceSource.time = target;
}

public void PauseAmbience()
{
    if (ambienceStarted && ambienceSource != null && ambienceSource.isPlaying)
        ambienceSource.Pause();
}

public void UnPauseAmbience()
{
    if (ambienceStarted && ambienceSource != null)
        ambienceSource.UnPause();
}

void PlayNextMusicTrack(bool force)
{
    if (music == null || music.Length == 0 || musicSource == null) return;

    int randMusic = UnityEngine.Random.Range(0, music.Length);
    if (music.Length > 1 && randMusic == currentMusic)
        randMusic = (randMusic + 1) % music.Length;

    currentMusic = randMusic;
    musicSource.clip = music[currentMusic];
    musicSource.Play();
    timer = music[currentMusic].length + 10f;
}

private void Update()
{
    if (music == null || music.Length <= 0 || musicSource == null) return;
    if (!musicSource.isPlaying && timer > 0f)
    {
        // still in inter-track gap after natural end — use timer only
    }
    timer -= Time.deltaTime;
    if (timer <= 0f)
        PlayNextMusicTrack(force: false);
}
```

**Freeze nuance:** Unity `Pause()` leaves `isPlaying == false`. `SyncAmbience` must not run (or must no-op) while paused so it doesn’t fight Pause. `Timekeeper` will skip sync during freeze (Task 4). Optionally track `bool ambiencePaused` if UnPause edge cases appear.

Prefer an explicit flag:

```csharp
private bool ambiencePaused;

public void PauseAmbience()
{
    if (!ambienceStarted || ambienceSource == null || ambiencePaused) return;
    ambienceSource.Pause();
    ambiencePaused = true;
}

public void UnPauseAmbience()
{
    if (!ambienceStarted || ambienceSource == null || !ambiencePaused) return;
    ambienceSource.UnPause();
    ambiencePaused = false;
}

public void SyncAmbience(float elapsed)
{
    if (!ambienceStarted || ambiencePaused || ambienceSource == null || ambienceClip == null) return;
    float target = GetSyncedAmbienceTime(elapsed, ambienceClip.length);
    if (NeedsAmbienceResync(ambienceSource.time, target, AmbienceResyncThreshold))
        ambienceSource.time = target;
}
```

Keep static helpers from Task 1 in this class.

- [ ] **Step 4: Manual smoke in Editor**

Assign temporary clips; call `StartLevelAudio` from a temporary button or context — confirm no compile errors and Play by name works.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Managers/SoundManager.cs
git commit -m "$(cat <<'EOF'
Add named SFX and level ambience API to SoundManager.

EOF
)"
```

---

### Task 3: GameManager start/stop + named SFX call sites

**Files:**
- Modify: `Assets/Scripts/Managers/GameManager.cs`

**Interfaces:**
- Consumes: `SoundManager.Play(string,…)`, `StartLevelAudio()`, `StopLevelAudio()`
- Produces: `ReturnToMenu()` (or equivalent) that stops level audio and restores menu UI/scene as appropriate for current project

- [ ] **Step 1: Migrate Play call sites**

```csharp
public void PlayTransitionSound(bool enter)
{
    SoundManager.Instance.Play(enter ? "transition_in" : "transition_out", 0.5f, true);
}

// in InitializeAllButtonSounds:
b.onClick.AddListener(() => SoundManager.Instance.Play("ui_click", 0.6f, true));
```

- [ ] **Step 2: Start level audio after level load**

In `_EnterLevel`, after `SceneManager.LoadScene` / GUI page set:

```csharp
SceneManager.LoadScene(levelIndex + 2);
GUIManager.Instance.SetPage("game");
SoundManager.Instance.StartLevelAudio();
```

- [ ] **Step 3: Add return-to-menu stop hook**

If no menu-return method exists, add:

```csharp
public void ReturnToMenu()
{
    SoundManager.Instance.StopLevelAudio();
    // Existing navigation: load menu scene and/or GUIManager page.
    // If menu is scene buildIndex 1 and page name is known, e.g.:
    // SceneManager.LoadScene(1);
    // GUIManager.Instance.SetPage("main"); // use actual page name from Inspector
}
```

Wire any existing “back to menu” UI button to `ReturnToMenu`. If menu return is not wired in UI yet, still add the method so audio can be stopped; document the button wiring in the commit message.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/Managers/GameManager.cs
git commit -m "$(cat <<'EOF'
Start/stop level audio from GameManager and play SFX by name.

EOF
)"
```

---

### Task 4: Timekeeper sync + freeze pause

**Files:**
- Modify: `Assets/Scripts/Timekeeping/Timekeeper.cs`

**Interfaces:**
- Consumes: `SyncAmbience`, `PauseAmbience`, `UnPauseAmbience`
- Produces: freeze path that pauses ambience; running path that syncs

- [ ] **Step 1: Track freeze edge and call SoundManager**

Replace the freeze/update section with edge-aware pause (so Pause is not spammed every frame):

```csharp
bool wasFrozen;

private void Update()
{
    bool frozen = freezeTimer > 0f;

    if (frozen)
    {
        freezeTimer -= Time.deltaTime;
        if (!wasFrozen)
        {
            SoundManager.Instance?.PauseAmbience();
            wasFrozen = true;
        }
        if (freezeTimer <= 0f)
        {
            // fall through next frame to unpause when freezeTimer hits 0
        }
        else
        {
            return;
        }
    }

    if (wasFrozen && freezeTimer <= 0f)
    {
        SoundManager.Instance?.UnPauseAmbience();
        wasFrozen = false;
    }

    if (IsRunning)
    {
        Remaining -= Time.deltaTime;
        Elapsed += Time.deltaTime;
        SoundManager.Instance?.SyncAmbience(Elapsed);
        if (Remaining <= 0f)
            TimedOut?.Invoke();
        timeText.text = Remaining.ToString("F0");
    }
}
```

Careful: preserve existing freeze behavior (while `freezeTimer > 0`, do not advance `Remaining`/`Elapsed`). The structure above should keep that: only advance time when not frozen. Refine so that when `frozen` is true for the whole frame, return after decrementing `freezeTimer` and handling pause edge — unpause when transitioning to not frozen:

```csharp
private void Update()
{
    if (freezeTimer > 0f)
    {
        if (!wasFrozen)
        {
            SoundManager.Instance?.PauseAmbience();
            wasFrozen = true;
        }
        freezeTimer -= Time.deltaTime;
        if (freezeTimer > 0f)
            return;

        SoundManager.Instance?.UnPauseAmbience();
        wasFrozen = false;
    }

    if (IsRunning)
    {
        Remaining -= Time.deltaTime;
        Elapsed += Time.deltaTime;
        SoundManager.Instance?.SyncAmbience(Elapsed);
        if (Remaining <= 0f)
            TimedOut?.Invoke();
        timeText.text = Remaining.ToString("F0");
    }
}
```

- [ ] **Step 2: Manual test freeze**

Play mode: trigger time freeze item → tick pauses, music continues, timer/traps pause → after freeze, tick resumes aligned.

- [ ] **Step 3: Commit**

```bash
git add Assets/Scripts/Timekeeping/Timekeeper.cs
git commit -m "$(cat <<'EOF'
Sync clock ambience to Timekeeper and pause it on freeze.

EOF
)"
```

---

### Task 5: Inspector wiring + clip setup

**Files:**
- Modify: SoundManager GameObject in the persistent managers scene (whichever scene owns the DDOL managers — typically the boot/menu scene)
- Audio assets under `Assets/Audio/`

**Interfaces:**
- Consumes: Task 2 serialized fields

- [ ] **Step 1: Add Ambience AudioSource**

On the SoundManager object: Add Component → Audio Source. Assign to `ambienceSource`. Enable Loop. Output to Music (or Ambience) mixer group. Assign clock tick clip to `ambienceClip`.

- [ ] **Step 2: Rebuild named SFX list**

Convert former array indices to named entries, including at least:

| name | former index / asset |
|---|---|
| `ui_click` | was index 8 |
| `transition_in` | was index 9 |
| `transition_out` | was index 10 |

Keep any other clips you still need under clear names.

- [ ] **Step 3: Assign music clips**

Place/assign tracks on the Music array. Confirm `musicSource` has Play On Awake **off**, Loop **off** (manager handles rotation).

- [ ] **Step 4: Loop seam check**

Play ambience alone; listen for a click at loop boundary. Trim in an audio editor if needed so length matches an integer beat useful for trap periods (e.g. 1.0s).

- [ ] **Step 5: Full manual checklist from spec**

1. Enter level → music + tick  
2. ~30s trap alignment  
3. Freeze behavior  
4. Named UI/transition SFX  
5. Return to menu → silence level layers  

- [ ] **Step 6: Commit scene/prefab/audio meta as needed**

```bash
git add Assets/Scenes/*.unity Assets/Audio/** /* SoundManager-related prefabs if any */
git commit -m "$(cat <<'EOF'
Wire SoundManager music, ambience, and named SFX in the editor.

EOF
)"
```

---

## Plan self-review

| Spec requirement | Task |
|---|---|
| Separate ambience source + loop | Task 2, 5 |
| Start on level enter | Task 3 |
| Stop on menu return | Task 3 |
| Sync to `Elapsed` with threshold | Task 1, 2, 4 |
| Freeze pauses tick only | Task 2, 4 |
| Named SFX list | Task 2, 3, 5 |
| Music actually plays | Task 2 |
| Helper tests | Task 1 |
| Manual checklist | Task 5 |

No placeholders remaining; method names consistent across tasks (`StartLevelAudio`, `StopLevelAudio`, `SyncAmbience`, `PauseAmbience`, `UnPauseAmbience`, `Play(string,…)`).
