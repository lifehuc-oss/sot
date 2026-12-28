using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionController : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private LayerMask interactionMask = ~0;

    [Header("UI")]
    [SerializeField] private InteractionUI interactionUI;

    [Header("Input Action (Optional Override)")]
    [SerializeField] private InputActionReference interactActionReference;

    private InputAction interactAction;
    private bool ownsInteractAction;

    private IInteractable currentInteractable;
    private IHoldInteractable activeHoldInteractable;
    private bool isInteractionEnabled = true;

    public bool IsInteractionEnabled => isInteractionEnabled;

    public event Action<bool, float, string> OnHoldStateChanged;

    private void Awake()
    {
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

    private void Update()
    {
        if (!isInteractionEnabled)
        {
            return;
        }

        // Наивная реализация прототипа: обращение к Camera.main и поиск UI каждый кадр
        Camera activeCam = Camera.main != null ? Camera.main : playerCamera;
        if (activeCam == null)
        {
            return;
        }

        CheckForInteractableNaive(activeCam);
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

    private void CheckForInteractableNaive(Camera activeCam)
    {
        // Аллоцирующий Physics.RaycastAll без LayerMask + сортировка через LINQ каждый кадр
        Ray ray = new Ray(activeCam.transform.position, activeCam.transform.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance);
        RaycastHit[] sortedHits = hits.OrderBy(h => h.distance).ToArray();

        IInteractable foundInteractable = null;
        for (int i = 0; i < sortedHits.Length; i++)
        {
            IInteractable candidate = sortedHits[i].collider.GetComponentInParent<IInteractable>();
            if (candidate != null)
            {
                foundInteractable = candidate;
                break;
            }
        }

        if (activeHoldInteractable != null && !ReferenceEquals(foundInteractable, activeHoldInteractable))
        {
            StopActiveHold();
        }

        currentInteractable = foundInteractable;

        InteractionUI ui = interactionUI != null ? interactionUI : FindFirstObjectByType<InteractionUI>();
        if (currentInteractable != null)
        {
            // Перезапись строки UI каждый кадр без кэширования предыдущего текста
            string prompt = currentInteractable.GetInteractionText();
            if (!string.IsNullOrEmpty(prompt))
            {
                ui?.ShowInteraction("[E] " + prompt);
            }
            else
            {
                ui?.HideInteraction();
            }
        }
        else
        {
            ui?.HideInteraction();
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

    private void ClearCurrentInteractable()
    {
        currentInteractable = null;
        InteractionUI ui = interactionUI != null ? interactionUI : FindFirstObjectByType<InteractionUI>();
        ui?.HideInteraction();
    }
}
