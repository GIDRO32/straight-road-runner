using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The in-game Pause button: opens / closes the pause panel, like Esc or P.
/// Wired in code because the button lives in the MainInterface prefab and the panel controller is in each scene.
/// </summary>
[RequireComponent(typeof(Button))]
public class PauseButton : MonoBehaviour
{
    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
    }

    private void Toggle()
    {
        if (GamePanelController.Instance != null)
            GamePanelController.Instance.TogglePause();
    }
}
