using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Handles pausing and resuming the level with Escape or Gamepad Start and hooks up pause menu buttons
public class PauseManager : MonoBehaviour
{
    #region Inspector Settings
    [Header("Pause Menu UI")]
    [SerializeField] private GameObject pauseCanvas;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button returnToTitleButton;
    [SerializeField] private Button exitButton;

    [Header("Scene")]
    [SerializeField] private string titleSceneName = "Title_Screen";
    #endregion

    private InputAction pauseAction;
    private bool paused;

    /// <summary>Binds Escape and Gamepad Start to the pause action.</summary>
    private void Awake()
    {
        pauseAction = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
        pauseAction.AddBinding("<Gamepad>/start");
    }

    /// <summary>Sets GameManager to Playing if the level was launched directly.</summary>
    private void Start()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.MainMenu)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
        }
    }

    /// <summary>Enables pause input and hooks up the pause menu button listeners.</summary>
    private void OnEnable()
    {
        pauseAction.Enable();

        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (optionsButton != null) optionsButton.onClick.AddListener(OnOptionsClicked);
        if (returnToTitleButton != null) returnToTitleButton.onClick.AddListener(ReturnToTitle);
        if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);
    }

    /// <summary>Disables pause input and removes button listeners.</summary>
    private void OnDisable()
    {
        pauseAction.Disable();

        if (resumeButton != null) resumeButton.onClick.RemoveListener(Resume);
        if (optionsButton != null) optionsButton.onClick.RemoveListener(OnOptionsClicked);
        if (returnToTitleButton != null) returnToTitleButton.onClick.RemoveListener(ReturnToTitle);
        if (exitButton != null) exitButton.onClick.RemoveListener(OnExitClicked);
    }

    /// <summary>Listens for the pause button press each frame.</summary>
    private void Update()
    {
        if (pauseAction.WasPressedThisFrame())
        {
            TogglePause();
        }
    }

    /// <summary>Toggles between paused and unpaused states.</summary>
    public void TogglePause()
    {
        if (paused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    /// <summary>Freezes the game, shows the pause menu, and selects the Resume button.</summary>
    public void Pause()
    {
        paused = true;
        Time.timeScale = 0f;

        if (pauseCanvas != null)
        {
            pauseCanvas.SetActive(true);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Paused);
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (EventSystem.current != null && resumeButton != null)
        {
            EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }
    }

    /// <summary>Unfreezes the game and hides the pause menu.</summary>
    public void Resume()
    {
        paused = false;
        Time.timeScale = 1f;

        if (pauseCanvas != null)
        {
            pauseCanvas.SetActive(false);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    /// <summary>Resets time scale and loads the title screen scene.</summary>
    public void ReturnToTitle()
    {
        paused = false;
        Time.timeScale = 1f;

        if (pauseCanvas != null)
        {
            pauseCanvas.SetActive(false);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.MainMenu);
        }

        SceneManager.LoadScene(titleSceneName);
    }

    /// <summary>Placeholder handler for the Options button.</summary>
    private void OnOptionsClicked()
    {
        Debug.Log("Options not implemented yet.");
    }

    /// <summary>Placeholder handler for the Exit button.</summary>
    private void OnExitClicked()
    {
        Debug.Log("Exit to Desktop not implemented yet.");
    }
}
