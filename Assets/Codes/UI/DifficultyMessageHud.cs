using TMPro;
using UnityEngine;

/// <summary>
/// Shows a short line when the difficulty goes up ("Enemy spawn chance increased to 45%")
/// right under the score counter: it pops in at once, then slowly fades out. A new message replaces the old one.
/// Hidden when the player turns Difficulty Messages off in Settings.
/// Added automatically by DifficultyManager and builds its own text; to style it yourself,
/// put one in the scene and assign Label (a TMP text; a CanvasGroup is added to it if missing).
/// </summary>
public class DifficultyMessageHud : MonoBehaviour
{
    [Header("Look (for the built text)")]
    [Tooltip("Empty = the score text's font and outline, else TMP's default font")]
    public TMP_FontAsset font;
    public Color color = new Color(1f, 0.82f, 0.3f, 1f);
    public float fontSize = 34f;
    [Tooltip("Smallest size when a long message has to shrink to fit")]
    public float minFontSize = 22f;
    [Tooltip("Outline thickness when the score's outline can't be borrowed")]
    public float outlineWidth = 0.3f;
    public Color outlineColor = Color.black;

    [Header("Placement")]
    [Tooltip("Put the message right under the score counter (same left edge and width)")]
    public bool belowScore = true;
    [Tooltip("Space between the score and the message")]
    public float gap = 4f;
    public float height = 50f;
    [Tooltip("Used when there's no score text: position from the top left corner (1920x1080 reference)")]
    public Vector2 fallbackPosition = new Vector2(60f, -220f);
    public float fallbackWidth = 800f;

    [Header("Animation")]
    [Tooltip("Seconds at full strength before fading")]
    public float holdTime = 0.35f;
    [Tooltip("Seconds to fade out")]
    public float fadeTime = 3f;
    [Tooltip("Starts this big and shrinks to normal size")]
    public float popScale = 1.08f;
    public float popTime = 0.15f;

    [Header("Optional (built if empty)")]
    public TMP_Text label;

    private CanvasGroup group;
    private float timer;
    private bool showing;

    // Start, not Awake: the score text has to be known first
    void Start()
    {
        if (label == null) Build();
        group = label.GetComponent<CanvasGroup>();
        if (group == null) group = label.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;
    }

    void OnEnable()
    {
        DifficultyManager.DifficultyChanged += Show;
        GameSettings.Changed += HandleSettingChanged;
    }

    void OnDisable()
    {
        DifficultyManager.DifficultyChanged -= Show;
        GameSettings.Changed -= HandleSettingChanged;
    }

    public void Show(string message)
    {
        if (string.IsNullOrEmpty(message) || !GameSettings.DifficultyMessages || label == null || group == null) return;

        label.text = message;
        timer = 0f;
        showing = true;
        group.alpha = 1f;
        label.rectTransform.localScale = Vector3.one * popScale;
    }

    public void Hide()
    {
        showing = false;
        if (group != null) group.alpha = 0f;
        if (label != null) label.rectTransform.localScale = Vector3.one;
    }

    private void HandleSettingChanged(string key)
    {
        if (key == GameSettings.DifficultyMessagesKey && !GameSettings.DifficultyMessages) Hide();
    }

    void Update()
    {
        if (!showing) return;

        timer += Time.deltaTime;
        float pop = popTime > 0f ? Mathf.Clamp01(timer / popTime) : 1f;
        label.rectTransform.localScale = Vector3.one * Mathf.Lerp(popScale, 1f, Mathf.SmoothStep(0f, 1f, pop));

        float fade = fadeTime > 0f ? Mathf.Clamp01((timer - holdTime) / fadeTime) : 1f;
        group.alpha = 1f - fade * fade; // Slow at first, then gone
        if (fade >= 1f) Hide();
    }

    // ===== DEFAULT LAYOUT =====

    private void Build()
    {
        TMP_Text score = ScoreManager.Instance != null ? ScoreManager.Instance.scoreText : null;
        if (font == null && score != null) font = score.font;
        if (font == null) font = TMP_Settings.defaultFontAsset;

        RectTransform rt;
        if (belowScore && score != null)
        {
            // A sibling of the score text, same anchors, pivot, left edge and width, just below it
            RectTransform s = score.rectTransform;
            rt = NewRect(s.parent);
            rt.anchorMin = s.anchorMin;
            rt.anchorMax = s.anchorMax;
            rt.pivot = s.pivot;
            rt.sizeDelta = new Vector2(s.sizeDelta.x, height);
            float scoreHeight = s.rect.height;
            rt.anchoredPosition = new Vector2(s.anchoredPosition.x,
                s.anchoredPosition.y - scoreHeight * s.pivot.y - gap - height * (1f - s.pivot.y));
        }
        else
        {
            rt = NewRect(BuildCanvas());
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = fallbackPosition;
            rt.sizeDelta = new Vector2(fallbackWidth, height);
        }

        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;

        // Outline: borrow the score's outlined material when it uses the same font, else add one
        if (score != null && score.font == font && score.fontSharedMaterial != null
            && score.fontSharedMaterial.IsKeywordEnabled("OUTLINE_ON"))
        {
            text.fontSharedMaterial = score.fontSharedMaterial;
        }
        else
        {
            text.outlineWidth = outlineWidth;
            text.outlineColor = outlineColor;
        }

        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = minFontSize;
        text.fontSizeMax = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        label = text;
    }

    private RectTransform NewRect(Transform parent)
    {
        var go = new GameObject("DifficultyMessage", typeof(RectTransform));
        go.layer = parent != null ? parent.gameObject.layer : go.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private Transform BuildCanvas()
    {
        var canvasGo = new GameObject("DifficultyMessageCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45; // Under the boss warnings (50)
        var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand; // Whole 1920x1080 always fits (tablets too)
        return canvasGo.transform;
    }
}
