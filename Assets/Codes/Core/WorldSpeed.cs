using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Global speed of the scrolling world (platforms, backgrounds, floor, decorations).
/// Every ScrollingObject multiplies its speed by <see cref="Multiplier"/> each physics step, so objects
/// already on screen speed up too; StageControl spawns platform rows <see cref="SpawnRateMultiplier"/> times as often.
/// The camera doesn't move, so this is what makes the world look faster (Highway Run).
/// Back to 1 on every scene load.
/// </summary>
public static class WorldSpeed
{
    public static float Multiplier { get; private set; } = 1f;
    public static float SpawnRateMultiplier { get; private set; } = 1f;

    public static void Set(float speedMultiplier, float spawnRateMultiplier)
    {
        Multiplier = Mathf.Max(0f, speedMultiplier);
        SpawnRateMultiplier = Mathf.Max(0f, spawnRateMultiplier);
    }

    public static void Reset() => Set(1f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        Reset();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Reset();
}
