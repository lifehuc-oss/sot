using System;
using UnityEngine;

public class Telegraph : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private CarryController carryController;
    [SerializeField] private GameObject intactVisualRoot;
    [SerializeField] private GameObject brokenVisualRoot;

    [Header("Shatter & Memory Fragment")]
    [SerializeField] private Material shardBrassMaterial;
    [SerializeField] private Material shardWoodMaterial;
    [SerializeField] private GameObject memoryFragmentPrefab;
    [SerializeField] private int shardCount = 10;
    [SerializeField] private float shardExplosionForce = 2.6f;

    [Header("Call Intervals (Seconds)")]
    [SerializeField] private float firstBalanceCallDelay = 4f;
    [SerializeField] private float balanceInterval = 10f;
    [SerializeField] private float escalationStartInterval = 5f;
    [SerializeField] private float escalationMinInterval = 2f;
    [SerializeField] private float escalationRampDuration = 60f;
    [SerializeField] private float anhedoniaContinuousInterval = 1.5f;

    [Header("Interaction Prompts")]
    [SerializeField] private string idlePrompt = "Осмотреть телеграф";
    [SerializeField] private string answerPrompt = "Ответить на сообщение";
    [SerializeField] private string anhedoniaPrompt = "Ответить на сообщение (визг не прекращается)";
    [SerializeField] private string smashPrompt = "Разбить телеграф";

    private RoomPhase currentPhase = RoomPhase.Balance;
    private float callTimer;
    private float escalationElapsed;
    private bool pendingFragmentSpawn;
    private Vector3 shatterWorldCenter;

    public int PendingMessagesCount { get; private set; }
    public bool IsRinging { get; private set; }
    public bool IsContinuousRinging { get; private set; }
    public bool IsBroken { get; private set; }

    public event Action<int> OnPendingMessagesChanged;
    public event Action<bool> OnRingingStateChanged;
    public event Action OnMessageAnswered;
    public event Action OnMorseMinigameRequested;
    public event Action OnBreakConfirmationRequested;
    public event Action OnTelegraphImpact;
    public event Action OnTelegraphBroken;
    public event Action<MemoryFragment> OnMemoryFragmentSpawned;
    public event Action<string> OnNarrativeFeedbackRequested;

    private void OnEnable()
    {
        if (carryController == null)
        {
            carryController = FindFirstObjectByType<CarryController>();
        }

        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged += HandlePhaseChanged;
            roomStateManager.OnResolutionSilenceEnded += HandleResolutionSilenceEnded;
        }
    }

    private void OnDisable()
    {
        if (roomStateManager != null)
        {
            roomStateManager.OnPhaseChanged -= HandlePhaseChanged;
            roomStateManager.OnResolutionSilenceEnded -= HandleResolutionSilenceEnded;
        }
    }

    private void Start()
    {
        if (roomStateManager != null)
        {
            currentPhase = roomStateManager.CurrentPhase;
        }

        if (brokenVisualRoot != null)
        {
            brokenVisualRoot.SetActive(false);
        }

        shatterWorldCenter = GetShatterOrigin();
        callTimer = currentPhase == RoomPhase.Balance ? firstBalanceCallDelay : GetIntervalForPhase(currentPhase);
        OnPendingMessagesChanged?.Invoke(PendingMessagesCount);
        OnRingingStateChanged?.Invoke(IsRinging);
    }

    private void Update()
    {
        if (IsBroken || currentPhase == RoomPhase.Resolution)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
        {
            return;
        }

        if (currentPhase == RoomPhase.Escalation)
        {
            escalationElapsed += Time.deltaTime;
        }

        callTimer -= Time.deltaTime;
        if (callTimer <= 0f)
        {
            ReceiveIncomingMessage();
            callTimer = GetIntervalForPhase(currentPhase);
        }
    }

    public string GetInteractionText()
    {
        if (IsBroken)
        {
            return string.Empty;
        }

        if (CanOfferSmash())
        {
            return smashPrompt;
        }

        if (currentPhase == RoomPhase.Anhedonia)
        {
            return anhedoniaPrompt;
        }

        return PendingMessagesCount > 0 ? answerPrompt : idlePrompt;
    }

    public void Interact()
    {
        if (IsBroken)
        {
            return;
        }

        // Правильное решение в Ангедонии: разбить телеграф тяжёлым предметом
        if (CanOfferSmash())
        {
            GameManager.Instance?.SetGameState(GameState.ModalUI);
            OnBreakConfirmationRequested?.Invoke();
            return;
        }

        if (PendingMessagesCount <= 0 && !IsContinuousRinging)
        {
            OnNarrativeFeedbackRequested?.Invoke("Телеграф пока молчит.");
            return;
        }

        // Ложный путь в Ангедонии: продолжение работы за телеграфом усиливает пожар
        if (currentPhase == RoomPhase.Anhedonia)
        {
            CompleteMessageAnswer();
            OnNarrativeFeedbackRequested?.Invoke("Телеграф визжит без остановки... Работа только разжигает огонь.");
            return;
        }

        // В фазах Balance / Escalation запускается ритм-мини-игра Морзе
        if (OnMorseMinigameRequested != null)
        {
            OnMorseMinigameRequested.Invoke();
        }
        else
        {
            CompleteMessageAnswer();
        }
    }

    public void ConfirmBreakTelegraph()
    {
        if (IsBroken)
        {
            return;
        }

        GameManager.Instance?.SetGameState(GameState.Playing);

        if (carryController != null && carryController.IsCarryingHeavyObject)
        {
            carryController.PlaySmashAnimation(BreakTelegraph);
        }
        else
        {
            BreakTelegraph();
        }
    }

    public void CancelBreakTelegraph()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.ModalUI)
        {
            GameManager.Instance.SetGameState(GameState.Playing);
        }
    }

    public void CompleteMessageAnswer()
    {
        if (IsBroken)
        {
            return;
        }

        if (PendingMessagesCount > 0)
        {
            PendingMessagesCount--;
            OnPendingMessagesChanged?.Invoke(PendingMessagesCount);
        }

        UpdateRingingState();
        OnMessageAnswered?.Invoke();
    }

    public void BreakTelegraph()
    {
        if (IsBroken)
        {
            return;
        }

        shatterWorldCenter = GetShatterOrigin();

        IsBroken = true;
        IsContinuousRinging = false;
        PendingMessagesCount = 0;
        pendingFragmentSpawn = true;

        SetRinging(false);
        OnPendingMessagesChanged?.Invoke(PendingMessagesCount);

        HideIntactVisual();
        DisableTelegraphColliders();

        if (brokenVisualRoot != null)
        {
            brokenVisualRoot.SetActive(true);
        }

        SpawnLowPolyShards(shatterWorldCenter);

        OnTelegraphImpact?.Invoke();
        OnTelegraphBroken?.Invoke();
        GameManager.Instance?.MarkTelegraphCompleted();
        roomStateManager?.SetPhase(RoomPhase.Resolution);
    }

    private bool CanOfferSmash()
    {
        return !IsBroken &&
               currentPhase == RoomPhase.Anhedonia &&
               carryController != null &&
               carryController.IsCarryingHeavyObject;
    }

    private Vector3 GetShatterOrigin()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col != null)
        {
            return col.bounds.center;
        }

        return transform.position;
    }

    private void DisableTelegraphColliders()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = false;
        }
    }

    private void SpawnLowPolyShards(Vector3 origin)
    {
        int count = Mathf.Clamp(shardCount, 8, 12);
        GameObject shardsParent = new GameObject("TelegraphShards");

        for (int i = 0; i < count; i++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "TelegraphShard_" + i;
            shard.transform.SetParent(shardsParent.transform, false);

            Vector3 randomOffset = new Vector3(
                UnityEngine.Random.Range(-0.14f, 0.14f),
                UnityEngine.Random.Range(-0.04f, 0.08f),
                UnityEngine.Random.Range(-0.08f, 0.08f)
            );
            shard.transform.position = origin + randomOffset;
            shard.transform.rotation = UnityEngine.Random.rotation;

            // Разнообразные лоу-поли обломки (латунные пластины и деревянные щепки)
            bool isBrass = i % 2 == 0;
            shard.transform.localScale = isBrass
                ? new Vector3(
                    UnityEngine.Random.Range(0.05f, 0.11f),
                    UnityEngine.Random.Range(0.02f, 0.05f),
                    UnityEngine.Random.Range(0.05f, 0.10f))
                : new Vector3(
                    UnityEngine.Random.Range(0.08f, 0.16f),
                    UnityEngine.Random.Range(0.03f, 0.06f),
                    UnityEngine.Random.Range(0.04f, 0.09f));

            MeshRenderer mr = shard.GetComponent<MeshRenderer>();
            Material chosenMat = isBrass ? shardBrassMaterial : shardWoodMaterial;
            if (chosenMat != null && mr != null)
            {
                mr.sharedMaterial = chosenMat;
            }

            Rigidbody rb = shard.AddComponent<Rigidbody>();
            rb.mass = 0.25f;
            rb.linearDamping = 0.4f;
            rb.angularDamping = 0.5f;

            Vector3 burstDir = new Vector3(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(0.55f, 1.35f),
                UnityEngine.Random.Range(-1f, 0.4f)
            ).normalized;

            rb.AddForce(burstDir * UnityEngine.Random.Range(shardExplosionForce * 0.65f, shardExplosionForce), ForceMode.Impulse);
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * 6f, ForceMode.Impulse);
        }
    }

    private void HandleResolutionSilenceEnded()
    {
        if (!pendingFragmentSpawn)
        {
            return;
        }

        pendingFragmentSpawn = false;
        SpawnMemoryFragment();
    }

    private void SpawnMemoryFragment()
    {
        if (memoryFragmentPrefab == null)
        {
            Debug.LogWarning("Telegraph: memoryFragmentPrefab не назначен!", this);
            return;
        }

        Vector3 spawnPos = shatterWorldCenter + new Vector3(0f, 0.08f, -0.06f);
        GameObject fragmentObj = Instantiate(memoryFragmentPrefab, spawnPos, Quaternion.Euler(0f, 180f, 0f));
        fragmentObj.name = "MemoryPhotoFragment";

        MemoryFragment fragment = fragmentObj.GetComponent<MemoryFragment>();
        OnMemoryFragmentSpawned?.Invoke(fragment);
        OnNarrativeFeedbackRequested?.Invoke("Из-под обломков телеграфа показалась старая фотография...");
    }

    private void ReceiveIncomingMessage()
    {
        PendingMessagesCount++;
        OnPendingMessagesChanged?.Invoke(PendingMessagesCount);
        UpdateRingingState();
    }

    private void HandlePhaseChanged(RoomPhase newPhase)
    {
        currentPhase = newPhase;

        if (newPhase == RoomPhase.Escalation)
        {
            escalationElapsed = 0f;
        }

        if (newPhase == RoomPhase.Anhedonia && !IsBroken)
        {
            IsContinuousRinging = true;
            if (PendingMessagesCount <= 0)
            {
                PendingMessagesCount = 1;
                OnPendingMessagesChanged?.Invoke(PendingMessagesCount);
            }
            SetRinging(true);
        }
        else if (newPhase == RoomPhase.Resolution)
        {
            IsContinuousRinging = false;
            SetRinging(false);
        }
        else
        {
            IsContinuousRinging = false;
            UpdateRingingState();
        }

        callTimer = GetIntervalForPhase(newPhase);
    }

    private float GetIntervalForPhase(RoomPhase phase)
    {
        switch (phase)
        {
            case RoomPhase.Balance:
                return balanceInterval;

            case RoomPhase.Escalation:
                float t = escalationRampDuration > 0f
                    ? Mathf.Clamp01(escalationElapsed / escalationRampDuration)
                    : 1f;
                return Mathf.Lerp(escalationStartInterval, escalationMinInterval, t);

            case RoomPhase.Anhedonia:
                return anhedoniaContinuousInterval;

            default:
                return float.PositiveInfinity;
        }
    }

    private void UpdateRingingState()
    {
        bool shouldRing = !IsBroken && (IsContinuousRinging || PendingMessagesCount > 0);
        SetRinging(shouldRing);
    }

    private void SetRinging(bool ringing)
    {
        if (IsRinging == ringing)
        {
            return;
        }

        IsRinging = ringing;
        OnRingingStateChanged?.Invoke(IsRinging);
    }

    private void HideIntactVisual()
    {
        if (intactVisualRoot != null)
        {
            intactVisualRoot.SetActive(false);
            return;
        }

        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = false;
        }
    }
}
