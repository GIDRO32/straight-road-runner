using TMPro;
using UnityEngine;

/// <summary>
/// Shows a short line when the difficulty goes up ("Enemies appear more often!"):
/// it pops in at once, then slowly fades out. A new message replaces the old one.
/// Hidden when the player turns Difficulty Messages off in Settings.
/// Added automatically by DifficultyManager and builds its own text; to style it yourself,
/// put one in the scene and assign Label (a TMP text; a CanvasGroup is added to it if missing).
/// </summary>
public class DifficultyMessageHud : MonoBehaviour
{
    [Header("Look (for the built text)")]
    [Tooltip("Empty = the score text's font, else TMP's default font")]
    public TMP_FontAsset font;
    public Color color = new Color(1f, 0.82f, 0.3f, 1f);
    public float fontSize = 58f;
    [Tooltip("Position from the screen center (1920x1080 reference)")]
    public Vector2 position = new Vector2(0f, 200f);
    public Vector2 size = new Vector2(1300f, 110f);

    [Header("Animation")]
    [Tooltip("Seconds at full strength before fading")]
    public float holdTime = 0.35f;
    [Tooltip("Seconds to fade out")]
    public float fadeTime = 3f;
    [Tooltip("Starts this big and shrinks to normal size")]
    public float popScale = 1.2f;
    public float popTime = 0.15f;

    [Header("Optional (built if empty)")]
    public TMP_Text label;

    private CanvasGroup group;
    private float timer;
    private bool showing;

    void Awake()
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
        if (string.IsNullOrEmpty(message) || !GameSettings.DifficultyMessages || label == null) return;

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

    private void Build()
    {
        if (font == null && ScoreManager.Instance != null && ScoreManager.Instance.scoreText != null)
            font = ScoreManager.Instance.scoreText.font;
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var canvasGo = new GameObject("DifficultyMessageCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45; // Under the boss warnings (50)
        var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var go = new GameObject("DifficultyMessage", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvasGo.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = true;
        text.enableAutoSizing = true;
        text.fontSizeMin = 30f;
        text.fontSizeMax = fontSize;
        text.raycastTarget = false;
        text.outlineWidth = 0.2f;
        text.outlineColor = new Color32(0, 0, 0, 255);
        label = text;
    }
}
