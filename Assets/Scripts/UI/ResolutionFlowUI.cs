using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ResolutionFlowUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Telegraph telegraph;

    [Header("Confirm Break Panel")]
    [SerializeField] private GameObject confirmBreakPanel;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;

    [Header("Photo Inspect Panel")]
    [SerializeField] private GameObject photoInspectPanel;
    [SerializeField] private RawImage photoPreviewImage;
    [SerializeField] private Button collectFragmentButton;

    [Header("Level Complete Panel")]
    [SerializeField] private GameObject levelCompletePanel;
    [SerializeField] private TextMeshProUGUI levelCompleteTitleText;
    [SerializeField] private TextMeshProUGUI levelCompleteSubtitleText;
    [SerializeField] private Button levelCompleteActionButton;
    [SerializeField] private TextMeshProUGUI levelCompleteActionButtonText;

    private MemoryFragment activeFragment;
    private bool hubSceneAvailable;

    private void Awake()
    {
        if (confirmBreakPanel != null) confirmBreakPanel.SetActive(false);
        if (photoInspectPanel != null) photoInspectPanel.SetActive(false);
        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);

        if (confirmYesButton != null) confirmYesButton.onClick.AddListener(HandleConfirmYes);
        if (confirmNoButton != null) confirmNoButton.onClick.AddListener(HandleConfirmNo);
        if (collectFragmentButton != null) collectFragmentButton.onClick.AddListener(HandleCollectFragment);
        if (levelCompleteActionButton != null) levelCompleteActionButton.onClick.AddListener(HandleLevelCompleteAction);
    }

    private void OnEnable()
    {
        if (telegraph != null)
        {
            telegraph.OnBreakConfirmationRequested += HandleBreakConfirmationRequested;
        }

        MemoryFragment.OnFragmentInspected += HandleFragmentInspected;
    }

    private void OnDisable()
    {
        if (telegraph != null)
        {
            telegraph.OnBreakConfirmationRequested -= HandleBreakConfirmationRequested;
        }

        MemoryFragment.OnFragmentInspected -= HandleFragmentInspected;
    }

    private void OnDestroy()
    {
        if (confirmYesButton != null) confirmYesButton.onClick.RemoveListener(HandleConfirmYes);
        if (confirmNoButton != null) confirmNoButton.onClick.RemoveListener(HandleConfirmNo);
        if (collectFragmentButton != null) collectFragmentButton.onClick.RemoveListener(HandleCollectFragment);
        if (levelCompleteActionButton != null) levelCompleteActionButton.onClick.RemoveListener(HandleLevelCompleteAction);
    }

    private void HandleBreakConfirmationRequested()
    {
        if (confirmBreakPanel != null)
        {
            confirmBreakPanel.SetActive(true);
        }
    }

    private void HandleConfirmYes()
    {
        if (confirmBreakPanel != null)
        {
            confirmBreakPanel.SetActive(false);
        }

        telegraph?.ConfirmBreakTelegraph();
    }

    private void HandleConfirmNo()
    {
        if (confirmBreakPanel != null)
        {
            confirmBreakPanel.SetActive(false);
        }

        telegraph?.CancelBreakTelegraph();
    }

    private void HandleFragmentInspected(MemoryFragment fragment)
    {
        if (fragment == null)
        {
            return;
        }

        activeFragment = fragment;
        GameManager.Instance?.SetGameState(GameState.ModalUI);

        if (photoPreviewImage != null && fragment.PhotoTexture != null)
        {
            photoPreviewImage.texture = fragment.PhotoTexture;
        }

        if (photoInspectPanel != null)
        {
            photoInspectPanel.SetActive(true);
        }
    }

    private void HandleCollectFragment()
    {
        if (photoInspectPanel != null)
        {
            photoInspectPanel.SetActive(false);
        }

        if (activeFragment != null)
        {
            GameManager.Instance?.CollectFragment(activeFragment.FragmentId);
            activeFragment.Collect();
            activeFragment = null;
        }

        GameManager.Instance?.MarkTelegraphCompleted();
        ShowLevelCompletePanel();
    }

    private void ShowLevelCompletePanel()
    {
        int fragmentsCount = GameManager.Instance != null ? GameManager.Instance.CollectedFragmentsCount : 1;
        hubSceneAvailable = Application.CanStreamedLevelBeLoaded(LevelManager.HubSceneName);

        if (levelCompleteTitleText != null)
        {
            levelCompleteTitleText.text = "Уровень 1 пройден (Фрагмент " + fragmentsCount + "/3 получен)";
        }

        if (levelCompleteSubtitleText != null)
        {
            levelCompleteSubtitleText.text = "В комнате наконец стало тихо. Вы готовы двигаться дальше.";
        }

        if (levelCompleteActionButtonText != null)
        {
            levelCompleteActionButtonText.text = hubSceneAvailable ? "Вернуться в дилижанс" : "Пройти ещё раз";
        }

        if (levelCompletePanel != null)
        {
            levelCompletePanel.SetActive(true);
        }

        GameManager.Instance?.SetGameState(GameState.ModalUI);
    }

    private void HandleLevelCompleteAction()
    {
        if (hubSceneAvailable)
        {
            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.LoadHub();
            }
            else
            {
                SceneManager.LoadScene(LevelManager.HubSceneName);
            }
        }
        else
        {
            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.RestartCurrentLevel();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }
    }
}
