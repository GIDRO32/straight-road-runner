using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A button that switches an on/off option (GameSettings) and shows its state: "Difficulty Messages: On".
/// Reusable: set Setting Key, Label and Default Value for any new option.
/// </summary>
[RequireComponent(typeof(Button))]
public class SettingToggle : MonoBehaviour
{
    [Tooltip("PlayerPrefs key of the option (see GameSettings)")]
    public string settingKey = GameSettings.DifficultyMessagesKey;
    [Tooltip("Value before the player ever touches it (must match GameSettings)")]
    public bool defaultValue = true;

    [Header("Text")]
    public string label = "Difficulty Messages";
    public string onText = "On";
    public string offText = "Off";
    public Color onColor = new Color(0.55f, 1f, 0.55f, 1f);
    public Color offColor = new Color(1f, 0.5f, 0.5f, 1f);
    [Tooltip("Empty = the button's own text")]
    public TMP_Text text;

    public bool Value => GameSettings.GetBool(settingKey, defaultValue);

    void Awake()
    {
        if (text == null) text = GetComponentInChildren<TMP_Text>(true);
        GetComponent<Button>().onClick.AddListener(Toggle);
    }

    void OnEnable()
    {
        GameSettings.Changed += HandleChanged;
        Refresh();
    }

    void OnDisable()
    {
        GameSettings.Changed -= HandleChanged;
    }

    public void Toggle()
    {
        GameSettings.SetBool(settingKey, !Value);
    }

    private void HandleChanged(string key)
    {
        if (key == settingKey) Refresh();
    }

    public void Refresh()
    {
        if (text == null) return;
        bool on = Value;
        string hex = ColorUtility.ToHtmlStringRGB(on ? onColor : offColor);
        text.text = $"{label}: <color=#{hex}>{(on ? onText : offText)}</color>";
    }
}
