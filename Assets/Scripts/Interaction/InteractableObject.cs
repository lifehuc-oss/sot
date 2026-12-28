using UnityEngine;

public class InteractableObject : MonoBehaviour, IInteractable
{
    [Header("Interaction Settings")]
    [SerializeField] private string interactionText = "Взаимодействовать";

    public virtual void Interact()
    {
        Debug.Log("Взаимодействие с объектом: " + gameObject.name);
    }

    public virtual string GetInteractionText()
    {
        return interactionText;
    }
}
