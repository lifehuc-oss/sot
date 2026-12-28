using System;
using UnityEngine;

public abstract class HobbyBase : MonoBehaviour, IInteractable
{
    private static readonly int DesaturationPropertyId = Shader.PropertyToID("_Desaturation");

    [Header("Hobby Core References")]
    [SerializeField] protected RoomStateManager roomStateManager;
    [SerializeField] protected FireController fireController;
    [SerializeField] protected Renderer[] targetRenderers;

    [Header("Hobby Balance & Visuals")]
    [SerializeField] protected float fireReductionAmount = 25f;
    [SerializeField] protected float desaturationFadeSpeed = 1.6f;

    private MaterialPropertyBlock propertyBlock;
    private float targetDesaturation;

    public bool IsBurnedOut { get; protected set; }
    public float CurrentDesaturation { get; private set; }

    protected RoomPhase CurrentPhase => roomStateManager != null ? roomStateManager.CurrentPhase : RoomPhase.Balance;
    protected int DifficultyStage => roomStateManager != null ? roomStateManager.EscalationDifficultyStage : 0;

    public event Action<HobbyBase> OnHobbyCompleted;
    public event Action<HobbyBase> OnHobbyBurnedOut;

    public static event Action<HobbyBase> OnAnyHobbyCompleted;
    public static event Action<HobbyBase> OnAnyHobbyBurnedOut;
    public static event Action<string> OnNarrativeMessageRequested;

    protected virtual void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();

        if (targetRenderers == null || targetRenderers.Length == 0)
        {
            targetRenderers = GetComponentsInChildren<Renderer>(true);
        }
    }

    protected virtual void OnEnable()
    {
        if (roomStateManager == null)
        {
            roomStateManager = FindFirstObjectByType<RoomStateManager>();
        }

        if (fireController == null)
        {
            fireController = FindFirstObjectByType<FireController>();
        }

        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
        }
    }

    protected virtual void OnDisable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
        }
    }

    protected virtual void Update()
    {
        if (Mathf.Approximately(CurrentDesaturation, targetDesaturation))
        {
            return;
        }

        CurrentDesaturation = Mathf.MoveTowards(
            CurrentDesaturation,
            targetDesaturation,
            desaturationFadeSpeed * Time.deltaTime
        );

        ApplyDesaturationToRenderers(CurrentDesaturation);
    }

    public abstract void Interact();
    public abstract string GetInteractionText();

    protected virtual void OnPhaseChanged(RoomPhase newPhase)
    {
    }

    protected virtual void OnAnhedoniaVisualDegrade()
    {
    }

    protected void ReduceFireStep(float amount)
    {
        if (amount <= 0f || IsBurnedOut || CurrentPhase == RoomPhase.Anhedonia || CurrentPhase == RoomPhase.Resolution)
        {
            return;
        }

        fireController?.ReduceFire(amount);
    }

    protected void CompleteHobbyAction(string narrativeMessage = null)
    {
        if (IsBurnedOut || CurrentPhase == RoomPhase.Anhedonia || CurrentPhase == RoomPhase.Resolution)
        {
            return;
        }

        bool reduced = fireController == null || fireController.ReduceFire(fireReductionAmount);
        if (reduced)
        {
            roomStateManager?.RegisterHobbyCompletion();
            OnHobbyCompleted?.Invoke(this);
            OnAnyHobbyCompleted?.Invoke(this);

            if (!string.IsNullOrEmpty(narrativeMessage))
            {
                RaiseNarrative(narrativeMessage);
            }
        }
    }

    protected void TriggerAnhedoniaBurnout(string narrativeMessage)
    {
        if (CurrentPhase != RoomPhase.Anhedonia)
        {
            return;
        }

        bool firstBurnout = !IsBurnedOut;
        IsBurnedOut = true;
        targetDesaturation = 1f;

        OnAnhedoniaVisualDegrade();

        if (!string.IsNullOrEmpty(narrativeMessage))
        {
            RaiseNarrative(narrativeMessage);
        }

        if (firstBurnout)
        {
            OnHobbyBurnedOut?.Invoke(this);
            OnAnyHobbyBurnedOut?.Invoke(this);
        }
    }

    public static void BroadcastNarrative(string message)
    {
        RaiseNarrative(message);
    }

    protected static void RaiseNarrative(string message)
    {
        if (!string.IsNullOrEmpty(message))
        {
            OnNarrativeMessageRequested?.Invoke(message);
        }
    }

    private void HandlePhaseChanged(RoomPhase newPhase)
    {
        if (newPhase == RoomPhase.Balance && IsBurnedOut)
        {
            IsBurnedOut = false;
            targetDesaturation = 0f;
        }

        OnPhaseChanged(newPhase);
    }

    private void ApplyDesaturationToRenderers(float value)
    {
        if (targetRenderers == null || propertyBlock == null)
        {
            return;
        }

        for (int i = 0; i < targetRenderers.Length; i++)
        {
            Renderer r = targetRenderers[i];
            if (r == null)
            {
                continue;
            }

            r.GetPropertyBlock(propertyBlock);
            propertyBlock.SetFloat(DesaturationPropertyId, value);
            r.SetPropertyBlock(propertyBlock);
        }
    }
}
