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
    /// <summary>Loads the scene with the given name.</summary>
    public void GoToScene(string sceneName)
    {
        // Implement scene transition logic here
        UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
    }
    #endregion
    
    #region Buttons Management
    public void StartGame()
    {
        GoToScene("Stage_Select");
    }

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
