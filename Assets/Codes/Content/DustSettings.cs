using UnityEngine;

/// <summary>
/// Collectible Dust (ContentDatabase ▸ Dust). Shows up at random moments at a random height in the platform lanes,
/// scrolls with the platforms (Highway Run included) and counts toward CollectDust tasks when the player touches it.
/// </summary>
[System.Serializable]
public class DustSettings
{
    [Tooltip("Untick to stop Dust from appearing")]
    public bool enabled = true;

    [Header("Look")]
    public Sprite sprite;
    [Tooltip("Width of the collectible in world units")]
    public float size = 0.9f;
    [Tooltip("Degrees per second")]
    public float spinSpeed = 120f;
    [Tooltip("How far it floats up and down (world units)")]
    public float bobHeight = 0.25f;
    [Tooltip("Up-and-down floats per second")]
    public float bobSpeed = 0.7f;
    public int sortingOrder = 13;

    [Header("Rainbow Dust Particles")]
    [Tooltip("Opacity of the pastel particles")]
    [Range(0f, 1f)] public float particleAlpha = 0.55f;
    [Tooltip("Particles per second around the collectible")]
    public float particleRate = 18f;
    [Tooltip("Particles in the burst when it's collected")]
    public int collectBurst = 24;
    [Tooltip("Your own particle prefab trailing the collectible. Empty = built-in pastel rainbow dust.")]
    public GameObject trailParticlesPrefab;
    [Tooltip("Your own particle prefab played where it's collected. Empty = built-in pastel rainbow burst.")]
    public GameObject collectParticlesPrefab;

    [Header("Spawning")]
    [Tooltip("Seconds between two Dust (random in this range), counted from when the player appears")]
    public Vector2 spawnInterval = new Vector2(4f, 9f);
    [Tooltip("Raised this far above the platform lanes, so it floats where the player runs")]
    public float heightAboveLanes = 1.2f;

    [Header("Collecting")]
    [Tooltip("Pickup radius in world units")]
    public float collectRadius = 0.55f;
    [Tooltip("One random clip when collected. Empty = silent.")]
    public AudioClip[] collectSounds;
}
