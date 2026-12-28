using System;
using UnityEngine;

public class FireController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private Telegraph telegraph;

    [Header("Fire Scale (0..100)")]
    [SerializeField] private float maxFireLevel = 100f;
    [SerializeField] private float fireBurstOnAnswer = 8f;

    [Header("Growth Rates Per Second")]
    [SerializeField] private float balanceGrowthPerMessage = 0.6f;
    [SerializeField] private float escalationGrowthPerMessage = 1.6f;
    [SerializeField] private float anhedoniaBaseGrowth = 5.0f;
    [SerializeField] private float anhedoniaGrowthPerMessage = 1.5f;
    [SerializeField] private float resolutionExtinguishRate = 18f;

    private RoomPhase currentPhase = RoomPhase.Balance;
    private int pendingMessagesCount;

    public float CurrentFireLevel { get; private set; }
    public float MaxFireLevel => maxFireLevel;
    public float FireNormalized => maxFireLevel > 0f ? CurrentFireLevel / maxFireLevel : 0f;
    public bool IsGameOverTriggered { get; private set; }

    public event Action<float, float> OnFireLevelChanged;
    public event Action OnBurnoutGameOver;

    private void OnEnable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnPendingMessagesChanged += HandlePendingMessagesChanged;
            telegraph.OnMessageAnswered += HandleTelegraphMessageAnswered;
        }
    }

    private void OnDisable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnPendingMessagesChanged -= HandlePendingMessagesChanged;
            telegraph.OnMessageAnswered -= HandleTelegraphMessageAnswered;
        }
    }

    private void Start()
    {
        if (roomStateManager != null)
        {
            currentPhase = roomStateManager.CurrentPhase;
        }

        if (telegraph != null)
        {
            pendingMessagesCount = telegraph.PendingMessagesCount;
        }

        OnFireLevelChanged?.Invoke(CurrentFireLevel, FireNormalized);
    }

    private void Update()
    {
        if (IsGameOverTriggered)
        {
            return;
        }

        if (currentPhase == RoomPhase.Resolution)
        {
            if (CurrentFireLevel > 0f)
            {
                SetFireLevel(CurrentFireLevel - resolutionExtinguishRate * Time.deltaTime);
            }

            return;
        }

        float growthPerSecond = CalculateGrowthRate();
        if (growthPerSecond > 0f)
        {
            SetFireLevel(CurrentFireLevel + growthPerSecond * Time.deltaTime);
        }
    }

    public void AddFire(float amount)
    {
        if (amount <= 0f || IsGameOverTriggered || currentPhase == RoomPhase.Resolution)
        {
            return;
        }

        SetFireLevel(CurrentFireLevel + amount);
    }

    /// <summary>
    /// Снижает уровень огня при взаимодействии с хобби.
    /// В фазе Ангедонии хобби перестают помогать (возвращает false).
    /// </summary>
    public bool ReduceFire(float amount)
    {
        if (amount <= 0f || IsGameOverTriggered)
        {
            return false;
        }

        if (currentPhase == RoomPhase.Anhedonia || currentPhase == RoomPhase.Resolution)
        {
            return false;
        }

        SetFireLevel(CurrentFireLevel - amount);
        return true;
    }

    public void ResetFire()
    {
        IsGameOverTriggered = false;
        SetFireLevel(0f, forceNotify: true);
    }

    private float CalculateGrowthRate()
    {
        switch (currentPhase)
        {
            case RoomPhase.Balance:
                return pendingMessagesCount > 0 ? pendingMessagesCount * balanceGrowthPerMessage : 0f;

            case RoomPhase.Escalation:
                return pendingMessagesCount > 0 ? pendingMessagesCount * escalationGrowthPerMessage : 0f;

            case RoomPhase.Anhedonia:
                return anhedoniaBaseGrowth + pendingMessagesCount * anhedoniaGrowthPerMessage;

            default:
                return 0f;
        }
    }

    private void SetFireLevel(float newValue, bool forceNotify = false)
    {
        float clamped = Mathf.Clamp(newValue, 0f, maxFireLevel);
        if (!forceNotify && Mathf.Approximately(clamped, CurrentFireLevel))
        {
            return;
        }

        CurrentFireLevel = clamped;
        OnFireLevelChanged?.Invoke(CurrentFireLevel, FireNormalized);

        if (!IsGameOverTriggered && CurrentFireLevel >= maxFireLevel)
        {
            TriggerBurnoutGameOver();
        }
    }

    private void TriggerBurnoutGameOver()
    {
        IsGameOverTriggered = true;
        GameManager.Instance?.SetGameState(GameState.GameOver);
        OnBurnoutGameOver?.Invoke();
    }

    private void HandlePhaseChanged(RoomPhase newPhase)
    {
        currentPhase = newPhase;
    }

    private void HandlePendingMessagesChanged(int count)
    {
        pendingMessagesCount = count;
    }

    private void HandleTelegraphMessageAnswered()
    {
        AddFire(fireBurstOnAnswer);
    }
}
