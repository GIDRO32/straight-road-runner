using System;
using UnityEngine;

/// <summary>
/// Player options that aren't volume (those live in VolumeSettings). Saved in PlayerPrefs.
/// To add an option: add a key + property here, then put a SettingToggle with that key in the Settings panel.
/// </summary>
public static class GameSettings
{
    public const string DifficultyMessagesKey = "Setting_DifficultyMessages";

    /// <summary>Fired with the key of the option that changed.</summary>
    public static event Action<string> Changed;

    /// <summary>Show "Enemies appear more often!" etc. when the difficulty goes up. On by default.</summary>
    public static bool DifficultyMessages
    {
        get => GetBool(DifficultyMessagesKey, true);
        set => SetBool(DifficultyMessagesKey, value);
    }

    public static bool GetBool(string key, bool defaultValue)
    {
        return PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) != 0;
    }

    public static void SetBool(string key, bool value)
    {
        PlayerPrefs.SetInt(key, value ? 1 : 0);
        PlayerPrefs.Save();
        Changed?.Invoke(key);
    }
}
