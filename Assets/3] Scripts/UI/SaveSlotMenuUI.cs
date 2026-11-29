using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Controls the Title Screen New Game / Continue / Manage Saves buttons, the 4-slot Save Manager page, View Save popup, and Confirm popup
public class SaveSlotMenuUI : MonoBehaviour
{
    #region Inspector Settings
    [Header("Pages")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject saveManagerPanel;

    [Header("Main Menu Buttons")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button manageSavesButton;

    [Header("Sprites & Fonts (Optional Auto-Load)")]
    [SerializeField] private Sprite panelFillSprite;
    [SerializeField] private Sprite panelBorderSprite;
    [SerializeField] private Sprite dotPatternSprite;
    [SerializeField] private Sprite headerTabSprite;
    [SerializeField] private Sprite buttonFillSprite;
    [SerializeField] private Sprite playLeftSprite;
    [SerializeField] private Sprite playRightSprite;
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private TMP_FontAsset counterFont;

    [Header("Animation Settings (DOTween)")]
    [SerializeField] private float popStartScale = 0.70f;
    [SerializeField] private float popStartAlpha = 0.30f;
    [SerializeField] private float popDuration = 0.22f;
    [SerializeField] private float dimTargetAlpha = 0.50f;
    #endregion

    #region Runtime State
    /// <summary>Tracks which destructive or creation action the Confirm popup is currently confirming.</summary>
    private enum ConfirmContext
    {
        None,
        CreateNew,
        CopyOverwrite,
        DeleteSave
    }

    /// <summary>Caches the UI component references for a single Save Slot card (A, B, C, or D).</summary>
    private class SlotCardRefs
    {
        public char SlotId;
        public GameObject Root;
        public Image Background;
        public RawImage Dots;
        public Image Border;
        public Image TitleTab;
        public TMP_Text TitleText;
        public TMP_Text SummaryPrimary;
        public TMP_Text SummarySecondary;
        public TMP_Text RankBadgeText;
        public Button CardButton;
    }

    private TMP_Text savePageTitleText;
    private Button savePageBackButton;
    private readonly List<SlotCardRefs> slotCards = new List<SlotCardRefs>();

    private GameObject popupOverlayRoot;
    private Image dimBackdrop;

    private GameObject viewSavePopup;
    private RectTransform viewTitleTabRt;
    private TMP_Text viewTitleText;
    private ScrollRect viewScrollRect;
    private RectTransform viewContentRoot;
    private TMP_Text startDateValueText;
    private TMP_Text progressValueText;
    private TMP_Text progressRankBadgeText;
    private TMP_Text masteryValueText;
    private TMP_Text playtimeValueText;
    private TMP_Text deathsValueText;
    private TMP_Text gameOversValueText;
    private readonly Dictionary<string, TMP_Text> killRowValues = new Dictionary<string, TMP_Text>();
    private Button viewLoadButton;
    private Button viewCloseButton;
    private Button viewCopyButton;
    private Button viewDeleteButton;

    private GameObject confirmPopup;
    private RectTransform confirmTitleTabRt;
    private TMP_Text confirmTitleText;
    private TMP_Text confirmBodyText;
    private Button confirmYesButton;
    private Button confirmNoButton;

    private bool isCopySelectionMode;
    private bool openedFromNewGame;
    private char viewingSlotId = 'A';
    private char pendingTargetSlotId = 'A';
    private ConfirmContext confirmContext = ConfirmContext.None;
    private InputAction cancelAction;

    // Shared UI palette (Future Blue, Slate Empty, Confirm Green, Deny Red)
    private static readonly Color BlueBg = new Color(0.043f, 0.086f, 0.188f, 0.94f);
    private static readonly Color BlueAccent = new Color(0.220f, 0.741f, 0.973f, 1f);
    private static readonly Color EmptyBg = new Color(0.11f, 0.13f, 0.17f, 0.85f);
    private static readonly Color EmptyAccent = new Color(0.52f, 0.60f, 0.70f, 1f);
    private static readonly Color GreenBg = new Color(0.05f, 0.22f, 0.11f, 0.95f);
    private static readonly Color GreenAccent = new Color(0.18f, 0.84f, 0.42f, 1f);
    private static readonly Color RedBg = new Color(0.24f, 0.05f, 0.07f, 0.95f);
    private static readonly Color RedAccent = new Color(0.95f, 0.28f, 0.30f, 1f);
    private static readonly Color DarkTabText = new Color(0.03f, 0.07f, 0.14f, 1f);
    #endregion

    #region Lifecycle
    /// <summary>Loads default fonts, binds Escape/Cancel, builds the Save Manager & popups if missing, and wires buttons.</summary>
    private void Awake()
    {
        LoadFallbackFonts();
        cancelAction = new InputAction("UICancel", InputActionType.Button, "<Keyboard>/escape");
        cancelAction.AddBinding("<Gamepad>/buttonEast");

        EnsureSaveManagerHierarchy();
    }

    /// <summary>Enables cancel input and binds Main Menu and popup button listeners.</summary>
    private void OnEnable()
    {
        cancelAction?.Enable();
        BindMainButtons(true);
        RefreshMainMenuButtons();
    }

    /// <summary>Disables cancel input and unbinds Main Menu button listeners.</summary>
    private void OnDisable()
    {
        cancelAction?.Disable();
        BindMainButtons(false);
    }

    /// <summary>Disposes the cancel input action when destroyed.</summary>
    private void OnDestroy()
    {
        cancelAction?.Dispose();
    }

    /// <summary>Handles Escape / Gamepad Cancel navigation across Confirm, View Save, Copy mode, and Save Manager.</summary>
    private void Update()
    {
        if (cancelAction == null || !cancelAction.WasPressedThisFrame())
        {
            return;
        }

        if (confirmPopup != null && confirmPopup.activeSelf)
        {
            OnConfirmDenied();
        }
        else if (viewSavePopup != null && viewSavePopup.activeSelf)
        {
            CloseAllPopups();
        }
        else if (saveManagerPanel != null && saveManagerPanel.activeSelf)
        {
            OnSavePageBackClicked();
        }
    }
    #endregion

    #region Main Menu & Navigation
    /// <summary>Updates the Main Menu left column between a single 'New Game' button or split 'Continue' + 'Manage Saves' buttons.</summary>
    public void RefreshMainMenuButtons()
    {
        bool hasSave = LevelProgressManager.HasAnySave();

        if (newGameButton != null)
        {
            newGameButton.gameObject.SetActive(!hasSave);
        }
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(hasSave);
        }
        if (manageSavesButton != null)
        {
            manageSavesButton.gameObject.SetActive(hasSave);
        }
    }

    /// <summary>Opens Save Slot Management from the Main Menu 'New Game' button.</summary>
    public void OnNewGameClicked()
    {
        openedFromNewGame = true;
        isCopySelectionMode = false;
        SwitchToSaveManagerPage("SAVE SLOT MANAGEMENT");
    }

    /// <summary>Loads the most recently played save slot and transitions to Stage Select.</summary>
    public void OnContinueClicked()
    {
        char recent = LevelProgressManager.GetMostRecentSlot();
        if (recent == '\0')
        {
            OnNewGameClicked();
            return;
        }

        LevelProgressManager.SelectActiveSlot(recent);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartGame();
        }
        else
        {
            SceneTransitionManager.LoadScene("Stage_Select");
        }
    }

    /// <summary>Opens the 4-slot Save Manager page from the Main Menu 'Manage Saves' button.</summary>
    public void OnManageSavesClicked()
    {
        openedFromNewGame = false;
        isCopySelectionMode = false;
        SwitchToSaveManagerPage("MANAGE SAVES");
    }

    /// <summary>Transitions from Main Menu Panel to Save Manager Panel using the 70%->100% DOTween pop-in.</summary>
    private void SwitchToSaveManagerPage(string pageTitle)
    {
        CloseAllPopupsImmediate();
        SetSavePageTitle(pageTitle);
        RefreshSlotCards();

        if (mainMenuPanel != null)
        {
            mainMenuPanel.SetActive(false);
        }
        if (saveManagerPanel != null)
        {
            saveManagerPanel.SetActive(true);
            PlayPanelPopIn(saveManagerPanel);
        }
    }

    /// <summary>Handles the Back button on the Save Manager page (cancels Copy mode first, otherwise returns to Main Menu).</summary>
    private void OnSavePageBackClicked()
    {
        if (isCopySelectionMode)
        {
            isCopySelectionMode = false;
            SetSavePageTitle("MANAGE SAVES");
            RefreshSlotCards();
            OpenViewSavePopup(viewingSlotId, resetScroll: true);
            return;
        }

        CloseAllPopupsImmediate();
        RefreshMainMenuButtons();

        if (saveManagerPanel != null)
        {
            saveManagerPanel.SetActive(false);
        }
        if (mainMenuPanel != null)
        {
            mainMenuPanel.SetActive(true);
            PlayPanelPopIn(mainMenuPanel);
        }
    }
    #endregion

    #region Slot Interactions, View Save & Confirm Popups
    /// <summary>Handles clicking one of the 4 save slot cards (A, B, C, or D) in Normal or Copy mode.</summary>
    private void OnSlotCardClicked(char slotId)
    {
        bool exists = LevelProgressManager.SlotExists(slotId);

        // Copy Save destination selection mode
        if (isCopySelectionMode)
        {
            if (slotId == viewingSlotId)
            {
                isCopySelectionMode = false;
                SetSavePageTitle("MANAGE SAVES");
                RefreshSlotCards();
                OpenViewSavePopup(viewingSlotId, resetScroll: true);
                return;
            }

            if (!exists)
            {
                LevelProgressManager.CopySlot(viewingSlotId, slotId);
                isCopySelectionMode = false;
                SetSavePageTitle("MANAGE SAVES");
                RefreshSlotCards();
                RefreshMainMenuButtons();
                return;
            }

            pendingTargetSlotId = slotId;
            confirmContext = ConfirmContext.CopyOverwrite;
            OpenConfirmPopup($"Are you sure you want to overwrite the save data in Slot {slotId}?");
            return;
        }

        // Normal mode: empty slot -> Confirm New Save; occupied slot -> View Save
        if (!exists)
        {
            pendingTargetSlotId = slotId;
            confirmContext = ConfirmContext.CreateNew;
            OpenConfirmPopup($"Are you sure you want to create a new save in slot {slotId}?");
        }
        else
        {
            OpenViewSavePopup(slotId, resetScroll: true);
        }
    }

    /// <summary>Populates and opens the scrollable View Save popup for the given slot ('A'..'D').</summary>
    private void OpenViewSavePopup(char slotId, bool resetScroll)
    {
        LevelProgressManager.SaveSlotData data = LevelProgressManager.LoadSlotPreview(slotId);
        if (data == null)
        {
            return;
        }

        viewingSlotId = slotId;
        LevelProgressManager.ComputeSlotSummary(data, out int completionPct, out string overallRating, out int masteryPct);

        if (viewTitleText != null)
        {
            viewTitleText.text = $"SLOT {slotId}";
            FitCornerTab(viewTitleTabRt, viewTitleText);
        }

        if (startDateValueText != null)
        {
            startDateValueText.text = string.IsNullOrEmpty(data.StartDate) ? "—" : data.StartDate;
        }
        if (progressValueText != null)
        {
            progressValueText.text = $"{completionPct}%";
        }
        if (progressRankBadgeText != null)
        {
            RankBadgeHelper.ApplyRankStyle(progressRankBadgeText, overallRating);
        }
        if (masteryValueText != null)
        {
            masteryValueText.text = $"{masteryPct}% S-Rank";
        }
        if (playtimeValueText != null)
        {
            playtimeValueText.text = LevelProgressManager.FormatPlaytime(data.TotalPlaytimeSeconds);
        }
        if (deathsValueText != null)
        {
            deathsValueText.text = data.TotalDeaths.ToString();
        }
        if (gameOversValueText != null)
        {
            gameOversValueText.text = data.TotalGameOvers.ToString();
        }

        for (int i = 0; i < LevelProgressManager.CanonicalEnemies.Length; i++)
        {
            string key = LevelProgressManager.CanonicalEnemies[i].Key;
            if (killRowValues.TryGetValue(key, out TMP_Text valTmp) && valTmp != null)
            {
                data.EnemyKills.TryGetValue(key, out int kills);
                valTmp.text = kills.ToString();
            }
        }

        ShowPopup(viewSavePopup);

        if (resetScroll && viewScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(viewContentRoot);
            viewScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    /// <summary>Opens the wide CONFIRM popup with the given centered prompt message.</summary>
    private void OpenConfirmPopup(string message)
    {
        if (confirmTitleText != null)
        {
            confirmTitleText.text = "CONFIRM";
            FitCornerTab(confirmTitleTabRt, confirmTitleText);
        }
        if (confirmBodyText != null)
        {
            confirmBodyText.text = message;
        }

        ShowPopup(confirmPopup);
    }

    /// <summary>Loads the currently viewed save slot and enters Stage Select.</summary>
    private void OnLoadViewedSaveClicked()
    {
        if (!LevelProgressManager.SelectActiveSlot(viewingSlotId))
        {
            return;
        }

        CloseAllPopupsImmediate();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartGame();
        }
        else
        {
            SceneTransitionManager.LoadScene("Stage_Select");
        }
    }

    /// <summary>Enters 'Select a Save Slot' copy destination mode from the View Save popup.</summary>
    private void OnCopySaveClicked()
    {
        isCopySelectionMode = true;
        CloseAllPopups();
        SetSavePageTitle("SELECT A SAVE SLOT");
        RefreshSlotCards();
    }

    /// <summary>Opens the permanent delete confirmation prompt for the currently viewed save slot.</summary>
    private void OnDeleteSaveClicked()
    {
        pendingTargetSlotId = viewingSlotId;
        confirmContext = ConfirmContext.DeleteSave;
        OpenConfirmPopup($"Are you sure you want to permanently delete the save data in slot {viewingSlotId}?");
    }

    /// <summary>Executes the confirmed action (Create New Save, Overwrite Copy, or Delete Save).</summary>
    private void OnConfirmAccepted()
    {
        ConfirmContext ctx = confirmContext;
        confirmContext = ConfirmContext.None;

        if (ctx == ConfirmContext.CreateNew)
        {
            LevelProgressManager.CreateNewSave(pendingTargetSlotId);
            CloseAllPopupsImmediate();
            RefreshMainMenuButtons();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartGame();
            }
            else
            {
                SceneTransitionManager.LoadScene("Stage_Select");
            }
            return;
        }

        if (ctx == ConfirmContext.CopyOverwrite)
        {
            LevelProgressManager.CopySlot(viewingSlotId, pendingTargetSlotId);
            isCopySelectionMode = false;
            CloseAllPopups();
            SetSavePageTitle("MANAGE SAVES");
            RefreshSlotCards();
            RefreshMainMenuButtons();
            return;
        }

        if (ctx == ConfirmContext.DeleteSave)
        {
            LevelProgressManager.DeleteSlot(pendingTargetSlotId);
            isCopySelectionMode = false;
            CloseAllPopups();
            SetSavePageTitle(LevelProgressManager.HasAnySave() || !openedFromNewGame ? "MANAGE SAVES" : "SAVE SLOT MANAGEMENT");
            RefreshSlotCards();
            RefreshMainMenuButtons();
        }
    }

    /// <summary>Cancels the active confirmation prompt and restores the expected previous view.</summary>
    private void OnConfirmDenied()
    {
        ConfirmContext ctx = confirmContext;
        confirmContext = ConfirmContext.None;

        if (ctx == ConfirmContext.CopyOverwrite)
        {
            isCopySelectionMode = false;
            SetSavePageTitle("MANAGE SAVES");
            RefreshSlotCards();
            OpenViewSavePopup(viewingSlotId, resetScroll: true);
            return;
        }

        if (ctx == ConfirmContext.DeleteSave)
        {
            OpenViewSavePopup(viewingSlotId, resetScroll: false);
            return;
        }

        CloseAllPopups();
    }
    #endregion

    #region Visual Refresh & DOTween Helpers
    /// <summary>Updates all 4 save slot cards to reflect empty vs occupied save data and Normal vs Copy mode.</summary>
    private void RefreshSlotCards()
    {
        for (int i = 0; i < slotCards.Count; i++)
        {
            SlotCardRefs card = slotCards[i];
            LevelProgressManager.SaveSlotData data = LevelProgressManager.LoadSlotPreview(card.SlotId);
            bool occupied = data != null;
            bool isCopySource = isCopySelectionMode && card.SlotId == viewingSlotId;

            Color bg = occupied ? BlueBg : EmptyBg;
            Color accent = occupied ? BlueAccent : EmptyAccent;

            if (isCopySource)
            {
                accent = new Color(0.961f, 0.725f, 0.259f, 1f);
            }

            if (card.Background != null)
            {
                card.Background.color = bg;
            }
            if (card.Border != null)
            {
                card.Border.color = accent;
            }
            if (card.TitleTab != null)
            {
                card.TitleTab.color = accent;
            }
            if (card.Dots != null)
            {
                Color dc = accent;
                dc.a = 0.28f;
                card.Dots.color = dc;
            }
            if (card.TitleText != null)
            {
                card.TitleText.text = $"SLOT {card.SlotId}";
                FitCornerTab(card.TitleTab != null ? card.TitleTab.rectTransform : null, card.TitleText);
            }

            if (!occupied)
            {
                if (card.SummaryPrimary != null)
                {
                    card.SummaryPrimary.text = "EMPTY SLOT";
                    card.SummaryPrimary.color = EmptyAccent;
                }
                if (card.SummarySecondary != null)
                {
                    card.SummarySecondary.text = isCopySelectionMode
                        ? $"Click to copy Slot {viewingSlotId} here"
                        : "Click to create a new save";
                }
                if (card.RankBadgeText != null)
                {
                    card.RankBadgeText.gameObject.SetActive(false);
                }
            }
            else
            {
                LevelProgressManager.ComputeSlotSummary(data, out int compPct, out string rating, out int mastPct);
                string timeStr = LevelProgressManager.FormatPlaytime(data.TotalPlaytimeSeconds);

                if (card.SummaryPrimary != null)
                {
                    card.SummaryPrimary.text = isCopySource
                        ? $"COPYING THIS SLOT  •  {compPct}%  •  {timeStr}"
                        : $"Progress: {compPct}%   •   Mastery: {mastPct}%   •   Time: {timeStr}";
                    card.SummaryPrimary.color = Color.white;
                }
                if (card.SummarySecondary != null)
                {
                    card.SummarySecondary.text = isCopySelectionMode && !isCopySource
                        ? $"Started: {data.StartDate}  (Click to overwrite with Slot {viewingSlotId})"
                        : $"Started: {data.StartDate}   •   Deaths: {data.TotalDeaths}   •   Game Overs: {data.TotalGameOvers}";
                }
                if (card.RankBadgeText != null)
                {
                    RankBadgeHelper.ApplyRankStyle(card.RankBadgeText, rating);
                }
            }
        }
    }

    /// <summary>Updates the Save Manager page's header text.</summary>
    private void SetSavePageTitle(string title)
    {
        if (savePageTitleText != null)
        {
            savePageTitleText.text = title;
        }
    }

    /// <summary>Sizes a 45-degree corner TitleTab width to fit snugly around its title TMP_Text.</summary>
    private static void FitCornerTab(RectTransform tabRt, TMP_Text titleTmp)
    {
        if (tabRt == null || titleTmp == null)
        {
            return;
        }

        titleTmp.ForceMeshUpdate();
        float h = tabRt.sizeDelta.y > 0f ? tabRt.sizeDelta.y : 44f;
        tabRt.sizeDelta = new Vector2(Mathf.Ceil(titleTmp.preferredWidth + 28f + h), h);
    }

    /// <summary>Activates the dim backdrop (0% -> 50%) and animates the requested popup in (70% -> 100% scale, 30% -> 100% alpha).</summary>
    private void ShowPopup(GameObject targetPopup)
    {
        if (popupOverlayRoot == null || targetPopup == null)
        {
            return;
        }

        bool wasOverlayOpen = popupOverlayRoot.activeSelf;
        popupOverlayRoot.SetActive(true);
        popupOverlayRoot.transform.SetAsLastSibling();

        if (viewSavePopup != null)
        {
            viewSavePopup.SetActive(targetPopup == viewSavePopup);
        }
        if (confirmPopup != null)
        {
            confirmPopup.SetActive(targetPopup == confirmPopup);
        }

        if (dimBackdrop != null)
        {
            dimBackdrop.gameObject.SetActive(true);
            dimBackdrop.transform.SetAsFirstSibling();
            dimBackdrop.DOKill();
            if (!wasOverlayOpen)
            {
                Color c = dimBackdrop.color;
                c.a = 0f;
                dimBackdrop.color = c;
            }
            dimBackdrop.DOFade(dimTargetAlpha, popDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(dimBackdrop.gameObject);
        }

        PlayPanelPopIn(targetPopup);
    }

    /// <summary>Fades out the dim backdrop (50% -> 0%) and active popup, then hides the popup overlay.</summary>
    private void CloseAllPopups()
    {
        if (popupOverlayRoot == null || !popupOverlayRoot.activeSelf)
        {
            return;
        }

        GameObject activePopup = (confirmPopup != null && confirmPopup.activeSelf)
            ? confirmPopup
            : ((viewSavePopup != null && viewSavePopup.activeSelf) ? viewSavePopup : null);

        if (activePopup != null)
        {
            Transform tr = activePopup.transform;
            CanvasGroup cg = GetOrAddCanvasGroup(activePopup);
            tr.DOKill();
            cg.DOKill();
            tr.DOScale(Vector3.one * popStartScale, popDuration).SetEase(Ease.InQuad).SetUpdate(true).SetLink(activePopup);
            cg.DOFade(0f, popDuration).SetEase(Ease.InQuad).SetUpdate(true).SetLink(activePopup);
        }

        if (dimBackdrop != null)
        {
            dimBackdrop.DOKill();
            dimBackdrop.DOFade(0f, popDuration)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .SetLink(dimBackdrop.gameObject)
                .OnComplete(CloseAllPopupsImmediate);
        }
        else
        {
            CloseAllPopupsImmediate();
        }
    }

    /// <summary>Immediately deactivates all popups and kills any running popup tweens.</summary>
    private void CloseAllPopupsImmediate()
    {
        if (dimBackdrop != null)
        {
            dimBackdrop.DOKill();
        }
        if (viewSavePopup != null)
        {
            viewSavePopup.transform.DOKill();
            viewSavePopup.SetActive(false);
        }
        if (confirmPopup != null)
        {
            confirmPopup.transform.DOKill();
            confirmPopup.SetActive(false);
        }
        if (popupOverlayRoot != null)
        {
            popupOverlayRoot.SetActive(false);
        }
    }

    /// <summary>Plays the standard 70%->100% scale and 30%->100% opacity DOTween entrance on a panel.</summary>
    private void PlayPanelPopIn(GameObject panel)
    {
        if (panel == null)
        {
            return;
        }

        Transform tr = panel.transform;
        CanvasGroup cg = GetOrAddCanvasGroup(panel);

        tr.DOKill();
        cg.DOKill();

        tr.localScale = Vector3.one * popStartScale;
        cg.alpha = popStartAlpha;

        tr.DOScale(Vector3.one, popDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true)
            .SetLink(panel);

        cg.DOFade(1f, popDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(panel);
    }

    /// <summary>Returns an existing CanvasGroup or adds one to the target GameObject.</summary>
    private static CanvasGroup GetOrAddCanvasGroup(GameObject go)
    {
        CanvasGroup cg = go.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = go.AddComponent<CanvasGroup>();
        }
        return cg;
    }
    #endregion

    #region Programmatic UI Construction (Save Manager, View Save, Confirm)
    /// <summary>Loads EditUndo, EditUndoLine, and Jersey25 TMP fonts from Resources if not assigned in the Inspector.</summary>
    private void LoadFallbackFonts()
    {
        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/EditUndo SDF");
        }
        if (labelFont == null)
        {
            labelFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/EditUndoLine SDF");
        }
        if (counterFont == null)
        {
            counterFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Jersey25 SDF");
        }
    }

    /// <summary>Subscribes or unsubscribes Main Menu button listeners.</summary>
    private void BindMainButtons(bool subscribe)
    {
        BindButton(newGameButton, OnNewGameClicked, subscribe);
        BindButton(continueButton, OnContinueClicked, subscribe);
        BindButton(manageSavesButton, OnManageSavesClicked, subscribe);
    }

    /// <summary>Safely adds or removes a single click listener on a Button.</summary>
    private static void BindButton(Button btn, UnityEngine.Events.UnityAction action, bool subscribe)
    {
        if (btn == null)
        {
            return;
        }
        if (subscribe)
        {
            btn.onClick.AddListener(action);
        }
        else
        {
            btn.onClick.RemoveListener(action);
        }
    }

    /// <summary>Builds the Save Manager page, 4 Slot cards, View Save popup, and Confirm popup cleanly under Main Canvas.</summary>
    private void EnsureSaveManagerHierarchy()
    {
        if (mainMenuPanel == null)
        {
            mainMenuPanel = transform.Find("Main Menu Panel")?.gameObject;
        }

        if (saveManagerPanel == null)
        {
            saveManagerPanel = BuildSaveManagerPage();
        }

        if (popupOverlayRoot == null)
        {
            BuildPopupsOverlay();
        }
    }

    /// <summary>Creates the full-screen Save Manager page with header bar and 4 save slot cards (A..D).</summary>
    private GameObject BuildSaveManagerPage()
    {
        GameObject page = CreateUIObject("Save Manager Panel", transform);
        RectTransform prt = page.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero;
        prt.anchorMax = Vector2.one;
        prt.sizeDelta = new Vector2(-100f, -100f);

        Image pageBg = page.AddComponent<Image>();
        pageBg.sprite = panelFillSprite;
        pageBg.type = Image.Type.Sliced;
        pageBg.color = BlueBg;

        BuildDotsOverlay(page.transform, BlueAccent, 0.25f);

        VerticalLayoutGroup vlg = page.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(36, 36, 28, 28);
        vlg.spacing = 18f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Top Header Row: Left-facing Back button + Page Title
        GameObject topRow = CreateUIObject("Header Row", page.transform);
        HorizontalLayoutGroup topHlg = topRow.AddComponent<HorizontalLayoutGroup>();
        topHlg.spacing = 20f;
        topHlg.childAlignment = TextAnchor.MiddleLeft;
        topHlg.childControlWidth = true;
        topHlg.childControlHeight = true;
        topHlg.childForceExpandWidth = false;
        topHlg.childForceExpandHeight = true;
        AddLayoutElement(topRow, -1f, 84f, -1f, 84f, 0f);

        savePageBackButton = CreateStyledButton(topRow.transform, "Back Button", string.Empty, BlueBg, BlueAccent, 84f, 76f, 28f);
        if (playLeftSprite != null)
        {
            GameObject iconObj = CreateUIObject("BackIcon", savePageBackButton.transform);
            RectTransform irt = iconObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.20f, 0.20f);
            irt.anchorMax = new Vector2(0.80f, 0.80f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = playLeftSprite;
            iconImg.color = BlueAccent;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconObj.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        savePageBackButton.onClick.AddListener(OnSavePageBackClicked);

        savePageTitleText = CreateTMP(topRow.transform, "Page Title", "SAVE SLOT MANAGEMENT", headerFont, 64f, Color.white, TextAlignmentOptions.Left);
        AddLayoutElement(savePageTitleText.gameObject, 400f, 84f, -1f, 84f, 1f);

        // 4 Save Slot Cards (A, B, C, D)
        GameObject slotsContainer = CreateUIObject("Slots Container", page.transform);
        VerticalLayoutGroup slotsVlg = slotsContainer.AddComponent<VerticalLayoutGroup>();
        slotsVlg.spacing = 16f;
        slotsVlg.childControlWidth = true;
        slotsVlg.childControlHeight = true;
        slotsVlg.childForceExpandWidth = true;
        slotsVlg.childForceExpandHeight = true;
        AddLayoutElement(slotsContainer, -1f, 680f, -1f, 760f, 1f);

        slotCards.Clear();
        for (int i = 0; i < LevelProgressManager.AllSlotIds.Length; i++)
        {
            char slotId = LevelProgressManager.AllSlotIds[i];
            slotCards.Add(BuildSingleSlotCard(slotsContainer.transform, slotId));
        }

        BuildPanelBorder(page.transform, BlueAccent);
        page.SetActive(false);
        return page;
    }

    /// <summary>Creates a single styled save slot card with 45-degree corner tab and two summary lines.</summary>
    private SlotCardRefs BuildSingleSlotCard(Transform parent, char slotId)
    {
        GameObject card = CreateUIObject($"Slot {slotId} Card", parent);
        Image bg = card.AddComponent<Image>();
        bg.sprite = panelFillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = EmptyBg;

        Button btn = card.AddComponent<Button>();
        btn.targetGraphic = bg;
        char captured = slotId;
        btn.onClick.AddListener(() => OnSlotCardClicked(captured));

        RawImage dots = BuildDotsOverlay(card.transform, EmptyAccent, 0.25f);

        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 28, 52, 16);
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.MiddleLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        Image tabImg = BuildCornerTitleTab(card.transform, $"SLOT {slotId}", 42f, EmptyAccent, out TMP_Text tabTmp);
        TMP_Text primary = CreateTMP(card.transform, "Summary Primary", "EMPTY SLOT", counterFont, 34f, EmptyAccent, TextAlignmentOptions.Left);
        TMP_Text secondary = CreateTMP(card.transform, "Summary Secondary", "Click to create a new save", labelFont, 24f, new Color(0.75f, 0.84f, 0.94f, 0.90f), TextAlignmentOptions.Left);

        // Right-aligned Grape Soda overall rank badge on occupied save slot cards
        TMP_Text rankBadge = CreateTMP(card.transform, "Slot Rank Text", string.Empty, headerFont, 64f, Color.white, TextAlignmentOptions.Center);
        rankBadge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform rbrt = rankBadge.rectTransform;
        rbrt.anchorMin = new Vector2(1f, 0.5f);
        rbrt.anchorMax = new Vector2(1f, 0.5f);
        rbrt.pivot = new Vector2(1f, 0.5f);
        rbrt.anchoredPosition = new Vector2(-28f, -6f);
        rbrt.sizeDelta = new Vector2(88f, 88f);
        rankBadge.gameObject.SetActive(false);

        Image border = BuildPanelBorder(card.transform, EmptyAccent);

        return new SlotCardRefs
        {
            SlotId = slotId,
            Root = card,
            Background = bg,
            Dots = dots,
            Border = border,
            TitleTab = tabImg,
            TitleText = tabTmp,
            SummaryPrimary = primary,
            SummarySecondary = secondary,
            RankBadgeText = rankBadge,
            CardButton = btn
        };
    }

    /// <summary>Creates the shared DimBackdrop overlay plus the View Save (760x500) and Confirm (760x300) popups.</summary>
    private void BuildPopupsOverlay()
    {
        popupOverlayRoot = CreateUIObject("Save Popups Overlay", transform);
        RectTransform ort = popupOverlayRoot.GetComponent<RectTransform>();
        ort.anchorMin = Vector2.zero;
        ort.anchorMax = Vector2.one;
        ort.offsetMin = Vector2.zero;
        ort.offsetMax = Vector2.zero;

        // Full-screen 50% black dimmer behind popups
        GameObject dimObj = CreateUIObject("DimBackdrop", popupOverlayRoot.transform);
        RectTransform drt = dimObj.GetComponent<RectTransform>();
        drt.anchorMin = Vector2.zero;
        drt.anchorMax = Vector2.one;
        drt.offsetMin = Vector2.zero;
        drt.offsetMax = Vector2.zero;
        dimBackdrop = dimObj.AddComponent<Image>();
        dimBackdrop.color = new Color(0f, 0f, 0f, 0f);
        dimBackdrop.raycastTarget = true;

        BuildViewSavePopup(popupOverlayRoot.transform);
        BuildConfirmPopup(popupOverlayRoot.transform);

        popupOverlayRoot.SetActive(false);
    }

    /// <summary>Builds the scrollable 760x500 View Save popup matching the Pause popup dimensions.</summary>
    private void BuildViewSavePopup(Transform parent)
    {
        viewSavePopup = CreateUIObject("View Save Popup", parent);
        RectTransform rt = viewSavePopup.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(760f, 500f);

        Image bg = viewSavePopup.AddComponent<Image>();
        bg.sprite = panelFillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = BlueBg;

        BuildDotsOverlay(viewSavePopup.transform, BlueAccent, 0.28f);

        Image tabImg = BuildCornerTitleTab(viewSavePopup.transform, "SLOT A", 46f, BlueAccent, out viewTitleText);
        viewTitleTabRt = tabImg.rectTransform;

        // Top-right Play Save & Close [X] buttons aligned beside the corner tab
        GameObject topActions = CreateUIObject("Header Actions", viewSavePopup.transform);
        topActions.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform tart = topActions.GetComponent<RectTransform>();
        tart.anchorMin = new Vector2(1f, 1f);
        tart.anchorMax = new Vector2(1f, 1f);
        tart.pivot = new Vector2(1f, 1f);
        tart.anchoredPosition = new Vector2(-14f, -8f);
        tart.sizeDelta = new Vector2(230f, 38f);
        HorizontalLayoutGroup tahlg = topActions.AddComponent<HorizontalLayoutGroup>();
        tahlg.spacing = 10f;
        tahlg.childAlignment = TextAnchor.MiddleRight;
        tahlg.childControlWidth = true;
        tahlg.childControlHeight = true;
        tahlg.childForceExpandWidth = false;
        tahlg.childForceExpandHeight = true;

        viewLoadButton = CreateStyledButton(topActions.transform, "Play Save Button", "PLAY SAVE", GreenBg, GreenAccent, 156f, 36f, 22f);
        viewLoadButton.onClick.AddListener(OnLoadViewedSaveClicked);

        viewCloseButton = CreateStyledButton(topActions.transform, "Close View Button", "X", RedBg, RedAccent, 48f, 36f, 22f);
        viewCloseButton.onClick.AddListener(CloseAllPopups);

        // Scroll View inside the popup below the corner tab
        GameObject scrollObj = CreateUIObject("Scroll View", viewSavePopup.transform);
        RectTransform srt = scrollObj.GetComponent<RectTransform>();
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(20f, 20f);
        srt.offsetMax = new Vector2(-20f, -56f);

        viewScrollRect = scrollObj.AddComponent<ScrollRect>();
        viewScrollRect.horizontal = false;
        viewScrollRect.vertical = true;
        viewScrollRect.movementType = ScrollRect.MovementType.Clamped;
        viewScrollRect.scrollSensitivity = 28f;

        GameObject viewport = CreateUIObject("Viewport", scrollObj.transform);
        RectTransform vprt = viewport.GetComponent<RectTransform>();
        vprt.anchorMin = Vector2.zero;
        vprt.anchorMax = Vector2.one;
        vprt.offsetMin = Vector2.zero;
        vprt.offsetMax = Vector2.zero;
        viewport.AddComponent<RectMask2D>();
        Image vpHit = viewport.AddComponent<Image>();
        vpHit.color = new Color(0f, 0f, 0f, 0f);

        GameObject content = CreateUIObject("Content", viewport.transform);
        viewContentRoot = content.GetComponent<RectTransform>();
        viewContentRoot.anchorMin = new Vector2(0f, 1f);
        viewContentRoot.anchorMax = new Vector2(1f, 1f);
        viewContentRoot.pivot = new Vector2(0.5f, 1f);
        viewContentRoot.anchoredPosition = Vector2.zero;
        viewContentRoot.sizeDelta = Vector2.zero;

        VerticalLayoutGroup cvlg = content.AddComponent<VerticalLayoutGroup>();
        cvlg.padding = new RectOffset(8, 12, 6, 8);
        cvlg.spacing = 10f;
        cvlg.childControlWidth = true;
        cvlg.childControlHeight = true;
        cvlg.childForceExpandWidth = true;
        cvlg.childForceExpandHeight = false;

        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        viewScrollRect.viewport = vprt;
        viewScrollRect.content = viewContentRoot;

        // Populate Save Overview Rows (Level Progress includes a Grape Soda Rank badge beside the completion %)
        startDateValueText = BuildStatRow(content.transform, "Start Date:", "—");
        BuildProgressWithRankRow(content.transform);
        masteryValueText = BuildStatRow(content.transform, "Level Mastery:", "0% S-Rank");
        playtimeValueText = BuildStatRow(content.transform, "Total Playtime:", "0h00m00s");
        deathsValueText = BuildStatRow(content.transform, "Total Deaths:", "0");
        gameOversValueText = BuildStatRow(content.transform, "Total Game Overs:", "0");

        BuildSectionDivider(content.transform);

        TMP_Text killsHdr = CreateTMP(content.transform, "Kills Section Header", "TOTAL ENEMIES KILLED", headerFont, 26f, BlueAccent, TextAlignmentOptions.Left);
        AddLayoutElement(killsHdr.gameObject, -1f, 34f, -1f, 34f, 0f);

        killRowValues.Clear();
        for (int i = 0; i < LevelProgressManager.CanonicalEnemies.Length; i++)
        {
            var entry = LevelProgressManager.CanonicalEnemies[i];
            killRowValues[entry.Key] = BuildStatRow(content.transform, entry.DisplayName + ":", "0");
        }

        BuildSectionDivider(content.transform);

        // Bottom of scrollable section: Copy Save and Delete side-by-side
        GameObject btnRow = CreateUIObject("Bottom Actions Row", content.transform);
        HorizontalLayoutGroup bhlg = btnRow.AddComponent<HorizontalLayoutGroup>();
        bhlg.spacing = 16f;
        bhlg.childControlWidth = true;
        bhlg.childControlHeight = true;
        bhlg.childForceExpandWidth = true;
        bhlg.childForceExpandHeight = true;
        AddLayoutElement(btnRow, -1f, 74f, -1f, 74f, 0f);

        viewCopyButton = CreateStyledButton(btnRow.transform, "Copy Save Button", "COPY SAVE", BlueBg, BlueAccent, -1f, 74f, 30f);
        viewCopyButton.onClick.AddListener(OnCopySaveClicked);

        viewDeleteButton = CreateStyledButton(btnRow.transform, "Delete Save Button", "DELETE", RedBg, RedAccent, -1f, 74f, 30f);
        viewDeleteButton.onClick.AddListener(OnDeleteSaveClicked);

        BuildPanelBorder(viewSavePopup.transform, BlueAccent);
        viewSavePopup.SetActive(false);
    }

    /// <summary>Builds the wide 760x300 CONFIRM popup with corner title tab, centered body text, and Green Confirm / Red Deny buttons.</summary>
    private void BuildConfirmPopup(Transform parent)
    {
        confirmPopup = CreateUIObject("Confirm Popup", parent);
        RectTransform rt = confirmPopup.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(760f, 300f);

        Image bg = confirmPopup.AddComponent<Image>();
        bg.sprite = panelFillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = BlueBg;

        BuildDotsOverlay(confirmPopup.transform, BlueAccent, 0.28f);

        Image tabImg = BuildCornerTitleTab(confirmPopup.transform, "CONFIRM", 46f, BlueAccent, out confirmTitleText);
        confirmTitleTabRt = tabImg.rectTransform;

        VerticalLayoutGroup vlg = confirmPopup.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 28, 60, 24);
        vlg.spacing = 18f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        confirmBodyText = CreateTMP(
            confirmPopup.transform,
            "Confirm Body Text",
            "Are you sure you want to create a new save in slot A?",
            headerFont,
            30f,
            Color.white,
            TextAlignmentOptions.Center);
        confirmBodyText.textWrappingMode = TextWrappingModes.Normal;
        AddLayoutElement(confirmBodyText.gameObject, -1f, 110f, -1f, 120f, 1f);

        GameObject btnRow = CreateUIObject("Confirm Buttons Row", confirmPopup.transform);
        HorizontalLayoutGroup bhlg = btnRow.AddComponent<HorizontalLayoutGroup>();
        bhlg.spacing = 18f;
        bhlg.childControlWidth = true;
        bhlg.childControlHeight = true;
        bhlg.childForceExpandWidth = true;
        bhlg.childForceExpandHeight = true;
        AddLayoutElement(btnRow, -1f, 78f, -1f, 78f, 0f);

        confirmYesButton = CreateStyledButton(btnRow.transform, "Confirm Button", "CONFIRM", GreenBg, GreenAccent, -1f, 78f, 32f);
        confirmYesButton.onClick.AddListener(OnConfirmAccepted);

        confirmNoButton = CreateStyledButton(btnRow.transform, "Deny Button", "DENY", RedBg, RedAccent, -1f, 78f, 32f);
        confirmNoButton.onClick.AddListener(OnConfirmDenied);

        BuildPanelBorder(confirmPopup.transform, BlueAccent);
        confirmPopup.SetActive(false);
    }

    /// <summary>Creates the Level Progress stat row with completion percentage and a Grape Soda rank badge on the right.</summary>
    private void BuildProgressWithRankRow(Transform parent)
    {
        GameObject row = CreateUIObject("Level Progress Row", parent);
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;
        AddLayoutElement(row, -1f, 40f, -1f, 40f, 0f);

        TMP_Text lbl = CreateTMP(row.transform, "Label", "Level Progress:", labelFont, 26f, new Color(0.76f, 0.88f, 0.98f, 1f), TextAlignmentOptions.Left);
        AddLayoutElement(lbl.gameObject, 200f, 40f, -1f, 40f, 1f);

        progressValueText = CreateTMP(row.transform, "Value", "0%", counterFont, 30f, Color.white, TextAlignmentOptions.Right);
        AddLayoutElement(progressValueText.gameObject, 80f, 40f, 110f, 40f, 0f);

        progressRankBadgeText = CreateTMP(row.transform, "Progress Rank Text", "D", headerFont, 38f, Color.white, TextAlignmentOptions.Center);
        AddLayoutElement(progressRankBadgeText.gameObject, 44f, 40f, 44f, 40f, 0f);
    }

    /// <summary>Creates a receipt-aligned two-column stat row (left label in EditUndoLine, right value in Jersey25).</summary>
    private TMP_Text BuildStatRow(Transform parent, string labelStr, string defaultVal)
    {
        GameObject row = CreateUIObject(labelStr + " Row", parent);
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        AddLayoutElement(row, -1f, 34f, -1f, 34f, 0f);

        CreateTMP(row.transform, "Label", labelStr, labelFont, 26f, new Color(0.76f, 0.88f, 0.98f, 1f), TextAlignmentOptions.Left);
        TMP_Text val = CreateTMP(row.transform, "Value", defaultVal, counterFont, 30f, Color.white, TextAlignmentOptions.Right);
        return val;
    }

    /// <summary>Creates a 2px inset horizontal divider bar matching the panel border colour.</summary>
    private void BuildSectionDivider(Transform parent)
    {
        GameObject wrap = CreateUIObject("Section Divider", parent);
        AddLayoutElement(wrap, -1f, 10f, -1f, 10f, 0f);

        GameObject line = CreateUIObject("Line", wrap.transform);
        RectTransform lrt = line.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0f, 0.5f);
        lrt.anchorMax = new Vector2(1f, 0.5f);
        lrt.sizeDelta = new Vector2(-24f, 2f);
        Image img = line.AddComponent<Image>();
        img.color = BlueAccent;
        img.raycastTarget = false;
    }

    /// <summary>Creates a 45-degree chamfered corner title tab anchored to the top-left of a panel.</summary>
    private Image BuildCornerTitleTab(Transform panelParent, string title, float height, Color tabColor, out TMP_Text titleTmp)
    {
        GameObject tabObj = CreateUIObject("TitleTab", panelParent);
        tabObj.AddComponent<LayoutElement>().ignoreLayout = true;

        RectTransform trt = tabObj.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.anchoredPosition = Vector2.zero;
        trt.sizeDelta = new Vector2(200f, height);

        Image img = tabObj.AddComponent<Image>();
        img.sprite = headerTabSprite;
        img.type = Image.Type.Sliced;
        img.color = tabColor;
        img.raycastTarget = false;

        titleTmp = CreateTMP(tabObj.transform, "Title Text", title, headerFont, 30f, DarkTabText, TextAlignmentOptions.Left);
        RectTransform txRt = titleTmp.rectTransform;
        txRt.anchorMin = Vector2.zero;
        txRt.anchorMax = Vector2.one;
        txRt.offsetMin = new Vector2(14f, 2f);
        txRt.offsetMax = new Vector2(-height * 0.65f, -2f);

        FitCornerTab(trt, titleTmp);
        return img;
    }

    /// <summary>Creates the tiled dot-matrix RawImage backdrop inset slightly inside a panel.</summary>
    private RawImage BuildDotsOverlay(Transform panelParent, Color tint, float alpha)
    {
        GameObject gridObj = CreateUIObject("Grid", panelParent);
        gridObj.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform grt = gridObj.GetComponent<RectTransform>();
        grt.anchorMin = Vector2.zero;
        grt.anchorMax = Vector2.one;
        grt.sizeDelta = new Vector2(-8f, -8f);

        RawImage raw = gridObj.AddComponent<RawImage>();
        if (dotPatternSprite != null)
        {
            raw.texture = dotPatternSprite.texture;
        }
        Color c = tint;
        c.a = alpha;
        raw.color = c;
        raw.uvRect = new Rect(0f, 0f, 28f, 16f);
        raw.raycastTarget = false;
        return raw;
    }

    /// <summary>Creates a 9-sliced rounded border overlay drawn on top of a panel's children.</summary>
    private Image BuildPanelBorder(Transform panelParent, Color borderColor)
    {
        GameObject borderObj = CreateUIObject("Border", panelParent);
        borderObj.AddComponent<LayoutElement>().ignoreLayout = true;
        borderObj.transform.SetAsLastSibling();

        RectTransform brt = borderObj.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;

        Image img = borderObj.AddComponent<Image>();
        img.sprite = panelBorderSprite;
        img.type = Image.Type.Sliced;
        img.color = borderColor;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Creates a rounded, bordered UI button matching the HUD/Pause button aesthetic.</summary>
    private Button CreateStyledButton(Transform parent, string name, string label, Color fillCol, Color borderCol, float prefW, float prefH, float fontSize)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        Image bg = btnObj.AddComponent<Image>();
        bg.sprite = buttonFillSprite != null ? buttonFillSprite : panelFillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = fillCol;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = bg;

        AddLayoutElement(btnObj, prefW > 0f ? prefW : -1f, prefH, prefW, prefH, prefW > 0f ? 0f : 1f);

        if (!string.IsNullOrEmpty(label))
        {
            TMP_Text txt = CreateTMP(btnObj.transform, "Text (TMP)", label, headerFont, fontSize, Color.white, TextAlignmentOptions.Center);
            RectTransform trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 4f);
            trt.offsetMax = new Vector2(-8f, -4f);
        }

        BuildPanelBorder(btnObj.transform, borderCol);
        return btn;
    }

    /// <summary>Creates a GameObject with a RectTransform parented to parent on the UI layer.</summary>
    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    /// <summary>Creates a TextMeshProUGUI child with the specified font, size, colour, and alignment.</summary>
    private static TMP_Text CreateTMP(Transform parent, string name, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = CreateUIObject(name, parent);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            tmp.font = font;
        }
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    /// <summary>Adds and configures a LayoutElement component on go.</summary>
    private static void AddLayoutElement(GameObject go, float minW, float minH, float prefW, float prefH, float flexW)
    {
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.minWidth = minW;
        le.minHeight = minH;
        le.preferredWidth = prefW;
        le.preferredHeight = prefH;
        le.flexibleWidth = flexW;
        le.flexibleHeight = 0f;
    }
    #endregion
}
