using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance { get; private set; }

    [Header("Game Over UI")]
    public GameObject gameOverPanel;
    public TMP_Text finalScoreText;
    
    [Header("Camera Bounds")]
    public Camera mainCamera;
    public float rightBoundaryOffset = 2f; // How far right of camera before game over

    [Header("Too Far Ahead (past the camera's left edge)")]
    [Tooltip("How far past the left edge of the screen before the player is sent back")]
    public float aheadBoundaryOffset = 1f;
    [Tooltip("Stamina lost when sent back. With less than this, it's game over instead.")]
    public float aheadStaminaCost = 25f;
    public string aheadMessage = "Don't get too far ahead.";
    public Color aheadMessageColor = new Color(1f, 0.6f, 0.1f, 1f);
    [Tooltip("Sent back onto the platform nearest the starting point within this distance (x), else to the starting point itself")]
    public float startPlatformSearchWidth = 4f;
    
    private Transform player;
    private Vector3 startPoint;
    private BossHud hud;
    private Coroutine messageRoutine;
    private bool isGameOver = false;
    public bool IsGameOver => isGameOver;
    
    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }
    
    void Start()
    {
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
            
        if (mainCamera == null)
            mainCamera = Camera.main;
    }
    
    void Update()
    {
        if (isGameOver || player == null) return;
        
        CheckPlayerBounds();
    }
    
    public void RegisterPlayer(Transform playerTransform)
    {
        player = playerTransform;
        if (player != null) startPoint = player.position;
    }
    
    private void CheckPlayerBounds()
    {
        if (mainCamera == null || player == null) return;
        
        // Get camera right edge in world space
        float cameraHeight = mainCamera.orthographicSize;
        float cameraWidth = cameraHeight * mainCamera.aspect;
        float cameraRightEdge = mainCamera.transform.position.x + cameraWidth;
        float cameraLeftEdge = mainCamera.transform.position.x - cameraWidth;

        // Too far ahead: sent back to the start, or game over with too little stamina
        if (player.position.x < cameraLeftEdge - aheadBoundaryOffset)
        {
            SendBack();
            return;
        }
        
        // Check if player is too far right (fallen behind)
        if (player.position.x > cameraRightEdge - rightBoundaryOffset)
        {
            TriggerGameOver();
        }
    }
    
    private void SendBack()
    {
        Movement movement = player.GetComponent<Movement>();
        PlayerData data = player.GetComponent<PlayerData>();

        if (data != null && data.currentStamina < aheadStaminaCost)
        {
            if (movement != null) movement.ForceGameOver();
            else TriggerGameOver();
            return;
        }

        if (data != null)
        {
            data.currentStamina -= aheadStaminaCost;
            data.UpdateStaminaUI();
        }

        Vector3 target = SafeStartPoint(movement);
        if (movement != null) movement.TeleportTo(target);
        else player.position = target;

        ShowAheadMessage();
        Debug.Log($"Too far ahead: sent back to the start, -{aheadStaminaCost} stamina");
    }

    // The starting point, but standing on the platform closest to it if there's one nearby (platforms keep moving)
    private Vector3 SafeStartPoint(Movement movement)
    {
        Collider2D body = movement != null ? movement.playerCollider : player.GetComponent<Collider2D>();
        if (body == null || startPlatformSearchWidth <= 0f) return startPoint;

        float feetBelowPivot = player.position.y - body.bounds.min.y;
        Vector2 center = new Vector2(startPoint.x, startPoint.y);
        Vector2 size = new Vector2(startPlatformSearchWidth * 2f, 30f);

        Collider2D best = null;
        float bestDistance = float.MaxValue;
        foreach (Collider2D col in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            if (col == null || col.isTrigger || !col.CompareTag("Platform")) continue;
            float distance = Mathf.Abs(col.bounds.center.x - startPoint.x) + Mathf.Abs(col.bounds.max.y - startPoint.y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = col;
            }
        }
        if (best == null) return startPoint;

        float x = Mathf.Clamp(startPoint.x, best.bounds.min.x + 0.5f, best.bounds.max.x - 0.5f);
        return new Vector3(x, best.bounds.max.y + feetBelowPivot + 0.05f, startPoint.z);
    }

    private void ShowAheadMessage()
    {
        if (string.IsNullOrEmpty(aheadMessage)) return;
        if (hud == null) hud = FindObjectOfType<BossHud>();
        if (hud == null) hud = new GameObject("BossHud").AddComponent<BossHud>();

        if (messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(hud.PlayWarning("", aheadMessage, 0.15f, 1.2f, 0.8f, aheadMessageColor));
    }

    public void TriggerGameOver()
    {
        if (isGameOver) return;
        
        isGameOver = true;
        Time.timeScale = 0f; // Pause game
        PlayerProgress.Save(); // Points / kills of this run count toward tasks
        
        // Show game over panel
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            
            // Display final score
            if (finalScoreText != null && ScoreManager.Instance != null)
            {
                int finalScore = ScoreManager.Instance.GetCurrentScore();
                finalScoreText.text = $"Final Score:\n{finalScore:N0}";
            }
        }

        SubmitRun();

        Debug.Log("Game Over!");
    }

    // Sends score + character + stage to the leaderboards
    private void SubmitRun()
    {
        RunInfo run = GameSession.CurrentRun;
        if (run == null || ScoreManager.Instance == null) return;

        int finalScore = ScoreManager.Instance.GetCurrentScore();
        GameSession.EndRun();

        if (finalScore <= 0 || LeaderboardManager.Instance == null) return;

        var result = new RunResult
        {
            score = finalScore,
            characterId = run.character != null ? run.character.id : "",
            stageId = run.stage != null ? run.stage.id : "",
            stageLeaderboardId = run.stage != null ? run.stage.LeaderboardId : "",
            durationSeconds = run.Duration,
            bossesDefeated = run.bossesDefeated
        };

        LeaderboardManager.Instance.Submit(result);
    }
    
    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
    
    public void ReturnToMenu()
    {
        Time.timeScale = 1f;
        GameSession.EndRun();
        SceneManager.LoadScene("MainMenu"); // Change to your menu scene name
    }
}