using UnityEngine;

/// <summary>
/// One collectible Dust: a spinning sprite floating up and down, trailing semi-transparent pastel rainbow dust.
/// Built in code by <see cref="Create"/> (DustSpawner); scrolls with the platforms through ScrollingObject,
/// so it speeds up on the Highway too. Touching it collects it: CollectDust tasks (20 Dust = 1 Shard).
/// </summary>
public class DustCollectible : MonoBehaviour
{
    /// <summary>A Dust was collected (for HUD counters etc.).</summary>
    public static event System.Action<DustCollectible> Collected;

    private DustSettings settings;
    private Transform visual;
    private ParticleSystem trail;
    private float phase;
    private bool collected;

    // ===== BUILDING =====

    /// <summary>Builds a Dust at the position, scrolling at scrollSpeed until destroyX.</summary>
    public static DustCollectible Create(DustSettings settings, Vector3 position, float scrollSpeed, float destroyX)
    {
        var root = new GameObject("Dust");
        root.transform.position = position;

        var rb = root.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        root.AddComponent<ScrollingObject>().Init(scrollSpeed, destroyX);

        // Visual child: spins and bobs, carries the pickup collider and the trail
        var visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(root.transform, false);

        var sr = visualGo.AddComponent<SpriteRenderer>();
        sr.sprite = settings.sprite;
        sr.sortingOrder = settings.sortingOrder;
        float spriteWidth = settings.sprite != null ? settings.sprite.bounds.size.x : 1f;
        float scale = spriteWidth > 0.0001f ? settings.size / spriteWidth : 1f;
        visualGo.transform.localScale = new Vector3(scale, scale, 1f);

        var col = visualGo.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = settings.collectRadius / Mathf.Max(0.0001f, scale);

        var dust = root.AddComponent<DustCollectible>();
        dust.settings = settings;
        dust.visual = visualGo.transform;
        dust.phase = Random.value * Mathf.PI * 2f;
        dust.trail = AttachTrail(settings, visualGo.transform);
        return dust;
    }

    // ===== LOOK =====

    void Update()
    {
        if (visual == null || collected) return;

        phase += Time.deltaTime * settings.bobSpeed * Mathf.PI * 2f;
        visual.localPosition = new Vector3(0f, Mathf.Sin(phase) * settings.bobHeight, 0f);
        visual.localRotation = Quaternion.Euler(0f, 0f, visual.localEulerAngles.z - settings.spinSpeed * Time.deltaTime);
    }

    // ===== COLLECTING =====

    // The trigger is on the Visual child; its events reach this Rigidbody's object
    void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || other.GetComponentInParent<Movement>() == null) return;
        Collect();
    }

    private void Collect()
    {
        collected = true;

        if (GameSession.CurrentRun != null) GameSession.CurrentRun.dustCollected++;
        PlayerProgress.Report(TaskType.CollectDust); // "Collect 20 Dust" tasks

        if (settings.collectSounds != null && settings.collectSounds.Length > 0)
            AudioManager.Instance?.PlayRandomClip(settings.collectSounds);

        Burst(settings, visual.position);
        ReleaseTrail();
        Collected?.Invoke(this);
        Destroy(gameObject);
    }

    // The trail's particles stay a moment after the Dust is gone (scrolled off or collected)
    void OnDestroy()
    {
        if (gameObject.scene.isLoaded) ReleaseTrail(); // Not while the scene itself is unloading
    }

    private void ReleaseTrail()
    {
        if (trail == null) return;
        trail.transform.SetParent(null, true);
        trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(trail.gameObject, 3f);
        trail = null;
    }

    // ===== PARTICLES =====

    private static ParticleSystem AttachTrail(DustSettings settings, Transform target)
    {
        GameObject go;
        if (settings.trailParticlesPrefab != null)
        {
            go = Instantiate(settings.trailParticlesPrefab, target);
            go.transform.localPosition = Vector3.zero;
        }
        else
        {
            go = new GameObject("RainbowDust");
            go.transform.SetParent(target, false);
            BuildRainbow(go, settings, settings.size * 0.35f, loop: true);
        }

        // World scale 1 (undo the sprite's scale), so particle sizes are in world units
        Vector3 s = target.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, s.x), 1f / Mathf.Max(0.0001f, s.y), 1f);

        ParticleSystem main = go.GetComponentInChildren<ParticleSystem>();
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
        return main;
    }

    private static void Burst(DustSettings settings, Vector3 position)
    {
        GameObject go;
        if (settings.collectParticlesPrefab != null)
        {
            go = Instantiate(settings.collectParticlesPrefab, position, Quaternion.identity);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
        }
        else
        {
            go = new GameObject("DustBurst");
            go.transform.position = position;
            BuildRainbow(go, settings, settings.size * 0.2f, loop: false).Play();
        }
        Destroy(go, 5f);
    }

    // Semi-transparent pastel rainbow specks drifting up (loop = trail, else a single burst)
    private static ParticleSystem BuildRainbow(GameObject go, DustSettings settings, float radius, bool loop)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = loop;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = loop ? new ParticleSystem.MinMaxCurve(0.7f, 1.3f) : new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = loop ? new ParticleSystem.MinMaxCurve(0.1f, 0.5f) : new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(settings.size * 0.08f, settings.size * 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(PastelRainbow(settings.particleAlpha)) { mode = ParticleSystemGradientMode.RandomColor };
        main.gravityModifier = loop ? -0.1f : 0.2f; // Trail drifts up, the burst settles
        main.simulationSpace = ParticleSystemSimulationSpace.World; // Trails behind as it scrolls
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = loop ? 60 : Mathf.Max(1, settings.collectBurst);

        var emission = ps.emission;
        if (loop)
        {
            emission.rateOverTime = settings.particleRate;
        }
        else
        {
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, settings.collectBurst)) });
        }

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(0.05f, radius);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        // Fades in quickly, out slowly (alpha multiplies the start color's)
        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = SmokePuff.SoftMaterial;
        renderer.sortingOrder = settings.sortingOrder - 1; // Behind the collectible

        if (loop) ps.Play();
        return ps;
    }

    // Pastel red → orange → yellow → green → blue → violet; each particle picks a random color along it
    private static Gradient PastelRainbow(float alpha)
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.70f, 0.75f), 0f),
                new GradientColorKey(new Color(1f, 0.85f, 0.65f), 0.2f),
                new GradientColorKey(new Color(1f, 0.98f, 0.70f), 0.4f),
                new GradientColorKey(new Color(0.72f, 1f, 0.78f), 0.6f),
                new GradientColorKey(new Color(0.70f, 0.85f, 1f), 0.8f),
                new GradientColorKey(new Color(0.85f, 0.72f, 1f), 1f)
            },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 1f) });
        return g;
    }
}
