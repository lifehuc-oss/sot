using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum MorseSignal
{
    Dot,
    Dash
}

public class MorseMinigame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Telegraph telegraph;
    [SerializeField] private RoomStateManager roomStateManager;

    [Header("Timing Settings")]
    [SerializeField] private float dashThresholdSeconds = 0.28f;
    [SerializeField] private int balanceMinLength = 3;
    [SerializeField] private int balanceMaxLength = 4;
    [SerializeField] private int escalationMinLength = 4;
    [SerializeField] private int escalationMaxLength = 6;

    private readonly List<MorseSignal> currentSequence = new List<MorseSignal>(6);

    private InputAction signalKeyAction;
    private InputAction cancelAction;

    private bool isActive;
    private bool isSignalKeyHeld;
    private float currentHoldTime;
    private int currentIndex;

    public bool IsActive => isActive;
    public IReadOnlyList<MorseSignal> CurrentSequence => currentSequence;
    public int CurrentIndex => currentIndex;
    public float DashThresholdSeconds => dashThresholdSeconds;

    public event Action<IReadOnlyList<MorseSignal>, int> OnMinigameStarted;
    public event Action<IReadOnlyList<MorseSignal>, int> OnSequenceProgressChanged;
    public event Action<float, bool> OnHoldProgressChanged;
    public event Action<int, MorseSignal, MorseSignal> OnSignalMistake;
    public event Action<bool> OnMinigameEnded;

    private void Awake()
    {
        signalKeyAction = new InputAction("MorseSignal", InputActionType.Button, "<Keyboard>/space");
        cancelAction = new InputAction("MorseCancel", InputActionType.Button, "<Keyboard>/escape");
    }

    private void OnEnable()
    {
        if (telegraph != null)
        {
            telegraph.OnMorseMinigameRequested += HandleMorseMinigameRequested;
            telegraph.OnTelegraphBroken += HandleTelegraphBroken;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }
    }

    private void OnDisable()
    {
        if (telegraph != null)
        {
            telegraph.OnMorseMinigameRequested -= HandleMorseMinigameRequested;
            telegraph.OnTelegraphBroken -= HandleTelegraphBroken;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
        }

        DisableInputActions();
    }

    private void OnDestroy()
    {
        signalKeyAction?.Dispose();
        cancelAction?.Dispose();
    }

    private void Update()
    {
        if (!isActive)
        {
            return;
        }

        if (cancelAction != null && cancelAction.WasPressedThisFrame())
        {
            EndMinigame(success: false);
            return;
        }

        if (signalKeyAction == null)
        {
            return;
        }

        if (signalKeyAction.WasPressedThisFrame())
        {
            isSignalKeyHeld = true;
            currentHoldTime = 0f;
            OnHoldProgressChanged?.Invoke(0f, false);
        }

        if (isSignalKeyHeld)
        {
            if (signalKeyAction.IsPressed())
            {
                currentHoldTime += Time.deltaTime;
                float normalized = dashThresholdSeconds > 0f
                    ? Mathf.Clamp01(currentHoldTime / dashThresholdSeconds)
                    : 1f;
                OnHoldProgressChanged?.Invoke(normalized, currentHoldTime >= dashThresholdSeconds);
            }

            if (signalKeyAction.WasReleasedThisFrame())
            {
                MorseSignal entered = currentHoldTime >= dashThresholdSeconds
                    ? MorseSignal.Dash
                    : MorseSignal.Dot;

                isSignalKeyHeld = false;
                currentHoldTime = 0f;
                OnHoldProgressChanged?.Invoke(0f, false);

                EvaluateSignal(entered);
            }
        }
    }

    private void HandleMorseMinigameRequested()
    {
        if (isActive || telegraph == null || telegraph.IsBroken)
        {
            return;
        }

        StartMinigame();
    }

    private void HandleTelegraphBroken()
    {
        if (isActive)
        {
            EndMinigame(success: false, restorePlayingState: false);
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (isActive && newState == GameState.GameOver)
        {
            EndMinigame(success: false, restorePlayingState: false);
        }
    }

    private void StartMinigame()
    {
        GenerateSequence();
        currentIndex = 0;
        isSignalKeyHeld = false;
        currentHoldTime = 0f;
        isActive = true;

        GameManager.Instance?.SetGameState(GameState.Minigame);
        EnableInputActions();

        OnMinigameStarted?.Invoke(currentSequence, currentIndex);
        OnHoldProgressChanged?.Invoke(0f, false);
    }

    private void GenerateSequence()
    {
        currentSequence.Clear();

        RoomPhase phase = roomStateManager != null ? roomStateManager.CurrentPhase : RoomPhase.Balance;
        int minLen = phase == RoomPhase.Balance ? balanceMinLength : escalationMinLength;
        int maxLen = phase == RoomPhase.Balance ? balanceMaxLength : escalationMaxLength;
        int length = UnityEngine.Random.Range(minLen, maxLen + 1);

        bool hasDot = false;
        bool hasDash = false;

        for (int i = 0; i < length; i++)
        {
            MorseSignal signal = UnityEngine.Random.value < 0.5f ? MorseSignal.Dot : MorseSignal.Dash;
            if (signal == MorseSignal.Dot)
            {
                hasDot = true;
            }
            else
            {
                hasDash = true;
            }

            currentSequence.Add(signal);
        }

        // Гарантируем, что в последовательности есть и точка, и тире
        if (!hasDot && currentSequence.Count > 1)
        {
            currentSequence[currentSequence.Count - 1] = MorseSignal.Dot;
        }
        else if (!hasDash && currentSequence.Count > 1)
        {
            currentSequence[currentSequence.Count - 1] = MorseSignal.Dash;
        }
    }

    private void EvaluateSignal(MorseSignal entered)
    {
        if (currentIndex < 0 || currentIndex >= currentSequence.Count)
        {
            return;
        }

        MorseSignal expected = currentSequence[currentIndex];
        if (entered == expected)
        {
            currentIndex++;
            OnSequenceProgressChanged?.Invoke(currentSequence, currentIndex);

            if (currentIndex >= currentSequence.Count)
            {
                EndMinigame(success: true);
                telegraph?.CompleteMessageAnswer();
            }
        }
        else
        {
            // Ошибка сбрасывает текущий символ с коротким визуальным фидбеком
            OnSignalMistake?.Invoke(currentIndex, expected, entered);
        }
    }

    private void EndMinigame(bool success, bool restorePlayingState = true)
    {
        if (!isActive)
        {
            return;
        }

        isActive = false;
        isSignalKeyHeld = false;
        currentHoldTime = 0f;

        DisableInputActions();
        OnHoldProgressChanged?.Invoke(0f, false);

        if (restorePlayingState && (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.GameOver))
        {
            GameManager.Instance?.SetGameState(GameState.Playing);
        }

        OnMinigameEnded?.Invoke(success);
    }

    private void EnableInputActions()
    {
        signalKeyAction?.Enable();
        cancelAction?.Enable();
    }

    private void DisableInputActions()
    {
        signalKeyAction?.Disable();
        cancelAction?.Disable();
    }
}
