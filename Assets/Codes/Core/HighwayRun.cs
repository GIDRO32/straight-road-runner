using System.Collections;
using UnityEngine;

/// <summary>
/// Highway Run: one of the two Intense phases (the other is a boss fight). BossDirector decides when it starts and ends;
/// this component makes the world faster and shows the messages.
/// - Entering: the red warning, while platforms, backgrounds, the floor and decorations smoothly speed up
///   (like the car behind the player suddenly accelerating) and platform rows spawn more often, so the gaps stay the same.
/// - Leaving (the highway song ended): the blue message, while everything smoothly slows back down.
/// Speeds go through WorldSpeed, so anything scrolling with ScrollingObject follows automatically.
/// Added automatically next to BossDirector; tweak the values on it in Play mode, or add it to the StageControl object yourself.
/// </summary>
public class HighwayRun : MonoBehaviour
{
    [Header("Speed")]
    [Tooltip("Scroll speed of platforms, backgrounds, floor and decorations on the highway")]
    public float speedMultiplier = 1.5f;
    [Tooltip("How much more often platform rows spawn on the highway")]
    public float spawnRateMultiplier = 1.5f;
    [Tooltip("Seconds to reach highway speed")]
    public float speedUpTime = 2.5f;
    [Tooltip("Seconds to get back to regular speed")]
    public float slowDownTime = 2.5f;

    [Header("Entering")]
    public string enterTitle = "Warning!";
    [TextArea] public string enterText = "You're entering the highway.\nMovement speed increased.";
    public Color enterColor = new Color(0.9f, 0.08f, 0.08f, 1f);

    [Header("Leaving")]
    [Tooltip("Empty = only the text below, centered")]
    public string exitTitle = "";
    [TextArea] public string exitText = "You're now leaving the highway.\nRegular speed restored.";
    public Color exitColor = new Color(0.2f, 0.55f, 1f, 1f);

    [Header("Message Timing")]
    public float messageFadeIn = 0.6f;
    public float messageHold = 2.2f;
    public float messageFadeOut = 0.5f;

    /// <summary>0 = regular speed, 1 = full highway speed.</summary>
    public float Blend { get; private set; }

    private Coroutine ramp;

    void Awake() => WorldSpeed.Reset();
    void OnDestroy() => WorldSpeed.Reset();

    /// <summary>Speeds up and shows the red warning. Finishes when the message is gone (the speed keeps ramping on its own).</summary>
    public IEnumerator Enter(BossHud hud)
    {
        RampTo(1f, speedUpTime);
        if (hud != null)
            yield return hud.PlayWarning(enterTitle, enterText, messageFadeIn, messageHold, messageFadeOut, enterColor);
    }

    /// <summary>Slows down and shows the blue message. Finishes when both are done.</summary>
    public IEnumerator Exit(BossHud hud)
    {
        RampTo(0f, slowDownTime);
        if (hud != null)
            yield return hud.PlayWarning(exitTitle, exitText, messageFadeIn, messageHold, messageFadeOut, exitColor);
        while (ramp != null) yield return null;
    }

    private void RampTo(float target, float duration)
    {
        if (ramp != null) StopCoroutine(ramp);
        ramp = StartCoroutine(Ramp(target, duration));
    }

    // Eases in and out from wherever the speed is now, so a speed change never jumps
    private IEnumerator Ramp(float target, float duration)
    {
        float from = Blend;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            Apply(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / duration)));
            yield return null;
        }
        Apply(target);
        ramp = null;
    }

    private void Apply(float blend)
    {
        Blend = blend;
        WorldSpeed.Set(Mathf.Lerp(1f, speedMultiplier, blend), Mathf.Lerp(1f, spawnRateMultiplier, blend));
    }
}
