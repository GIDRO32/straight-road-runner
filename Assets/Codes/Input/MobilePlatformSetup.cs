using UnityEngine;

/// <summary>
/// Phone-only setup at startup: 60 FPS (Android defaults to 30) and the screen never dims while playing.
/// </summary>
public static class MobilePlatformSetup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Setup()
    {
        if (!Application.isMobilePlatform) return;

        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }
}
