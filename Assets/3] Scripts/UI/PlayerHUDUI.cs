using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Stores a static or animated sprite sequence for a single Gear Panel upgrade level
[System.Serializable]
public struct GearIconSet
{
    public Sprite[] frames;
    public float framesPerSecond;
}

// Ties the in-game HUD sliders, dynamic sectioned shield bar, gear icons/counters, debug controls, and score panel to live stats
public class PlayerHUDUI : MonoBehaviour
{
    #region Inspector Settings
    [Header("Player Bars & Readouts")]
    [SerializeField] private Slider hpSlider;
    [SerializeField] private TMP_Text hpValueText;
    [SerializeField] private Slider shieldSlider;
    [SerializeField] private TMP_Text shieldValueText;
    [SerializeField] private Slider fuelSlider;
    [SerializeField] private TMP_Text fuelValueText;
    [SerializeField] private TMP_Text livesValueText;

    [Header("Gear & Equipment Readouts")]
    [SerializeField] private TMP_Text gunGearText;
    [SerializeField] private TMP_Text shieldGearText;
    [SerializeField] private TMP_Text jetsGearText;
    [SerializeField] private TMP_Text bombGearText;
    [SerializeField] private TMP_Text bombCountText;
    [SerializeField] private TMP_Text fuelChargeCountText;
    [SerializeField] private Sprite fuelEquipmentIcon;

    [Header("Gear Level Icon Sets")]
    [SerializeField] private GearIconSet[] gunLevelIcons;
    [SerializeField] private GearIconSet[] shieldLevelIcons;
    [SerializeField] private GearIconSet[] jetsLevelIcons;
    [SerializeField] private GearIconSet[] bombLevelIcons;

    [Header("Score Panel")]
    [SerializeField] private TMP_Text scoreValueText;
    [SerializeField] private TMP_Text killsValueText;
    [SerializeField] private TMP_Text missedValueText;

    [Header("Visual Bar Step Increments")]
    [SerializeField] private int hpBarStep = 25;
    [SerializeField] private int shieldBarStep = 25;
    [SerializeField] private int fuelBarStep = 10;

    [Header("Colours")]
    [SerializeField] private Color hpFilledColor = new Color(0.925f, 0.048f, 0.048f, 1f);
    [SerializeField] private Color hpEmptyColor = new Color(0.698f, 0.109f, 0.109f, 0.30f);
    [SerializeField] private Color shieldFilledColor = new Color(0.047f, 0.582f, 0.925f, 1f);
    [SerializeField] private Color shieldEmptyColor = new Color(0.110f, 0.330f, 0.698f, 0.30f);
    [SerializeField] private Color fuelFilledColor = new Color(0.653f, 0.925f, 0.047f, 1f);
    [SerializeField] private Color fuelEmptyColor = new Color(0.429f, 0.698f, 0.110f, 0.30f);
    [SerializeField] private int sectionSize = 25;
    [SerializeField] private float barSectionGap = 6f;
    [SerializeField] private Sprite barPillFillSprite;
    [SerializeField] private Sprite barPillOutlineSprite;
    [SerializeField] private Color emptySlotLabelColor = new Color(0.62f, 0.70f, 0.80f, 0.58f);
    [SerializeField] private Color emptyEquipmentIconColor = new Color(0.75f, 0.80f, 0.85f, 0.35f);
    [SerializeField] private Color activeCounterColor = new Color(0.886f, 0.945f, 1f, 1f);

    [Header("Score Panel Feedback (DOTween)")]
    [SerializeField] private Color pointsFlashColor = new Color(0.980f, 0.800f, 0.082f, 1f);
    [SerializeField] private Color killsFlashColor = new Color(0.290f, 0.871f, 0.502f, 1f);
    [SerializeField] private Color missedFlashColor = new Color(0.973f, 0.443f, 0.443f, 1f);
    [SerializeField] private float scoreBumpPixels = 7f;
    [SerializeField] private float scoreBumpUpDuration = 0.06f;
    [SerializeField] private float scoreBumpDownDuration = 0.10f;
    [SerializeField] private float scoreFlashDuration = 0.22f;
    #endregion

    #region Runtime State
    /// <summary>Caches the generated UI hierarchy for a 25-point sectioned pill stat bar.</summary>
    private class SectionedBar
    {
        public Transform root;
        public Image outlineImage;
        public readonly List<Image> fillImages = new List<Image>();
        public int builtSectionCount = -1;
    }

    private PlayerScript player;
    private KillsPanelUI killsPanel;
    private readonly SectionedBar hpBar = new SectionedBar();
    private readonly SectionedBar shieldBar = new SectionedBar();
    private readonly SectionedBar fuelBar = new SectionedBar();

    private Image gunIconImage;
    private Image shieldIconImage;
    private Image jetsIconImage;
    private Image bombIconImage;
    private Image equipBombIconImage;
    private Image equipFuelIconImage;
    private GearIconSet activeGunIcon;
    private GearIconSet activeShieldIcon;
    private GearIconSet activeJetsIcon;
    private GearIconSet activeBombIcon;
    private float iconAnimTime;

    private readonly List<GameObject> debugButtonObjects = new List<GameObject>();
    private bool debugEnabled;
    private Image debugCheckmarkImage;

    private bool scorePanelInitialized;
    private int lastScore;
    private int lastKills;
    private int lastMissed;
    private bool gearInitialized;
    private int lastGunLevel;
    private PlayerScript.ShootingMode lastGunMode;
    private int lastShieldLevel;
    private int lastJetsLevel;
    private int lastBombLevel;
    private bool bombsInitialized;
    private int lastBombs;
    private bool fuelChargesInitialized;
    private int lastFuelCharges;
    private bool fuelInitialized;
    private int lastFuel;
    private readonly Dictionary<RectTransform, Vector2> rectBasePositions = new Dictionary<RectTransform, Vector2>();
    private readonly Dictionary<TMP_Text, Color> scoreBaseColors = new Dictionary<TMP_Text, Color>();
    #endregion

    #region Lifecycle
    /// <summary>Finds PlayerScript and KillsPanelUI, subscribes to stat events, builds debug UI, and syncs starting values.</summary>
    private void Start()
    {
        player = FindFirstObjectByType<PlayerScript>();
        killsPanel = KillsPanelUI.Instance != null ? KillsPanelUI.Instance : FindFirstObjectByType<KillsPanelUI>();

        BuildDebugControls();

        if (player != null)
        {
            player.OnHealthChanged += UpdateHealth;
            player.OnShieldChanged += UpdateShield;
            player.OnFuelChanged += UpdateFuel;
            player.OnLivesChanged += UpdateLives;
            player.OnBombsChanged += UpdateBombs;
            player.OnWarpChargesChanged += UpdateFuelCharges;
            player.OnGearChanged += UpdateGearPanel;

            UpdateHealth(player.CurrentHP, player.MaxHP);
            UpdateShield(player.CurrentShield, player.MaxShield);
            UpdateFuel(player.CurrentFuel, player.MaxFuel);
            UpdateLives(player.CurrentLives);
            UpdateGearPanel();
            UpdateBombs(player.CurrentBombs);
            UpdateFuelCharges(player.CurrentWarpCharges);
        }

        if (killsPanel != null)
        {
            killsPanel.OnStatsChanged += UpdateScorePanel;
            UpdateScorePanel();
        }

        FitHeaderTabs();
    }

    /// <summary>Unsubscribes from PlayerScript and KillsPanelUI events when destroyed.</summary>
    private void OnDestroy()
    {
        if (player != null)
        {
            player.OnHealthChanged -= UpdateHealth;
            player.OnShieldChanged -= UpdateShield;
            player.OnFuelChanged -= UpdateFuel;
            player.OnLivesChanged -= UpdateLives;
            player.OnBombsChanged -= UpdateBombs;
            player.OnWarpChargesChanged -= UpdateFuelCharges;
            player.OnGearChanged -= UpdateGearPanel;
        }

        if (killsPanel != null)
        {
            killsPanel.OnStatsChanged -= UpdateScorePanel;
        }
    }

    /// <summary>Updates animated Gear Panel icons and temporary weapon countdown timer each frame.</summary>
    private void Update()
    {
        iconAnimTime += Time.unscaledDeltaTime;
        StepGearIcon(gunIconImage, activeGunIcon);
        StepGearIcon(shieldIconImage, activeShieldIcon);
        StepGearIcon(jetsIconImage, activeJetsIcon);
        StepGearIcon(bombIconImage, activeBombIcon);

        if (player != null && gunGearText != null && player.TempGunTimeRemaining > 0f)
        {
            string tag = player.ActiveShootingMode == PlayerScript.ShootingMode.Lazer ? "Z" : "W";
            gunGearText.text = $"{tag} {player.TempGunTimeRemaining:0.0}s";
        }
    }
    #endregion

    #region Player Bars & Score Panel
    /// <summary>Updates the HP readout (exact value) and 25-point sectioned red bar.</summary>
    private void UpdateHealth(int current, int max)
    {
        float snapped = SnapBarCeiling(current, max, hpBarStep);
        UpdateSectionedBar(hpSlider, hpBar, snapped, max, hpFilledColor, hpEmptyColor);

        if (hpValueText != null)
        {
            hpValueText.text = current.ToString();
        }
    }

    /// <summary>Updates the Shield readout and dynamically divided 25-point sectioned blue bar.</summary>
    private void UpdateShield(int current, int max)
    {
        int level = player != null ? player.ShieldLevel : 0;
        float snapped = level > 0 ? SnapBarCeiling(current, max, shieldBarStep) : 0f;
        UpdateSectionedBar(shieldSlider, shieldBar, snapped, max, shieldFilledColor, shieldEmptyColor);

        if (shieldValueText != null)
        {
            shieldValueText.text = current.ToString();
        }
    }

    /// <summary>Updates the Fuel readout (exact value, starts at 0) and 25-point sectioned green bar (stepped by 10).</summary>
    private void UpdateFuel(int current, int max)
    {
        float snapped = SnapBarFloor(current, max, fuelBarStep);
        UpdateSectionedBar(fuelSlider, fuelBar, snapped, max, fuelFilledColor, fuelEmptyColor);

        if (fuelValueText != null)
        {
            fuelValueText.text = current.ToString();

            if (fuelInitialized)
            {
                int delta = player != null ? player.LastFuelDelta : (current - lastFuel);
                if (delta < 0)
                {
                    PlayScoreBumpTween(fuelValueText, missedFlashColor);
                }
                else if (delta > 0)
                {
                    PlayRectBumpTween(fuelValueText.rectTransform);
                }
            }
        }

        lastFuel = current;
        fuelInitialized = true;
    }

    /// <summary>Builds/updates a bar divided into even sections of sectionSize (25) spanning the slider's exact width.</summary>
    private void UpdateSectionedBar(Slider slider, SectionedBar bar, float displayValue, int maxValue, Color fillColor, Color emptyColor)
    {
        if (slider == null)
        {
            return;
        }

        int step = Mathf.Max(1, sectionSize);
        int sectionCount = maxValue > 0 ? Mathf.Max(1, Mathf.CeilToInt((float)maxValue / step)) : 1;

        if (bar.builtSectionCount != sectionCount)
        {
            bar.builtSectionCount = sectionCount;

            Transform bg = slider.transform.Find("Background");
            if (bg != null)
            {
                bg.gameObject.SetActive(false);
            }

            Transform fillArea = slider.transform.Find("Fill Area");
            if (fillArea != null)
            {
                fillArea.gameObject.SetActive(false);
            }

            if (bar.root == null)
            {
                Transform sectionParent = slider.transform;

                if (barPillFillSprite != null)
                {
                    GameObject maskObj = new GameObject("PillMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
                    maskObj.transform.SetParent(slider.transform, false);
                    RectTransform mrt = maskObj.GetComponent<RectTransform>();
                    mrt.anchorMin = Vector2.zero;
                    mrt.anchorMax = Vector2.one;
                    mrt.offsetMin = Vector2.zero;
                    mrt.offsetMax = Vector2.zero;

                    Image maskImg = maskObj.GetComponent<Image>();
                    maskImg.sprite = barPillFillSprite;
                    maskImg.type = Image.Type.Sliced;
                    maskImg.color = Color.white;
                    maskImg.raycastTarget = false;

                    Mask mask = maskObj.GetComponent<Mask>();
                    mask.showMaskGraphic = false;

                    sectionParent = maskObj.transform;
                }

                GameObject rootObj = new GameObject("Sections", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rootObj.transform.SetParent(sectionParent, false);
                RectTransform rt = rootObj.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                HorizontalLayoutGroup hlg = rootObj.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = barSectionGap;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;
                bar.root = rootObj.transform;

                if (barPillOutlineSprite != null)
                {
                    GameObject outObj = new GameObject("Outline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    outObj.transform.SetParent(slider.transform, false);
                    outObj.transform.SetAsLastSibling();
                    RectTransform ort = outObj.GetComponent<RectTransform>();
                    ort.anchorMin = Vector2.zero;
                    ort.anchorMax = Vector2.one;
                    ort.offsetMin = Vector2.zero;
                    ort.offsetMax = Vector2.zero;

                    Image outImg = outObj.GetComponent<Image>();
                    outImg.sprite = barPillOutlineSprite;
                    outImg.type = Image.Type.Sliced;
                    outImg.color = fillColor;
                    outImg.raycastTarget = false;
                    bar.outlineImage = outImg;
                }
            }

            if (bar.outlineImage != null)
            {
                bar.outlineImage.color = fillColor;
                bar.outlineImage.transform.SetAsLastSibling();
            }

            for (int i = bar.root.childCount - 1; i >= 0; i--)
            {
                Destroy(bar.root.GetChild(i).gameObject);
            }
            bar.fillImages.Clear();

            for (int i = 0; i < sectionCount; i++)
            {
                // Recessed empty track per 25-point section
                GameObject trackObj = new GameObject("Section_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                trackObj.transform.SetParent(bar.root, false);
                Image trackImg = trackObj.GetComponent<Image>();
                trackImg.color = emptyColor;
                trackImg.raycastTarget = false;

                // Inner horizontal fill rect anchored [0..fillRatio]
                GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                fillObj.transform.SetParent(trackObj.transform, false);
                RectTransform frt = fillObj.GetComponent<RectTransform>();
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = Vector2.one;
                frt.offsetMin = Vector2.zero;
                frt.offsetMax = Vector2.zero;

                Image fillImg = fillObj.GetComponent<Image>();
                fillImg.color = fillColor;
                fillImg.raycastTarget = false;
                bar.fillImages.Add(fillImg);
            }
        }

        // Update each 25-point section's horizontal fill fraction (0..1)
        for (int i = 0; i < bar.fillImages.Count; i++)
        {
            Image fillImg = bar.fillImages[i];
            if (fillImg == null)
            {
                continue;
            }

            float ratio = maxValue <= 0 ? 0f : Mathf.Clamp01((displayValue - i * step) / step);
            fillImg.enabled = ratio > 0f;
            fillImg.rectTransform.anchorMax = new Vector2(ratio, 1f);
        }
    }

    /// <summary>Updates the Lives counter text.</summary>
    private void UpdateLives(int lives)
    {
        if (livesValueText != null)
        {
            livesValueText.text = "x" + lives;
        }
    }

    /// <summary>Updates the Equipment Panel Bomb slot with the current-level Bomb icon and xN counter.</summary>
    private void UpdateBombs(int bombs)
    {
        if (equipBombIconImage == null && bombCountText != null)
        {
            equipBombIconImage = GetOrCreateSlotIcon(bombCountText);
        }

        GearIconSet bombSet = player != null ? GetIconSet(bombLevelIcons, player.BombLevel) : default;
        Sprite bombSprite = (bombSet.frames != null && bombSet.frames.Length > 0) ? bombSet.frames[0] : null;
        ApplyEquipmentSlot(equipBombIconImage, bombCountText, bombSprite, bombs);

        if (bombsInitialized && bombs > lastBombs)
        {
            PlayRectBumpTween(equipBombIconImage != null ? equipBombIconImage.rectTransform : null);
            PlayRectBumpTween(bombCountText != null ? bombCountText.rectTransform : null);
        }
        lastBombs = bombs;
        bombsInitialized = true;
    }

    /// <summary>Updates the Equipment Panel Fuel/Warp slot with the Fuel icon and xN charge counter.</summary>
    private void UpdateFuelCharges(int charges)
    {
        if (equipFuelIconImage == null && fuelChargeCountText != null)
        {
            equipFuelIconImage = GetOrCreateSlotIcon(fuelChargeCountText);
        }

        ApplyEquipmentSlot(equipFuelIconImage, fuelChargeCountText, fuelEquipmentIcon, charges);

        if (fuelChargesInitialized && charges > lastFuelCharges)
        {
            PlayRectBumpTween(equipFuelIconImage != null ? equipFuelIconImage.rectTransform : null);
            PlayRectBumpTween(fuelChargeCountText != null ? fuelChargeCountText.rectTransform : null);
        }
        lastFuelCharges = charges;
        fuelChargesInitialized = true;
    }

    /// <summary>Renders an Equipment slot icon (dimmed/semi-transparent when count == 0) with xN counter underneath.</summary>
    private void ApplyEquipmentSlot(Image iconImg, TMP_Text label, Sprite sprite, int count)
    {
        bool hasStock = count > 0;
        if (iconImg != null)
        {
            iconImg.enabled = sprite != null;
            if (sprite != null)
            {
                iconImg.sprite = sprite;
                iconImg.color = hasStock ? Color.white : emptyEquipmentIconColor;
            }
        }

        if (label == null)
        {
            return;
        }

        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.alignment = TextAlignmentOptions.Center;

        LayoutElement labelLayout = label.GetComponent<LayoutElement>();
        if (labelLayout == null)
        {
            labelLayout = label.gameObject.AddComponent<LayoutElement>();
        }
        labelLayout.ignoreLayout = true;

        RectTransform rt = label.rectTransform;
        rt.anchorMin = new Vector2(0f, -0.08f);
        rt.anchorMax = new Vector2(1f, 0.28f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        label.fontSize = 22f;
        label.color = hasStock ? activeCounterColor : emptySlotLabelColor;
        label.text = "x" + count;
    }

    /// <summary>Syncs Pts, Kills, and Missed on the Score Panel and triggers DOTween bump + colour flash on changes.</summary>
    private void UpdateScorePanel()
    {
        if (killsPanel == null)
        {
            return;
        }

        int score = killsPanel.TotalScore;
        int kills = killsPanel.TotalKills;
        int missed = killsPanel.TotalMissed;

        if (scoreValueText != null)
        {
            scoreValueText.text = score.ToString("N0");
            if (scorePanelInitialized && score != lastScore)
            {
                PlayScoreBumpTween(scoreValueText, pointsFlashColor);
            }
        }
        if (killsValueText != null)
        {
            killsValueText.text = kills.ToString();
            if (scorePanelInitialized && kills != lastKills)
            {
                PlayScoreBumpTween(killsValueText, killsFlashColor);
            }
        }
        if (missedValueText != null)
        {
            missedValueText.text = missed.ToString();
            if (scorePanelInitialized && missed != lastMissed)
            {
                PlayScoreBumpTween(missedValueText, missedFlashColor);
            }
        }

        lastScore = score;
        lastKills = kills;
        lastMissed = missed;
        scorePanelInitialized = true;
    }

    /// <summary>Uses DOTween to bounce a Score Panel counter upward then back down while flashing the given colour.</summary>
    private void PlayScoreBumpTween(TMP_Text label, Color flashColor)
    {
        if (label == null)
        {
            return;
        }

        PlayRectBumpTween(label.rectTransform);

        if (!scoreBaseColors.TryGetValue(label, out Color baseColor))
        {
            baseColor = label.color;
            scoreBaseColors[label] = baseColor;
        }

        label.DOKill();
        label.color = flashColor;
        label.DOColor(baseColor, scoreFlashDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(label.gameObject);
    }

    /// <summary>Uses DOTween to bounce any HUD RectTransform upward by scoreBumpPixels then straight back to its resting position.</summary>
    private void PlayRectBumpTween(RectTransform rt)
    {
        if (rt == null)
        {
            return;
        }

        if (!rectBasePositions.TryGetValue(rt, out Vector2 basePos))
        {
            basePos = rt.anchoredPosition;
            rectBasePositions[rt] = basePos;
        }

        rt.DOKill();
        rt.anchoredPosition = basePos;

        Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(rt.gameObject);
        seq.Append(rt.DOAnchorPosY(basePos.y + scoreBumpPixels, scoreBumpUpDuration).SetEase(Ease.OutQuad));
        seq.Append(rt.DOAnchorPosY(basePos.y, scoreBumpDownDuration).SetEase(Ease.InQuad));
    }
    #endregion

    #region Gear Panel Slots
    /// <summary>Updates all 4 Gear Panel slots: Shield Lv0 shows empty greyed label; all other levels show their icon + counter.</summary>
    private void UpdateGearPanel()
    {
        if (player == null)
        {
            return;
        }

        EnsureGearIconSlots();

        // GUN: always shows icon (Lv0 Single, Lv1 Double, Lv2 Triple, LvW Wide, LvZ Lazer)
        bool gunTempActive = player.TempGunTimeRemaining > 0f;
        int gunIndex = player.ActiveShootingMode switch
        {
            PlayerScript.ShootingMode.Wide => 3,
            PlayerScript.ShootingMode.Lazer => 4,
            _ => Mathf.Clamp(player.GunLevel, 0, 2)
        };
        activeGunIcon = GetIconSet(gunLevelIcons, gunIndex);
        string gunCounter = gunTempActive
            ? $"{(player.ActiveShootingMode == PlayerScript.ShootingMode.Lazer ? "Z" : "W")} {player.TempGunTimeRemaining:0.0}s"
            : $"{player.GunLevel}/2";
        ApplySlotState(gunIconImage, gunGearText, activeGunIcon, true, "GUN", gunCounter);

        // SHIELD: Lv0 has no shield (empty centered greyed text); Lv1..Lv4 show icon + 1/4..4/4
        bool shieldHasItem = player.ShieldLevel > 0;
        activeShieldIcon = shieldHasItem ? GetIconSet(shieldLevelIcons, player.ShieldLevel) : default;
        ApplySlotState(shieldIconImage, shieldGearText, activeShieldIcon, shieldHasItem, "SHLD", $"{player.ShieldLevel}/4");

        // JETS: always shows icon (Lv0 Base, Lv1 Blue, Lv2 Green)
        activeJetsIcon = GetIconSet(jetsLevelIcons, player.JetsLevel);
        ApplySlotState(jetsIconImage, jetsGearText, activeJetsIcon, true, "JETS", $"{player.JetsLevel}/2");

        // BOMB: always shows icon (Lv0 Small, Lv1 Large, Lv2 Homing S, Lv3 Homing L)
        activeBombIcon = GetIconSet(bombLevelIcons, player.BombLevel);
        ApplySlotState(bombIconImage, bombGearText, activeBombIcon, true, "BOMB", $"{player.BombLevel}/3");

        if (gearInitialized)
        {
            bool gunUpgraded = player.GunLevel > lastGunLevel ||
                (player.ActiveShootingMode != lastGunMode &&
                 (player.ActiveShootingMode == PlayerScript.ShootingMode.Wide || player.ActiveShootingMode == PlayerScript.ShootingMode.Lazer));
            if (gunUpgraded && gunIconImage != null)
            {
                PlayRectBumpTween(gunIconImage.rectTransform);
            }
            if (player.ShieldLevel > lastShieldLevel && shieldIconImage != null)
            {
                PlayRectBumpTween(shieldIconImage.rectTransform);
            }
            if (player.JetsLevel > lastJetsLevel && jetsIconImage != null)
            {
                PlayRectBumpTween(jetsIconImage.rectTransform);
            }
            if (player.BombLevel > lastBombLevel && bombIconImage != null)
            {
                PlayRectBumpTween(bombIconImage.rectTransform);
            }
        }

        lastGunLevel = player.GunLevel;
        lastGunMode = player.ActiveShootingMode;
        lastShieldLevel = player.ShieldLevel;
        lastJetsLevel = player.JetsLevel;
        lastBombLevel = player.BombLevel;
        gearInitialized = true;

        // Keep Equipment Panel bomb icon synced with current BombLevel
        UpdateBombs(player.CurrentBombs);
    }

    /// <summary>Renders a Gear slot's persistent above-slot title, icon, and bottom level counter.</summary>
    private void ApplySlotState(Image iconImg, TMP_Text label, GearIconSet iconSet, bool hasItem, string slotTitle, string counterText)
    {
        if (iconImg != null)
        {
            bool showSprite = hasItem && iconSet.frames != null && iconSet.frames.Length > 0 && iconSet.frames[0] != null;
            iconImg.enabled = showSprite;
            if (showSprite)
            {
                iconImg.sprite = iconSet.frames[0];
            }
        }

        if (label == null)
        {
            return;
        }

        EnsureGearSlotTitle(label, slotTitle);

        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.alignment = TextAlignmentOptions.Center;

        LayoutElement labelLayout = label.GetComponent<LayoutElement>();
        if (labelLayout == null)
        {
            labelLayout = label.gameObject.AddComponent<LayoutElement>();
        }
        labelLayout.ignoreLayout = true;

        // Small counter tucked neatly between the two lower corner brackets underneath the icon
        RectTransform rt = label.rectTransform;
        rt.anchorMin = new Vector2(0f, -0.08f);
        rt.anchorMax = new Vector2(1f, 0.28f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        label.fontSize = 22f;
        label.color = hasItem ? activeCounterColor : emptySlotLabelColor;
        label.text = counterText;
    }

    /// <summary>Sizes every HUD panel's 45-degree TitleTab to fit snugly around its title text.</summary>
    private void FitHeaderTabs()
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name != "TitleTab")
            {
                continue;
            }

            RectTransform tabRt = all[i] as RectTransform;
            Transform panel = all[i].parent;
            if (tabRt == null || panel == null)
            {
                continue;
            }

            Transform titleObj = panel.Find("Stat Panel Title");
            TMP_Text titleTmp = titleObj != null ? titleObj.GetComponent<TMP_Text>() : null;
            if (titleTmp == null)
            {
                continue;
            }

            titleTmp.ForceMeshUpdate();
            float tabH = tabRt.sizeDelta.y > 0f ? tabRt.sizeDelta.y : 48f;
            float textW = titleTmp.preferredWidth;
            // Left panel padding (10) + breathing room (12) + text width + 45-degree chamfer width (= tabH)
            tabRt.sizeDelta = new Vector2(Mathf.Ceil(textW + 22f + tabH), tabH);
        }
    }

    /// <summary>Creates or updates the persistent Gear slot label resting just above the bracket slot.</summary>
    private void EnsureGearSlotTitle(TMP_Text counterLabel, string titleText)
    {
        Transform slot = counterLabel.transform.parent;
        if (slot == null)
        {
            return;
        }

        Transform existing = slot.Find("SlotTitle");
        TMP_Text titleTmp;
        if (existing != null)
        {
            titleTmp = existing.GetComponent<TMP_Text>();
        }
        else
        {
            GameObject titleObj = new GameObject("SlotTitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
            titleObj.transform.SetParent(slot, false);
            titleObj.GetComponent<LayoutElement>().ignoreLayout = true;

            RectTransform trt = titleObj.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1.03f);
            trt.anchorMax = new Vector2(1f, 1.40f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            titleTmp = titleObj.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset labelFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/EditUndoLine SDF");
            titleTmp.font = labelFont != null ? labelFont : counterLabel.font;
            titleTmp.fontSize = 20f;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            titleTmp.overflowMode = TextOverflowModes.Overflow;
            titleTmp.raycastTarget = false;
        }

        if (titleTmp != null)
        {
            titleTmp.color = emptySlotLabelColor;
            titleTmp.text = titleText;
        }
    }

    /// <summary>Auto-creates centered inset GearIcon Images inside each Gear Panel bracket slot.</summary>
    private void EnsureGearIconSlots()
    {
        if (gunIconImage == null && gunGearText != null)
        {
            gunIconImage = GetOrCreateSlotIcon(gunGearText);
        }
        if (shieldIconImage == null && shieldGearText != null)
        {
            shieldIconImage = GetOrCreateSlotIcon(shieldGearText);
        }
        if (jetsIconImage == null && jetsGearText != null)
        {
            jetsIconImage = GetOrCreateSlotIcon(jetsGearText);
        }
        if (bombIconImage == null && bombGearText != null)
        {
            bombIconImage = GetOrCreateSlotIcon(bombGearText);
        }
    }

    /// <summary>Creates an inset icon Image inside a Gear slot parent.</summary>
    private static Image GetOrCreateSlotIcon(TMP_Text label)
    {
        Transform slot = label.transform.parent;
        if (slot == null)
        {
            return null;
        }

        Transform existing = slot.Find("GearIcon");
        GameObject iconObj;
        if (existing != null)
        {
            iconObj = existing.gameObject;
        }
        else
        {
            iconObj = new GameObject("GearIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            iconObj.transform.SetParent(slot, false);
            iconObj.transform.SetAsFirstSibling();
        }

        LayoutElement le = iconObj.GetComponent<LayoutElement>();
        if (le == null)
        {
            le = iconObj.AddComponent<LayoutElement>();
        }
        le.ignoreLayout = true;

        RectTransform rt = iconObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.14f, 0.24f);
        rt.anchorMax = new Vector2(0.86f, 0.88f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = iconObj.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Safely retrieves a GearIconSet by index from an array.</summary>
    private static GearIconSet GetIconSet(GearIconSet[] sets, int index)
    {
        if (sets == null || index < 0 || index >= sets.Length)
        {
            return default;
        }
        return sets[index];
    }

    /// <summary>Advances an animated Gear slot Image based on its framesPerSecond.</summary>
    private void StepGearIcon(Image img, GearIconSet set)
    {
        if (img == null || !img.enabled || set.frames == null || set.frames.Length <= 1 || set.framesPerSecond <= 0f)
        {
            return;
        }

        int frame = Mathf.FloorToInt(iconAnimTime * set.framesPerSecond) % set.frames.Length;
        img.sprite = set.frames[frame];
    }
    #endregion

    #region Floating Debug Controls
    /// <summary>Creates the Debug checkbox in the top-right of Player Panel and floating [-][+] buttons for Gear & Bars.</summary>
    private void BuildDebugControls()
    {
        debugButtonObjects.Clear();

        // 1. Debug checkbox in the top-right of [Stat Panel] Player
        Transform playerPanel = FindAncestorByName(hpValueText != null ? hpValueText.transform : null, "[Stat Panel] Player");
        if (playerPanel != null)
        {
            CreateDebugCheckbox(playerPanel);
        }

        // 2. Floating red [-] (top-left) and green [+] (top-right) above each Gear slot
        CreateGearDebugPair(gunGearText, () => player?.DebugCycleGun(-1), () => player?.DebugCycleGun(1));
        CreateGearDebugPair(shieldGearText, () => player?.DebugCycleShield(-1), () => player?.DebugCycleShield(1));
        CreateGearDebugPair(jetsGearText, () => player?.DebugCycleJets(-1), () => player?.DebugCycleJets(1));
        CreateGearDebugPair(bombGearText, () => player?.DebugCycleBomb(-1), () => player?.DebugCycleBomb(1));

        // 3. Floating [-][+] to the left of the HP, SHLD, and Fuel numeric readouts (+/- 10)
        CreateBarDebugPair(hpValueText, () => player?.Heal(-10), () => player?.Heal(10));
        CreateBarDebugPair(shieldValueText, () => player?.AddShield(-10), () => player?.AddShield(10));
        CreateBarDebugPair(fuelValueText, () => player?.AddFuel(-10), () => player?.AddFuel(10));

        SetDebugControlsVisible(false);
    }

    /// <summary>Builds the "Debug" label + checkbox pinned to the top-right of the Player Panel without affecting layout.</summary>
    private void CreateDebugCheckbox(Transform playerPanel)
    {
        GameObject container = new GameObject("DebugToggle", typeof(RectTransform), typeof(LayoutElement));
        container.transform.SetParent(playerPanel, false);
        container.GetComponent<LayoutElement>().ignoreLayout = true;

        RectTransform crt = container.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(1f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-12f, -10f);
        crt.sizeDelta = new Vector2(110f, 26f);

        // "Debug" label to the left of the checkbox
        GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        lblObj.transform.SetParent(container.transform, false);
        RectTransform lrt = lblObj.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(1f, 1f);
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = new Vector2(-30f, 0f);
        TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
        lbl.text = "Debug";
        lbl.fontSize = 18f;
        lbl.alignment = TextAlignmentOptions.MidlineRight;
        lbl.color = new Color(0.85f, 0.92f, 1f, 0.9f);
        lbl.raycastTarget = false;

        // Checkbox button on the right
        GameObject boxObj = new GameObject("Checkbox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        boxObj.transform.SetParent(container.transform, false);
        RectTransform brt = boxObj.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(1f, 0.5f);
        brt.anchorMax = new Vector2(1f, 0.5f);
        brt.pivot = new Vector2(1f, 0.5f);
        brt.anchoredPosition = Vector2.zero;
        brt.sizeDelta = new Vector2(22f, 22f);

        Image boxImg = boxObj.GetComponent<Image>();
        boxImg.color = new Color(0.10f, 0.18f, 0.30f, 0.95f);

        // Inner checkmark fill
        GameObject checkObj = new GameObject("Check", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        checkObj.transform.SetParent(boxObj.transform, false);
        RectTransform krt = checkObj.GetComponent<RectTransform>();
        krt.anchorMin = new Vector2(0.2f, 0.2f);
        krt.anchorMax = new Vector2(0.8f, 0.8f);
        krt.offsetMin = Vector2.zero;
        krt.offsetMax = Vector2.zero;
        debugCheckmarkImage = checkObj.GetComponent<Image>();
        debugCheckmarkImage.color = new Color(0.25f, 0.92f, 0.45f, 1f);
        debugCheckmarkImage.raycastTarget = false;
        debugCheckmarkImage.enabled = false;

        Button btn = boxObj.GetComponent<Button>();
        btn.onClick.AddListener(ToggleDebugControls);
    }

    /// <summary>Toggles all floating debug buttons on or off.</summary>
    private void ToggleDebugControls()
    {
        debugEnabled = !debugEnabled;
        if (debugCheckmarkImage != null)
        {
            debugCheckmarkImage.enabled = debugEnabled;
        }
        SetDebugControlsVisible(debugEnabled);
    }

    /// <summary>Shows or hides all floating debug buttons.</summary>
    private void SetDebugControlsVisible(bool visible)
    {
        for (int i = 0; i < debugButtonObjects.Count; i++)
        {
            if (debugButtonObjects[i] != null)
            {
                debugButtonObjects[i].SetActive(visible);
            }
        }
    }

    /// <summary>Places a floating red [-] above top-left and green [+] above top-right of a Gear slot.</summary>
    private void CreateGearDebugPair(TMP_Text slotLabel, UnityEngine.Events.UnityAction onMinus, UnityEngine.Events.UnityAction onPlus)
    {
        if (slotLabel == null || slotLabel.transform.parent == null)
        {
            return;
        }

        Transform slot = slotLabel.transform.parent;
        GameObject minusBtn = CreateFloatingButton(slot, "DebugMinus", "-", new Color(0.85f, 0.20f, 0.22f, 0.95f),
            new Vector2(0f, 1f), new Vector2(10f, -8f), new Vector2(22f, 20f), onMinus);
        GameObject plusBtn = CreateFloatingButton(slot, "DebugPlus", "+", new Color(0.18f, 0.78f, 0.32f, 0.95f),
            new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(22f, 20f), onPlus);

        debugButtonObjects.Add(minusBtn);
        debugButtonObjects.Add(plusBtn);
    }

    /// <summary>Places floating red [-] and green [+] buttons directly to the left of a bar's numeric value readout.</summary>
    private void CreateBarDebugPair(TMP_Text valueText, UnityEngine.Events.UnityAction onMinus, UnityEngine.Events.UnityAction onPlus)
    {
        if (valueText == null)
        {
            return;
        }

        Transform parent = valueText.transform;
        GameObject minusBtn = CreateFloatingButton(parent, "DebugBarMinus", "-", new Color(0.85f, 0.20f, 0.22f, 0.95f),
            new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(24f, 20f), onMinus);
        GameObject plusBtn = CreateFloatingButton(parent, "DebugBarPlus", "+", new Color(0.18f, 0.78f, 0.32f, 0.95f),
            new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(24f, 20f), onPlus);

        debugButtonObjects.Add(minusBtn);
        debugButtonObjects.Add(plusBtn);
    }

    /// <summary>Creates a compact floating debug button with ignoreLayout enabled so it never shifts surrounding UI.</summary>
    private static GameObject CreateFloatingButton(
        Transform parent,
        string name,
        string symbol,
        Color bgColor,
        Vector2 anchor,
        Vector2 anchoredPos,
        Vector2 size,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnObj.transform.SetParent(parent, false);
        btnObj.transform.SetAsLastSibling();
        btnObj.GetComponent<LayoutElement>().ignoreLayout = true;

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        img.color = bgColor;

        GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform trt = txtObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
        txt.text = symbol;
        txt.fontSize = 16f;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = Color.white;
        txt.raycastTarget = false;

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(onClick);
        return btnObj;
    }

    /// <summary>Walks up the transform hierarchy to find an ancestor with the matching name.</summary>
    private static Transform FindAncestorByName(Transform start, string targetName)
    {
        Transform t = start;
        while (t != null)
        {
            if (t.name == targetName)
            {
                return t;
            }
            t = t.parent;
        }
        return null;
    }
    #endregion

    #region Helpers
    /// <summary>Snaps HP up to the next step so non-zero values always display at least one segment.</summary>
    private static float SnapBarCeiling(int current, int max, int step)
    {
        if (current <= 0)
        {
            return 0f;
        }
        if (step <= 1)
        {
            return Mathf.Clamp(current, 0, max);
        }
        return Mathf.Min(max, Mathf.CeilToInt((float)current / step) * step);
    }

    /// <summary>Snaps Fuel down to the nearest step increment (0, 10, 20, ... 100).</summary>
    private static float SnapBarFloor(int current, int max, int step)
    {
        if (current <= 0)
        {
            return 0f;
        }
        if (step <= 1)
        {
            return Mathf.Clamp(current, 0, max);
        }
        return Mathf.Min(max, (current / step) * step);
    }
    #endregion
}
