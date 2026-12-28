using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Level1DebugHUD : MonoBehaviour
{
    [Header("Level References")]
    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private FireController fireController;
    [SerializeField] private Telegraph telegraph;

    [Header("HUD Elements")]
    [SerializeField] private TextMeshProUGUI phaseText;
    [SerializeField] private TextMeshProUGUI fireText;
    [SerializeField] private Image fireFillImage;
    [SerializeField] private TextMeshProUGUI messagesText;

    [Header("Game Over UI")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private Button restartButton;

    private void Awake()
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        if (restartButton != null)
        {
            restartButton.onClick.AddListener(HandleRestartClicked);
        }
    }

    private void OnEnable()
    {
        if (fireController != null)
        {
            fireController.OnBurnoutGameOver += HandleBurnoutGameOver;
        }
    }

    private void OnDisable()
    {
        if (fireController != null)
        {
            fireController.OnBurnoutGameOver -= HandleBurnoutGameOver;
        }
    }

    private void OnDestroy()
    {
        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(HandleRestartClicked);
        }
    }

    private void Update()
    {
        // Наивная реализация прототипа: поиск менеджеров и полная пересборка строк UI каждый кадр
        RoomStateManager rsm = FindFirstObjectByType<RoomStateManager>();
        FireController fc = FindFirstObjectByType<FireController>();
        Telegraph tel = FindFirstObjectByType<Telegraph>();

        if (rsm != null && phaseText != null)
        {
            phaseText.text = "Фаза: " + GetPhaseLabel(rsm.CurrentPhase) + " (" + Time.frameCount + ")";
        }

        if (fc != null)
        {
            if (fireFillImage != null)
            {
                fireFillImage.fillAmount = Mathf.Clamp01(fc.FireNormalized);
            }

            if (fireText != null)
            {
                fireText.text = "Огонь: " + (fc.FireNormalized * 100f).ToString("F1") + "%";
            }
        }

        if (tel != null && messagesText != null)
        {
            messagesText.text = "Ожидают ответа: " + tel.PendingMessagesCount;
        }
    }

    private void HandleBurnoutGameOver()
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }
    }

    private void HandleRestartClicked()
    {
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.RestartCurrentLevel();
        }
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private static string GetPhaseLabel(RoomPhase phase)
    {
        switch (phase)
        {
            case RoomPhase.Balance:
                return "Баланс";
            case RoomPhase.Escalation:
                return "Эскалация";
            case RoomPhase.Anhedonia:
                return "Ангедония";
            case RoomPhase.Resolution:
                return "Разрешение";
            default:
                return phase.ToString();
        }
    }
}
