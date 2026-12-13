using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// On-screen controls for phones, built in code when the player appears (StageControl adds it).
/// - Left: 8-way D-Pad (slide the thumb between arrows; diagonals press two, e.g. Up + Right).
/// - Right: Punch, Uppercut, Low Kick, plus up to 3 character buttons (CharacterDefinition ▸ Mobile Buttons).
/// - Anywhere else: gestures. Swipe left/right/up/down, hold one finger, hold two fingers.
/// Touches that start on real UI (Pause button, open panels) are left alone.
/// Feeds GameInput; the movement scripts decide what each control does for their character.
/// Look and layout: ContentDatabase ▸ Mobile Controls (empty icons = placeholders drawn here).
/// </summary>
[DefaultExecutionOrder(-200)] // Before the movement scripts read GameInput this frame
public class TouchControls : MonoBehaviour
{
    private enum TouchKind { Ignored, DPad, Button, Free }

    private class ButtonView
    {
        public GameControl control;
        public RectTransform rect;
        public Image background;
        public Graphic icon;
    }

    private class TouchState
    {
        public TouchKind kind;
        public ButtonView button;
        public Vector2 start;
        public Vector2 position;
        public float startTime;
        public bool swiped;
        public bool holding;
    }

    private struct Pointer
    {
        public int id;
        public Vector2 position;
        public TouchPhase phase;
    }

    private const int MouseId = -100;

    // Controls that are held (gestures that are one-off pulses aren't listed)
    private static readonly GameControl[] HeldControls =
    {
        GameControl.Left, GameControl.Right, GameControl.Up, GameControl.Down,
        GameControl.Punch, GameControl.Uppercut, GameControl.LowKick,
        GameControl.Special1, GameControl.Special2, GameControl.Special3,
        GameControl.Hold, GameControl.TwoFingerHold,
    };

    private MobileControlsSettings settings;
    private CharacterDefinition character;
    private TMP_FontAsset font;

    private Canvas canvas;
    private CanvasGroup group;
    private RectTransform safeArea;
    private Rect appliedSafeArea;
    private RectTransform dpad;
    private readonly List<ButtonView> dpadArrows = new List<ButtonView>();
    private readonly List<ButtonView> buttons = new List<ButtonView>();
    private readonly Dictionary<int, TouchState> touches = new Dictionary<int, TouchState>();
    private readonly List<Pointer> pointers = new List<Pointer>();
    private readonly bool[] held = new bool[System.Enum.GetValues(typeof(GameControl)).Length];

    /// <summary>Whether touch controls are used on this device (always on phones; in the Editor if Show In Editor).</summary>
    public static bool ShouldShow(MobileControlsSettings settings)
    {
        if (Application.isMobilePlatform) return true;
        return Application.isEditor && settings != null && settings.showInEditor;
    }

    /// <summary>Builds the controls for this character. Returns null on PC.</summary>
    public static TouchControls Create(CharacterDefinition character)
    {
        var db = ContentDatabase.Instance;
        MobileControlsSettings settings = db != null && db.mobileControls != null ? db.mobileControls : new MobileControlsSettings();
        if (!ShouldShow(settings)) return null;

        var existing = FindObjectOfType<TouchControls>();
        if (existing != null) Destroy(existing.gameObject);

        var go = new GameObject("TouchControls");
        var controls = go.AddComponent<TouchControls>();
        controls.settings = settings;
        controls.character = character;
        controls.Build();
        return controls;
    }

    void OnDestroy()
    {
        GameInput.ReleaseAllTouch();
        GameInput.TouchControlsActive = false;
    }

    // ===== INPUT =====

    void Update()
    {
        if (settings == null) return;
        FitSafeArea();

        bool active = Time.timeScale > 0f && (GameOverManager.Instance == null || !GameOverManager.Instance.IsGameOver);
        group.alpha = active ? 1f : 0f;
        GameInput.TouchControlsActive = active;
        if (!active)
        {
            touches.Clear();
            GameInput.ReleaseAllTouch();
            return;
        }

        ReadPointers();
        foreach (Pointer p in pointers)
        {
            if (p.phase == TouchPhase.Began) touches[p.id] = Classify(p);
            if (!touches.TryGetValue(p.id, out TouchState state)) continue;

            state.position = p.position;
            if (p.phase == TouchPhase.Ended || p.phase == TouchPhase.Canceled) touches.Remove(p.id);
            else if (state.kind == TouchKind.Free) UpdateGesture(state);
        }

        // What's held now
        for (int i = 0; i < held.Length; i++) held[i] = false;
        int holding = 0;
        foreach (TouchState state in touches.Values)
        {
            switch (state.kind)
            {
                case TouchKind.DPad: PressDPad(state.position); break;
                case TouchKind.Button: held[(int)state.button.control] = true; break;
                case TouchKind.Free: if (state.holding) holding++; break;
            }
        }
        held[(int)GameControl.Hold] = holding == 1;
        held[(int)GameControl.TwoFingerHold] = holding >= 2;

        foreach (GameControl control in HeldControls)
            GameInput.SetTouch(control, held[(int)control]);

        // Pressed look
        foreach (ButtonView view in dpadArrows) Tint(view, held[(int)view.control]);
        foreach (ButtonView view in buttons) Tint(view, held[(int)view.control]);
    }

    private void ReadPointers()
    {
        pointers.Clear();
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            pointers.Add(new Pointer { id = t.fingerId, position = t.position, phase = t.phase });
        }

        // Editor testing: the mouse is one finger
        if (Input.touchCount == 0 && Application.isEditor)
        {
            if (Input.GetMouseButtonDown(0))
                pointers.Add(new Pointer { id = MouseId, position = Input.mousePosition, phase = TouchPhase.Began });
            else if (Input.GetMouseButtonUp(0))
                pointers.Add(new Pointer { id = MouseId, position = Input.mousePosition, phase = TouchPhase.Ended });
            else if (Input.GetMouseButton(0))
                pointers.Add(new Pointer { id = MouseId, position = Input.mousePosition, phase = TouchPhase.Moved });
        }
    }

    private TouchState Classify(Pointer p)
    {
        var state = new TouchState { start = p.position, position = p.position, startTime = Time.unscaledTime };

        if (OverUi(p.position)) { state.kind = TouchKind.Ignored; return state; }

        // D-Pad: the whole pad area, a bit generous
        if (Vector2.Distance(p.position, ScreenCenter(dpad)) <= ScreenRadius(dpad) * 1.1f)
        {
            state.kind = TouchKind.DPad;
            return state;
        }

        foreach (ButtonView view in buttons)
        {
            if (Vector2.Distance(p.position, ScreenCenter(view.rect)) <= ScreenRadius(view.rect) * 1.15f)
            {
                state.kind = TouchKind.Button;
                state.button = view;
                return state;
            }
        }

        state.kind = TouchKind.Free;
        return state;
    }

    // Raycast ourselves: IsPointerOverGameObject misses touches on the frame they begin (we run before the EventSystem).
    // Our own canvas has no raycaster, so only the game's real UI counts.
    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private static bool OverUi(Vector2 screenPosition)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;
        var data = new PointerEventData(events) { position = screenPosition };
        uiHits.Clear();
        events.RaycastAll(data, uiHits);
        return uiHits.Count > 0;
    }

    private void PressDPad(Vector2 position)
    {
        Vector2 offset = position - ScreenCenter(dpad);
        float deadZone = ScreenRadius(dpad) * 0.18f;
        if (offset.magnitude < deadZone) return;

        Vector2 dir = offset.normalized;
        const float diagonal = 0.38f; // sin 22.5°: 8 equal slices
        if (dir.x < -diagonal) held[(int)GameControl.Left] = true;
        if (dir.x > diagonal) held[(int)GameControl.Right] = true;
        if (dir.y > diagonal) held[(int)GameControl.Up] = true;
        if (dir.y < -diagonal) held[(int)GameControl.Down] = true;
    }

    private void UpdateGesture(TouchState state)
    {
        if (state.swiped || state.holding) return;

        Vector2 moved = state.position - state.start;
        float elapsed = Time.unscaledTime - state.startTime;
        float swipeDistance = settings.swipeDistance * Screen.height;

        if (moved.magnitude >= swipeDistance)
        {
            if (elapsed <= settings.swipeMaxTime)
            {
                GameControl swipe = Mathf.Abs(moved.x) > Mathf.Abs(moved.y)
                    ? (moved.x < 0f ? GameControl.SwipeLeft : GameControl.SwipeRight)
                    : (moved.y > 0f ? GameControl.SwipeUp : GameControl.SwipeDown);
                GameInput.PulseTouch(swipe);
            }
            state.swiped = true; // Too slow for a swipe: just a drag, nothing happens
            return;
        }

        if (elapsed >= settings.holdDelay && moved.magnitude <= settings.holdTolerance * Screen.height)
            state.holding = true;
    }

    // ===== LAYOUT =====

    private void Build()
    {
        if (ScoreManager.Instance != null && ScoreManager.Instance.scoreText != null) font = ScoreManager.Instance.scoreText.font;
        if (font == null) font = TMP_Settings.defaultFontAsset;

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30; // Under the game's UI (40), so pause / game over panels cover it
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false; // Never steal touches from the real UI
        group.interactable = false;

        safeArea = NewRect("SafeArea", (RectTransform)transform);
        safeArea.anchorMin = Vector2.zero;
        safeArea.anchorMax = Vector2.one;
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        FitSafeArea();

        BuildDPad();

        Vector2 bottomRight = new Vector2(1f, 0f);
        AddButton(GameControl.Punch, "PUNCH", settings.punchIcon, bottomRight, settings.punchPosition, settings.buttonSize);
        AddButton(GameControl.Uppercut, "UPPER\nCUT", settings.uppercutIcon, bottomRight, settings.uppercutPosition, settings.buttonSize);
        AddButton(GameControl.LowKick, "LOW\nKICK", settings.lowKickIcon, bottomRight, settings.lowKickPosition, settings.buttonSize);

        // The character's extra buttons
        if (character != null && character.mobileButtons != null && settings.specialPositions != null)
        {
            int slots = Mathf.Min(3, Mathf.Min(character.mobileButtons.Length, settings.specialPositions.Length));
            for (int i = 0; i < slots; i++)
            {
                MobileButtonInfo info = character.mobileButtons[i];
                if (info == null) continue;
                AddButton(GameControl.Special1 + i, string.IsNullOrEmpty(info.label) ? $"S{i + 1}" : info.label,
                    info.icon, bottomRight, settings.specialPositions[i], settings.specialButtonSize);
            }
        }
    }

    private void BuildDPad()
    {
        float size = settings.dpadSpacing * 2f + settings.dpadButtonSize;
        dpad = NewRect("DPad", safeArea);
        dpad.anchorMin = dpad.anchorMax = Vector2.zero;
        dpad.anchoredPosition = settings.dpadCenter;
        dpad.sizeDelta = new Vector2(size, size);

        // Faint disc behind the arrows shows the whole touch area
        Image back = dpad.gameObject.AddComponent<Image>();
        back.sprite = CircleSprite();
        back.color = new Color(settings.buttonColor.r, settings.buttonColor.g, settings.buttonColor.b, settings.buttonColor.a * 0.35f);
        back.raycastTarget = false;

        AddArrow(GameControl.Up, new Vector2(0f, 1f), 0f);
        AddArrow(GameControl.Left, new Vector2(-1f, 0f), 90f);
        AddArrow(GameControl.Down, new Vector2(0f, -1f), 180f);
        AddArrow(GameControl.Right, new Vector2(1f, 0f), 270f);
    }

    private void AddArrow(GameControl control, Vector2 direction, float angle)
    {
        RectTransform rect = NewRect(control + "Arrow", dpad);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = direction * settings.dpadSpacing;
        rect.sizeDelta = Vector2.one * settings.dpadButtonSize;

        var view = new ButtonView { control = control, rect = rect };
        view.background = rect.gameObject.AddComponent<Image>();
        view.background.sprite = settings.buttonSprite != null ? settings.buttonSprite : CircleSprite();
        view.background.raycastTarget = false;

        RectTransform iconRect = NewRect("Icon", rect);
        iconRect.anchorMin = new Vector2(0.2f, 0.2f);
        iconRect.anchorMax = new Vector2(0.8f, 0.8f);
        iconRect.offsetMin = iconRect.offsetMax = Vector2.zero;
        iconRect.localEulerAngles = new Vector3(0f, 0f, angle);
        Image icon = iconRect.gameObject.AddComponent<Image>();
        icon.sprite = settings.dpadArrowIcon != null ? settings.dpadArrowIcon : ArrowSprite();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        view.icon = icon;

        dpadArrows.Add(view);
        Tint(view, false);
    }

    private void AddButton(GameControl control, string label, Sprite iconSprite, Vector2 anchor, Vector2 position, float size)
    {
        RectTransform rect = NewRect(control + "Button", safeArea);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = Vector2.one * size;

        var view = new ButtonView { control = control, rect = rect };
        view.background = rect.gameObject.AddComponent<Image>();
        view.background.sprite = settings.buttonSprite != null ? settings.buttonSprite : CircleSprite();
        view.background.raycastTarget = false;

        RectTransform iconRect = NewRect("Icon", rect);
        iconRect.anchorMin = new Vector2(0.15f, 0.15f);
        iconRect.anchorMax = new Vector2(0.85f, 0.85f);
        iconRect.offsetMin = iconRect.offsetMax = Vector2.zero;

        if (iconSprite != null)
        {
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = iconSprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            view.icon = icon;
        }
        else
        {
            // Placeholder: the move's name
            var text = iconRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = label;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = size * 0.22f;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            view.icon = text;
        }

        buttons.Add(view);
        Tint(view, false);
    }

    private void Tint(ButtonView view, bool pressed)
    {
        view.background.color = pressed ? settings.pressedColor : settings.buttonColor;
        if (view.icon != null)
        {
            Color c = settings.iconColor;
            if (!pressed) c.a *= 0.8f;
            view.icon.color = c;
        }
        view.rect.localScale = Vector3.one * (pressed ? 0.93f : 1f);
    }

    // Keep the controls inside the notch-free part of the screen
    private void FitSafeArea()
    {
        Rect area = Screen.safeArea;
        if (area == appliedSafeArea || safeArea == null || Screen.width <= 0 || Screen.height <= 0) return;
        appliedSafeArea = area;
        safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
    }

    private static Vector2 ScreenCenter(RectTransform rect)
    {
        return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
    }

    private static float ScreenRadius(RectTransform rect)
    {
        return rect.rect.width * 0.5f * rect.lossyScale.x;
    }

    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // ===== PLACEHOLDER SPRITES =====

    private static Sprite circle;
    private static Sprite CircleSprite()
    {
        if (circle != null) return circle;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
                float a = Mathf.Clamp01((1f - d) * c);                   // Soft edge
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.07f); // Brighter rim
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * Mathf.Lerp(0.55f, 1f, ring)));
            }
        tex.Apply();
        circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return circle;
    }

    private static Sprite arrow;
    private static Sprite ArrowSprite()
    {
        if (arrow != null) return arrow;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Triangle pointing up: wide at the bottom, a point at the top
                float v = (y + 0.5f) / size;
                float halfWidth = (1f - v) * 0.5f;
                float u = Mathf.Abs((x + 0.5f) / size - 0.5f);
                float a = v > 0.12f && v < 0.92f ? Mathf.Clamp01((halfWidth - u) * size) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        arrow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return arrow;
    }
}
