using UnityEngine;

/// <summary>
/// Spawns collectible Dust (ContentDatabase ▸ Dust) at random moments, at a random height in the platform lanes,
/// on the platform spawn side. It scrolls like a platform, so it speeds up on the Highway too.
/// Added automatically to the StageControl object when the player appears.
/// </summary>
public class DustSpawner : MonoBehaviour
{
    private StageControl stage;
    private DustSettings settings;
    private float timer;
    private bool running;

    public void Begin(StageControl stageControl)
    {
        stage = stageControl;
        var db = ContentDatabase.Instance;
        settings = db != null ? db.dust : null;
        running = stage != null && settings != null && settings.enabled;

        if (running && settings.sprite == null)
            Debug.LogWarning("DustSpawner: No Dust sprite set (ContentDatabase ▸ Dust ▸ Sprite).");

        timer = NextInterval();
    }

    void Update()
    {
        if (!running) return;
        if (GameOverManager.Instance != null && GameOverManager.Instance.IsGameOver) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        timer = NextInterval();
        Spawn();
    }

    // Testing: right-click the DustSpawner component in Play mode (it's on the StageControl object)
    [ContextMenu("Spawn Dust Now")]
    public void Spawn()
    {
        if (stage == null || settings == null) return;

        Vector3 position = new Vector3(stage.spawnX, RandomHeight(), 0f);
        DustCollectible.Create(settings, position, stage.platformScrollSpeed, stage.platformDestroyX);
    }

    // Anywhere between the lowest and highest platform lane, a bit above them
    private float RandomHeight()
    {
        float min = stage.minY, max = stage.maxY;
        if (stage.Ypositions != null && stage.Ypositions.Length > 0)
        {
            min = max = stage.Ypositions[0];
            foreach (float y in stage.Ypositions)
            {
                min = Mathf.Min(min, y);
                max = Mathf.Max(max, y);
            }
        }
        return Random.Range(min, max) + settings.heightAboveLanes;
    }

    private float NextInterval()
    {
        if (settings == null) return 1f;
        float a = Mathf.Max(0.1f, Mathf.Min(settings.spawnInterval.x, settings.spawnInterval.y));
        float b = Mathf.Max(a, Mathf.Max(settings.spawnInterval.x, settings.spawnInterval.y));
        return Random.Range(a, b);
    }
}
