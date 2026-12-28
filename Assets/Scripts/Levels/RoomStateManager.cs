using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class RoomStateManager : MonoBehaviour
{
    [Header("Phase Settings")]
    [SerializeField] private RoomPhase initialPhase = RoomPhase.Balance;
    [SerializeField] private Volume globalVolume;
    [SerializeField] private FireController fireController;
    [SerializeField] private Telegraph telegraph;
    [SerializeField] private CarryController carryController;

    [Header("Automatic Phase Progression")]
    [SerializeField] private bool enableAutoProgression = true;
    [SerializeField] private int messagesForEscalation = 2;
    [SerializeField] private bool requireHobbyForEscalation = true;
    [SerializeField] private int totalMessagesForAnhedonia = 6;
    [SerializeField] private float escalationMaxDuration = 120f;

    [Header("Anhedonia Stall Hint & Resolution Silence")]
    [SerializeField] private float anhedoniaHintDelaySeconds = 15f;
    [SerializeField] private int burnedHobbiesForEarlyHint = 2;
    [SerializeField] private float resolutionSilenceDuration = 3f;

    [Header("Post-Processing Tuning")]
    [SerializeField] private float visualTransitionSpeed = 2.5f;
    [SerializeField] private Color balanceColorFilter = Color.white;
    [SerializeField] private Color escalationMaxColorFilter = new Color(1f, 0.42f, 0.32f, 1f);
    [SerializeField] private Color anhedoniaColorFilter = new Color(0.82f, 0.84f, 0.88f, 1f);
    [SerializeField] private Color resolutionColorFilter = new Color(0.95f, 0.96f, 0.98f, 1f);

    [SerializeField] private float balanceVignette = 0.18f;
    [SerializeField] private float escalationMaxVignette = 0.56f;
    [SerializeField] private float anhedoniaVignette = 0.44f;
    [SerializeField] private float resolutionVignette = 0.2f;

    [SerializeField] private float anhedoniaSaturation = -100f;
    [SerializeField] private float anhedoniaPostExposure = -0.25f;
    [SerializeField] private float resolutionPostExposure = 0.15f;

    [Header("Debug Controls (F1-F4: Phases, F5: Break Telegraph)")]
    [SerializeField] private bool enableDebugHotkeys = true;

    private ColorAdjustments colorAdjustments;
    private Vignette vignette;

    private float currentFireNormalized;
    private float targetSaturation;
    private float targetPostExposure;
    private float targetVignette;
    private Color targetColorFilter = Color.white;

    private InputAction debugBalanceAction;
    private InputAction debugEscalationAction;
    private InputAction debugAnhedoniaAction;
    private InputAction debugResolutionAction;
    private InputAction debugBreakTelegraphAction;

    private float anhedoniaElapsed;
    private int burnedHobbiesCount;
    private bool hasShownStopHint;
    private bool isInResolutionSilence;
    private float resolutionSilenceTimer;

    public RoomPhase CurrentPhase { get; private set; }
    public int AnsweredMessagesTotal { get; private set; }
    public int CompletedHobbiesCount { get; private set; }
    public float EscalationElapsed { get; private set; }
    public bool IsInResolutionSilence => isInResolutionSilence;

    /// <summary>
    /// Коэффициент усталости/сложности внутри фазы Escalation (0..1).
    /// </summary>
    public float EscalationProgress { get; private set; }

    /// <summary>
    /// Дискретная ступень сложности хобби: 0 — Balance, 1 — ранняя Escalation, 2 — поздняя Escalation / Anhedonia.
    /// </summary>
    public int EscalationDifficultyStage
    {
        get
        {
            if (CurrentPhase == RoomPhase.Balance)
            {
                return 0;
            }

            if (CurrentPhase == RoomPhase.Escalation)
            {
                return EscalationProgress >= 0.5f ? 2 : 1;
            }

            return 2;
        }
    }

    public event Action<RoomPhase> OnPhaseChanged;
    public event Action<float> OnEscalationProgressChanged;
    public event Action OnResolutionSilenceStarted;
    public event Action OnResolutionSilenceEnded;

    private void Awake()
    {
        CurrentPhase = initialPhase;
        InitializeVolumeOverrides();
        InitializeDebugActions();
    }

    private void OnEnable()
    {
        if (carryController == null)
        {
            carryController = FindFirstObjectByType<CarryController>();
        }

        if (fireController != null)
        {
            fireController.OnFireLevelChanged += HandleFireLevelChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnMessageAnswered += HandleTelegraphMessageAnswered;
        }

        HobbyBase.OnAnyHobbyBurnedOut += HandleHobbyBurnedOut;

        if (enableDebugHotkeys)
        {
            EnableDebugActions(true);
        }
    }

    private void OnDisable()
    {
        if (fireController != null)
        {
            fireController.OnFireLevelChanged -= HandleFireLevelChanged;
        }

        if (telegraph != null)
        {
            telegraph.OnMessageAnswered -= HandleTelegraphMessageAnswered;
        }

        HobbyBase.OnAnyHobbyBurnedOut -= HandleHobbyBurnedOut;

        EnableDebugActions(false);
    }

    private void OnDestroy()
    {
        debugBalanceAction?.Dispose();
        debugEscalationAction?.Dispose();
        debugAnhedoniaAction?.Dispose();
        debugResolutionAction?.Dispose();
        debugBreakTelegraphAction?.Dispose();
    }

    private void Start()
    {
        currentFireNormalized = fireController != null ? fireController.FireNormalized : 0f;
        RecalculateVisualTargets();
        ApplyVisualsImmediate();
        OnPhaseChanged?.Invoke(CurrentPhase);
    }

    private void Update()
    {
        if (enableDebugHotkeys)
        {
            HandleDebugHotkeys();
        }

        UpdateEscalationProgression(Time.deltaTime);
        UpdateAnhedoniaHint(Time.deltaTime);
        UpdateResolutionSilence(Time.deltaTime);
        UpdateVolumeVisuals(Time.deltaTime);
    }

    public void SetPhase(RoomPhase newPhase)
    {
        if (CurrentPhase == newPhase)
        {
            return;
        }

        CurrentPhase = newPhase;

        if (newPhase == RoomPhase.Balance)
        {
            EscalationElapsed = 0f;
            anhedoniaElapsed = 0f;
            burnedHobbiesCount = 0;
            hasShownStopHint = false;
            isInResolutionSilence = false;
            resolutionSilenceTimer = 0f;
            SetEscalationProgress(0f);
        }
        else if (newPhase == RoomPhase.Escalation)
        {
            EscalationElapsed = 0f;
            isInResolutionSilence = false;
            RecalculateEscalationProgress();
        }
        else if (newPhase == RoomPhase.Anhedonia)
        {
            anhedoniaElapsed = 0f;
            isInResolutionSilence = false;
            SetEscalationProgress(1f);
        }
        else if (newPhase == RoomPhase.Resolution)
        {
            isInResolutionSilence = true;
            resolutionSilenceTimer = resolutionSilenceDuration;
            OnResolutionSilenceStarted?.Invoke();
        }

        RecalculateVisualTargets();
        OnPhaseChanged?.Invoke(CurrentPhase);
    }

    public void AdvancePhase()
    {
        switch (CurrentPhase)
        {
            case RoomPhase.Balance:
                SetPhase(RoomPhase.Escalation);
                break;
            case RoomPhase.Escalation:
                SetPhase(RoomPhase.Anhedonia);
                break;
            case RoomPhase.Anhedonia:
                SetPhase(RoomPhase.Resolution);
                break;
        }
    }

    public void RegisterHobbyCompletion()
    {
        CompletedHobbiesCount++;
        // Не переключаем фазу мгновенно на кадре завершения хобби, чтобы игрок
        // сначала ощутил снижение огня и облегчение; переход в Escalation
        // произойдёт при следующем ответе на телеграф.
    }

    [ContextMenu("Debug/Phase: Balance")]
    private void DebugSetBalance() => SetPhase(RoomPhase.Balance);

    [ContextMenu("Debug/Phase: Escalation")]
    private void DebugSetEscalation() => SetPhase(RoomPhase.Escalation);

    [ContextMenu("Debug/Phase: Anhedonia")]
    private void DebugSetAnhedonia() => SetPhase(RoomPhase.Anhedonia);

    [ContextMenu("Debug/Phase: Resolution")]
    private void DebugSetResolution() => SetPhase(RoomPhase.Resolution);

    private void HandleHobbyBurnedOut(HobbyBase hobby)
    {
        burnedHobbiesCount++;
        TryShowAnhedoniaStopHint();
    }

    private void UpdateAnhedoniaHint(float deltaTime)
    {
        if (CurrentPhase != RoomPhase.Anhedonia || hasShownStopHint)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
        {
            return;
        }

        anhedoniaElapsed += deltaTime;
        TryShowAnhedoniaStopHint();
    }

    private void TryShowAnhedoniaStopHint()
    {
        if (hasShownStopHint || CurrentPhase != RoomPhase.Anhedonia)
        {
            return;
        }

        if (carryController != null && carryController.IsCarryingHeavyObject)
        {
            return;
        }

        if (anhedoniaElapsed >= anhedoniaHintDelaySeconds || burnedHobbiesCount >= burnedHobbiesForEarlyHint)
        {
            hasShownStopHint = true;
            HobbyBase.BroadcastNarrative("Что, если просто остановиться?");
        }
    }

    private void UpdateResolutionSilence(float deltaTime)
    {
        if (!isInResolutionSilence)
        {
            return;
        }

        resolutionSilenceTimer -= deltaTime;
        if (resolutionSilenceTimer <= 0f)
        {
            isInResolutionSilence = false;
            resolutionSilenceTimer = 0f;
            OnResolutionSilenceEnded?.Invoke();
        }
    }

    private void HandleTelegraphMessageAnswered()
    {
        AnsweredMessagesTotal++;
        RecalculateEscalationProgress();
        EvaluateAutoProgression();
    }

    private void UpdateEscalationProgression(float deltaTime)
    {
        if (CurrentPhase != RoomPhase.Escalation)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.GameOver)
        {
            return;
        }

        EscalationElapsed += deltaTime;
        RecalculateEscalationProgress();

        if (enableAutoProgression && escalationMaxDuration > 0f && EscalationElapsed >= escalationMaxDuration)
        {
            SetPhase(RoomPhase.Anhedonia);
        }
    }

    private void RecalculateEscalationProgress()
    {
        if (CurrentPhase != RoomPhase.Escalation)
        {
            return;
        }

        float timeProgress = escalationMaxDuration > 0f
            ? Mathf.Clamp01(EscalationElapsed / escalationMaxDuration)
            : 0f;

        int escalationSpan = Mathf.Max(1, totalMessagesForAnhedonia - messagesForEscalation);
        int messagesDuringEscalation = Mathf.Max(0, AnsweredMessagesTotal - messagesForEscalation);
        float messageProgress = Mathf.Clamp01((float)messagesDuringEscalation / escalationSpan);

        SetEscalationProgress(Mathf.Max(timeProgress, messageProgress));
    }

    private void SetEscalationProgress(float newProgress)
    {
        float clamped = Mathf.Clamp01(newProgress);
        if (Mathf.Approximately(clamped, EscalationProgress))
        {
            return;
        }

        EscalationProgress = clamped;
        OnEscalationProgressChanged?.Invoke(EscalationProgress);
    }

    private void EvaluateAutoProgression()
    {
        if (!enableAutoProgression)
        {
            return;
        }

        if (CurrentPhase == RoomPhase.Balance)
        {
            bool enoughMessages = AnsweredMessagesTotal >= messagesForEscalation;
            bool hobbyRequirementMet = !requireHobbyForEscalation || CompletedHobbiesCount >= 1;

            if (enoughMessages && hobbyRequirementMet)
            {
                SetPhase(RoomPhase.Escalation);
            }
        }
        else if (CurrentPhase == RoomPhase.Escalation)
        {
            if (AnsweredMessagesTotal >= totalMessagesForAnhedonia)
            {
                SetPhase(RoomPhase.Anhedonia);
            }
        }
    }

    private void HandleFireLevelChanged(float fireLevel, float normalized)
    {
        currentFireNormalized = normalized;
        RecalculateVisualTargets();
    }

    private void InitializeVolumeOverrides()
    {
        if (globalVolume == null)
        {
            globalVolume = FindFirstObjectByType<Volume>();
        }

        if (globalVolume == null)
        {
            Debug.LogWarning("RoomStateManager: Global Volume не найден — постпроцессинг фаз отключён.", this);
            return;
        }

        // Используем volume.profile (runtime-копию), чтобы не изменять sharedProfile на диске.
        VolumeProfile runtimeProfile = globalVolume.profile;
        if (runtimeProfile == null)
        {
            Debug.LogWarning("RoomStateManager: у Global Volume отсутствует VolumeProfile.", this);
            return;
        }

        if (!runtimeProfile.TryGet(out colorAdjustments))
        {
            colorAdjustments = runtimeProfile.Add<ColorAdjustments>(false);
        }

        colorAdjustments.active = true;
        colorAdjustments.saturation.overrideState = true;
        colorAdjustments.colorFilter.overrideState = true;
        colorAdjustments.postExposure.overrideState = true;

        if (!runtimeProfile.TryGet(out vignette))
        {
            vignette = runtimeProfile.Add<Vignette>(false);
        }

        vignette.active = true;
        vignette.intensity.overrideState = true;
        vignette.smoothness.overrideState = true;
        vignette.color.overrideState = true;
    }

    private void RecalculateVisualTargets()
    {
        float fire = Mathf.Clamp01(currentFireNormalized);

        switch (CurrentPhase)
        {
            case RoomPhase.Balance:
                targetSaturation = 0f;
                targetPostExposure = 0f;
                targetColorFilter = Color.Lerp(balanceColorFilter, escalationMaxColorFilter, fire * 0.25f);
                targetVignette = Mathf.Lerp(balanceVignette, escalationMaxVignette, fire * 0.25f);
                break;

            case RoomPhase.Escalation:
                // В Эскалации комната остаётся цветной (обесцвечивание — строго в Ангедонии),
                // а тревожный красный оттенок и виньетка зависят от текущего уровня огня.
                targetSaturation = 0f;
                targetPostExposure = Mathf.Lerp(0f, -0.15f, fire);
                targetColorFilter = Color.Lerp(balanceColorFilter, escalationMaxColorFilter, fire * 0.9f);
                targetVignette = Mathf.Lerp(balanceVignette, escalationMaxVignette, fire);
                break;

            case RoomPhase.Anhedonia:
                targetSaturation = anhedoniaSaturation;
                targetPostExposure = anhedoniaPostExposure;
                targetColorFilter = anhedoniaColorFilter;
                targetVignette = Mathf.Lerp(anhedoniaVignette, escalationMaxVignette, fire * 0.5f);
                break;

            case RoomPhase.Resolution:
                targetSaturation = anhedoniaSaturation;
                targetPostExposure = resolutionPostExposure;
                targetColorFilter = resolutionColorFilter;
                targetVignette = resolutionVignette;
                break;
        }
    }

    private void ApplyVisualsImmediate()
    {
        if (colorAdjustments != null)
        {
            colorAdjustments.saturation.value = targetSaturation;
            colorAdjustments.postExposure.value = targetPostExposure;
            colorAdjustments.colorFilter.value = targetColorFilter;
        }

        if (vignette != null)
        {
            vignette.intensity.value = targetVignette;
        }
    }

    private void UpdateVolumeVisuals(float deltaTime)
    {
        float step = visualTransitionSpeed * deltaTime;

        if (colorAdjustments != null)
        {
            if (!Mathf.Approximately(colorAdjustments.saturation.value, targetSaturation))
            {
                colorAdjustments.saturation.value = Mathf.MoveTowards(
                    colorAdjustments.saturation.value,
                    targetSaturation,
                    step * 45f
                );
            }

            if (!Mathf.Approximately(colorAdjustments.postExposure.value, targetPostExposure))
            {
                colorAdjustments.postExposure.value = Mathf.MoveTowards(
                    colorAdjustments.postExposure.value,
                    targetPostExposure,
                    step * 0.5f
                );
            }

            colorAdjustments.colorFilter.value = Color.Lerp(
                colorAdjustments.colorFilter.value,
                targetColorFilter,
                Mathf.Clamp01(step)
            );
        }

        if (vignette != null && !Mathf.Approximately(vignette.intensity.value, targetVignette))
        {
            vignette.intensity.value = Mathf.MoveTowards(
                vignette.intensity.value,
                targetVignette,
                step * 0.35f
            );
        }
    }

    private void InitializeDebugActions()
    {
        debugBalanceAction = new InputAction("DebugPhaseBalance", InputActionType.Button, "<Keyboard>/f1");
        debugEscalationAction = new InputAction("DebugPhaseEscalation", InputActionType.Button, "<Keyboard>/f2");
        debugAnhedoniaAction = new InputAction("DebugPhaseAnhedonia", InputActionType.Button, "<Keyboard>/f3");
        debugResolutionAction = new InputAction("DebugPhaseResolution", InputActionType.Button, "<Keyboard>/f4");
        debugBreakTelegraphAction = new InputAction("DebugBreakTelegraph", InputActionType.Button, "<Keyboard>/f5");
    }

    private void EnableDebugActions(bool enable)
    {
        if (enable)
        {
            debugBalanceAction?.Enable();
            debugEscalationAction?.Enable();
            debugAnhedoniaAction?.Enable();
            debugResolutionAction?.Enable();
            debugBreakTelegraphAction?.Enable();
        }
        else
        {
            debugBalanceAction?.Disable();
            debugEscalationAction?.Disable();
            debugAnhedoniaAction?.Disable();
            debugResolutionAction?.Disable();
            debugBreakTelegraphAction?.Disable();
        }
    }

    private void HandleDebugHotkeys()
    {
        if (debugBalanceAction != null && debugBalanceAction.WasPressedThisFrame())
        {
            SetPhase(RoomPhase.Balance);
        }
        else if (debugEscalationAction != null && debugEscalationAction.WasPressedThisFrame())
        {
            SetPhase(RoomPhase.Escalation);
        }
        else if (debugAnhedoniaAction != null && debugAnhedoniaAction.WasPressedThisFrame())
        {
            SetPhase(RoomPhase.Anhedonia);
        }
        else if (debugResolutionAction != null && debugResolutionAction.WasPressedThisFrame())
        {
            SetPhase(RoomPhase.Resolution);
        }
        else if (debugBreakTelegraphAction != null && debugBreakTelegraphAction.WasPressedThisFrame())
        {
            if (telegraph != null)
            {
                telegraph.BreakTelegraph();
            }
            else
            {
                Debug.LogWarning("RoomStateManager: ссылка на Telegraph не назначена для F5.", this);
            }
        }
    }
}
