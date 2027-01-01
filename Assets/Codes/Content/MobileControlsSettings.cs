using System;
using UnityEngine;

/// <summary>
/// Look, layout and gesture feel of the touch controls (ContentDatabase ▸ Mobile Controls).
/// Every sprite can stay empty: a placeholder is drawn in code until the real icon is assigned.
/// </summary>
[Serializable]
public class MobileControlsSettings
{
    [Tooltip("Show the touch controls in the Editor too (mouse = one finger), to test them")]
    public bool showInEditor = false;

    [Header("Icons (empty = placeholder)")]
    [Tooltip("Round button background")]
    public Sprite buttonSprite;
    [Tooltip("D-Pad arrow pointing UP; it's turned for the other directions")]
    public Sprite dpadArrowIcon;
    public Sprite punchIcon;
    public Sprite uppercutIcon;
    public Sprite lowKickIcon;

    [Header("Colors")]
    public Color buttonColor = new Color(1f, 1f, 1f, 0.3f);
    public Color pressedColor = new Color(1f, 0.82f, 0.3f, 0.65f);
    public Color iconColor = new Color(1f, 1f, 1f, 0.85f);

    [Header("Layout (1920x1080 reference, inside the screen's safe area)")]
    [Tooltip("D-Pad center, from the bottom left corner")]
    public Vector2 dpadCenter = new Vector2(260f, 260f);
    public float dpadButtonSize = 150f;
    [Tooltip("Distance from the D-Pad center to each arrow")]
    public float dpadSpacing = 150f;
    public float buttonSize = 170f;
    [Tooltip("From the bottom right corner (x is negative). One row: Punch, Uppercut, Low Kick")]
    public Vector2 punchPosition = new Vector2(-540f, 170f);
    public Vector2 uppercutPosition = new Vector2(-340f, 170f);
    public Vector2 lowKickPosition = new Vector2(-140f, 170f);
    public float specialButtonSize = 140f;
    [Tooltip("Slots for the character's extra buttons (Special 1-3), from the bottom right corner: a row above the base buttons")]
    public Vector2[] specialPositions =
    {
        new Vector2(-540f, 380f),
        new Vector2(-340f, 380f),
        new Vector2(-140f, 380f),
    };

    [Header("Gestures (on the free part of the screen)")]
    [Tooltip("A finger counts as holding after this many seconds")]
    public float holdDelay = 0.2f;
    [Tooltip("How far a holding finger may wander (part of the screen height)")]
    public float holdTolerance = 0.04f;
    [Tooltip("How far a finger has to move to be a swipe (part of the screen height)")]
    public float swipeDistance = 0.08f;
    [Tooltip("A swipe has to be this quick (seconds)")]
    public float swipeMaxTime = 0.35f;
}
