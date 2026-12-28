using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MorseMinigameUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MorseMinigame morseMinigame;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TextMeshProUGUI sequenceText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Image holdFillImage;

    [Header("Colors")]
    [SerializeField] private Color dotHoldColor = new Color(0.75f, 0.85f, 0.95f, 1f);
    [SerializeField] private Color dashHoldColor = new Color(0.96f, 0.68f, 0.25f, 1f);
    [SerializeField] private Color normalStatusColor = new Color(0.85f, 0.82f, 0.76f, 1f);
    [SerializeField] private Color errorStatusColor = new Color(0.95f, 0.34f, 0.28f, 1f);

    [SerializeField] private float errorFeedbackDuration = 0.55f;

    private readonly StringBuilder sequenceBuilder = new StringBuilder(128);
    private float errorTimer;
    private bool showingError;
    private IReadOnlyList<MorseSignal> cachedSequence;
    private int cachedIndex;

    private void Awake()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (morseMinigame == null)
        {
            return;
        }

        morseMinigame.OnMinigameStarted += HandleStarted;
        morseMinigame.OnSequenceProgressChanged += HandleProgressChanged;
        morseMinigame.OnHoldProgressChanged += HandleHoldChanged;
        morseMinigame.OnSignalMistake += HandleMistake;
        morseMinigame.OnMinigameEnded += HandleEnded;
    }

    private void OnDisable()
    {
        if (morseMinigame == null)
        {
            return;
        }

        morseMinigame.OnMinigameStarted -= HandleStarted;
        morseMinigame.OnSequenceProgressChanged -= HandleProgressChanged;
        morseMinigame.OnHoldProgressChanged -= HandleHoldChanged;
        morseMinigame.OnSignalMistake -= HandleMistake;
        morseMinigame.OnMinigameEnded -= HandleEnded;
    }

    private void Update()
    {
        if (!showingError)
        {
            return;
        }

        errorTimer -= Time.deltaTime;
        if (errorTimer <= 0f)
        {
            showingError = false;
            SetNormalStatus();
            if (cachedSequence != null)
            {
                RenderSequence(cachedSequence, cachedIndex, highlightError: false);
            }
        }
    }

    private void HandleStarted(IReadOnlyList<MorseSignal> sequence, int index)
    {
        showingError = false;
        cachedSequence = sequence;
        cachedIndex = index;

        if (panelRoot != null)
        {
            panelRoot.SetActive(true);
        }

        SetNormalStatus();
        RenderSequence(sequence, index, highlightError: false);
    }

    private void HandleProgressChanged(IReadOnlyList<MorseSignal> sequence, int index)
    {
        showingError = false;
        cachedSequence = sequence;
        cachedIndex = index;
        SetNormalStatus();
        RenderSequence(sequence, index, highlightError: false);
    }

    private void HandleHoldChanged(float normalized, bool isDash)
    {
        if (holdFillImage == null)
        {
            return;
        }

        holdFillImage.fillAmount = Mathf.Clamp01(normalized);
        holdFillImage.color = isDash ? dashHoldColor : dotHoldColor;
    }

    private void HandleMistake(int index, MorseSignal expected, MorseSignal entered)
    {
        showingError = true;
        errorTimer = errorFeedbackDuration;
        cachedIndex = index;

        if (statusText != null)
        {
            string expectedLabel = expected == MorseSignal.Dot ? "точка (•)" : "тире (—)";
            statusText.color = errorStatusColor;
            statusText.text = "Ошибка! Ожидалось: " + expectedLabel;
        }

        if (cachedSequence != null)
        {
            RenderSequence(cachedSequence, index, highlightError: true);
        }
    }

    private void HandleEnded(bool success)
    {
        showingError = false;
        cachedSequence = null;

        if (holdFillImage != null)
        {
            holdFillImage.fillAmount = 0f;
        }

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void SetNormalStatus()
    {
        if (statusText != null)
        {
            statusText.color = normalStatusColor;
            statusText.text = "Коротко: •  |  Удержать: —";
        }
    }

    private void RenderSequence(IReadOnlyList<MorseSignal> sequence, int activeIndex, bool highlightError)
    {
        if (sequenceText == null || sequence == null)
        {
            return;
        }

        sequenceBuilder.Clear();

        for (int i = 0; i < sequence.Count; i++)
        {
            if (i > 0)
            {
                sequenceBuilder.Append("   ");
            }

            string symbol = sequence[i] == MorseSignal.Dot ? "•" : "—";

            if (i < activeIndex)
            {
                sequenceBuilder.Append("<color=#7BC47F>").Append(symbol).Append("</color>");
            }
            else if (i == activeIndex)
            {
                string colorHex = highlightError ? "#F25749" : "#FFD166";
                sequenceBuilder.Append("<color=").Append(colorHex).Append("><b>[").Append(symbol).Append("]</b></color>");
            }
            else
            {
                sequenceBuilder.Append("<color=#D8D2C5>").Append(symbol).Append("</color>");
            }
        }

        sequenceText.text = sequenceBuilder.ToString();
    }
}
