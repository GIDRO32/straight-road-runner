using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ramps up a run's difficulty. Every pacing.difficultyInterval seconds it picks ONE random value
/// that hasn't reached its limit yet and steps it: platform/enemy pacing from StageDefinition.pacing,
/// plus every special platform and obstacle chance from the stage's lists, and the next boss's max health.
/// Paused during the Intense phase (boss fights and Highway Runs).
/// When everything has reached its limit, the endgame starts: platforms keep speeding up.
/// All numbers live on the stage asset, so each stage can ramp differently.
/// Every nudge fires DifficultyChanged with a line for the player (shown by DifficultyMessageHud).
/// </summary>
public class DifficultyManager : MonoBehaviour
{
    public static DifficultyManager Instance { get; private set; }

    [Header("Progression")]
    public bool isDifficultyProgressing = true; // Toggle for boss fights

    [Header("Stage References")]
    public StageControl stageControl;

    [Header("Debug")]
    [Tooltip("Log every nudge to the Console")]
    public bool logChanges = true;

    [Header("Messages")]
    [Tooltip("Shown once, when every value has reached its limit")]
    public string endgameStartMessage = "Maximum difficulty! Platforms keep speeding up!";
    [Tooltip("Shown at every endgame speed-up after that")]
    public string endgameMessage = "Platforms speed up!";

    /// <summary>Fired with a line for the player each time the difficulty goes up.</summary>
    public static event Action<string> DifficultyChanged;

    /// <summary>One value DifficultyManager can nudge.</summary>
    private class Track
    {
        public string name;
        public DifficultyRange range;
        public Func<float> get;
        public Action<float> set;
        public string messageUp;   // When the value grows (step > 0)
        public string messageDown; // When it shrinks (step < 0)
        public string Message => range != null && range.step < 0f ? messageDown : messageUp;

        public bool IsMaxed => range == null || range.IsMaxed(get());
        public void Step() => set(range.Next(get()));
    }

    private readonly List<Track> tracks = new List<Track>();
    private StagePacing pacing;
    private float difficultyTimer = 0f;
    private bool allLimitsReached = false;
    private float endgameTimer = 0f;

    public int Nudges { get; private set; }
    public bool AllLimitsReached => allLimitsReached;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        // The on-screen difficulty messages (built at runtime, no scene setup)
        if (FindObjectOfType<DifficultyMessageHud>() == null)
            gameObject.AddComponent<DifficultyMessageHud>();

        isDifficultyProgressing = false;
    }

    /// <summary>Called by StageControl once the stage's starting values are in place.</summary>
    public void Initialize(StageControl control, StagePacing stagePacing)
    {
        stageControl = control;
        pacing = stagePacing ?? new StagePacing();
        tracks.Clear();
        allLimitsReached = false;
        difficultyTimer = 0f;
        endgameTimer = 0f;
        Nudges = 0;

        if (stageControl == null) return;
        StageControl sc = stageControl;

        // Messages: first one when the value grows, second when it shrinks (a smaller interval = more often)
        Add("Platform interval", pacing.platformInterval, () => sc.platformSpawnInterval, v => sc.platformSpawnInterval = v,
            "Platforms appear less often!", "Platforms appear more often!");
        Add("Platform lane chance", pacing.platformLaneChance, () => sc.currentPlatformSpawnChance, v => sc.currentPlatformSpawnChance = v,
            "More platforms at once!", "Fewer platforms at once!");
        Add("Enemy interval", pacing.enemyInterval, () => sc.enemySpawnInterval, v => sc.enemySpawnInterval = v,
            "Enemies appear less often!", "Enemies appear more often!");
        Add("Enemy chance", pacing.enemyChance, () => sc.enemySpawnChance, v => sc.enemySpawnChance = v,
            "Enemies are more likely to appear!", "Enemies are less likely to appear!");
        Add("Max enemies", pacing.maxEnemies, () => sc.maxEnemies, v => sc.maxEnemies = Mathf.RoundToInt(v),
            "More enemies at once!", "Fewer enemies at once!");
        Add("Boss max health", pacing.bossMaxHealth, () => sc.bossMaxHealth, v => sc.bossMaxHealth = Mathf.RoundToInt(v),
            "Bosses get tougher!", "Bosses get weaker!");

        foreach (var spawn in sc.PlatformSpawns)
        {
            var s = spawn;
            string name = Name(s.definition);
            Add($"{name} platform chance", s.range, () => s.chance, v => s.chance = v,
                $"More {Plural(name)}!", $"Fewer {Plural(name)}!");
        }
        foreach (var spawn in sc.ObstacleSpawns)
        {
            var s = spawn;
            string name = Name(s.definition);
            Add($"{name} chance", s.range, () => s.chance, v => s.chance = v,
                $"More {Plural(name)}!", $"Fewer {Plural(name)}!");
        }
    }

    private void Add(string name, DifficultyRange range, Func<float> get, Action<float> set, string messageUp, string messageDown)
    {
        if (range == null || range.step == 0f) return; // Constant: nothing to ramp
        tracks.Add(new Track { name = name, range = range, get = get, set = set, messageUp = messageUp, messageDown = messageDown });
    }

    private static string Name(ContentDefinition definition) => definition != null ? definition.DisplayName : "?";

    // "Wall" -> "Walls", "Fragile Platform" -> "Fragile Platforms"
    private static string Plural(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        if (name.EndsWith("s") || name.EndsWith("x") || name.EndsWith("ch") || name.EndsWith("sh")) return name + "es";
        if (name.EndsWith("y") && name.Length > 1 && "aeiou".IndexOf(name[name.Length - 2]) < 0) return name.Substring(0, name.Length - 1) + "ies";
        return name + "s";
    }

    void Update()
    {
        if (!isDifficultyProgressing || pacing == null || stageControl == null) return;

        if (!allLimitsReached)
        {
            difficultyTimer += Time.deltaTime;
            if (difficultyTimer >= pacing.difficultyInterval)
            {
                difficultyTimer = 0f;
                IncreaseDifficulty();
            }
        }
        else
        {
            endgameTimer += Time.deltaTime;
            if (endgameTimer >= pacing.endgameInterval)
            {
                endgameTimer = 0f;
                IncreaseEndgameDifficulty();
            }
        }
    }

    // Step ONE random value that can still change
    private void IncreaseDifficulty()
    {
        var open = tracks.FindAll(t => !t.IsMaxed);
        if (open.Count == 0)
        {
            allLimitsReached = true;
            Debug.Log("ALL DIFFICULTY LIMITS REACHED! Entering endgame difficulty mode - platform speed will increase infinitely!");
            DifficultyChanged?.Invoke(endgameStartMessage);
            return;
        }

        Track track = open[UnityEngine.Random.Range(0, open.Count)];
        track.Step();
        Nudges++;

        if (logChanges)
            Debug.Log($"Difficulty: {track.name} → {track.get():0.##}");
        DifficultyChanged?.Invoke(track.Message);
    }

    // Endgame: keep making platforms faster (in whichever direction they scroll)
    private void IncreaseEndgameDifficulty()
    {
        float speed = stageControl.platformScrollSpeed;
        float direction = speed < 0f ? -1f : 1f;
        stageControl.platformScrollSpeed = speed + direction * pacing.endgameSpeedStep;

        if (logChanges)
            Debug.Log($"ENDGAME: Platform speed → {stageControl.platformScrollSpeed:F2} (increasing every {pacing.endgameInterval}s)");
        DifficultyChanged?.Invoke(endgameMessage);
    }

    // Call this when an Intense phase (boss fight / Highway Run) starts
    public void PauseDifficultyProgression()
    {
        isDifficultyProgressing = false;
        Debug.Log("Difficulty progression paused (Intense phase)");
    }

    // Call this when it ends
    public void ResumeDifficultyProgression()
    {
        isDifficultyProgressing = true;
        difficultyTimer = 0f; // Reset timer
        Debug.Log("Difficulty progression resumed");
    }
}
