using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NarrativeFeedbackUI : MonoBehaviour
{
    [Header("Event Sources")]
    [SerializeField] private InteractionController interactionController;
    [SerializeField] private Telegraph telegraph;

    [Header("Hold Progress Bar UI")]
    [SerializeField] private GameObject holdBarRoot;
    [SerializeField] private Image holdFillImage;
    [SerializeField] private TextMeshProUGUI holdLabelText;

    [Header("Narrative Notification UI")]
    [SerializeField] private GameObject notificationRoot;
    [SerializeField] private TextMeshProUGUI notificationText;
    [SerializeField] private float defaultNotificationDuration = 3f;

    private float notificationTimer;
    private bool isNotificationVisible;
    private bool isHoldVisible;
    private string lastHoldLabel;

    private void Awake()
    {
        if (holdBarRoot != null)
        {
            holdBarRoot.SetActive(false);
        }

        if (notificationRoot != null)
        {
            notificationRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        HobbyBase.OnNarrativeMessageRequested += HandleNarrativeRequested;

        if (interactionController != null)
        {
            interactionController.OnHoldStateChanged += HandleHoldStateChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnNarrativeFeedbackRequested += HandleNarrativeRequested;
        }
    }

    private void OnDisable()
    {
        HobbyBase.OnNarrativeMessageRequested -= HandleNarrativeRequested;

        if (interactionController != null)
        {
            interactionController.OnHoldStateChanged -= HandleHoldStateChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnNarrativeFeedbackRequested -= HandleNarrativeRequested;
        }
    }

    private void Update()
    {
        if (!isNotificationVisible)
        {
            return;
        }

        notificationTimer -= Time.deltaTime;
        if (notificationTimer <= 0f)
        {
            HideNotification();
        }
    }

    public void ShowNotification(string message, float duration = -1f)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        if (notificationText != null)
        {
            notificationText.text = message;
        }

        if (notificationRoot != null && !isNotificationVisible)
        {
            notificationRoot.SetActive(true);
        }

        isNotificationVisible = true;
        notificationTimer = duration > 0f ? duration : defaultNotificationDuration;
    }

    private void HideNotification()
    {
        isNotificationVisible = false;
        notificationTimer = 0f;

        if (notificationRoot != null)
        {
            notificationRoot.SetActive(false);
        }
    }

    private void HandleNarrativeRequested(string message)
    {
        ShowNotification(message, defaultNotificationDuration);
    }

    private void HandleHoldStateChanged(bool active, float progress, string label)
    {
        if (active)
        {
            if (holdBarRoot != null && !isHoldVisible)
            {
                holdBarRoot.SetActive(true);
                isHoldVisible = true;
            }

            if (holdFillImage != null)
            {
                holdFillImage.fillAmount = Mathf.Clamp01(progress);
            }

            if (holdLabelText != null && label != lastHoldLabel)
            {
                lastHoldLabel = label;
                holdLabelText.text = label;
            }
        }
        else if (isHoldVisible)
        {
            isHoldVisible = false;
            lastHoldLabel = null;

            if (holdFillImage != null)
            {
                holdFillImage.fillAmount = 0f;
            }

            if (holdBarRoot != null)
            {
                holdBarRoot.SetActive(false);
            }
        }
    }
}
