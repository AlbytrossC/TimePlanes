using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Ties the in-game HUD sliders and counters to live PlayerScript and KillsPanelUI stats
public class PlayerHUDUI : MonoBehaviour
{
    [Header("Player Bars & Readouts")]
    [SerializeField] private Slider hpSlider;
    [SerializeField] private TMP_Text hpValueText;
    [SerializeField] private Slider shieldSlider;
    [SerializeField] private TMP_Text shieldValueText;
    [SerializeField] private Slider fuelSlider;
    [SerializeField] private TMP_Text fuelValueText;
    [SerializeField] private TMP_Text livesValueText;

    [Header("Score Panel")]
    [SerializeField] private TMP_Text scoreValueText;
    [SerializeField] private TMP_Text killsValueText;
    [SerializeField] private TMP_Text missedValueText;

    [Header("Visual Bar Step Increments")]
    [SerializeField] private int hpBarStep = 25;
    [SerializeField] private int shieldBarStep = 25;
    [SerializeField] private int fuelBarStep = 10;

    private PlayerScript player;
    private KillsPanelUI killsPanel;

    /// <summary>Finds PlayerScript and KillsPanelUI, subscribes to stat events, and syncs starting values.</summary>
    private void Start()
    {
        player = FindFirstObjectByType<PlayerScript>();
        killsPanel = KillsPanelUI.Instance != null ? KillsPanelUI.Instance : FindFirstObjectByType<KillsPanelUI>();

        if (player != null)
        {
            player.OnHealthChanged += UpdateHealth;
            player.OnShieldChanged += UpdateShield;
            player.OnFuelChanged += UpdateFuel;
            player.OnLivesChanged += UpdateLives;

            UpdateHealth(player.CurrentHP, player.MaxHP);
            UpdateShield(player.CurrentShield, player.MaxShield);
            UpdateFuel(player.CurrentFuel, player.MaxFuel);
            UpdateLives(player.CurrentLives);
        }

        if (killsPanel != null)
        {
            killsPanel.OnStatsChanged += UpdateScorePanel;
            UpdateScorePanel();
        }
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
        }

        if (killsPanel != null)
        {
            killsPanel.OnStatsChanged -= UpdateScorePanel;
        }
    }

    /// <summary>Updates the HP readout (exact value) and visual bar (stepped by hpBarStep).</summary>
    private void UpdateHealth(int current, int max)
    {
        if (hpSlider != null)
        {
            hpSlider.minValue = 0f;
            hpSlider.maxValue = Mathf.Max(1, max);
            hpSlider.value = SnapBarCeiling(current, max, hpBarStep);
        }
        if (hpValueText != null)
        {
            hpValueText.text = current.ToString();
        }
    }

    /// <summary>Updates the Shield readout (exact value) and visual bar (stepped by shieldBarStep).</summary>
    private void UpdateShield(int current, int max)
    {
        if (shieldSlider != null)
        {
            shieldSlider.minValue = 0f;
            shieldSlider.maxValue = Mathf.Max(1, max);
            shieldSlider.value = SnapBarCeiling(current, max, shieldBarStep);
        }
        if (shieldValueText != null)
        {
            shieldValueText.text = current.ToString();
        }
    }

    /// <summary>Updates the Fuel readout (exact value, starts at 0) and visual bar (stepped by fuelBarStep).</summary>
    private void UpdateFuel(int current, int max)
    {
        if (fuelSlider != null)
        {
            fuelSlider.minValue = 0f;
            fuelSlider.maxValue = Mathf.Max(1, max);
            fuelSlider.value = SnapBarFloor(current, max, fuelBarStep);
        }
        if (fuelValueText != null)
        {
            fuelValueText.text = current.ToString();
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

    /// <summary>Syncs Pts, Kills, and Missed on the Score Panel.</summary>
    private void UpdateScorePanel()
    {
        if (killsPanel == null)
        {
            return;
        }
        if (scoreValueText != null)
        {
            scoreValueText.text = killsPanel.TotalScore.ToString("N0");
        }
        if (killsValueText != null)
        {
            killsValueText.text = killsPanel.TotalKills.ToString();
        }
        if (missedValueText != null)
        {
            missedValueText.text = killsPanel.TotalMissed.ToString();
        }
    }

    /// <summary>Snaps HP/Shield up to the next step so non-zero values always display at least one segment.</summary>
    private static float SnapBarCeiling(int current, int max, int step)
    {
        if (current <= 0) return 0f;
        if (step <= 1) return Mathf.Clamp(current, 0, max);
        return Mathf.Min(max, Mathf.CeilToInt((float)current / step) * step);
    }

    /// <summary>Snaps Fuel down to the nearest step increment (0, 10, 20, ... 100).</summary>
    private static float SnapBarFloor(int current, int max, int step)
    {
        if (current <= 0) return 0f;
        if (step <= 1) return Mathf.Clamp(current, 0, max);
        return Mathf.Min(max, (current / step) * step);
    }
}
