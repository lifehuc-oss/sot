using UnityEngine;

public class TrainHobby : HobbyBase, IHoldInteractable
{
    [Header("Train Settings")]
    [SerializeField] private Transform[] wheelTransforms;
    [SerializeField] private HeavyObject heavyObject;
    [SerializeField] private float wheelSpinSpeed = 240f;
    [SerializeField] private float balanceHoldDuration = 2f;
    [SerializeField] private float escalationMidHoldDuration = 5f;
    [SerializeField] private float escalationHardHoldDuration = 10f;
    [SerializeField] private float anhedoniaFailHoldDuration = 0.65f;

    private bool isHolding;
    private float holdElapsed;

    public bool IsHolding => isHolding;

    public float HoldProgress
    {
        get
        {
            float required = GetRequiredHoldDuration();
            return required > 0f ? Mathf.Clamp01(holdElapsed / required) : 0f;
        }
    }

    public override string GetInteractionText()
    {
        if (heavyObject != null && heavyObject.IsPickedUp)
        {
            return string.Empty;
        }

        if (IsBurnedOut)
        {
            if (CurrentPhase == RoomPhase.Anhedonia && heavyObject != null && heavyObject.CanBePickedUp())
            {
                return "Взять паровоз";
            }

            return "Ржавый паровоз (не помогает)";
        }

        if (CurrentPhase == RoomPhase.Resolution)
        {
            return "Модель паровоза (тихо)";
        }

        int seconds = Mathf.RoundToInt(GetRequiredHoldDuration());
        return "Крутить паровоз (удерж. E — " + seconds + "с)";
    }

    public string GetHoldLabel()
    {
        if (CurrentPhase == RoomPhase.Anhedonia || IsBurnedOut)
        {
            return "Колесо почти не поддаётся...";
        }

        return "Заводим паровоз...";
    }

    public override void Interact()
    {
        // Основное взаимодействие с паровозом выполняется через удержание IHoldInteractable.
    }

    public void BeginHold()
    {
        if (heavyObject != null && heavyObject.IsPickedUp)
        {
            return;
        }

        if (CurrentPhase == RoomPhase.Resolution)
        {
            RaiseNarrative("Паровоз больше не нужен. В комнате тихо.");
            return;
        }

        if (IsBurnedOut)
        {
            if (CurrentPhase == RoomPhase.Anhedonia && heavyObject != null && heavyObject.CanBePickedUp())
            {
                heavyObject.TryPickUp();
                return;
            }

            TriggerAnhedoniaBurnout("Ржавый паровоз замер... Больше не приносит радости.");
            return;
        }

        isHolding = true;
        holdElapsed = 0f;
    }

    public void UpdateHold(float deltaTime)
    {
        if (!isHolding)
        {
            return;
        }

        holdElapsed += deltaTime;

        if (CurrentPhase == RoomPhase.Anhedonia)
        {
            SpinWheels(deltaTime * 0.12f);

            if (holdElapsed >= anhedoniaFailHoldDuration)
            {
                isHolding = false;
                holdElapsed = 0f;
                TriggerAnhedoniaBurnout("Паровоз сереет и ржавеет на глазах... Больше не приносит радости.");
            }

            return;
        }

        SpinWheels(deltaTime);

        float required = GetRequiredHoldDuration();
        if (holdElapsed >= required)
        {
            isHolding = false;
            holdElapsed = 0f;
            CompleteHobbyAction("Мерный стук колёс паровоза ненадолго успокаивает.");
        }
    }

    public void EndHold()
    {
        isHolding = false;
        holdElapsed = 0f;
    }

    private float GetRequiredHoldDuration()
    {
        if (CurrentPhase == RoomPhase.Anhedonia)
        {
            return anhedoniaFailHoldDuration;
        }

        switch (DifficultyStage)
        {
            case 0:
                return balanceHoldDuration;
            case 1:
                return escalationMidHoldDuration;
            default:
                return escalationHardHoldDuration;
        }
    }

    private void SpinWheels(float deltaTime)
    {
        if (wheelTransforms == null)
        {
            return;
        }

        float angle = wheelSpinSpeed * deltaTime;
        for (int i = 0; i < wheelTransforms.Length; i++)
        {
            if (wheelTransforms[i] != null)
            {
                wheelTransforms[i].Rotate(Vector3.right, angle, Space.Self);
            }
        }
    }
}
