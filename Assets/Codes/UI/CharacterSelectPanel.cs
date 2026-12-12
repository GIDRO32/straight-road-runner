using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Character selection: character grid on the left, artwork + name in the middle,
/// and an info wall on the right switching between Bio, Stats and Moveset.
/// The animated Menu Art is only for the title screen (MenuControl); this panel shows selectArtwork.
/// Characters come from ContentDatabase, so new CharacterDefinitions show up automatically.
/// Build the UI with Tools > Straight Road Runner > Build Character Select Panel.
/// </summary>
public class CharacterSelectPanel : MonoBehaviour
{
    public enum InfoTab { Bio, Stats, Moveset }

    [Header("Grid")]
    public Transform gridContent;
    [Tooltip("Inactive tile cloned for every character")]
    public ContentEntryView characterTileTemplate;
    public Color tileNormalColor = Color.white;
    public Color tileSelectedColor = new Color(1f, 0.82f, 0.3f, 1f);

    [Header("Middle: Artwork + Name")]
    public Image artworkImage;
    public TMP_Text characterNameText;

    [Header("Right: Info Wall")]
    public Button bioTabButton;
    public Button statsTabButton;
    public Button movesetTabButton;
    public Color tabActiveColor = new Color(1f, 0.82f, 0.3f, 1f);
    public Color tabInactiveColor = Color.white;
    public ScrollRect infoScroll;
    public Transform infoContent;

    [Header("Info Templates (inactive)")]
    public TMP_Text paragraphTemplate;
    public StatRowView statRowTemplate;
    public ContentEntryView moveEntryTemplate;
    public TMP_Text emptyTextTemplate;

    [Header("Stat Labels")]
    public string speedLabel = "Speed";
    public string jumpLabel = "Jump";
    public string sizeLabel = "Size";
    public string weightLabel = "Weight";
    public string staminaLabel = "Stamina";

    [Header("Texts")]
    public string noBioText = "No bio yet.";
    public string noMovesText = "No moves listed yet.";

    [Header("Moveset Controls")]
    [Tooltip("Label before the keyboard controls of a move")]
    public string pcLabel = "PC";
    [Tooltip("Label before the touch controls of a move")]
    public string mobileLabel = "Mobile";
    public Color controlsLabelColor = new Color(1f, 0.82f, 0.3f, 1f);

    [Header("Confirm")]
    [Tooltip("Optional: closes the panel (the selection is already saved on click). Unlocks locked characters.")]
    public Button confirmButton;
    public PanelManager panelManager;

    [Header("Locked Characters")]
    [Tooltip("Confirm button label for a locked character. {0} = price in Shards")]
    public string unlockFormat = "Unlock ({0} Shards)";
    public string notEnoughText = "Not enough Shards";
    [Tooltip("Shown on a selected locked tile: clicking it again unlocks it")]
    public string tileUnlockHint = "Unlock?";
    public string tileNotEnoughHint = "Not enough";

    private readonly List<CharacterDefinition> characters = new List<CharacterDefinition>();
    private readonly List<ContentEntryView> tiles = new List<ContentEntryView>();
    private readonly List<GameObject> infoRows = new List<GameObject>();
    private CharacterDefinition selected;
    private InfoTab currentTab = InfoTab.Bio;
    private bool initialized = false;
    private TMP_Text confirmLabel;
    private string confirmText;
    private float notEnoughUntil;

    public CharacterDefinition Selected => selected;

    // PanelManager deactivates the panel in Awake, so set up on first open instead
    void OnEnable()
    {
        if (!initialized)
            Initialize();

        PlayerProgress.Changed += RefreshLocks;
        Select(GameSession.SelectedCharacter);
    }

    void OnDisable()
    {
        PlayerProgress.Changed -= RefreshLocks;
    }

    void Update()
    {
        if (notEnoughUntil > 0f && Time.unscaledTime > notEnoughUntil)
        {
            notEnoughUntil = 0f;
            RefreshLocks();
        }
    }

    private void Initialize()
    {
        initialized = true;

        if (bioTabButton != null) bioTabButton.onClick.AddListener(() => ShowTab(InfoTab.Bio));
        if (statsTabButton != null) statsTabButton.onClick.AddListener(() => ShowTab(InfoTab.Stats));
        if (movesetTabButton != null) movesetTabButton.onClick.AddListener(() => ShowTab(InfoTab.Moveset));
        if (confirmButton != null)
        {
            confirmButton.onClick.AddListener(Confirm);
            confirmLabel = confirmButton.GetComponentInChildren<TMP_Text>(true);
            if (confirmLabel != null) confirmText = confirmLabel.text;
        }

        if (panelManager == null) panelManager = GetComponent<PanelManager>();

        HideTemplates();
        BuildGrid();
    }

    private void HideTemplates()
    {
        if (characterTileTemplate != null) characterTileTemplate.gameObject.SetActive(false);
        if (paragraphTemplate != null) paragraphTemplate.gameObject.SetActive(false);
        if (statRowTemplate != null) statRowTemplate.gameObject.SetActive(false);
        if (moveEntryTemplate != null) moveEntryTemplate.gameObject.SetActive(false);
        if (emptyTextTemplate != null) emptyTextTemplate.gameObject.SetActive(false);
    }

    // ===== GRID =====

    private void BuildGrid()
    {
        var db = ContentDatabase.Instance;
        if (db == null || gridContent == null || characterTileTemplate == null) return;

        characters.AddRange(db.Characters);

        foreach (var character in characters)
        {
            ContentEntryView tile = Instantiate(characterTileTemplate, gridContent);
            tile.gameObject.SetActive(true);
            tile.name = character.id;
            tile.Set(character.DisplayName, character.icon != null ? character.icon : character.selectArtwork);

            CharacterDefinition captured = character;
            Button button = tile.button != null ? tile.button : tile.GetComponent<Button>();
            if (button != null)
                button.onClick.AddListener(() => OnTileClicked(captured));

            tiles.Add(tile);
        }
    }

    // ===== SELECTION =====

    public void Select(CharacterDefinition character)
    {
        if (characters.Count == 0) return;
        if (character == null || !characters.Contains(character)) character = characters[0];

        selected = character;
        if (PlayerProgress.IsUnlocked(character))
            GameSession.SelectedCharacter = character; // Locked ones can be looked at, not picked

        for (int i = 0; i < tiles.Count; i++)
            tiles[i].SetHighlighted(characters[i] == character, tileNormalColor, tileSelectedColor);
        RefreshLocks();

        if (characterNameText != null) characterNameText.text = character.DisplayName;
        ShowArtwork(character);

        ShowTab(currentTab);
    }

    public void SelectById(string characterId)
    {
        var db = ContentDatabase.Instance;
        if (db != null) Select(db.GetCharacter(characterId));
    }

    public void Confirm()
    {
        if (selected != null && !PlayerProgress.IsUnlocked(selected))
        {
            if (PlayerProgress.TryUnlock(selected))
                GameSession.SelectedCharacter = selected;
            else
            {
                if (confirmLabel != null) confirmLabel.text = notEnoughText;
                notEnoughUntil = Time.unscaledTime + 1.5f;
            }
            return; // Stay open: the player sees it unlocked
        }

        if (panelManager != null) panelManager.ClosePanel();
    }

    // ===== LOCKS =====

    private void RefreshLocks()
    {
        TMP_FontAsset font = characterNameText != null ? characterNameText.font : null;
        for (int i = 0; i < tiles.Count; i++)
            LockBadge.For(tiles[i], font).Show(!PlayerProgress.IsUnlocked(characters[i]), characters[i].unlockCost);

        // Selected locked tile: click it again to unlock
        int index = selected != null ? characters.IndexOf(selected) : -1;
        if (index >= 0 && !PlayerProgress.IsUnlocked(selected))
            LockBadge.For(tiles[index], font).SetHint(notEnoughUntil > 0f ? tileNotEnoughHint : tileUnlockHint);

        RefreshConfirmLabel();
    }

    // First click on a locked tile selects it (shows "Unlock?"), the second click buys it
    private void OnTileClicked(CharacterDefinition item)
    {
        if (item != null && item == selected && !PlayerProgress.IsUnlocked(item))
            TryUnlockSelected();
        else
            Select(item);
    }

    /// <summary>Buys the selected locked character with Shards. False if there aren't enough.</summary>
    public bool TryUnlockSelected()
    {
        if (selected == null) return false;
        if (PlayerProgress.TryUnlock(selected))
        {
            GameSession.SelectedCharacter = selected;
            notEnoughUntil = 0f;
            RefreshLocks();
            return true;
        }

        notEnoughUntil = Time.unscaledTime + 1.5f;
        RefreshLocks();
        return false;
    }

    private void RefreshConfirmLabel()
    {
        if (confirmLabel == null || notEnoughUntil > 0f) return;
        bool locked = selected != null && !PlayerProgress.IsUnlocked(selected);
        confirmLabel.text = locked ? string.Format(unlockFormat, selected.unlockCost) : confirmText;
    }

    // ===== MIDDLE: ARTWORK =====

    private void ShowArtwork(CharacterDefinition character)
    {
        if (artworkImage == null) return;

        Sprite art = character.selectArtwork != null ? character.selectArtwork : character.icon;
        artworkImage.sprite = art;
        artworkImage.enabled = art != null;
    }

    // ===== RIGHT: INFO WALL =====

    public void ShowBio() => ShowTab(InfoTab.Bio);
    public void ShowStats() => ShowTab(InfoTab.Stats);
    public void ShowMoveset() => ShowTab(InfoTab.Moveset);

    public void ShowTab(InfoTab tab)
    {
        currentTab = tab;
        TintTab(bioTabButton, tab == InfoTab.Bio);
        TintTab(statsTabButton, tab == InfoTab.Stats);
        TintTab(movesetTabButton, tab == InfoTab.Moveset);

        ClearInfo();
        if (selected == null || infoContent == null) return;

        switch (tab)
        {
            case InfoTab.Bio: FillBio(); break;
            case InfoTab.Stats: FillStats(); break;
            case InfoTab.Moveset: FillMoveset(); break;
        }

        if (infoScroll != null)
            infoScroll.verticalNormalizedPosition = 1f; // Back to top
    }

    private void FillBio()
    {
        AddText(paragraphTemplate, string.IsNullOrWhiteSpace(selected.bio) ? noBioText : selected.bio);
    }

    private void FillStats()
    {
        if (statRowTemplate == null) return;

        CharacterProfile profile = selected.profile ?? new CharacterProfile();
        AddStat(speedLabel, profile.speed.ToString());
        AddStat(jumpLabel, profile.jump.ToString());
        AddStat(sizeLabel, profile.size.ToString());
        AddStat(weightLabel, profile.weight.ToString());
        AddStat(staminaLabel, Mathf.RoundToInt(selected.stats.maxStamina).ToString());
    }

    private void AddStat(string label, string value)
    {
        Add(statRowTemplate).Set(label, value);
    }

    // Each move: [Icon] Name / Description / PC: keys / Mobile: gesture or button
    private void FillMoveset()
    {
        bool any = false;
        if (selected.moveset != null && moveEntryTemplate != null)
        {
            foreach (var move in selected.moveset)
            {
                if (move == null) continue;

                ContentEntryView row = Add(moveEntryTemplate);
                row.Set(move.moveName, move.icon, MoveDetails(move));
                if (row.icon != null) row.icon.gameObject.SetActive(move.icon != null);
                any = true;
            }
        }

        if (!any) AddText(emptyTextTemplate, noMovesText);
    }

    private string MoveDetails(MoveInfo move)
    {
        var sb = new System.Text.StringBuilder();
        if (!string.IsNullOrWhiteSpace(move.description)) sb.Append(move.description.Trim());
        AppendControls(sb, pcLabel, move.pcInput);
        AppendControls(sb, mobileLabel, move.mobileInput);
        return sb.ToString();
    }

    private void AppendControls(System.Text.StringBuilder sb, string label, string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return;
        if (sb.Length > 0) sb.Append('\n');
        sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(controlsLabelColor)).Append('>')
          .Append(label).Append(":</color> ").Append(input.Trim());
    }

    private T Add<T>(T template) where T : Component
    {
        T item = Instantiate(template, infoContent);
        item.gameObject.SetActive(true);
        infoRows.Add(item.gameObject);
        return item;
    }

    private void AddText(TMP_Text template, string text)
    {
        if (template == null) return;
        Add(template).text = text;
    }

    private void ClearInfo()
    {
        foreach (var row in infoRows)
            Destroy(row);
        infoRows.Clear();
    }

    private void TintTab(Button tab, bool active)
    {
        if (tab != null && tab.targetGraphic != null)
            tab.targetGraphic.color = active ? tabActiveColor : tabInactiveColor;
    }
}
