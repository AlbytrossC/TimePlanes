using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Handles Pause, Stage Complete, and Game Over overlay screens, dimmer sheet, and 3-2-1 countdown
public class PauseManager : MonoBehaviour
{
    #region Inspector Settings
    [Header("Pause Menu UI")]
    [SerializeField] private GameObject pauseCanvas;
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button returnToTitleButton;
    [SerializeField] private Button exitButton;

    [Header("Stage Complete UI")]
    [SerializeField] private GameObject stageCompletePanel;
    [SerializeField] private TMP_Text pointsValueText;
    [SerializeField] private TMP_Text killsBonusText;
    [SerializeField] private TMP_Text missedPenaltyText;
    [SerializeField] private TMP_Text stageTotalText;
    [SerializeField] private Button replayButton;
    [SerializeField] private Button nextStageButton;
    [SerializeField] private Button selectLevelButton;
    [SerializeField] private Button stageCompleteMenuButton;

    [Header("Game Over UI")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private Button restartLevelButton;
    [SerializeField] private TMP_Text restartLevelButtonText;
    [SerializeField] private Button gameOverMenuButton;

    [Header("Scenes")]
    [SerializeField] private string titleSceneName = "Title_Screen";
    [SerializeField] private string stageSelectSceneName = "Stage_Select";

    [Header("Overlay Open Animation (DOTween)")]
    [SerializeField] private float panelPopStartScale = 0.70f;
    [SerializeField] private float panelPopStartAlpha = 0.30f;
    [SerializeField] private float panelPopDuration = 0.22f;
    [SerializeField] private float dimTargetAlpha = 0.50f;

    [Header("Resume / Level-Start Countdown (DOTween)")]
    [SerializeField] private bool countdownOnLevelStart = true;
    [SerializeField] private float countdownStepDuration = 1f;
    [SerializeField] private float countdownStartScale = 0.85f;
    [SerializeField] private float countdownEndScale = 1.15f;
    [SerializeField] private Color countdown3Color = new Color(0.937f, 0.267f, 0.267f, 1f);
    [SerializeField] private Color countdown2Color = new Color(0.980f, 0.800f, 0.082f, 1f);
    [SerializeField] private Color countdown1Color = new Color(0.290f, 0.871f, 0.502f, 1f);
    #endregion

    #region Runtime State
    private InputAction pauseAction;
    private bool paused;
    private bool outcomeScreenOpen;
    private bool isCountingDown;
    private Coroutine countdownRoutine;
    private Image dimBackdrop;
    private TMP_Text countdownText;
    private TMP_Text stageRankBadgeText;
    private bool stageCompleteLayoutUpgraded;
    private string unlockedNextSceneName;
    private int gameOverLevelNumber = 1;
    #endregion

    #region Lifecycle
    /// <summary>Binds Escape and Gamepad Start to the pause action, auto-finds panels, builds the dim backdrop and countdown UI, and ensures level progress CSV is loaded.</summary>
    private void Awake()
    {
        pauseAction = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
        pauseAction.AddBinding("<Gamepad>/start");
        AutoFindPanels();
        EnsureBackdropAndCountdownUI();
        LevelProgressManager.EnsureLoaded();
    }

    /// <summary>Begins the level coming out of pause with the 3-2-1 countdown (or sets Playing directly if disabled).</summary>
    private void Start()
    {
        if (countdownOnLevelStart)
        {
            BeginResumeCountdown(fromMenu: false);
        }
        else if (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameManager.GameState.MainMenu)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
        }
    }

    /// <summary>Enables pause input and hooks up all overlay menu button listeners.</summary>
    private void OnEnable()
    {
        pauseAction.Enable();
        SetAllButtonListeners(true);
    }

    /// <summary>Disables pause input and removes all overlay menu button listeners.</summary>
    private void OnDisable()
    {
        pauseAction.Disable();
        SetAllButtonListeners(false);
    }

    /// <summary>Adds or removes click listeners for all Pause, Stage Complete, and Game Over buttons.</summary>
    private void SetAllButtonListeners(bool subscribe)
    {
        BindButton(resumeButton, Resume, subscribe);
        BindButton(optionsButton, OnOptionsClicked, subscribe);
        BindButton(returnToTitleButton, ReturnToTitle, subscribe);
        BindButton(exitButton, OnExitClicked, subscribe);

        BindButton(replayButton, ReplayStage, subscribe);
        BindButton(nextStageButton, GoToNextStage, subscribe);
        BindButton(selectLevelButton, GoToStageSelect, subscribe);
        BindButton(stageCompleteMenuButton, ReturnToTitle, subscribe);

        BindButton(restartLevelButton, RestartFromLevelStageA, subscribe);
        BindButton(gameOverMenuButton, ReturnToTitle, subscribe);
    }

    /// <summary>Safely adds or removes a single UnityAction click listener on a button.</summary>
    private static void BindButton(Button button, UnityEngine.Events.UnityAction action, bool subscribe)
    {
        if (button == null)
        {
            return;
        }

        if (subscribe)
        {
            button.onClick.AddListener(action);
        }
        else
        {
            button.onClick.RemoveListener(action);
        }
    }

    /// <summary>Listens for the pause button press each frame when no outcome screen is open.</summary>
    private void Update()
    {
        if (outcomeScreenOpen)
        {
            return;
        }

        if (pauseAction.WasPressedThisFrame())
        {
            TogglePause();
        }
    }
    #endregion

    #region Pause & Outcome Screens
    /// <summary>Toggles between paused and unpaused states (cancelling and re-pausing if pressed during the 3-2-1 countdown).</summary>
    public void TogglePause()
    {
        if (outcomeScreenOpen)
        {
            return;
        }

        if (isCountingDown)
        {
            CancelCountdown();
            Pause();
            return;
        }

        if (paused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    /// <summary>Freezes the game, fades in the dim backdrop, shows the pause menu, and selects the Resume button.</summary>
    public void Pause()
    {
        CancelCountdown();
        paused = true;
        Time.timeScale = 0f;

        ShowOnlyPanel(mainMenuPanel);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Paused);
        }

        ShowCursorAndSelect(resumeButton);
    }

    /// <summary>Hides the pause menu and starts the 3-2-1 resume countdown while fading out the dim backdrop.</summary>
    public void Resume()
    {
        if (outcomeScreenOpen || isCountingDown)
        {
            return;
        }

        BeginResumeCountdown(fromMenu: true);
    }

    /// <summary>Displays the Stage Complete screen with receipt score breakdown, Grape Soda rank badge, and unlocks the next stage in the CSV.</summary>
    public void ShowStageComplete(int points, int kills, int missed)
    {
        outcomeScreenOpen = true;
        paused = true;
        Time.timeScale = 0f;

        int killBonus = 10 * kills;
        int missedPenalty = 10 * missed;
        int stageTotal = points + killBonus - missedPenalty;

        string currentCode = LevelProgressManager.GetCurrentStageCode();
        string achievedRank = LevelProgressManager.CalculateRank(currentCode, stageTotal);
        unlockedNextSceneName = LevelProgressManager.CompleteStage(currentCode, stageTotal);
        LevelProgressManager.PendingLives = null;

        EnsureStageCompleteBreakdownAndRankUI();

        if (pointsValueText != null)
        {
            pointsValueText.text = points.ToString("N0");
        }
        if (killsBonusText != null)
        {
            killsBonusText.text = "+" + killBonus.ToString("N0");
        }
        if (missedPenaltyText != null)
        {
            missedPenaltyText.text = "-" + missedPenalty.ToString("N0");
        }
        if (stageTotalText != null)
        {
            stageTotalText.text = stageTotal.ToString("N0");
        }
        if (stageRankBadgeText != null)
        {
            RankBadgeHelper.ApplyRankStyle(stageRankBadgeText, achievedRank);
            Transform rtr = stageRankBadgeText.transform;
            rtr.DOKill();
            rtr.localScale = Vector3.one * 0.5f;
            rtr.DOScale(Vector3.one, 0.30f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(stageRankBadgeText.gameObject);
        }

        ShowOnlyPanel(stageCompletePanel);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Paused);
        }

        ShowCursorAndSelect(nextStageButton != null ? nextStageButton : replayButton);
    }

    /// <summary>Ensures all Stage Complete receipt labels/values are active, properly labelled, and paired beside a Grape Soda Rank badge.</summary>
    private void EnsureStageCompleteBreakdownAndRankUI()
    {
        AutoFindPanels();
        if (stageCompletePanel == null)
        {
            return;
        }

        Transform card = stageCompletePanel.transform.Find("Stage Complete Card");
        Transform sb = card != null ? card.Find("Score Breakdown") : null;
        if (sb == null)
        {
            return;
        }

        // Activate every child in Score Breakdown and restore any stripped receipt labels
        TMP_FontAsset hdrFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/EditUndo SDF");
        TMP_FontAsset lblFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/EditUndoLine SDF");
        TMP_FontAsset numFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Jersey25 SDF");

        RestoreReceiptRow(sb.Find("Points Row"), "Points:", lblFont, numFont, ref pointsValueText);
        RestoreReceiptRow(sb.Find("Kills Row"), "Kills x 10:", lblFont, numFont, ref killsBonusText);
        RestoreReceiptRow(sb.Find("Missed Row"), "Miss x 10:", lblFont, numFont, ref missedPenaltyText);
        RestoreReceiptRow(sb.Find("Total Row"), "TOTAL:", hdrFont, numFont, ref stageTotalText);

        if (stageCompleteLayoutUpgraded)
        {
            return;
        }
        stageCompleteLayoutUpgraded = true;

        // Convert Score Breakdown into a 2-column horizontal layout: Receipt Rows (left) + Grape Soda Rank Badge (right)
        VerticalLayoutGroup oldVlg = sb.GetComponent<VerticalLayoutGroup>();
        if (oldVlg != null)
        {
            DestroyImmediate(oldVlg);
        }

        GameObject rowsCol = new GameObject("Receipt Column", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        rowsCol.layer = 5;
        rowsCol.transform.SetParent(sb, false);

        VerticalLayoutGroup rvlg = rowsCol.GetComponent<VerticalLayoutGroup>();
        rvlg.spacing = 6f;
        rvlg.childAlignment = TextAnchor.MiddleCenter;
        rvlg.childControlWidth = true;
        rvlg.childControlHeight = true;
        rvlg.childForceExpandWidth = true;
        rvlg.childForceExpandHeight = false;

        LayoutElement rle = rowsCol.GetComponent<LayoutElement>();
        rle.flexibleWidth = 1f;
        rle.minHeight = 165f;
        rle.preferredHeight = 165f;

        string[] rowNames = { "Points Row", "Kills Row", "Missed Row", "Total Row" };
        for (int i = 0; i < rowNames.Length; i++)
        {
            Transform rowTr = sb.Find(rowNames[i]);
            if (rowTr != null)
            {
                rowTr.SetParent(rowsCol.transform, false);
            }
        }

        HorizontalLayoutGroup sbHlg = sb.GetComponent<HorizontalLayoutGroup>();
        if (sbHlg == null)
        {
            sbHlg = sb.gameObject.AddComponent<HorizontalLayoutGroup>();
        }
        sbHlg.padding = new RectOffset(6, 10, 0, 0);
        sbHlg.spacing = 16f;
        sbHlg.childAlignment = TextAnchor.MiddleCenter;
        sbHlg.childControlWidth = true;
        sbHlg.childControlHeight = true;
        sbHlg.childForceExpandWidth = false;
        sbHlg.childForceExpandHeight = true;

        GameObject rankCol = new GameObject("Rank Badge Box", typeof(RectTransform), typeof(LayoutElement));
        rankCol.layer = 5;
        rankCol.transform.SetParent(sb, false);
        LayoutElement bkle = rankCol.GetComponent<LayoutElement>();
        bkle.minWidth = 150f;
        bkle.preferredWidth = 160f;
        bkle.flexibleWidth = 0f;

        GameObject rankObj = new GameObject("Stage Rank Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        rankObj.layer = 5;
        rankObj.transform.SetParent(rankCol.transform, false);
        RectTransform rrt = rankObj.GetComponent<RectTransform>();
        rrt.anchorMin = Vector2.zero;
        rrt.anchorMax = Vector2.one;
        rrt.offsetMin = Vector2.zero;
        rrt.offsetMax = Vector2.zero;

        TextMeshProUGUI rtmp = rankObj.GetComponent<TextMeshProUGUI>();
        rtmp.fontSize = 104f;
        rtmp.alignment = TextAlignmentOptions.Center;
        rtmp.raycastTarget = false;
        stageRankBadgeText = rtmp;
    }

    /// <summary>Ensures a receipt row and its left label / right value TMPs are active, sized, and assigned.</summary>
    private static void RestoreReceiptRow(Transform row, string labelText, TMP_FontAsset leftFont, TMP_FontAsset rightFont, ref TMP_Text valueRef)
    {
        if (row == null)
        {
            return;
        }

        row.gameObject.SetActive(true);
        if (row.childCount >= 2)
        {
            GameObject leftGo = row.GetChild(0).gameObject;
            GameObject rightGo = row.GetChild(1).gameObject;
            leftGo.SetActive(true);
            rightGo.SetActive(true);

            TMP_Text leftTmp = leftGo.GetComponent<TMP_Text>();
            if (leftTmp != null)
            {
                leftTmp.text = labelText;
                leftTmp.enableAutoSizing = false;
                leftTmp.textWrappingMode = TextWrappingModes.NoWrap;
                leftTmp.overflowMode = TextOverflowModes.Overflow;
                if (leftFont != null)
                {
                    leftTmp.font = leftFont;
                }
            }

            TMP_Text rightTmp = rightGo.GetComponent<TMP_Text>();
            if (rightTmp != null)
            {
                rightTmp.enableAutoSizing = false;
                rightTmp.textWrappingMode = TextWrappingModes.NoWrap;
                rightTmp.overflowMode = TextOverflowModes.Overflow;
                if (rightFont != null)
                {
                    rightTmp.font = rightFont;
                }
                valueRef = rightTmp;
            }
        }
    }

    /// <summary>Displays the Game Over screen when the last life is lost and resets current-level stage progress to Stage A.</summary>
    public void ShowGameOver()
    {
        outcomeScreenOpen = true;
        paused = true;
        Time.timeScale = 0f;

        gameOverLevelNumber = LevelProgressManager.GetCurrentLevelNumber();
        LevelProgressManager.ResetLevelStageProgress(gameOverLevelNumber);
        LevelProgressManager.RecordGameOver();
        LevelProgressManager.PendingLives = null;

        if (restartLevelButtonText != null)
        {
            restartLevelButtonText.text = "RECOVER CHECKPOINT (" + gameOverLevelNumber + "A)";
        }

        ShowOnlyPanel(gameOverPanel);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.GameOver);
        }

        ShowCursorAndSelect(restartLevelButton);
    }
    #endregion

    #region Button Handlers
    /// <summary>Restarts the current stage fresh from Stage Complete with full starting lives.</summary>
    public void ReplayStage()
    {
        LevelProgressManager.PendingLives = null;
        LoadLevelScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Loads the newly unlocked next stage if present in Build Settings, otherwise opens Stage Select.</summary>
    public void GoToNextStage()
    {
        LevelProgressManager.PendingLives = null;
        if (!string.IsNullOrEmpty(unlockedNextSceneName) && Application.CanStreamedLevelBeLoaded(unlockedNextSceneName))
        {
            LoadLevelScene(unlockedNextSceneName);
            return;
        }

        GoToStageSelect();
    }

    /// <summary>Loads the Stage Select scene with a smooth fade transition.</summary>
    public void GoToStageSelect()
    {
        LevelProgressManager.PendingLives = null;
        paused = false;
        outcomeScreenOpen = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.StageSelection);
        }

        SceneTransitionManager.LoadScene(stageSelectSceneName);
    }

    /// <summary>Restarts the current level from its Stage A scene with full starting lives after Game Over.</summary>
    public void RestartFromLevelStageA()
    {
        LevelProgressManager.PendingLives = null;
        string stageAScene = LevelProgressManager.GetLevelStageASceneName(gameOverLevelNumber);
        if (!Application.CanStreamedLevelBeLoaded(stageAScene))
        {
            stageAScene = SceneManager.GetActiveScene().name;
        }
        LoadLevelScene(stageAScene);
    }

    /// <summary>Clears retry lives and loads the title screen scene with a smooth fade transition.</summary>
    public void ReturnToTitle()
    {
        LevelProgressManager.PendingLives = null;
        paused = false;
        outcomeScreenOpen = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.MainMenu);
        }

        SceneTransitionManager.LoadScene(titleSceneName);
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
    #endregion

    #region Helpers
    /// <summary>Auto-discovers overlay panel references under pauseCanvas if any are unassigned.</summary>
    private void AutoFindPanels()
    {
        if (pauseCanvas == null)
        {
            return;
        }

        Transform root = pauseCanvas.transform;
        if (mainMenuPanel == null)
        {
            mainMenuPanel = root.Find("Main Menu Panel")?.gameObject;
        }
        if (stageCompletePanel == null)
        {
            stageCompletePanel = root.Find("Stage Complete Panel")?.gameObject;
        }
        if (gameOverPanel == null)
        {
            gameOverPanel = root.Find("Game Over Panel")?.gameObject;
        }
    }

    /// <summary>Activates pauseCanvas, enables the dim backdrop and only the requested screen panel, and plays their DOTween entrance.</summary>
    private void ShowOnlyPanel(GameObject activePanel)
    {
        AutoFindPanels();
        EnsureBackdropAndCountdownUI();

        if (pauseCanvas != null)
        {
            bool wasCanvasActive = pauseCanvas.activeSelf;
            pauseCanvas.SetActive(true);
            Transform root = pauseCanvas.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                GameObject child = root.GetChild(i).gameObject;
                if (dimBackdrop != null && child == dimBackdrop.gameObject)
                {
                    child.SetActive(true);
                }
                else
                {
                    child.SetActive(child == activePanel);
                }
            }

            if (dimBackdrop != null)
            {
                dimBackdrop.transform.SetAsFirstSibling();
                dimBackdrop.DOKill();
                if (!wasCanvasActive)
                {
                    Color c = dimBackdrop.color;
                    c.a = 0f;
                    dimBackdrop.color = c;
                }
                dimBackdrop.DOFade(dimTargetAlpha, panelPopDuration)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(dimBackdrop.gameObject);
            }
        }
        else if (activePanel != null)
        {
            activePanel.SetActive(true);
        }

        PlayPanelPopIn(activePanel);
    }

    /// <summary>Creates the full-screen DimBackdrop (index 0) and centered 1/4-screen CountdownText inside pauseCanvas if missing.</summary>
    private void EnsureBackdropAndCountdownUI()
    {
        if (pauseCanvas == null)
        {
            return;
        }

        Transform root = pauseCanvas.transform;

        if (dimBackdrop == null)
        {
            Transform existingDim = root.Find("DimBackdrop");
            if (existingDim != null)
            {
                dimBackdrop = existingDim.GetComponent<Image>();
            }
            else
            {
                GameObject dimObj = new GameObject("DimBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dimObj.transform.SetParent(root, false);
                dimObj.transform.SetAsFirstSibling();

                RectTransform drt = dimObj.GetComponent<RectTransform>();
                drt.anchorMin = Vector2.zero;
                drt.anchorMax = Vector2.one;
                drt.offsetMin = Vector2.zero;
                drt.offsetMax = Vector2.zero;
                drt.localScale = Vector3.one;

                dimBackdrop = dimObj.GetComponent<Image>();
                dimBackdrop.color = new Color(0f, 0f, 0f, 0f);
                dimBackdrop.raycastTarget = false;
            }
        }

        if (countdownText == null)
        {
            Transform existingCd = root.Find("CountdownText");
            if (existingCd != null)
            {
                countdownText = existingCd.GetComponent<TMP_Text>();
            }
            else
            {
                GameObject cdObj = new GameObject("CountdownText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                cdObj.transform.SetParent(root, false);
                cdObj.transform.SetAsLastSibling();

                RectTransform crt = cdObj.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0.5f, 0.5f);
                crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = Vector2.zero;
                crt.sizeDelta = new Vector2(400f, 400f);

                TextMeshProUGUI tmp = cdObj.GetComponent<TextMeshProUGUI>();
                TMP_FontAsset stripedFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/EditUndoLine SDF");
                if (stripedFont != null)
                {
                    tmp.font = stripedFont;
                }
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.raycastTarget = false;
                tmp.text = string.Empty;

                countdownText = tmp;
                cdObj.SetActive(false);
            }
        }
    }

    /// <summary>Starts the 3-2-1 resume countdown (red 3 -> yellow 2 -> green 1) while fading the dim sheet from 50% to 0%.</summary>
    private void BeginResumeCountdown(bool fromMenu)
    {
        CancelCountdown();
        AutoFindPanels();
        EnsureBackdropAndCountdownUI();

        paused = true;
        isCountingDown = true;
        Time.timeScale = 0f;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Paused);
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        if (pauseCanvas != null)
        {
            pauseCanvas.SetActive(true);
            Transform root = pauseCanvas.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                GameObject child = root.GetChild(i).gameObject;
                bool keepDim = dimBackdrop != null && child == dimBackdrop.gameObject;
                bool keepMenuForFadeOut = fromMenu && mainMenuPanel != null && child == mainMenuPanel;
                child.SetActive(keepDim || keepMenuForFadeOut);
            }
        }

        if (fromMenu && mainMenuPanel != null)
        {
            PlayPanelPopOut(mainMenuPanel);
        }

        countdownRoutine = StartCoroutine(CountdownRoutine());
    }

    /// <summary>Runs the 3 -> 2 -> 1 scaled countdown (1/4 screen height) and fades the dim backdrop from 50% to 0%, then resumes gameplay.</summary>
    private IEnumerator CountdownRoutine()
    {
        float totalDuration = countdownStepDuration * 3f;

        if (dimBackdrop != null)
        {
            dimBackdrop.transform.SetAsFirstSibling();
            dimBackdrop.DOKill();
            Color c = dimBackdrop.color;
            c.a = dimTargetAlpha;
            dimBackdrop.color = c;

            dimBackdrop.DOFade(0f, totalDuration)
                .SetEase(Ease.Linear)
                .SetUpdate(true)
                .SetLink(dimBackdrop.gameObject);
        }

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);
            countdownText.transform.SetAsLastSibling();

            // Size the countdown glyph to 1/4 of the canvas/screen height
            RectTransform canvasRt = pauseCanvas != null ? pauseCanvas.GetComponent<RectTransform>() : null;
            float canvasHeight = (canvasRt != null && canvasRt.rect.height > 0f) ? canvasRt.rect.height : 1080f;
            countdownText.fontSize = canvasHeight * 0.25f;

            string[] labels = { "3", "2", "1" };
            Color[] colors = { countdown3Color, countdown2Color, countdown1Color };

            for (int i = 0; i < labels.Length; i++)
            {
                countdownText.text = labels[i];
                countdownText.color = colors[i];

                Transform tr = countdownText.transform;
                tr.DOKill();
                tr.localScale = Vector3.one * countdownStartScale;

                Tween scaleTween = tr.DOScale(Vector3.one * countdownEndScale, countdownStepDuration)
                    .SetEase(Ease.Linear)
                    .SetUpdate(true)
                    .SetLink(countdownText.gameObject);

                yield return scaleTween.WaitForCompletion();
            }

            countdownText.gameObject.SetActive(false);
        }
        else
        {
            yield return new WaitForSecondsRealtime(totalDuration);
        }

        isCountingDown = false;
        countdownRoutine = null;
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
    }

    /// <summary>Cancels any active 3-2-1 countdown and kills its running DOTween animations.</summary>
    private void CancelCountdown()
    {
        if (countdownRoutine != null)
        {
            StopCoroutine(countdownRoutine);
            countdownRoutine = null;
        }

        isCountingDown = false;

        if (countdownText != null)
        {
            countdownText.transform.DOKill();
            countdownText.gameObject.SetActive(false);
        }

        if (dimBackdrop != null)
        {
            dimBackdrop.DOKill();
        }
    }

    /// <summary>Tweens an overlay panel out (100% -> 70% scale and 100% -> 0% opacity) then deactivates it.</summary>
    private void PlayPanelPopOut(GameObject panel)
    {
        if (panel == null)
        {
            return;
        }

        Transform tr = panel.transform;
        CanvasGroup cg = panel.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = panel.AddComponent<CanvasGroup>();
        }

        tr.DOKill();
        cg.DOKill();

        tr.DOScale(Vector3.one * panelPopStartScale, panelPopDuration)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(panel);

        cg.DOFade(0f, panelPopDuration)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(panel)
            .OnComplete(() =>
            {
                if (panel != null && !panel.transform.localScale.Equals(Vector3.one))
                {
                    panel.SetActive(false);
                }
            });
    }

    /// <summary>Tweens an overlay panel from 70% scale and 30% opacity up to 100% using unscaled DOTween time.</summary>
    private void PlayPanelPopIn(GameObject panel)
    {
        if (panel == null)
        {
            return;
        }

        Transform tr = panel.transform;
        CanvasGroup cg = panel.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = panel.AddComponent<CanvasGroup>();
        }

        tr.DOKill();
        cg.DOKill();

        tr.localScale = Vector3.one * panelPopStartScale;
        cg.alpha = panelPopStartAlpha;

        tr.DOScale(Vector3.one, panelPopDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true)
            .SetLink(panel);

        cg.DOFade(1f, panelPopDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(panel);
    }

    /// <summary>Unlocks the cursor and focuses the default button for keyboard/gamepad navigation.</summary>
    private static void ShowCursorAndSelect(Button defaultButton)
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (EventSystem.current != null && defaultButton != null)
        {
            EventSystem.current.SetSelectedGameObject(defaultButton.gameObject);
        }
    }

    /// <summary>Resets pause state and reloads the target gameplay scene with a smooth fade transition.</summary>
    private void LoadLevelScene(string sceneName)
    {
        CancelCountdown();
        paused = false;
        outcomeScreenOpen = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGameState(GameManager.GameState.Playing);
        }

        SceneTransitionManager.LoadScene(sceneName);
    }
    #endregion
}
