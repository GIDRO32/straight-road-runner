using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One claw of the Black Ink Crab. BlackInkCrab hands it one spot at a time (picked near the player right then):
/// 1. Travel: the open claw glides to the spot (eases in and out) at a speed BlackInkCrab picks for this strike.
///    The spot's red WarningCircle appears only Warning Time seconds before the claw gets there.
/// 2. Snap: as soon as it arrives, the claw snaps shut. Only this moment hurts, and only inside the Snap Zone.
/// 3. Hold, then it drifts back to the body (a new strike starts from wherever it is).
///
/// Positions are in the claw object's space (= the crab rig's space), so the claw follows the crab.
/// The arm is a chain of Segment copies stretched from the Shoulder to the Head (wrist).
/// </summary>
public class CrabClaw : MonoBehaviour
{
    public enum Phase { Idle, Travel, Snap, Hold, Retract }

    [Header("Rig")]
    [Tooltip("Pivot at the wrist. Its rotation 0 is the rest pose.")]
    public Transform head;
    [Tooltip("Hinge of the moving finger")]
    public Transform fingerPivot;
    [Tooltip("Where the arm leaves the body")]
    public Transform shoulder;
    [Tooltip("Arm segment, copied as needed when the claw reaches out")]
    public SpriteRenderer armSegment;
    [Tooltip("Angle of the segment sprite's long axis (degrees)")]
    public float armAxisAngle = 0f;
    [Tooltip("Length of the segment sprite along its axis (local units)")]
    public float armSegmentLength = 3.6f;
    [Tooltip("Between the fingers: the only part that hurts, at the moment of the snap")]
    public CircleCollider2D snapZone;

    [Header("Fingers (degrees, relative to the drawn pose)")]
    public float fingerIdleAngle = 0f;
    public float fingerOpenAngle = -12f;
    public float fingerClosedAngle = 20f;

    [Header("Reach (world units)")]
    [Tooltip("How far the snap point can get from the shoulder")]
    public float maxReach = 15f;
    [Tooltip("Max rotation of the claw away from its drawn direction")]
    public float maxTurn = 80f;

    [Header("Idle")]
    public float idleSway = 0.3f;
    public float idleSwaySpeed = 1.6f;

    [Header("Strike Timing (seconds; the travel speed comes from BlackInkCrab)")]
    [Tooltip("Shortest possible travel, however close the spot is")]
    public float minTravelTime = 0.25f;
    public float snapTime = 0.06f;
    public float holdTime = 0.2f;
    public float retractTime = 0.6f;
    [Tooltip("The spot's red circle appears this many seconds before the claw arrives. BlackInkCrab overrides it per phase.")]
    public float warningTime = 0.35f;
    public int circleSortingOrder = 40;

    [Header("Drawing")]
    [Tooltip("Added to the pincer's sorting orders while it attacks, so it's drawn over the crab's head and the player")]
    public int attackSortingBoost = 14;

    public Phase CurrentPhase { get; private set; } = Phase.Idle;
    /// <summary>Moving to a spot, snapping or holding (not idle or on its way back).</summary>
    public bool IsStriking => CurrentPhase == Phase.Travel || CurrentPhase == Phase.Snap || CurrentPhase == Phase.Hold;
    /// <summary>Anything but resting at the body.</summary>
    public bool IsBusy => CurrentPhase != Phase.Idle;
    public bool IsAttacking => CurrentPhase == Phase.Travel || CurrentPhase == Phase.Snap;
    /// <summary>The current strike has snapped (or there is none).</summary>
    public bool HasSnapped => CurrentPhase != Phase.Travel && CurrentPhase != Phase.Snap;

    private BlackInkCrab crab;
    private bool stopped;
    private float phaseTimer;

    private Vector3 target;        // World: the spot being struck
    private float targetRadius;
    private WarningCircle circle;
    private float travelTime;

    private Vector3 restPos;
    private float fingerRest;
    private Vector2 snapOffset;   // Snap point in head space
    private float restAngle;     // Direction wrist → snap point at rotation 0

    private float headAngle;
    private Vector3 travelFrom;              // Claw space (wrist)
    private float travelAngleFrom, travelAngleTo;
    private float travelFingerFrom;
    private Vector3 retractFrom;
    private float retractAngleFrom, retractFingerFrom;
    private float fingerAngle;
    private float swayPhase;

    private readonly List<SpriteRenderer> segments = new List<SpriteRenderer>();
    private SpriteRenderer[] renderers;
    private int[] baseOrders;
    private int armBaseOrder;

    public void Init(BlackInkCrab owner)
    {
        crab = owner;
    }

    void Awake()
    {
        restPos = head.localPosition;
        fingerRest = fingerPivot != null ? fingerPivot.localEulerAngles.z : 0f;
        if (snapZone != null)
        {
            Vector3 p = head.InverseTransformPoint(snapZone.transform.TransformPoint(snapZone.offset));
            snapOffset = new Vector2(p.x * head.localScale.x, p.y * head.localScale.y);
        }
        else snapOffset = Vector2.left;
        restAngle = Mathf.Atan2(snapOffset.y, snapOffset.x) * Mathf.Rad2Deg;
        fingerAngle = fingerIdleAngle;
        swayPhase = Random.value * 10f;

        if (armSegment != null)
        {
            segments.Add(armSegment);
            armBaseOrder = armSegment.sortingOrder;
        }

        // Only the pincer (palm + finger) is lifted while attacking; the arm keeps its order
        renderers = head.GetComponentsInChildren<SpriteRenderer>(true);
        baseOrders = new int[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseOrders[i] = renderers[i].sortingOrder;
    }

    // ===== CONTROL (from BlackInkCrab) =====

    /// <summary>
    /// Strike a spot (world position) now: the claw glides there at <paramref name="speed"/> world units per second
    /// (never faster than Min Travel Time) and snaps as soon as it arrives. Starts from wherever the claw is.
    /// </summary>
    public void Strike(Vector3 worldPoint, float radius, float speed)
    {
        if (stopped) return;
        PopCircle();

        target = ClampReach(worldPoint);
        targetRadius = radius;

        float distance = Vector2.Distance(SnapWorldPosition(), target);
        travelTime = Mathf.Max(minTravelTime, distance / Mathf.Max(0.01f, speed));

        travelFrom = head.localPosition;
        travelAngleFrom = headAngle;
        travelAngleTo = AngleToward(target);
        travelFingerFrom = fingerAngle;

        SetBoost(true);
        Enter(Phase.Travel);
        if (travelTime <= warningTime) ShowCircle();
    }

    /// <summary>Whether a spot (world) is within this claw's reach.</summary>
    public bool CanReach(Vector3 worldPoint, float margin = 0.3f)
    {
        return Vector2.Distance(shoulder.position, worldPoint) <= maxReach - margin;
    }

    /// <summary>Stop attacking for good (crab defeated): drop the spot and go back to rest.</summary>
    public void Stop()
    {
        stopped = true;
        PopCircle();
        if (CurrentPhase != Phase.Idle && CurrentPhase != Phase.Retract) StartRetract();
    }

    // ===== UPDATE =====

    void Update()
    {
        phaseTimer += Time.deltaTime;

        switch (CurrentPhase)
        {
            case Phase.Idle: UpdateIdle(); break;
            case Phase.Travel: UpdateTravel(); break;
            case Phase.Snap: UpdateSnap(); break;
            case Phase.Hold:
                if (phaseTimer >= holdTime) StartRetract();
                break;
            case Phase.Retract: UpdateRetract(); break;
        }

        ApplyPose();
    }

    void LateUpdate()
    {
        UpdateArm();
    }

    private void UpdateIdle()
    {
        float t = Time.time * idleSwaySpeed + swayPhase;
        head.localPosition = restPos + new Vector3(Mathf.Sin(t), Mathf.Cos(t * 1.3f) * 0.6f, 0f) * idleSway;
        headAngle = Mathf.Sin(t * 0.8f) * 4f;
        fingerAngle = fingerIdleAngle + Mathf.Sin(t * 1.7f) * 3f;
    }

    private void UpdateTravel()
    {
        float k = Mathf.Clamp01(phaseTimer / travelTime);

        // Turn toward the spot early, open up, and glide in (eases in and out, so it settles on the spot)
        headAngle = Mathf.LerpAngle(travelAngleFrom, travelAngleTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2f)));
        fingerAngle = Mathf.Lerp(travelFingerFrom, fingerOpenAngle, Mathf.Clamp01(k * 4f));
        Vector3 wristTo = ToLocal(target) - (Vector3)Rotate(snapOffset, headAngle);
        head.localPosition = Vector3.Lerp(travelFrom, wristTo, Mathf.SmoothStep(0f, 1f, k));

        // The circle shows up only shortly before the claw gets there
        if (travelTime - phaseTimer <= warningTime) ShowCircle();

        if (k >= 1f) Enter(Phase.Snap);
    }

    private void UpdateSnap()
    {
        // Stay on the spot (the crab may be bobbing) and snap shut right away
        head.localPosition = ToLocal(target) - (Vector3)Rotate(snapOffset, headAngle);
        fingerAngle = Mathf.MoveTowards(fingerAngle, fingerClosedAngle,
            Mathf.Abs(fingerClosedAngle - fingerOpenAngle) * Time.deltaTime / Mathf.Max(0.01f, snapTime));

        if (Mathf.Approximately(fingerAngle, fingerClosedAngle))
        {
            PopCircle();
            if (crab != null) crab.OnClawSnap(this, SnapWorldPosition(), SnapWorldRadius());
            Enter(Phase.Hold);
        }
    }

    private void StartRetract()
    {
        retractFrom = head.localPosition;
        retractAngleFrom = headAngle;
        retractFingerFrom = fingerAngle;
        Enter(Phase.Retract);
    }

    private void UpdateRetract()
    {
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phaseTimer / Mathf.Max(0.01f, retractTime)));
        head.localPosition = Vector3.Lerp(retractFrom, restPos, k);
        headAngle = Mathf.LerpAngle(retractAngleFrom, 0f, k);
        fingerAngle = Mathf.Lerp(retractFingerFrom, fingerIdleAngle, k);

        if (k >= 1f)
        {
            SetBoost(false);
            Enter(Phase.Idle);
        }
    }

    private void Enter(Phase phase)
    {
        CurrentPhase = phase;
        phaseTimer = 0f;
    }

    private void ShowCircle()
    {
        if (circle != null || stopped) return;
        circle = WarningCircle.Create(target, targetRadius, circleSortingOrder);
        circle.Lock();
    }

    private void PopCircle()
    {
        if (circle != null) circle.Pop();
        circle = null;
    }

    void OnDestroy()
    {
        if (circle != null) Destroy(circle.gameObject);
    }

    // ===== POSE =====

    // Claw rotation that points it from the shoulder toward a spot (world), within Max Turn
    private float AngleToward(Vector3 world)
    {
        Vector3 d = ToLocal(world) - shoulder.localPosition;
        if (d.sqrMagnitude < 0.0001f) return headAngle;
        float desired = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        return Mathf.Clamp(Mathf.DeltaAngle(restAngle, desired), -maxTurn, maxTurn);
    }

    private void ApplyPose()
    {
        head.localRotation = Quaternion.Euler(0f, 0f, headAngle);
        if (fingerPivot != null)
            fingerPivot.localRotation = Quaternion.Euler(0f, 0f, fingerRest + fingerAngle);
    }

    // Arm: segment copies evenly spaced from the shoulder to the wrist
    private void UpdateArm()
    {
        if (armSegment == null || shoulder == null) return;

        Vector3 a = shoulder.localPosition;
        Vector3 b = head.localPosition;
        Vector3 d = b - a;
        float length = d.magnitude;
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        int count = Mathf.Max(1, Mathf.CeilToInt((length - armSegmentLength * 0.2f) / (armSegmentLength * 0.8f)));
        while (segments.Count < count) AddSegment();

        for (int i = 0; i < segments.Count; i++)
        {
            bool on = i < count;
            segments[i].enabled = on;
            if (!on) continue;

            Vector3 p = a + d * ((i + 0.5f) / count);
            Transform t = segments[i].transform;
            t.position = transform.TransformPoint(p);
            t.rotation = transform.rotation * Quaternion.Euler(0f, 0f, angle - armAxisAngle);
        }
    }

    private void AddSegment()
    {
        SpriteRenderer copy = Instantiate(armSegment, armSegment.transform.parent);
        copy.name = armSegment.name + " " + segments.Count;
        copy.sortingOrder = armBaseOrder;
        segments.Add(copy);
    }

    private void SetBoost(bool on)
    {
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null)
                renderers[i].sortingOrder = baseOrders[i] + (on ? attackSortingBoost : 0);
    }

    // ===== HELPERS =====

    public Vector3 SnapWorldPosition() => head.TransformPoint(snapOffset.x / head.localScale.x, snapOffset.y / head.localScale.y, 0f);

    public float SnapWorldRadius()
    {
        if (snapZone == null) return 1f;
        return snapZone.radius * Mathf.Abs(snapZone.transform.lossyScale.x);
    }

    private Vector3 ToLocal(Vector3 world)
    {
        Vector3 p = transform.InverseTransformPoint(world);
        p.z = 0f;
        return p;
    }

    // World point, kept within reach of the shoulder
    private Vector3 ClampReach(Vector3 world)
    {
        Vector3 from = shoulder.position;
        Vector3 d = world - from;
        d.z = 0f;
        return d.magnitude > maxReach ? from + d.normalized * maxReach : new Vector3(world.x, world.y, from.z);
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
    }
}
