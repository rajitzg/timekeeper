using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Validates settings, runs seeded layout planning with retries, then materializes a successful plan once.
/// Assign layout parameters on <see cref="settings"/>; use a non-negative <c>settings.seed</c> to reproduce a layout.
/// </summary>
public class LevelGenerator : MonoBehaviour
{
    /// <summary>Raised at the start of <see cref="Generate"/> so scene systems (e.g. drawings) can reset.</summary>
    public static event Action OnBeforeGenerate;

    [Tooltip("Layout generation parameters passed to the planner.")]
    public LevelGenerationSettings settings = new LevelGenerationSettings();

    [Tooltip("If true, destroy existing RoomData instances before generating.")]
    public bool clearExistingRooms = true;

    [Tooltip("If true, generate automatically from Start().")]
    public bool generateOnStart = true;

    public LevelPlan LastPlan { get; private set; }
    public PlanResult LastResult { get; private set; }

    private void Start()
    {
        if (generateOnStart)
        {
            Generate();
        }
    }

    [ContextMenu("Generate Level")]
    public void Generate()
    {
        OnBeforeGenerate?.Invoke();

        if (settings == null)
        {
            Debug.LogError("LevelGenerator.settings is null.");
            LastResult = PlanResult.Fail(-1, "settings is null.");
            return;
        }

        if (settings.typeQuotas == null)
        {
            settings.typeQuotas = Array.Empty<RoomTypeQuota>();
        }

        RoomDefinition startDefinition;
        List<RoomDefinition> pool;

        try
        {
            startDefinition = settings.startRoom.ToDefinition();
            pool = settings.roomOptions.Select(r => r.ToDefinition()).ToList();
        }
        catch (Exception ex)
        {
            Debug.LogError($"LevelGenerator authoring invalid: {ex.Message}");
            LastResult = PlanResult.Fail(settings.seed, ex.Message);
            return;
        }

        string validation = LevelLayoutPlanner.ValidateSettings(settings, startDefinition, pool);
        if (validation != null)
        {
            Debug.LogError($"LevelGenerator settings invalid: {validation}");
            LastResult = PlanResult.Fail(settings.seed, validation);
            return;
        }

        if (clearExistingRooms)
        {
            ClearExisting();
        }

        var stopwatch = Stopwatch.StartNew();
        int baseSeed = settings.seed >= 0 ? settings.seed : Environment.TickCount;
        PlanResult result = null;

        for (int attempt = 0; attempt < settings.maxAttempts; attempt++)
        {
            if (stopwatch.Elapsed.TotalSeconds > settings.maxGenTime)
            {
                break;
            }

            int attemptSeed = unchecked(baseSeed + attempt * 9973);
            var random = new System.Random(attemptSeed);
            var planner = new LevelLayoutPlanner(settings, startDefinition, pool, random);
            result = planner.TryPlan(attemptSeed);
            if (result.Success)
            {
                LastPlan = result.Plan;
                LastResult = result;
                Materialize(result.Plan);
                Debug.Log($"Level generated on attempt {attempt + 1} with seed {attemptSeed}: {result.Plan.Placements.Count} rooms.");
                return;
            }

            Debug.Log($"Level gen attempt {attempt + 1} seed {attemptSeed} failed: {result.FailureReason}");
        }

        LastResult = result ?? PlanResult.Fail(baseSeed, "No attempts executed.");
        Debug.LogError(
            $"Room generation failed after retries. Last seed {LastResult.Seed}. Reason: {LastResult.FailureReason}");
    }

    private void ClearExisting()
    {
        RoomData[] rooms = FindObjectsByType<RoomData>(FindObjectsSortMode.None);
        foreach (RoomData room in rooms)
        {
            // Never destroy authored templates referenced by the generator.
            if (room == settings.startRoom ||
                (settings.roomOptions != null && settings.roomOptions.Contains(room)))
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(room.gameObject);
            }
            else
            {
                DestroyImmediate(room.gameObject);
            }
        }
    }

    private void Materialize(LevelPlan plan)
    {
        foreach (RoomPlacement placement in plan.Placements)
        {
            Vector3 worldPos = new Vector3(
                (placement.Translation.x * settings.roomSize.x) + settings.startPosition.x,
                (placement.Translation.y * settings.roomSize.y) + settings.startPosition.y,
                0f);
            Quaternion rotation = MirrorMath.ToQuaternion(placement.Orientation);
            RoomData instance = Instantiate(placement.Room.Prefab, worldPos, rotation, transform);
            instance.name = $"{placement.Room.Id}_d{placement.GraphDepth}_b{placement.BranchIndex}";
            instance.ApplyActiveDoors(placement.ActiveDoorsByAuthorIndex);
            instance.NormalizeVirtualCamera();
        }
    }
}
