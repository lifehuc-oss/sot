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

    private static readonly string[] CachedFirePercentStrings = BuildPercentCache();
    private static readonly string[] CachedMessagesStrings = BuildMessagesCache();

    private int lastDisplayedFirePercent = -1;
    private int lastDisplayedMessages = -1;
    private RoomPhase lastDisplayedPhase = (RoomPhase)(-1);

    private void Awake()
    {
        if (roomStateManager == null) roomStateManager = FindFirstObjectByType<RoomStateManager>();
        if (fireController == null) fireController = FindFirstObjectByType<FireController>();
        if (telegraph == null) telegraph = FindFirstObjectByType<Telegraph>();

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
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged += HandleFireLevelChanged;
            fireController.OnBurnoutGameOver += HandleBurnoutGameOver;
        }

        if (telegraph != null)
        {
            telegraph.OnPendingMessagesChanged += HandlePendingMessagesChanged;
        }
    }

    private void OnDisable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged -= HandleFireLevelChanged;
            fireController.OnBurnoutGameOver -= HandleBurnoutGameOver;
        }

        if (telegraph != null)
        {
            telegraph.OnPendingMessagesChanged -= HandlePendingMessagesChanged;
        }
    }

    private void OnDestroy()
    {
        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(HandleRestartClicked);
        }
    }

    private void Start()
    {
        if (roomStateManager != null)
        {
            HandlePhaseChanged(roomStateManager.CurrentPhase);
        }

        if (fireController != null)
        {
            HandleFireLevelChanged(fireController.CurrentFireLevel, fireController.FireNormalized);
        }

        if (telegraph != null)
        {
            HandlePendingMessagesChanged(telegraph.PendingMessagesCount);
        }
    }

    private void HandlePhaseChanged(RoomPhase phase)
    {
        if (phase == lastDisplayedPhase || phaseText == null)
        {
            return;
        }

        lastDisplayedPhase = phase;
        phaseText.text = GetPhaseHeader(phase);
    }

    private void HandleFireLevelChanged(float fireLevel, float normalized)
    {
        float clamped = Mathf.Clamp01(normalized);
        int percent = Mathf.RoundToInt(clamped * 100f);
        if (percent == lastDisplayedFirePercent)
        {
            return;
        }

        lastDisplayedFirePercent = percent;

        if (fireFillImage != null)
        {
            fireFillImage.fillAmount = clamped;
        }

        if (fireText != null)
        {
            fireText.text = CachedFirePercentStrings[percent];
        }
    }

    private void HandlePendingMessagesChanged(int count)
    {
        if (count == lastDisplayedMessages)
        {
            return;
        }

        lastDisplayedMessages = count;

        if (messagesText != null)
        {
            if (count >= 0 && count < CachedMessagesStrings.Length)
            {
                messagesText.text = CachedMessagesStrings[count];
            }
            else
            {
                messagesText.text = "Ожидают ответа: " + count;
            }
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

    private static string GetPhaseHeader(RoomPhase phase)
    {
        switch (phase)
        {
            case RoomPhase.Balance: return "Фаза: Баланс";
            case RoomPhase.Escalation: return "Фаза: Эскалация";
            case RoomPhase.Anhedonia: return "Фаза: Ангедония";
            case RoomPhase.Resolution: return "Фаза: Разрешение";
            default: return "Фаза: Баланс";
        }
    }

    private static string[] BuildPercentCache()
    {
        string[] arr = new string[101];
        for (int i = 0; i <= 100; i++)
        {
            arr[i] = "Огонь: " + i + "%";
        }

        return arr;
    }

    private static string[] BuildMessagesCache()
    {
        string[] arr = new string[64];
        for (int i = 0; i < arr.Length; i++)
        {
            arr[i] = "Ожидают ответа: " + i;
        }

        return arr;
    }
}
