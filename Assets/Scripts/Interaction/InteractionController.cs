using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionController : MonoBehaviour
{
    private const int MaxRaycastHits = 16;

    [Header("Interaction Settings")]
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private LayerMask interactionMask = ~0;

    [Header("UI")]
    [SerializeField] private InteractionUI interactionUI;

    [Header("Input Action (Optional Override)")]
    [SerializeField] private InputActionReference interactActionReference;

    private readonly RaycastHit[] raycastHitsBuffer = new RaycastHit[MaxRaycastHits];

    private InputAction interactAction;
    private bool ownsInteractAction;

    private IInteractable currentInteractable;
    private IHoldInteractable activeHoldInteractable;
    private string currentPromptText;
    private bool isInteractionEnabled = true;

    public bool IsInteractionEnabled => isInteractionEnabled;

    public event Action<bool, float, string> OnHoldStateChanged;

    private void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (interactionUI == null)
        {
            interactionUI = FindFirstObjectByType<InteractionUI>();
        }

        InitializeInputAction();
    }

    private void OnEnable()
    {
        interactAction?.Enable();
    }

    private void OnDisable()
    {
        interactAction?.Disable();
        StopActiveHold();
        ClearCurrentInteractable();
    }

    private void OnDestroy()
    {
        if (ownsInteractAction)
        {
            interactAction?.Dispose();
        }
    }

    private void Start()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            if (playerCamera == null)
            {
                enabled = false;
                return;
            }
        }

        if (interactionUI == null)
        {
            interactionUI = FindFirstObjectByType<InteractionUI>();
        }
    }

    private void Update()
    {
        if (!isInteractionEnabled || playerCamera == null)
        {
            return;
        }

        CheckForInteractable();
        HandleInteraction();
    }

    public void SetInteractionEnabled(bool enabledState)
    {
        isInteractionEnabled = enabledState;

        if (!enabledState)
        {
            StopActiveHold();
            ClearCurrentInteractable();
        }
    }

    private void InitializeInputAction()
    {
        if (interactActionReference != null && interactActionReference.action != null)
        {
            interactAction = interactActionReference.action;
        }
        else if (InputSystem.actions != null)
        {
            interactAction = InputSystem.actions.FindAction("Player/Interact", throwIfNotFound: false);
        }

        if (interactAction == null)
        {
            ownsInteractAction = true;
            interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
        }
    }

    private void CheckForInteractable()
    {
        IInteractable foundInteractable = null;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        int hitCount = Physics.RaycastNonAlloc(ray, raycastHitsBuffer, interactionDistance, interactionMask, QueryTriggerInteraction.Ignore);

        if (hitCount > 0)
        {
            float closestDist = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                float d = raycastHitsBuffer[i].distance;
                if (d >= closestDist)
                {
                    continue;
                }

                Collider col = raycastHitsBuffer[i].collider;
                if (col == null)
                {
                    continue;
                }

                IInteractable candidate = col.GetComponentInParent<IInteractable>();
                if (candidate != null)
                {
                    closestDist = d;
                    foundInteractable = candidate;
                }
            }
        }

        if (ReferenceEquals(foundInteractable, currentInteractable))
        {
            if (currentInteractable != null)
            {
                string updatedText = currentInteractable.GetInteractionText();
                if (!string.Equals(updatedText, currentPromptText, StringComparison.Ordinal))
                {
                    currentPromptText = updatedText;
                    UpdatePromptUI(currentPromptText);
                }
            }

            return;
        }

        if (activeHoldInteractable != null && !ReferenceEquals(foundInteractable, activeHoldInteractable))
        {
            StopActiveHold();
        }

        currentInteractable = foundInteractable;

        if (currentInteractable != null)
        {
            currentPromptText = currentInteractable.GetInteractionText();
            UpdatePromptUI(currentPromptText);
        }
        else
        {
            currentPromptText = null;
            interactionUI?.HideInteraction();
        }
    }

    private void HandleInteraction()
    {
        if (interactAction == null)
        {
            return;
        }

        if (activeHoldInteractable != null)
        {
            if (interactAction.IsPressed() && ReferenceEquals(currentInteractable, activeHoldInteractable))
            {
                activeHoldInteractable.UpdateHold(Time.deltaTime);

                if (activeHoldInteractable != null && activeHoldInteractable.IsHolding)
                {
                    OnHoldStateChanged?.Invoke(true, activeHoldInteractable.HoldProgress, activeHoldInteractable.GetHoldLabel());
                }
                else
                {
                    StopActiveHold();
                }
            }
            else
            {
                StopActiveHold();
            }

            return;
        }

        if (currentInteractable == null || !interactAction.WasPressedThisFrame())
        {
            return;
        }

        if (currentInteractable is IHoldInteractable holdInteractable)
        {
            activeHoldInteractable = holdInteractable;
            activeHoldInteractable.BeginHold();

            if (activeHoldInteractable.IsHolding)
            {
                OnHoldStateChanged?.Invoke(true, activeHoldInteractable.HoldProgress, activeHoldInteractable.GetHoldLabel());
            }
            else
            {
                activeHoldInteractable = null;
            }
        }
        else
        {
            currentInteractable.Interact();
        }
    }

    private void StopActiveHold()
    {
        if (activeHoldInteractable == null)
        {
            return;
        }

        IHoldInteractable ended = activeHoldInteractable;
        activeHoldInteractable = null;
        ended.EndHold();
        OnHoldStateChanged?.Invoke(false, 0f, string.Empty);
    }

    private void UpdatePromptUI(string promptText)
    {
        if (string.IsNullOrEmpty(promptText))
        {
            interactionUI?.HideInteraction();
        }
        else
        {
            interactionUI?.ShowInteraction(promptText);
        }
    }

    private void ClearCurrentInteractable()
    {
        if (currentInteractable == null && currentPromptText == null)
        {
            return;
        }

        currentInteractable = null;
        currentPromptText = null;
        interactionUI?.HideInteraction();
    }
}
