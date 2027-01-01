using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Testing only (TestScene): on-screen buttons to summon a boss from the ContentDatabase right away.
/// "&lt;" / "&gt;" pick the boss, "Summon" brings it in, "Defeat" / "Remove" end it.
/// With a running BossDirector (stage scenes) the fight goes through it, warning and music included;
/// otherwise the boss is spawned directly with Test Health, and the BossHud shows its health bar.
/// </summary>
public class BossTestButton : MonoBehaviour
{
    [Tooltip("Boss health when there's no StageControl to take Boss Max Health from")]
    public int testHealth = 50;
    [Tooltip("Where the boss is created when there's no BossDirector (bosses usually place themselves)")]
    public Vector3 spawnPosition = new Vector3(25f, 0f, 0f);
    [Tooltip("Button size at 720 pixels of screen height (scales with the screen)")]
    public Vector2 buttonSize = new Vector2(220f, 44f);
    public int fontSize = 18;

    private int selected;
    private BossBase spawned;
    private BossHud hud;
    private GUIStyle buttonStyle, labelStyle;

    void OnEnable() => BossBase.BossDefeated += HandleDefeated;
    void OnDisable() => BossBase.BossDefeated -= HandleDefeated;

    private static IReadOnlyList<BossDefinition> Bosses =>
        ContentDatabase.Instance != null ? ContentDatabase.Instance.Bosses : null;

    private BossBase ActiveBoss
    {
        get
        {
            if (spawned != null) return spawned;
            return BossDirector.Instance != null ? BossDirector.Instance.ActiveBoss : null;
        }
    }

    void OnGUI()
    {
        float scale = Screen.height / 720f;
        float w = buttonSize.x * scale, h = buttonSize.y * scale, pad = 10f * scale;
        if (buttonStyle == null)
        {
            buttonStyle = new GUIStyle(GUI.skin.button);
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        }
        buttonStyle.fontSize = labelStyle.fontSize = Mathf.RoundToInt(fontSize * scale);

        // Top right corner
        float x = Screen.width - w - pad, y = pad;

        var bosses = Bosses;
        if (bosses == null || bosses.Count == 0)
        {
            GUI.Label(new Rect(x, y, w, h), "No bosses in ContentDatabase", labelStyle);
            return;
        }
        selected = Mathf.Clamp(selected, 0, bosses.Count - 1);
        BossDefinition boss = bosses[selected];

        // Boss picker
        if (bosses.Count > 1)
        {
            if (GUI.Button(new Rect(x, y, h, h), "<", buttonStyle)) selected = (selected + bosses.Count - 1) % bosses.Count;
            if (GUI.Button(new Rect(x + w - h, y, h, h), ">", buttonStyle)) selected = (selected + 1) % bosses.Count;
            GUI.Label(new Rect(x + h, y, w - 2f * h, h), boss.DisplayName, labelStyle);
            y += h + pad * 0.5f;
        }

        BossBase active = ActiveBoss;
        bool directorBusy = BossDirector.Instance != null && BossDirector.Instance.IsFightInProgress;

        if (active == null)
        {
            GUI.enabled = !directorBusy && boss.prefab != null;
            if (GUI.Button(new Rect(x, y, w, h), "Summon " + boss.DisplayName, buttonStyle)) Summon(boss);
            GUI.enabled = true;
        }
        else
        {
            if (GUI.Button(new Rect(x, y, w * 0.5f - pad * 0.25f, h), "Defeat", buttonStyle))
                active.Defeat();
            if (GUI.Button(new Rect(x + w * 0.5f + pad * 0.25f, y, w * 0.5f - pad * 0.25f, h), "Remove", buttonStyle))
                Remove(active);
        }
    }

    private void Summon(BossDefinition boss)
    {
        // Stage scene: the full fight (warning, music, frozen spawning)
        if (BossDirector.Instance != null && BossDirector.Instance.isActiveAndEnabled)
        {
            BossDirector.Instance.StartFight(boss);
            return;
        }

        GameObject obj = Instantiate(boss.prefab, spawnPosition, Quaternion.identity);
        spawned = obj.GetComponent<BossBase>();
        if (spawned == null)
        {
            Debug.LogError($"BossTestButton: Prefab of boss '{boss.id}' has no BossBase component!");
            Destroy(obj);
            return;
        }

        spawned.Init(boss);
        StageControl stage = FindObjectOfType<StageControl>();
        spawned.SetMaxHealth(stage != null ? stage.bossMaxHealth : testHealth);

        if (hud == null) hud = FindObjectOfType<BossHud>();
        if (hud == null) hud = new GameObject("BossHud").AddComponent<BossHud>();
        hud.ShowBoss(spawned);
    }

    private void Remove(BossBase boss)
    {
        if (boss == spawned)
        {
            spawned = null;
            if (hud != null) hud.HideBoss();
        }
        Destroy(boss.gameObject); // BossDirector notices a vanished boss and ends the fight
    }

    private void HandleDefeated(BossBase boss)
    {
        if (boss != spawned) return;
        spawned = null;
        if (hud != null) hud.HideBoss();
    }
}
