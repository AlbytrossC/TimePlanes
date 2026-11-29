using UnityEngine;

// Persistent game manager that tracks the overall game state and scene transitions
public class GameManager : MonoBehaviour
{
    #region Singleton Setup (make child of Mono later)
    private static GameManager instance;
    public static GameManager Instance
    {
        get { return instance; }
    }

    /// <summary>Sets up the persistent singleton instance.</summary>
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject); // Prevent duplicates
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject); // Persist across scenes
    }
    #endregion

    #region Game State Management
    /// <summary>High-level application and gameplay states tracked by GameManager.</summary>
    public enum GameState
    {
        MainMenu,
        StageSelection,
        Playing,
        Paused,
        GameOver
    }

    public GameState CurrentGameState { get; private set; }

    /// <summary>Updates the current game state.</summary>
    public void SetGameState(GameState state)
    {
        CurrentGameState = state;
    }
    #endregion

    #region Scene Management
    /// <summary>Transitions to the scene with the given name via a smooth 1s fade to/from black.</summary>
    public void GoToScene(string sceneName)
    {
        SceneTransitionManager.LoadScene(sceneName);
    }
    #endregion
    
    #region Buttons Management
    /// <summary>Loads the Stage Select scene to begin a game.</summary>
    public void StartGame()
    {
        GoToScene("Stage_Select");
    }

    /// <summary>Exits the application.</summary>
    public void QuitGame()
    {
        Application.Quit();
    }

    /// <summary>Cycles to the settings panel via the scene's PanelSwitcher.</summary>
    public void OpenSettings()
    {
        PanelSwitcher panelSwitcher = FindFirstObjectByType<PanelSwitcher>();
        if (panelSwitcher != null)
        {
            panelSwitcher.OnPageCycle();
        }
    }
    #endregion
    
}
