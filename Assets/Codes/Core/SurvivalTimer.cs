using UnityEngine;

/// <summary>
/// Counts the seconds the player stays alive and reports them to the "Survive" task (TaskType.SurviveTime),
/// one whole second at a time, so the time adds up over every run.
/// Added by StageControl when the player spawns; stops at game over. Pausing (timeScale 0) stops it too.
/// </summary>
public class SurvivalTimer : MonoBehaviour
{
    private bool running;
    private float pending;

    /// <summary>Seconds survived this run.</summary>
    public float Seconds { get; private set; }

    public void Begin()
    {
        running = true;
        pending = 0f;
        Seconds = 0f;
    }

    void Update()
    {
        if (!running) return;
        if (GameOverManager.Instance != null && GameOverManager.Instance.IsGameOver)
        {
            running = false;
            return;
        }

        Seconds += Time.deltaTime;
        pending += Time.deltaTime;
        if (pending >= 1f)
        {
            int whole = Mathf.FloorToInt(pending);
            pending -= whole;
            if (GameSession.CurrentRun != null) GameSession.CurrentRun.secondsSurvived += whole;
            PlayerProgress.Report(TaskType.SurviveTime, null, whole);
        }
    }
}
