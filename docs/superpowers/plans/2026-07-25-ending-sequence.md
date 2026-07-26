# Ending Sequence Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship BossKey → End portal → boss arena fight → Win GUI, with loadout preserved and run-start logic living in `StartNewRun` (not `EnterLevel`).

**Architecture:** Refactor `GameManager` so `StartNewRun` clears loadout and enters the dungeon, `EnterLevel` only loads scenes, and `EnterBossScene` reuses that load path without countdown. Boss uses `EnemyHandler` + `BossBehavior` SO + `BossController` FSM (smash / dash / shoot by range) with Animator triggers and placeholder clips. Win page appears on boss death; `ReturnToMenu` clears the run.

**Tech Stack:** Unity 2D, C#, existing `EnemyHandler` / `ItemEvents` / `GUIManager` Page pattern, NUnit EditMode tests.

**Spec:** `docs/superpowers/specs/2026-07-25-ending-sequence-design.md`

## Global Constraints

- BossKey in Special room; End room has locked portal only (human wires rooms/quotas)
- New `ItemId.BossKey`; regular `Key` still opens `LockedDoor`
- Fresh scene-local `Timekeeper`; sand banking unchanged
- Boss start: intro delay → activate boss + `BeginRun` (no 3-2-1 countdown UI)
- Boss AI: `BossBehavior` + `BossController` on `EnemyHandler`
- Placeholder Animator clips + real triggers/events
- Win → Main Menu; `ReturnToMenu` clears loadout
- Boss timeout: existing Timekeeper behavior only (no lose UI)
- Out of scope: lose GUI, final boss art, Dungeon Special/End pool wiring, HP bars/cutscenes
- Prefer scene-name loads over `levelIndex + 2`
- Match existing singleton / ScriptableObject enemy patterns

---

## File structure

| Path | Responsibility |
|---|---|
| `Assets/Scripts/RunLoadout/ItemEvents.cs` | `ItemId.BossKey`, `BossKeyUsed` event |
| `Assets/Scripts/Interactables/BossPortal.cs` | Unlock with BossKey → `EnterBossScene` |
| `Assets/Scripts/Managers/GameManager.cs` | `StartNewRun` / `EnterLevel` / `EnterBossScene` / clear on menu |
| `Assets/Scripts/LevelGen/BossArenaStarter.cs` | Intro delay → boss + Timekeeper + level audio |
| `Assets/Scripts/Enemy/EnemyBehavior/BossBehavior.cs` | SO tunables + `Move` / `ShouldShoot` |
| `Assets/Scripts/Enemy/EnemyBehavior/BossController.cs` | Attack FSM + anim events + smash/dash damage |
| `Assets/Scripts/Enemy/EnemyHandler.cs` | Public `FireProjectileAtPlayer()` for boss shoot event |
| `Assets/Scripts/Player/PlayerHandler.cs` | `SetInputLocked(bool)` for Win screen |
| `Assets/Scripts/Enemy/BossOutcome.cs` | On boss death → stop timer/audio, lock input, Win page |
| `Assets/Tests/EditMode/BossCombatHelpersTests.cs` | Pure range→attack selection tests |
| `Assets/Tests/EditMode/ItemEventsTests.cs` | BossKey event raise test |
| `Assets/Scenes/BossArena.unity` | Minimal arena (player, Timekeeper, boss, starter) |
| `Assets/GameObjects/Enemy/Boss.prefab` | Boss prefab + Animator |
| `Assets/GameObjects/Pickups/Item BossKey.prefab` | BossKey pickup variant |
| `Assets/Animations/Boss.*` | Controller + placeholder clips |
| GUIManager pages (Entry / DDOL GUI object) | `"Win"` page + Main Menu button |
| `ProjectSettings/EditorBuildSettings.asset` | Add `BossArena` |

**Human-owned (not in these tasks):** Special/End room prefabs, Dungeon/LevelGenTest quotas and room pools.

---

### Task 1: BossKey item id + events

**Files:**
- Modify: `Assets/Scripts/RunLoadout/ItemEvents.cs`
- Create: `Assets/Tests/EditMode/ItemEventsTests.cs`

**Interfaces:**
- Produces: `ItemId.BossKey` (= 2)
- Produces: `ItemEvents.BossKeyUsed` event; `Raise` invokes it for `BossKey`

- [ ] **Step 1: Write the failing test**

```csharp
using NUnit.Framework;
using UnityEngine;

public class ItemEventsTests
{
    [Test]
    public void Raise_BossKey_InvokesBossKeyUsed()
    {
        bool invoked = false;
        void Handler(ItemUseAttempt attempt) => invoked = true;

        ItemEvents.BossKeyUsed += Handler;
        try
        {
            var attempt = new ItemUseAttempt { User = null, Success = false };
            ItemEvents.Raise(ItemId.BossKey, attempt);
            Assert.IsTrue(invoked);
        }
        finally
        {
            ItemEvents.BossKeyUsed -= Handler;
        }
    }

    [Test]
    public void Raise_Key_DoesNotInvokeBossKeyUsed()
    {
        bool invoked = false;
        void Handler(ItemUseAttempt attempt) => invoked = true;

        ItemEvents.BossKeyUsed += Handler;
        try
        {
            ItemEvents.Raise(ItemId.Key, new ItemUseAttempt());
            Assert.IsFalse(invoked);
        }
        finally
        {
            ItemEvents.BossKeyUsed -= Handler;
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Unity Test Runner → EditMode → `ItemEventsTests`.  
Expected: FAIL (enum / event missing) or compile error.

- [ ] **Step 3: Implement**

Update `ItemEvents.cs`:

```csharp
public enum ItemId
{
    Key = 0,
    TimeFreeze = 1,
    BossKey = 2
}

public static class ItemEvents
{
    public static event Action<ItemUseAttempt> KeyUsed;
    public static event Action<ItemUseAttempt> TimeFreezeUsed;
    public static event Action<ItemUseAttempt> BossKeyUsed;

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
            case ItemId.BossKey:
                BossKeyUsed?.Invoke(attempt);
                break;
        }
    }
}
```

- [ ] **Step 4: Run tests — expect PASS**

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/RunLoadout/ItemEvents.cs Assets/Tests/EditMode/ItemEventsTests.cs
git commit -m "$(cat <<'EOF'
Add BossKey item id and ItemEvents.BossKeyUsed.

EOF
)"
```

---

### Task 2: BossPortal unlockable

**Files:**
- Create: `Assets/Scripts/Interactables/BossPortal.cs`
- Create: `Assets/GameObjects/Interactables/BossPortal.prefab` (or under LevelGeneration — simple sprite + collider + script; can be a cube/sprite placeholder)

**Interfaces:**
- Consumes: `ItemEvents.BossKeyUsed`, `GameManager.EnterBossScene()` (stub OK until Task 3)
- Produces: `BossPortal` implementing `IUnlockable`

- [ ] **Step 1: Implement `BossPortal`**

```csharp
using UnityEngine;

public class BossPortal : MonoBehaviour, IUnlockable
{
    [SerializeField] float useRadius = 1.5f;
    [SerializeField] GameObject visualRoot;
    [SerializeField] string unlockSfxName = "Door Unlock";

    public bool IsLocked { get; private set; } = true;

    void OnEnable() => ItemEvents.BossKeyUsed += OnBossKeyUsed;
    void OnDisable() => ItemEvents.BossKeyUsed -= OnBossKeyUsed;

    void OnBossKeyUsed(ItemUseAttempt attempt)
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
        if (!string.IsNullOrEmpty(unlockSfxName))
            SoundManager.Instance?.Play(unlockSfxName, 0.7f, true);
        if (visualRoot != null)
            visualRoot.SetActive(false);

        if (GameManager.Instance == null)
        {
            Debug.LogError("BossPortal: GameManager missing.", this);
            return;
        }
        GameManager.Instance.EnterBossScene();
    }
}
```

- [ ] **Step 2: Create placeholder prefab in Editor**

Sprite/Quad + `BossPortal` + optional child `visualRoot`. No need to place in dungeon rooms yet (human-owned).

- [ ] **Step 3: Manual sanity**

Enter Play Mode in an empty test scene with GameManager + portal + temporary button that raises `ItemEvents.Raise(ItemId.BossKey, attempt)` near/far. Far = no unlock; near = unlock. (Full `EnterBossScene` lands in Task 3 — for now expect log/error if method missing; add empty public stub on GameManager if needed to compile:

```csharp
public void EnterBossScene() { Debug.Log("EnterBossScene stub"); }
```

)

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/Interactables/BossPortal.cs Assets/GameObjects/Interactables/BossPortal.prefab
git commit -m "$(cat <<'EOF'
Add BossPortal unlockable that consumes BossKey.

EOF
)"
```

---

### Task 3: GameManager run/level API refactor

**Files:**
- Modify: `Assets/Scripts/Managers/GameManager.cs`
- Modify: `Assets/Scenes/Entry.unity` (or Main Menu) — Play button: `EnterLevel` → `StartNewRun`
- Modify: `ProjectSettings/EditorBuildSettings.asset` — add BossArena when scene exists (Task 4); for this task, prepare scene-name API first

**Interfaces:**
- Produces: `void StartNewRun()` — clear + `EnterLevel(defaultLevelSceneName)`
- Produces: `void EnterLevel(string sceneName)` — load only; runs dungeon countdown after load
- Produces: `void EnterBossScene()` — load boss scene name; **no** countdown
- Produces: `ReturnToMenu()` also calls `ClearRunLoadout()`

- [ ] **Step 1: Replace level entry API**

Serialized fields:

```csharp
[SerializeField] private string defaultLevelSceneName = "Dungeon";
[SerializeField] private string bossSceneName = "BossArena";
```

Replace current methods with:

```csharp
public void StartNewRun()
{
    ClearRunLoadout();
    EnterLevel(defaultLevelSceneName);
}

public void EnterLevel(string sceneName)
{
    StartCoroutine(_EnterLevel(sceneName, runLevelStartCountdown: true));
}

public void EnterBossScene()
{
    StartCoroutine(_EnterLevel(bossSceneName, runLevelStartCountdown: false));
}

private IEnumerator _EnterLevel(string sceneName, bool runLevelStartCountdown)
{
    if (string.IsNullOrEmpty(sceneName))
    {
        Debug.LogError("EnterLevel: scene name is empty.");
        yield break;
    }

    transitionAnim.SetTrigger("Start");
    PlayTransitionSound(true);
    yield return new WaitForSeconds(0.5f);

    var op = SceneManager.LoadSceneAsync(sceneName);
    if (op == null)
    {
        Debug.LogError($"EnterLevel: scene '{sceneName}' not in Build Settings.");
        yield break;
    }
    while (!op.isDone)
        yield return null;

    GUIManager.Instance.SetPage("Game GUI");

    transitionAnim.SetTrigger("End");
    PlayTransitionSound(false);

    yield return null;

    if (runLevelStartCountdown)
        yield return StartCoroutine(LevelStartCountdown());
    // Boss: BossArenaStarter owns BeginRun + StartLevelAudio
}

public void ReturnToMenu()
{
    ClearRunLoadout();
    SoundManager.Instance.StopLevelAudio();
    SceneManager.LoadScene(1); // or "Main Menu" by name if preferred
    GUIManager.Instance.SetPage("Main Menu");
}
```

Remove the old `EnterLevel(int levelIndex)` path **or** keep a thin obsolete wrapper that maps `0 → "Dungeon"` only if something still needs the int — prefer updating the menu to `StartNewRun` and deleting the int overload.

- [ ] **Step 2: Wire menu Play button**

In Entry/Main Menu UI OnClick: change `GameManager.EnterLevel` (int 0) → `GameManager.StartNewRun`.

- [ ] **Step 3: Manual test**

- Play from menu → loadout cleared, Dungeon loads, countdown still runs, audio starts.
- From a debug button or temporary call, `EnterBossScene` should not clear loadout (add a relic/item first, call EnterBossScene after Task 4 scene exists). For now, calling `EnterBossScene` before BossArena exists should log the missing-scene error cleanly.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/Managers/GameManager.cs Assets/Scenes/Entry.unity "Assets/Scenes/Main Menu.unity"
git commit -m "$(cat <<'EOF'
Split StartNewRun from EnterLevel; add EnterBossScene.

EOF
)"
```

---

### Task 4: BossArena scene + starter

**Files:**
- Create: `Assets/Scripts/LevelGen/BossArenaStarter.cs` (or `Assets/Scripts/Managers/BossArenaStarter.cs` — prefer `Assets/Scripts/Boss/BossArenaStarter.cs` if creating a Boss folder)
- Create: `Assets/Scenes/BossArena.unity`
- Modify: `ProjectSettings/EditorBuildSettings.asset` — append BossArena

**Interfaces:**
- Consumes: scene-local `Timekeeper`, boss `GameObject`, `SoundManager.StartLevelAudio`
- Produces: after `introDelaySeconds`, activates boss and starts run

- [ ] **Step 1: Implement starter**

```csharp
using System.Collections;
using UnityEngine;

public class BossArenaStarter : MonoBehaviour
{
    [SerializeField] float introDelaySeconds = 1.75f;
    [SerializeField] GameObject bossRoot;
    [SerializeField] Timekeeper timekeeper;

    IEnumerator Start()
    {
        if (bossRoot != null)
            bossRoot.SetActive(false);

        yield return new WaitForSeconds(introDelaySeconds);

        if (bossRoot != null)
            bossRoot.SetActive(true);

        if (timekeeper == null)
            timekeeper = FindFirstObjectByType<Timekeeper>();

        timekeeper?.Reset();
        timekeeper?.BeginRun();
        SoundManager.Instance?.StartLevelAudio();
    }
}
```

- [ ] **Step 2: Create `BossArena` scene in Editor**

Minimum:
1. Camera + lighting matching dungeon style (or copy a sparse slice of Dungeon).
2. Floor/walls (simple colliders) — placeholder OK.
3. Player prefab instance at spawn.
4. `Timekeeper` (same prefab/setup as Dungeon; set `initialTime` for boss, e.g. 120).
5. Empty GameObject `BossSpawn` with inactive child for boss (boss prefab filled in Task 7).
6. `BossArenaStarter` referencing boss root + Timekeeper.
7. File → Build Settings → Add Open Scenes (`BossArena` after Dungeon).

- [ ] **Step 3: Manual test**

Call `EnterBossScene` from dungeon debug or temporary portal. Confirm: loadout intact, no countdown numbers, after ~1.75s Timekeeper running + level audio. Boss inactive until delay ends.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scripts/Boss/BossArenaStarter.cs Assets/Scenes/BossArena.unity Assets/Scenes/BossArena.unity.meta ProjectSettings/EditorBuildSettings.asset
git commit -m "$(cat <<'EOF'
Add BossArena scene and intro starter.

EOF
)"
```

---

### Task 5: Boss attack selection helpers + EditMode tests

**Files:**
- Create: `Assets/Scripts/Enemy/EnemyBehavior/BossCombatHelpers.cs`
- Create: `Assets/Tests/EditMode/BossCombatHelpersTests.cs`

**Interfaces:**
- Produces: `enum BossAttackKind { Smash, Dash, Shoot }`
- Produces: `BossCombatHelpers.SelectAttack(float distance, float closeRange, float midRange)` → `BossAttackKind`

- [ ] **Step 1: Write failing tests**

```csharp
using NUnit.Framework;

public class BossCombatHelpersTests
{
    [Test]
    public void SelectAttack_Close_IsSmash()
    {
        Assert.AreEqual(BossAttackKind.Smash, BossCombatHelpers.SelectAttack(1f, 2f, 5f));
        Assert.AreEqual(BossAttackKind.Smash, BossCombatHelpers.SelectAttack(2f, 2f, 5f));
    }

    [Test]
    public void SelectAttack_Mid_IsDash()
    {
        Assert.AreEqual(BossAttackKind.Dash, BossCombatHelpers.SelectAttack(2.01f, 2f, 5f));
        Assert.AreEqual(BossAttackKind.Dash, BossCombatHelpers.SelectAttack(5f, 2f, 5f));
    }

    [Test]
    public void SelectAttack_Long_IsShoot()
    {
        Assert.AreEqual(BossAttackKind.Shoot, BossCombatHelpers.SelectAttack(5.01f, 2f, 5f));
    }
}
```

- [ ] **Step 2: Run — expect FAIL**

- [ ] **Step 3: Implement**

```csharp
public enum BossAttackKind
{
    Smash,
    Dash,
    Shoot
}

public static class BossCombatHelpers
{
    public static BossAttackKind SelectAttack(float distance, float closeRange, float midRange)
    {
        if (distance <= closeRange) return BossAttackKind.Smash;
        if (distance <= midRange) return BossAttackKind.Dash;
        return BossAttackKind.Shoot;
    }
}
```

- [ ] **Step 4: Run — expect PASS**

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Enemy/EnemyBehavior/BossCombatHelpers.cs Assets/Tests/EditMode/BossCombatHelpersTests.cs
git commit -m "$(cat <<'EOF'
Add boss range-to-attack selection helper and tests.

EOF
)"
```

---

### Task 6: BossBehavior + BossController + EnemyHandler fire API

**Files:**
- Create: `Assets/Scripts/Enemy/EnemyBehavior/BossBehavior.cs`
- Create: `Assets/Scripts/Enemy/EnemyBehavior/BossController.cs`
- Modify: `Assets/Scripts/Enemy/EnemyHandler.cs` — extract `FireProjectileAtPlayer()`

**Interfaces:**
- Consumes: `BossCombatHelpers.SelectAttack`, `EnemyHandler.FireProjectileAtPlayer`, `PlayerHandler.TakeDamage`
- Produces: SO + controller FSM; anim event methods `AnimEvent_SmashHit`, `AnimEvent_Shoot`, `AnimEvent_DashStart` (optional)

- [ ] **Step 1: Extract projectile fire on `EnemyHandler`**

Refactor the shoot block in `Update` to call:

```csharp
public void FireProjectileAtPlayer()
{
    if (projectile == null || playerPos == null)
    {
        Debug.Log($"No projectile set on {enemyName}");
        return;
    }

    Vector2 toPlayer = ((Vector2)playerPos.position - (Vector2)transform.position).normalized;
    float angle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;
    Quaternion aimRotation = Quaternion.Euler(0f, 0f, angle);

    ProjectileBase newProjectile = Instantiate(projectile, transform.position, aimRotation);
    newProjectile.SetEnemyAsShooter();
    Rigidbody2D projectileRb = newProjectile.GetComponent<Rigidbody2D>();
    if (projectileRb != null)
        projectileRb.linearVelocity = toPlayer * projectileSpeed;
}
```

Keep `Update` rate-limited shoot for normal ranged enemies via `ShouldShoot`.

- [ ] **Step 2: Implement `BossBehavior`**

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "BossBehavior", menuName = "Enemies/EnemyBehaviors/Boss")]
public class BossBehavior : EnemyBehavior
{
    public float closeRange = 2f;
    public float midRange = 5f;
    public float recoveryDuration = 0.75f;

    public float smashRadius = 2.25f;
    public float smashDamage = 12f;

    public float dashWindup = 0.6f;
    public float dashSpeed = 12f;
    public float dashDuration = 0.45f;
    public float dashContactDamage = 10f;

    public float shootWindup = 0.35f;

    public override Vector2 Move(
        Transform curPos,
        Transform playerPos,
        float attackRange,
        Vector2 currentVel,
        float maxSpeed,
        float acceleration,
        float stopDistance)
    {
        if (!TryGetController(curPos, out BossController controller))
            return Vector2.zero;
        return controller.Tick(this, playerPos, maxSpeed);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        // Boss shoots only via animation events / BossController.
        return false;
    }

    public override float GetFaceDirectionX(Transform curPos, Transform playerPos)
    {
        if (TryGetController(curPos, out BossController controller))
            return controller.GetFaceDirectionX(playerPos);
        return base.GetFaceDirectionX(curPos, playerPos);
    }

    static bool TryGetController(Transform owner, out BossController controller)
    {
        controller = owner.GetComponent<BossController>();
        if (controller != null) return true;
        Debug.LogError($"BossBehavior requires BossController on '{owner.name}'.", owner);
        return false;
    }
}
```

- [ ] **Step 3: Implement `BossController` FSM**

States: `Chase`, `SmashWindup`, `DashWindup`, `Dashing`, `ShootWindup`, `Recovery`.

Core rules:
- While `Chase` and recovery elapsed: `SelectAttack(distance, close, mid)` → enter matching windup; set Animator trigger (`Smash` / `Dash` / `Shoot`).
- `ShouldShoot` stays false; shoot happens in `AnimEvent_Shoot` → `enemyHandler.FireProjectileAtPlayer()`.
- `AnimEvent_SmashHit` → `Physics2D.OverlapCircle` at boss position with `smashRadius`; if player collider in results and not dashing, `TakeDamage(smashDamage)`.
- While `Dashing`: move `dashDirection * dashSpeed`; on first contact with player (Distance overlap like EnemyHandler), apply `dashContactDamage` once per dash.
- Set `EnemyHandler.meleeDamage = 0` on boss prefab so latch never runs.
- After attack finishes → `Recovery` for `recoveryDuration`, then `Chase`.

Skeleton (fill timers mirroring `DashEnemyController`):

```csharp
using UnityEngine;

public class BossController : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] EnemyHandler enemyHandler;

    // state fields...

    public Vector2 Tick(BossBehavior config, Transform playerPos, float maxSpeed) { /* FSM */ }

    public float GetFaceDirectionX(Transform playerPos) { /* dash dir or to player */ }

    // Animation Events (function names must match clip events):
    public void AnimEvent_SmashHit() { /* overlap smash */ }
    public void AnimEvent_Shoot() { enemyHandler.FireProjectileAtPlayer(); }
}
```

Wire `animator` + `enemyHandler` in Awake via `GetComponent` if null.

- [ ] **Step 4: Create BossBehavior asset**

`Assets/GameObjects/Enemy/Behaviors/BossBehavior.asset` via Create → Enemies → EnemyBehaviors → Boss. Tune defaults from the SO fields above.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Enemy/EnemyBehavior/BossBehavior.cs Assets/Scripts/Enemy/EnemyBehavior/BossController.cs Assets/Scripts/Enemy/EnemyHandler.cs Assets/GameObjects/Enemy/Behaviors/BossBehavior.asset
git commit -m "$(cat <<'EOF'
Add boss behavior FSM and projectile fire API.

EOF
)"
```

---

### Task 7: Boss prefab + placeholder animations

**Files:**
- Create: `Assets/Animations/Boss.controller`
- Create: `Assets/Animations/BossIdle.anim`, `BossSmash.anim`, `BossDash.anim`, `BossShoot.anim` (placeholder scale/color keys)
- Create: `Assets/GameObjects/Enemy/Boss.prefab`
- Modify: `Assets/Scenes/BossArena.unity` — assign boss prefab under starter’s `bossRoot`

**Interfaces:**
- Animator parameters (Triggers): `Smash`, `Dash`, `Shoot`
- Animation events on Smash clip → `AnimEvent_SmashHit` near impact frame
- Animation events on Shoot clip → `AnimEvent_Shoot` near release frame
- Any State → attack states on triggers; attack states → Idle on exit time

- [ ] **Step 1: Build Animator in Editor**

1. Create controller + 4 clips. Placeholder: punch scale 1→1.2→1 over 0.4–0.6s; tint flash optional via SpriteRenderer.color curves.
2. Add triggers `Smash`, `Dash`, `Shoot`.
3. Transitions from Idle/Any State; Has Exit Time back to Idle.
4. On Smash clip: add event calling `AnimEvent_SmashHit`.
5. On Shoot clip: add event calling `AnimEvent_Shoot`.

- [ ] **Step 2: Build Boss prefab**

Duplicate a tanky enemy prefab as base, then:
- Larger scale / distinct sprite if available (else recolor)
- `EnemyHandler`: high `maxHealth` (e.g. 200), `meleeDamage = 0`, assign projectile (Circle), `projectileSpeed`, `BossBehavior` asset, `sandAmount` 0 or small
- Add `BossController` + `Animator` with Boss.controller
- Add `BossOutcome` (Task 8) when ready — or add empty placeholder component in Task 8
- Layer Enemy, tag as appropriate

- [ ] **Step 3: Place in BossArena** as child of starter’s boss root (start inactive)

- [ ] **Step 4: Play Mode smoke**

Enter boss scene, wait for intro, confirm boss chases and picks smash/dash/shoot by range; anim triggers fire; smash/projectile deal damage.

- [ ] **Step 5: Commit**

```bash
git add Assets/Animations/Boss.controller Assets/Animations/BossIdle.anim Assets/Animations/BossSmash.anim Assets/Animations/BossDash.anim Assets/Animations/BossShoot.anim Assets/GameObjects/Enemy/Boss.prefab Assets/Scenes/BossArena.unity
git commit -m "$(cat <<'EOF'
Add boss prefab with placeholder attack animations.

EOF
)"
```

---

### Task 8: Win GUI + boss death outcome + input lock

**Files:**
- Create: `Assets/Scripts/Enemy/BossOutcome.cs`
- Modify: `Assets/Scripts/Player/PlayerHandler.cs` — input lock
- Modify: GUIManager host scene/prefab (Entry DDOL GUI) — add `"Win"` page
- Modify: `Assets/GameObjects/Enemy/Boss.prefab` — add `BossOutcome`

**Interfaces:**
- Produces: `PlayerHandler.SetInputLocked(bool locked)`
- Produces: `BossOutcome` listens to `EnemyHandler.OnEnemyDestroyed`

- [ ] **Step 1: Input lock on player**

In `PlayerHandler`:

```csharp
bool inputLocked;

public void SetInputLocked(bool locked)
{
    inputLocked = locked;
    if (locked)
    {
        Controls.Player.Disable();
        if (rigidbody != null) rigidbody.linearVelocity = Vector2.zero;
    }
    else
    {
        Controls.Player.Enable();
    }
}
```

Early-out at top of `Update` / movement if `inputLocked` (belt and suspenders with Disable).

- [ ] **Step 2: `BossOutcome`**

```csharp
using UnityEngine;

[RequireComponent(typeof(EnemyHandler))]
public class BossOutcome : MonoBehaviour
{
    EnemyHandler enemy;

    void Awake() => enemy = GetComponent<EnemyHandler>();

    void OnEnable() => enemy.OnEnemyDestroyed += HandleBossDefeated;
    void OnDisable() => enemy.OnEnemyDestroyed -= HandleBossDefeated;

    void HandleBossDefeated()
    {
        var timekeeper = FindFirstObjectByType<Timekeeper>();
        timekeeper?.Stop();
        SoundManager.Instance?.StopLevelAudio();

        var player = FindFirstObjectByType<PlayerHandler>();
        player?.SetInputLocked(true);

        if (GUIManager.Instance != null)
            GUIManager.Instance.SetPage("Win");
        else
            Debug.LogError("BossOutcome: GUIManager missing.");
    }
}
```

Note: `OnEnemyDestroyed` is invoked in `Die()` before `Destroy` — subscription on same GameObject is fine for that frame; handler must not depend on boss surviving after the event.

- [ ] **Step 3: Add Win page in Editor**

On the DDOL GUI object (`GUIManager.pages`):
1. Duplicate Main Menu page object → rename content to “You Win” + Button “Main Menu”.
2. Button OnClick → `GameManager.ReturnToMenu` (already clears loadout after Task 3).
3. Add Page entry: `name = "Win"`, `pageObject =` that root. Start inactive.

- [ ] **Step 4: Manual test**

Kill boss (debug `TakeDamage(9999)` or fight). Expect: timer/audio stop, player locked, Win page, Main Menu clears items/relics/sand and returns to menu.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Enemy/BossOutcome.cs Assets/Scripts/Player/PlayerHandler.cs Assets/GameObjects/Enemy/Boss.prefab Assets/Scenes/Entry.unity
git commit -m "$(cat <<'EOF'
Show Win GUI on boss defeat and lock player input.

EOF
)"
```

---

### Task 9: BossKey pickup + HUD icon

**Files:**
- Create: `Assets/GameObjects/Pickups/Item BossKey.prefab` (duplicate Item Key, set `itemId = BossKey`, distinct color/sprite if easy)
- Modify: ItemInventoryHUD inspector on Game GUI — add `ItemIcon { BossKey, sprite }`

**Interfaces:**
- Consumes: existing `Pickup` + `ItemInventory.TryAdd`

- [ ] **Step 1: Prefab + HUD icon entry**

Duplicate `Item Key.prefab` → `Item BossKey.prefab`; set Pickup `itemId` to BossKey. Assign a temporary sprite (tinted key OK).

On HUD component, add BossKey to `itemIcons`.

- [ ] **Step 2: Smoke test**

Drop BossKey in a test scene, pick up, select, use near `BossPortal` → enters boss flow.

- [ ] **Step 3: Commit**

```bash
git add "Assets/GameObjects/Pickups/Item BossKey.prefab" Assets/Scenes/Entry.unity
git commit -m "$(cat <<'EOF'
Add BossKey pickup prefab and HUD icon hookup.

EOF
)"
```

---

## Human follow-ups (not agent tasks)

1. Author Special room with BossKey pickup; End room with BossPortal; `roomType` / occurrence / depth.
2. Wire Special `[1,1]` and End `[1,1]` into Dungeon (and LevelGenTest) quotas + room pools.
3. Replace placeholder boss/portal art and polish arena.

---

## Spec coverage checklist

| Spec requirement | Task |
|---|---|
| BossKey item + events | 1, 9 |
| BossPortal IUnlockable | 2 |
| StartNewRun vs EnterLevel vs EnterBossScene | 3 |
| Preserve loadout into boss | 3 |
| BossArena + intro starter + Timekeeper + audio | 4 |
| Boss range moves smash/dash/shoot | 5, 6, 7 |
| Placeholder anims + events | 7 |
| No melee latch on boss | 6 (`meleeDamage = 0`) |
| Win GUI + Main Menu clears run | 3, 8 |
| Sand banking unchanged | 4 (reuse Timekeeper) |
| Room wiring human-owned | Follow-ups |
| Lose UI later | Out of scope |

---

## Self-review notes

- No TBD placeholders remain for agent tasks; Unity Editor steps are explicit.
- `EnterBossScene` uses shared `_EnterLevel(..., runLevelStartCountdown: false)`.
- `BossKeyUsed` naming consistent across Tasks 1–2, 9.
- `AnimEvent_SmashHit` / `AnimEvent_Shoot` names stable for art swap.
