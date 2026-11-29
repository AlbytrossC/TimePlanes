using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Drives Level Select and Stage Select card themes (Locked Grey, Unlocked Yellow, Completed Blue, S-Rank Green) and Play/Padlock icons
public class StageSelectUI : MonoBehaviour
{
    #region Inspector Settings
    [Header("Icons")]
    [SerializeField] private Sprite playRightIcon;
    [SerializeField] private Sprite playLeftIcon;
    [SerializeField] private Sprite padlockIcon;

    [Header("Level Cards (Level 1..3)")]
    [SerializeField] private GameObject[] levelCards;

    [Header("Stage Select Header & Stage Cards (A..C)")]
    [SerializeField] private GameObject stageBackHeaderCard;
    [SerializeField] private GameObject[] stageCards;

    [Header("Theme Colours")]
    [SerializeField] private Color lockedBgColor = new Color(0.20f, 0.04f, 0.05f, 0.88f);
    [SerializeField] private Color lockedAccentColor = new Color(0.937f, 0.267f, 0.267f, 1f);

    [SerializeField] private Color unlockedBgColor = new Color(0.043f, 0.086f, 0.188f, 0.90f);
    [SerializeField] private Color unlockedAccentColor = new Color(0.220f, 0.741f, 0.973f, 1f);

    [SerializeField] private Color rankDBgColor = new Color(0.14f, 0.06f, 0.22f, 0.90f);
    [SerializeField] private Color rankDAccentColor = new Color(0.659f, 0.333f, 0.969f, 1f);

    [SerializeField] private Color rankCBgColor = new Color(0.18f, 0.10f, 0.04f, 0.90f);
    [SerializeField] private Color rankCAccentColor = new Color(0.804f, 0.498f, 0.196f, 1f);

    [SerializeField] private Color rankBBgColor = new Color(0.14f, 0.16f, 0.20f, 0.90f);
    [SerializeField] private Color rankBAccentColor = new Color(0.796f, 0.835f, 0.882f, 1f);

    [SerializeField] private Color rankABgColor = new Color(0.16f, 0.14f, 0.05f, 0.90f);
    [SerializeField] private Color rankAAccentColor = new Color(0.961f, 0.725f, 0.259f, 1f);

    [SerializeField] private Color rankSBgColor = new Color(0f, 0f, 0f, 0.95f);
    [SerializeField] private Color rankSAccentColor = new Color(1f, 1f, 1f, 1f);

    [SerializeField] private float dotOverlayAlpha = 0.30f;
    #endregion

    #region Runtime State
    private int selectedLevel = 1;
    private PanelSwitcher panelSwitcher;
    #endregion

    #region Lifecycle
    /// <summary>Loads CSV progress, finds PanelSwitcher, wires dynamic level/stage button listeners, and applies card themes and icons.</summary>
    private void Start()
    {
        panelSwitcher = FindFirstObjectByType<PanelSwitcher>();
        LevelProgressManager.EnsureLoaded();
        RefreshAllCards();
    }
    #endregion

    #region Refresh & Styling
    /// <summary>Refreshes all Level cards, the Stage Select back header, and Stage A/B/C cards from CSV progress.</summary>
    public void RefreshAllCards()
    {
        if (levelCards != null)
        {
            for (int i = 0; i < levelCards.Length; i++)
            {
                int levelNum = i + 1;
                GameObject card = levelCards[i];
                if (card == null)
                {
                    continue;
                }

                TMP_Text levelTitle = GetCardTitleText(card);
                if (levelTitle != null)
                {
                    levelTitle.text = "Level " + levelNum;
                }

                LevelProgressManager.CardProgressState state = LevelProgressManager.GetLevelCardState(levelNum);
                bool unlocked = state != LevelProgressManager.CardProgressState.Locked;
                string levelRank = LevelProgressManager.GetLevelBestRank(levelNum);
                ApplyCardVisuals(card, state, unlocked ? playRightIcon : padlockIcon, unlocked, levelRank);

                Button btn = card.GetComponentInChildren<Button>(true);
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    if (unlocked)
                    {
                        int capturedLevel = levelNum;
                        btn.onClick.AddListener(() => OnLevelCardSelected(capturedLevel));
                    }
                }
            }
        }

        if (stageBackHeaderCard != null)
        {
            Button backBtn = stageBackHeaderCard.GetComponentInChildren<Button>(true);
            if (backBtn != null)
            {
                backBtn.onClick.RemoveAllListeners();
                backBtn.onClick.AddListener(OnBackToLevelsClicked);
            }
        }

        RefreshStageCardsForLevel(selectedLevel);
    }

    /// <summary>Updates the Stage Select back header and Stage A/B/C cards for the chosen level number.</summary>
    private void RefreshStageCardsForLevel(int levelNumber)
    {
        selectedLevel = levelNumber;

        if (stageBackHeaderCard != null)
        {
            TMP_Text headerTmp = GetCardTitleText(stageBackHeaderCard);
            if (headerTmp != null)
            {
                headerTmp.text = "Level " + levelNumber;
            }

            LevelProgressManager.CardProgressState lvlState = LevelProgressManager.GetLevelCardState(levelNumber);
            string lvlRank = LevelProgressManager.GetLevelBestRank(levelNumber);
            ApplyCardVisuals(stageBackHeaderCard, lvlState, playLeftIcon, true, lvlRank);
        }

        string[] stageLetters = { "A", "B", "C" };
        if (stageCards != null)
        {
            for (int i = 0; i < stageCards.Length && i < stageLetters.Length; i++)
            {
                GameObject card = stageCards[i];
                if (card == null)
                {
                    continue;
                }

                string stageCode = $"L{levelNumber}S{stageLetters[i]}";
                TMP_Text stageTitle = GetCardTitleText(card);
                if (stageTitle != null)
                {
                    stageTitle.text = $"Stage {stageLetters[i]}";
                }

                LevelProgressManager.CardProgressState state = LevelProgressManager.GetStageCardState(stageCode);
                bool unlocked = state != LevelProgressManager.CardProgressState.Locked;
                string stageRank = LevelProgressManager.GetStageBestRank(stageCode);

                ApplyCardVisuals(card, state, unlocked ? playRightIcon : padlockIcon, unlocked, stageRank);

                Button btn = card.GetComponentInChildren<Button>(true);
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    if (unlocked)
                    {
                        string capturedCode = stageCode;
                        btn.onClick.AddListener(() => LaunchStage(capturedCode));
                    }
                }
            }
        }
    }

    /// <summary>Populates the chosen level's stages (e.g. 2A, 2B, 2C) and switches to the Stage Select page.</summary>
    private void OnLevelCardSelected(int levelNumber)
    {
        RefreshStageCardsForLevel(levelNumber);
        if (panelSwitcher != null)
        {
            panelSwitcher.OnPageCycle();
        }
    }

    /// <summary>Refreshes all Level cards and switches back to the Level Select page.</summary>
    private void OnBackToLevelsClicked()
    {
        RefreshAllCards();
        if (panelSwitcher != null)
        {
            panelSwitcher.OnPageCycle();
        }
    }

    /// <summary>Loads the scene for the given StageCode if present in Build Settings.</summary>
    private void LaunchStage(string stageCode)
    {
        LevelProgressManager.PendingLives = null;
        string sceneName = LevelProgressManager.GetStageSceneName(stageCode);

        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetGameState(GameManager.GameState.Playing);
            }
            SceneTransitionManager.LoadScene(sceneName);
        }
        else
        {
            Debug.LogWarning("StageSelectUI: Scene '" + sceneName + "' is not yet in Build Settings.");
        }
    }

    /// <summary>Applies Locked/Unlocked/Rank colours, the Grape Soda rank badge right of the title, and the Play/Padlock icon.</summary>
    private void ApplyCardVisuals(GameObject card, LevelProgressManager.CardProgressState state, Sprite buttonIcon, bool interactable, string rankLetter)
    {
        // Prevent TimelineHUDPanel from overwriting our state-driven card colours
        TimelineHUDPanel thp = card.GetComponent<TimelineHUDPanel>();
        if (thp != null)
        {
            thp.enabled = false;
        }

        GetThemeColors(state, out Color bgCol, out Color accentCol);

        Image bgImg = card.GetComponent<Image>();
        if (bgImg != null)
        {
            bgImg.color = bgCol;
        }

        Transform borderTr = card.transform.Find("Border");
        if (borderTr != null && borderTr.TryGetComponent(out Image borderImg))
        {
            borderImg.color = accentCol;
        }

        Transform gridTr = card.transform.Find("Grid");
        if (gridTr != null && gridTr.TryGetComponent(out RawImage gridImg))
        {
            Color dotCol = accentCol;
            dotCol.a = dotOverlayAlpha;
            gridImg.color = dotCol;
        }

        TMP_Text titleTmp = GetCardTitleText(card);
        if (titleTmp != null)
        {
            titleTmp.color = state == LevelProgressManager.CardProgressState.Locked
                ? lockedAccentColor
                : Color.white;
            ApplyCardRankBadge(titleTmp, rankLetter);
        }

        Button btn = card.GetComponentInChildren<Button>(true);
        if (btn != null)
        {
            btn.interactable = interactable;
            ApplyButtonIcon(btn, buttonIcon, accentCol);
        }
    }

    /// <summary>Places a Grape Soda rank letter with thick black outline directly to the right of a card's title text.</summary>
    private static void ApplyCardRankBadge(TMP_Text titleTmp, string rankLetter)
    {
        Transform existing = titleTmp.transform.Find("RankBadgeText");
        TMP_Text badgeTmp;

        if (existing != null)
        {
            badgeTmp = existing.GetComponent<TMP_Text>();
        }
        else if (string.IsNullOrEmpty(rankLetter))
        {
            return;
        }
        else
        {
            GameObject badgeObj = new GameObject("RankBadgeText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
            badgeObj.layer = 5;
            badgeObj.transform.SetParent(titleTmp.transform, false);
            badgeObj.GetComponent<LayoutElement>().ignoreLayout = true;

            RectTransform brt = badgeObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f);
            brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.sizeDelta = new Vector2(80f, 80f);

            TextMeshProUGUI tmp = badgeObj.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = 54f;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.raycastTarget = false;
            badgeTmp = tmp;
        }

        if (badgeTmp == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(rankLetter))
        {
            badgeTmp.gameObject.SetActive(false);
            return;
        }

        titleTmp.ForceMeshUpdate();
        float halfTextWidth = titleTmp.preferredWidth * 0.5f;
        badgeTmp.rectTransform.anchoredPosition = new Vector2(halfTextWidth + 24f, 2f);
        RankBadgeHelper.ApplyRankStyle(badgeTmp, rankLetter);
    }

    /// <summary>Replaces the button's placeholder text ('&lt;') with a centered Play or Padlock icon Image.</summary>
    private static void ApplyButtonIcon(Button btn, Sprite iconSprite, Color tint)
    {
        TMP_Text btnTxt = btn.GetComponentInChildren<TMP_Text>(true);
        if (btnTxt != null)
        {
            btnTxt.enabled = false;
        }

        Transform existing = btn.transform.Find("ButtonIcon");
        Image iconImg;
        if (existing != null)
        {
            iconImg = existing.GetComponent<Image>();
        }
        else
        {
            GameObject iconObj = new GameObject("ButtonIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(btn.transform, false);

            RectTransform irt = iconObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.18f, 0.18f);
            irt.anchorMax = new Vector2(0.82f, 0.82f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;

            iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        if (iconImg != null)
        {
            iconImg.sprite = iconSprite;
            iconImg.color = tint;
            iconImg.enabled = iconSprite != null;
        }
    }

    /// <summary>Returns the card's main title TMP_Text (ignoring any Button TMP_Text or RankBadgeText).</summary>
    private static TMP_Text GetCardTitleText(GameObject card)
    {
        TMP_Text[] texts = card.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].gameObject.name == "RankBadgeText")
            {
                continue;
            }
            if (texts[i].GetComponentInParent<Button>(true) == null)
            {
                return texts[i];
            }
        }
        return null;
    }

    /// <summary>Maps a CardProgressState to its background and border/dot accent colours.</summary>
    private void GetThemeColors(LevelProgressManager.CardProgressState state, out Color bg, out Color accent)
    {
        switch (state)
        {
            case LevelProgressManager.CardProgressState.RankS:
                bg = rankSBgColor;
                accent = rankSAccentColor;
                break;
            case LevelProgressManager.CardProgressState.RankA:
                bg = rankABgColor;
                accent = rankAAccentColor;
                break;
            case LevelProgressManager.CardProgressState.RankB:
                bg = rankBBgColor;
                accent = rankBAccentColor;
                break;
            case LevelProgressManager.CardProgressState.RankC:
                bg = rankCBgColor;
                accent = rankCAccentColor;
                break;
            case LevelProgressManager.CardProgressState.RankD:
                bg = rankDBgColor;
                accent = rankDAccentColor;
                break;
            case LevelProgressManager.CardProgressState.UnlockedIncomplete:
                bg = unlockedBgColor;
                accent = unlockedAccentColor;
                break;
            default:
                bg = lockedBgColor;
                accent = lockedAccentColor;
                break;
        }
    }
    #endregion
}
