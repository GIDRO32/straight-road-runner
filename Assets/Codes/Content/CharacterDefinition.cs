using UnityEngine;
using UnityEngine.Serialization;

[System.Serializable]
public class CharacterStats
{
    [Header("Movement")]
    public float runSpeed = 7f;
    public float superRunSpeed = 15f;
    public float jumpHeight = 10f;
    public float superJumpHeight = 15f;
    public float dashSpeedMultiplier = 2f;

    [Header("Combat")]
    public float punchSpeedReduction = 4f;
    public float uppercutSpeedReduction = 2f;
    public float kickSpeedReduction = 3f;

    [Header("Stamina")]
    public float maxStamina = 100f;
}

public enum StatGrade { F, E, D, C, B, A, S }
public enum SizeClass { XS, S, M, L, XL }
public enum WeightClass { Light, Medium, Heavy }

/// <summary>What Character Select shows under "Stats". Stamina is taken from the gameplay stats.</summary>
[System.Serializable]
public class CharacterProfile
{
    public StatGrade speed = StatGrade.C;
    public StatGrade jump = StatGrade.C;
    public SizeClass size = SizeClass.M;
    public WeightClass weight = WeightClass.Medium;
}

/// <summary>
/// One move in Character Select ▸ Moveset, shown as:
///   [Icon] Move name
///   Description
///   PC: keys
///   Mobile: gesture or button
/// </summary>
[System.Serializable]
public class MoveInfo
{
    public string moveName;
    public Sprite icon;
    [TextArea] public string description;

    [Header("Controls")]
    [Tooltip("Keyboard, e.g. \"Z\" or \"Hold S, then C\". Empty = the PC line is hidden.")]
    [FormerlySerializedAs("input")]
    public string pcInput;
    [Tooltip("Touch screen, e.g. \"Punch button\", \"Hold the screen\" or \"Swipe up\". Empty = the Mobile line is hidden.")]
    public string mobileInput;
}

/// <summary>An extra touch button for a move that needs one (e.g. a projectile). Most moves use gestures instead.</summary>
[System.Serializable]
public class MobileButtonInfo
{
    [Tooltip("Shown on the button while there's no icon")]
    public string label;
    [Tooltip("Empty = the label on a plain button")]
    public Sprite icon;
}

[CreateAssetMenu(fileName = "NewCharacter", menuName = "SRR/Character")]
public class CharacterDefinition : ContentDefinition
{
    [Header("Prefabs & Art")]
    [Tooltip("Gameplay prefab spawned from the portal (Assets/Prefabs/Players)")]
    public GameObject prefab;
    [Tooltip("Image shown in the middle of Character Select")]
    [FormerlySerializedAs("portrait")]
    public Sprite selectArtwork;
    [Tooltip("Animated art on the title screen (prefab with SpriteRenderer/Animator)")]
    public GameObject menuArt;

    [Header("Character Select Info")]
    [TextArea(4, 12)] public string bio;
    public CharacterProfile profile = new CharacterProfile();

    [Header("Gameplay")]
    public CharacterStats stats = new CharacterStats();
    public MoveInfo[] moveset;

    [Header("Mobile")]
    [Tooltip("Extra touch buttons, in order: Special 1, 2, 3 (GameControl.Special1-3, read them in the character's Movement). " +
             "The base buttons (D-Pad, Punch, Uppercut, Low Kick) and the gestures are always there.")]
    public MobileButtonInfo[] mobileButtons;
}
