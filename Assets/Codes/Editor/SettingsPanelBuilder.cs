using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static MenuUiKit;

/// <summary>
/// Turns the main menu Settings panel into a scrollable list with sections:
/// Tools > Straight Road Runner > Build Scrollable Settings (MainMenu scene open).
///   Audio     - the Volume and Sound sliders
///   Gameplay  - Difficulty Messages: On/Off
///   Progress  - Save / Load
///   Info      - Upcoming Features / How to play?
///   Credits   - a text you can edit in the scene
/// The existing sliders and buttons are MOVED (not rebuilt), so their look and wiring stay.
/// Adding more later: under SettingsScroll/Viewport/Content, duplicate a header and a row and change them;
/// the list lays itself out and scrolls. A row keeps its children where you put them (x), centered vertically,
/// and its height is the Preferred Height of its Layout Element.
/// Ctrl+Z undoes it.
/// </summary>
public static class SettingsPanelBuilder
{
    private const string Title = "Build Scrollable Settings";
    private const string ScrollName = "SettingsScroll";
    private const string ToggleName = "DifficultyMessagesToggle";

    [MenuItem("Tools/Straight Road Runner/Build Scrollable Settings")]
    private static void Build()
    {
        if (!TryGetMenu(Title, out MenuRefs refs)) return;
        if (refs.settingsPanel == null)
        {
            EditorUtility.DisplayDialog(Title, "Couldn't find Canvas/PanelCollection/Settings.", "OK");
            return;
        }

        Transform group = refs.settingsPanel.Find("MainFrame/Settings");
        if (group == null) group = refs.settingsPanel.Find("MainFrame");
        if (group == null)
        {
            EditorUtility.DisplayDialog(Title, "Couldn't find Settings/MainFrame.", "OK");
            return;
        }

        if (group.Find(ScrollName) != null)
        {
            EditorUtility.DisplayDialog(Title,
                "Settings is already scrollable.\n\nTo add a section: in SettingsScroll/Viewport/Content, duplicate a header " +
                "and a row (Ctrl+D), rename them and put your controls in the row.", "OK");
            return;
        }

        Undo.SetCurrentGroupName(Title);
        int undoGroup = Undo.GetCurrentGroup();
        ReadStyle(refs.canvas);

        // What's there now
        RectTransform groupRect = group.GetComponent<RectTransform>();
        Transform title = group.Find("Text (TMP)");
        Transform volume = group.Find("VolumeSlider");
        Transform sound = group.Find("SoundSlider");
        Transform features = group.Find("Button (Legacy)");
        Transform tutorial = group.Find("TutorialButton");
        Transform save = group.Find("SaveButton");
        Transform load = group.Find("LoadButton");

        var known = new HashSet<Transform> { title, volume, sound, features, tutorial, save, load };
        var others = new List<Transform>();
        foreach (Transform child in group)
            if (!known.Contains(child)) others.Add(child);

        // Scroll area: under the title, down to the bottom of the frame
        float top = groupRect.rect.height / 2f - 20f;
        if (title != null)
        {
            RectTransform t = title.GetComponent<RectTransform>();
            top = t.anchoredPosition.y - t.rect.height / 2f;
        }
        float bottom = -groupRect.rect.height / 2f + 25f;

        GameObject area = NewUI(ScrollName, group);
        Undo.RegisterCreatedObjectUndo(area, "Create " + ScrollName);
        SetRect(area, Center, Center, new Vector2(0f, (top + bottom) / 2f), new Vector2(groupRect.rect.width - 40f, top - bottom));
        RectTransform content = CreateScrollView(area, true, out _);
        MakeVerticalList(content, 12);
        content.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;

        // Sections
        Header(content, "Audio");
        Row(content, "VolumeRow", 140f, volume);
        Row(content, "SoundRow", 140f, sound);

        Header(content, "Gameplay");
        Row(content, "DifficultyMessagesRow", 140f, BuildToggle(group, save != null ? save : features));

        if (save != null || load != null)
        {
            Header(content, "Progress");
            Row(content, "SaveLoadRow", 150f, save, load);
        }

        if (features != null || tutorial != null)
        {
            Header(content, "Info");
            Row(content, "InfoRow", 150f, features, tutorial);
        }

        if (others.Count > 0)
        {
            Header(content, "More");
            foreach (Transform other in others)
            {
                RectTransform rt = other.GetComponent<RectTransform>();
                Row(content, other.name + "Row", Mathf.Max(100f, rt != null ? rt.rect.height + 10f : 0f), other);
            }
        }

        Header(content, "Credits");
        GameObject credits = NewUI("CreditsText", content);
        AddText(credits, "Made by Olexandr Danilchenko (GEEDRO)\n\nThanks for playing!", 40, TextAlignmentOptions.Center, Color.white, true);

        EditorSceneManager.MarkSceneDirty(group.gameObject.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = area;
        EditorUtility.DisplayDialog(Title,
            "Done. Settings now scrolls, with Audio, Gameplay, Progress, Info and Credits sections.\n\n" +
            "Edit the credits in SettingsScroll/Viewport/Content/CreditsText, then save the scene.", "OK");
    }

    private static void Header(RectTransform content, string text)
    {
        GameObject go = NewUI(text + "Header", content);
        AddText(go, text, 60, TextAlignmentOptions.Center, Gold, true);
        LayoutElement layout = go.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = 85f;
    }

    /// <summary>A fixed-height line of the list; the items keep their x position and size, centered vertically.</summary>
    private static void Row(RectTransform content, string name, float height, params Transform[] items)
    {
        GameObject row = NewUI(name, content);
        LayoutElement layout = row.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;

        foreach (Transform item in items)
        {
            if (item == null) continue;
            Undo.SetTransformParent(item, row.transform, "Move " + item.name);
            RectTransform rt = item.GetComponent<RectTransform>();
            Undo.RecordObject(item, "Move " + item.name);
            item.localScale = Vector3.one;
            item.localRotation = Quaternion.identity;
            if (rt == null) continue;
            float x = rt.anchoredPosition.x;
            rt.anchorMin = rt.anchorMax = Center;
            rt.anchoredPosition3D = new Vector3(x, 0f, 0f);
        }
    }

    /// <summary>"Difficulty Messages: On" - a copy of an existing settings button with a SettingToggle.</summary>
    private static Transform BuildToggle(Transform parent, Transform styleSource)
    {
        Button button;
        if (styleSource != null && styleSource.GetComponent<Button>() != null)
        {
            GameObject copy = Object.Instantiate(styleSource.gameObject, parent, false);
            copy.name = ToggleName;
            button = copy.GetComponent<Button>();
            while (button.onClick.GetPersistentEventCount() > 0)
                UnityEventTools.RemovePersistentListener(button.onClick, 0);
        }
        else
        {
            button = MakeButton(parent, ToggleName, "", Vector2.zero, Vector2.one, 50);
        }
        Undo.RegisterCreatedObjectUndo(button.gameObject, "Create " + ToggleName);

        SetRect(button.gameObject, Center, Center, Vector2.zero, new Vector2(950f, 130f));
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.enableWordWrapping = false;
            text.text = "Difficulty Messages: <color=#8CFF8C>On</color>";
        }

        SettingToggle toggle = button.gameObject.AddComponent<SettingToggle>();
        toggle.settingKey = GameSettings.DifficultyMessagesKey;
        toggle.label = "Difficulty Messages";
        toggle.defaultValue = true;
        toggle.text = text;
        return button.transform;
    }
}
