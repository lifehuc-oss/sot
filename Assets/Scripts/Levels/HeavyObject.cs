using UnityEngine;

public class HeavyObject : MonoBehaviour, IInteractable
{
    [Header("Heavy Object Settings")]
    [SerializeField] private string displayName = "Стул";
    [SerializeField] private bool allowDirectInteract = true;
    [SerializeField] private RoomStateManager roomStateManager;
    [SerializeField] private CarryController carryController;

    [Header("Held Visual Settings")]
    [SerializeField] private Transform visualToCarry;
    [SerializeField] private Vector3 heldLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 heldLocalEulerAngles = Vector3.zero;
    [SerializeField] private Vector3 heldLocalScale = new Vector3(0.45f, 0.45f, 0.45f);

    public bool IsPickedUp { get; private set; }
    public string DisplayName => displayName;

    private void OnEnable()
    {
        if (roomStateManager == null)
        {
            roomStateManager = FindFirstObjectByType<RoomStateManager>();
        }

        if (carryController == null)
        {
            carryController = FindFirstObjectByType<CarryController>();
        }
    }

    public bool CanBePickedUp()
    {
        if (IsPickedUp || roomStateManager == null || carryController == null)
        {
            return false;
        }

        return roomStateManager.CurrentPhase == RoomPhase.Anhedonia && !carryController.IsCarryingHeavyObject;
    }

    public string GetInteractionText()
    {
        if (!allowDirectInteract || !CanBePickedUp())
        {
            return string.Empty;
        }

        return "Взять " + displayName;
    }

    public void Interact()
    {
        if (!allowDirectInteract)
        {
            return;
        }

        TryPickUp();
    }

    public bool TryPickUp()
    {
        if (!CanBePickedUp())
        {
            return false;
        }

        bool picked = carryController.PickUp(this);
        if (picked)
        {
            HobbyBase.BroadcastNarrative("В руках тяжёлый предмет (" + displayName + ").");
        }

        return picked;
    }

    public void AttachToHoldPoint(Transform holdPoint)
    {
        IsPickedUp = true;

        // Отключаем коллайдеры объекта, чтобы он не мешал движению и лучу интеракции
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (visualToCarry == null || colliders[i].transform.IsChildOf(visualToCarry))
            {
                colliders[i].enabled = false;
            }
        }

        Transform target = visualToCarry != null ? visualToCarry : transform;
        target.SetParent(holdPoint, false);
        target.localPosition = heldLocalPosition;
        target.localRotation = Quaternion.Euler(heldLocalEulerAngles);
        target.localScale = heldLocalScale;
    }

    public void HideAfterUse()
    {
        Transform target = visualToCarry != null ? visualToCarry : transform;
        if (target != null)
        {
            target.gameObject.SetActive(false);
        }
    }
}
