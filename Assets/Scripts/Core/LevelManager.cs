using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelManager : MonoBehaviour
{
    public const string HubSceneName = "Hub_2D";
    public const string Level1SceneName = "Level1_Telegraph";
    public const string Level2SceneName = "Level2_Lady";
    public const string Level3SceneName = "Level3_Student";
    public const string Level4SceneName = "Level4_Final";

    public static LevelManager Instance { get; private set; }

    public event Action<string> OnSceneLoadRequested;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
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
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void LoadHub()
    {
        if (SceneManager.GetActiveScene().name != HubSceneName)
        {
            GameManager.Instance?.MarkReturningFrom3DLevel();
        }

        LoadScene(HubSceneName);
    }

    public void LoadLevel1()
    {
        LoadScene(Level1SceneName);
    }

    public void LoadLevel2()
    {
        LoadScene(Level2SceneName);
    }

    public void LoadLevel3()
    {
        LoadScene(Level3SceneName);
    }

    public void LoadLevel4()
    {
        LoadScene(Level4SceneName);
    }

    public void RestartCurrentLevel()
    {
        string activeSceneName = SceneManager.GetActiveScene().name;
        LoadScene(activeSceneName);
    }

    public void LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("LevelManager: имя сцены не задано.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("LevelManager: сцена '" + sceneName + "' не добавлена в Build Settings.", this);
            return;
        }

        Time.timeScale = 1f;
        GameManager.Instance?.SetGameState(GameState.Playing);
        OnSceneLoadRequested?.Invoke(sceneName);
        SceneManager.LoadScene(sceneName);
    }
}
