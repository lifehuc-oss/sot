using TMPro;
using UnityEngine;

public class InteractionUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private GameObject interactionPanel;
    [SerializeField] private TextMeshProUGUI interactionText;

    private bool isVisible;
    private string lastDisplayedText;

    private void Awake()
    {
        if (interactionPanel == null)
        {
            Debug.LogWarning("InteractionUI: interactionPanel не назначен!", this);
        }

        if (interactionText == null)
        {
            Debug.LogWarning("InteractionUI: interactionText не назначен!", this);
        }
    }

    private void Start()
    {
        ForceHide();
    }

    public void ShowInteraction(string text)
    {
        if (interactionText != null && text != lastDisplayedText)
        {
            lastDisplayedText = text;
            interactionText.text = "E — " + text;
        }

        if (!isVisible && interactionPanel != null)
        {
            interactionPanel.SetActive(true);
            isVisible = true;
        }
    }

    public void HideInteraction()
    {
        if (!isVisible)
        {
            return;
        }

        ForceHide();
    }

    private void ForceHide()
    {
        isVisible = false;
        lastDisplayedText = null;

        if (interactionPanel != null)
        {
            interactionPanel.SetActive(false);
        }
    }
}
