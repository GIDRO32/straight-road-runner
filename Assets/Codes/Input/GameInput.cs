using System;
using UnityEngine;

/// <summary>
/// Everything the player can press, from the keyboard or the touch controls.
/// Movement scripts ask GameInput instead of Input, so the same code works on PC and Android.
/// </summary>
public enum GameControl
{
    // D-Pad (keyboard: A / D / W / S, arrows, Space = Up)
    Left, Right, Up, Down,
    // Base buttons every character has (keyboard: Z, X, C)
    Punch, Uppercut, LowKick,
    // Extra buttons for moves that need one (CharacterDefinition ▸ Mobile Buttons). No keys: characters read their own.
    Special1, Special2, Special3,
    // Gestures on the free part of the screen (touch only)
    SwipeLeft, SwipeRight, SwipeUp, SwipeDown,
    Hold,          // One finger held down
    TwoFingerHold  // Two fingers held down
}

public static class GameInput
{
    private static readonly int Count = Enum.GetValues(typeof(GameControl)).Length;
    private static readonly bool[] touchHeld = new bool[Count];
    private static readonly int[] touchPressedFrame = NewFrames();

    // Keyboard keys per control (index = GameControl)
    private static readonly KeyCode[][] keys =
    {
        new[] { KeyCode.A, KeyCode.LeftArrow },
        new[] { KeyCode.D, KeyCode.RightArrow },
        new[] { KeyCode.W, KeyCode.UpArrow, KeyCode.Space },
        new[] { KeyCode.S, KeyCode.DownArrow },
        new[] { KeyCode.Z },
        new[] { KeyCode.X },
        new[] { KeyCode.C }, // Low Kick (Placeholder Man's Super Jump while ducking)
    };

    /// <summary>The touch controls are on screen (phone, or testing them in the Editor).</summary>
    public static bool TouchControlsActive { get; set; }

    /// <summary>Held down right now (key or touch).</summary>
    public static bool Held(GameControl control)
    {
        return touchHeld[(int)control] || KeyHeld(control);
    }

    /// <summary>Pressed this frame (key or touch). Use in Update, not FixedUpdate.</summary>
    public static bool Pressed(GameControl control)
    {
        return touchPressedFrame[(int)control] == Time.frameCount || KeyPressed(control);
    }

    /// <summary>-1 left, 1 right, 0 none (left wins when both are held, as before).</summary>
    public static float Horizontal
    {
        get
        {
            if (Held(GameControl.Left)) return -1f;
            if (Held(GameControl.Right)) return 1f;
            return 0f;
        }
    }

    // ===== TOUCH SIDE (TouchControls feeds these) =====

    /// <summary>Sets a held touch control; turning it on counts as a press this frame.</summary>
    public static void SetTouch(GameControl control, bool held)
    {
        int i = (int)control;
        if (held && !touchHeld[i]) touchPressedFrame[i] = Time.frameCount;
        touchHeld[i] = held;
    }

    /// <summary>A one-off touch press (swipes).</summary>
    public static void PulseTouch(GameControl control)
    {
        touchPressedFrame[(int)control] = Time.frameCount;
    }

    public static void ReleaseAllTouch()
    {
        for (int i = 0; i < Count; i++) touchHeld[i] = false;
    }

    // ===== KEYBOARD =====

    private static bool KeyHeld(GameControl control)
    {
        int i = (int)control;
        if (i >= keys.Length) return false;
        foreach (KeyCode key in keys[i])
            if (Input.GetKey(key)) return true;
        return false;
    }

    private static bool KeyPressed(GameControl control)
    {
        int i = (int)control;
        if (i >= keys.Length) return false;
        foreach (KeyCode key in keys[i])
            if (Input.GetKeyDown(key)) return true;
        return false;
    }

    private static int[] NewFrames()
    {
        var frames = new int[Enum.GetValues(typeof(GameControl)).Length];
        for (int i = 0; i < frames.Length; i++) frames[i] = -1;
        return frames;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ReleaseAllTouch();
        for (int i = 0; i < Count; i++) touchPressedFrame[i] = -1;
        TouchControlsActive = false;
    }
}
