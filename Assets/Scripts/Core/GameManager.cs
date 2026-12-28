using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    Playing,
    Minigame,
    ModalUI,
    GameOver
}

public class GameManager : MonoBehaviour
{
    public const string Level1FragmentId = "Level1_Telegraph_Photo";
    public const string Level2FragmentId = "Level2_Lady_Medallion";
    public const string Level3FragmentId = "Level3_Student_Mask";

    public static GameManager Instance { get; private set; }

    [Header("Scene Controller References")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private InteractionController interactionController;

    private readonly HashSet<string> collectedFragments = new HashSet<string>();

    public GameState CurrentState { get; private set; } = GameState.Playing;
    public bool IsTelegraphCompleted { get; private set; }
    public bool IsLadyCompleted { get; private set; }
    public bool IsStudentCompleted { get; private set; }
    public bool IsFinalCompleted { get; private set; }
    public bool PendingEpilogue { get; private set; }
    public bool AreAllThreeLevelsCompleted => IsTelegraphCompleted && IsLadyCompleted && IsStudentCompleted;
    public bool ReturningFrom3DLevel { get; private set; }
    public int LastCompletedLevelIndex { get; private set; }
    public int CollectedFragmentsCount => collectedFragments.Count;
    public IReadOnlyCollection<string> CollectedFragments => collectedFragments;

    public event Action<GameState> OnGameStateChanged;
    public event Action<string, int> OnFragmentCollected;
    public event Action OnTelegraphCompleted;
    public event Action OnLadyCompleted;
    public event Action OnStudentCompleted;
    public event Action OnFinalCompleted;
    public event Action<int> OnLevelCompleted;
    public event Action OnProgressReset;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Instance.RegisterSceneControllers(playerController, interactionController);
            Instance.SetGameState(GameState.Playing);

            if (GetComponent<RoomStateManager>() == null && GetComponent<FireController>() == null)
            {
                Destroy(gameObject);
            }
            else
            {
                Destroy(this);
            }

            return;
        }

        Instance = this;

        if (transform.parent != null)
        {
            transform.SetParent(null);
        }

        DontDestroyOnLoad(gameObject);
        LoadProgressFromDisk();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        ResolveSceneControllersIfMissing();
        ApplyControlState(CurrentState);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Instance = null;
        }
    }

    public void RegisterSceneControllers(PlayerController player, InteractionController interaction)
    {
        playerController = player;
        interactionController = interaction;
        ApplyControlState(CurrentState);
    }

    public void SetGameState(GameState newState)
    {
        bool changed = CurrentState != newState;
        CurrentState = newState;

        ApplyControlState(newState);

        if (changed)
        {
            OnGameStateChanged?.Invoke(newState);
        }
    }

    public bool CollectFragment(string fragmentId)
    {
        if (string.IsNullOrWhiteSpace(fragmentId))
        {
            return false;
        }

        if (!collectedFragments.Add(fragmentId))
        {
            return false;
        }

        SaveProgressToDisk();
        OnFragmentCollected?.Invoke(fragmentId, collectedFragments.Count);
        return true;
    }

    public bool HasFragment(string fragmentId)
    {
        return !string.IsNullOrWhiteSpace(fragmentId) && collectedFragments.Contains(fragmentId);
    }

    public void CompleteLevel(int levelIndex, string fragmentId = null)
    {
        bool levelFlagChanged = false;

        switch (levelIndex)
        {
            case 1:
                if (!IsTelegraphCompleted)
                {
                    IsTelegraphCompleted = true;
                    levelFlagChanged = true;
                }
                break;

            case 2:
                if (!IsLadyCompleted)
                {
                    IsLadyCompleted = true;
                    levelFlagChanged = true;
                }
                break;

            case 3:
                if (!IsStudentCompleted)
                {
                    IsStudentCompleted = true;
                    levelFlagChanged = true;
                }
                break;
        }

        LastCompletedLevelIndex = levelIndex;

        bool fragmentAdded = false;
        if (!string.IsNullOrWhiteSpace(fragmentId))
        {
            fragmentAdded = collectedFragments.Add(fragmentId);
        }

        if (levelFlagChanged || fragmentAdded)
        {
            SaveProgressToDisk();
        }

        if (fragmentAdded)
        {
            OnFragmentCollected?.Invoke(fragmentId, collectedFragments.Count);
        }

        if (levelFlagChanged)
        {
            if (levelIndex == 1) OnTelegraphCompleted?.Invoke();
            else if (levelIndex == 2) OnLadyCompleted?.Invoke();
            else if (levelIndex == 3) OnStudentCompleted?.Invoke();
            OnLevelCompleted?.Invoke(levelIndex);
        }
    }

    public void MarkTelegraphCompleted() => CompleteLevel(1);
    public void MarkLadyCompleted() => CompleteLevel(2);
    public void MarkStudentCompleted() => CompleteLevel(3);

    public void CompleteFinalLevel()
    {
        bool changed = !IsFinalCompleted;
        IsFinalCompleted = true;
        PendingEpilogue = true;
        LastCompletedLevelIndex = 4;

        SaveProgressToDisk();

        if (changed)
        {
            OnFinalCompleted?.Invoke();
            OnLevelCompleted?.Invoke(4);
        }
    }

    public bool ConsumePendingEpilogue()
    {
        if (!PendingEpilogue)
        {
            return false;
        }

        PendingEpilogue = false;
        return true;
    }

    public void GrantAllThreeFragmentsForDebug()
    {
        IsTelegraphCompleted = true;
        IsLadyCompleted = true;
        IsStudentCompleted = true;
        IsFinalCompleted = false;
        PendingEpilogue = false;
        LastCompletedLevelIndex = 3;

        collectedFragments.Add(Level1FragmentId);
        collectedFragments.Add(Level2FragmentId);
        collectedFragments.Add(Level3FragmentId);

        SaveProgressToDisk();
        OnFragmentCollected?.Invoke(Level3FragmentId, collectedFragments.Count);
        OnLevelCompleted?.Invoke(3);
    }

    public void MarkReturningFrom3DLevel()
    {
        ReturningFrom3DLevel = true;
    }

    public bool ConsumeReturningFrom3DLevel()
    {
        if (!ReturningFrom3DLevel)
        {
            return false;
        }

        ReturningFrom3DLevel = false;
        return true;
    }

    public void ResetProgress()
    {
        collectedFragments.Clear();
        IsTelegraphCompleted = false;
        IsLadyCompleted = false;
        IsStudentCompleted = false;
        IsFinalCompleted = false;
        PendingEpilogue = false;
        ReturningFrom3DLevel = false;
        LastCompletedLevelIndex = 0;
        SaveSystem.DeleteSave();
        OnProgressReset?.Invoke();
    }

    private void LoadProgressFromDisk()
    {
        GameSaveData data = SaveSystem.Load();
        IsTelegraphCompleted = data.isTelegraphCompleted;
        IsLadyCompleted = data.isLadyCompleted;
        IsStudentCompleted = data.isStudentCompleted;
        IsFinalCompleted = data.isFinalCompleted;

        collectedFragments.Clear();
        if (data.collectedFragments != null)
        {
            for (int i = 0; i < data.collectedFragments.Count; i++)
            {
                string id = data.collectedFragments[i];
                if (!string.IsNullOrWhiteSpace(id))
                {
                    collectedFragments.Add(id);
                }
            }
        }
    }

    private void SaveProgressToDisk()
    {
        SaveSystem.Save(IsTelegraphCompleted, IsLadyCompleted, IsStudentCompleted, collectedFragments, IsFinalCompleted);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        playerController = null;
        interactionController = null;
        ResolveSceneControllersIfMissing();
        SetGameState(GameState.Playing);
    }

    private void ResolveSceneControllersIfMissing()
    {
        if (playerController == null)
        {
            playerController = FindFirstObjectByType<PlayerController>();
        }

        if (interactionController == null)
        {
            interactionController = FindFirstObjectByType<InteractionController>();
        }
    }

    private void ApplyControlState(GameState state)
    {
        ResolveSceneControllersIfMissing();

        bool allowControl = state == GameState.Playing;

        if (playerController != null)
        {
            playerController.SetControlEnabled(allowControl);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (interactionController != null)
        {
            interactionController.SetInteractionEnabled(allowControl);
        }
    }
}
