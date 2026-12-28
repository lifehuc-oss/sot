using UnityEngine;

public class BooksHobby : HobbyBase
{
    [Header("Books Settings")]
    [SerializeField] private Transform bookVisual;
    [SerializeField] private int balancePagesRequired = 3;
    [SerializeField] private int escalationMidPagesRequired = 6;
    [SerializeField] private int escalationHardPagesRequired = 10;
    [SerializeField] private float pageFlipTiltAngle = 14f;
    [SerializeField] private float tiltReturnSpeed = 8f;

    private int currentPagesTurned;
    private Quaternion restLocalRotation;
    private float currentTiltOffset;

    protected override void Awake()
    {
        base.Awake();

        if (bookVisual != null)
        {
            restLocalRotation = bookVisual.localRotation;
        }
    }

    protected override void Update()
    {
        base.Update();

        if (bookVisual != null && !Mathf.Approximately(currentTiltOffset, 0f))
        {
            currentTiltOffset = Mathf.MoveTowards(currentTiltOffset, 0f, tiltReturnSpeed * 20f * Time.deltaTime);
            bookVisual.localRotation = restLocalRotation * Quaternion.Euler(0f, 0f, currentTiltOffset);
        }
    }

    public override string GetInteractionText()
    {
        if (IsBurnedOut)
        {
            return "Пустая серая книга (страницы пусты)";
        }

        if (CurrentPhase == RoomPhase.Resolution)
        {
            return "Пыльные книги";
        }

        int required = GetRequiredPages();
        return "Листать книгу (" + currentPagesTurned + "/" + required + ")";
    }

    public override void Interact()
    {
        if (CurrentPhase == RoomPhase.Resolution)
        {
            RaiseNarrative("Старые книги покрылись пылью.");
            return;
        }

        if (CurrentPhase == RoomPhase.Anhedonia || IsBurnedOut)
        {
            TriggerPageTilt();
            TriggerAnhedoniaBurnout("Книга серая, а страницы пустые... Больше не приносит радости.");
            return;
        }

        TriggerPageTilt();
        currentPagesTurned++;

        int required = GetRequiredPages();
        if (currentPagesTurned >= required)
        {
            currentPagesTurned = 0;
            CompleteHobbyAction("Знакомые строки на миг возвращают покой.");
        }
    }

    protected override void OnPhaseChanged(RoomPhase newPhase)
    {
        int required = GetRequiredPages();
        if (currentPagesTurned >= required)
        {
            currentPagesTurned = Mathf.Max(0, required - 1);
        }
    }

    private int GetRequiredPages()
    {
        switch (DifficultyStage)
        {
            case 0:
                return balancePagesRequired;
            case 1:
                return escalationMidPagesRequired;
            default:
                return escalationHardPagesRequired;
        }
    }

    private void TriggerPageTilt()
    {
        if (bookVisual == null)
        {
            return;
        }

        currentTiltOffset = (currentPagesTurned % 2 == 0) ? pageFlipTiltAngle : -pageFlipTiltAngle;
        bookVisual.localRotation = restLocalRotation * Quaternion.Euler(0f, 0f, currentTiltOffset);
    }
}
