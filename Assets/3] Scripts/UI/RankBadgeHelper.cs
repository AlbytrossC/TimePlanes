using TMPro;
using UnityEngine;

// Applies the Grape Soda font, thick black outline, and rank-tier fill colour (S=White/Platinum, A=Gold, B=Silver, C=Bronze, D=Purple) to rank TMP labels
public static class RankBadgeHelper
{
    #region Cached Font & Material
    private static TMP_FontAsset cachedFont;
    private static Material cachedOutlineMat;

    private static readonly Color RankSColor = new Color(1f, 1f, 1f, 1f);
    private static readonly Color RankAColor = new Color(0.961f, 0.725f, 0.259f, 1f);
    private static readonly Color RankBColor = new Color(0.796f, 0.835f, 0.882f, 1f);
    private static readonly Color RankCColor = new Color(0.804f, 0.498f, 0.196f, 1f);
    private static readonly Color RankDColor = new Color(0.659f, 0.333f, 0.969f, 1f);

    /// <summary>Clears cached material references when entering Play Mode (supports disabled Domain Reload).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        cachedFont = null;
        cachedOutlineMat = null;
    }
    #endregion

    #region Public Styling API
    /// <summary>Returns the GrapeSoda SDF font asset from Resources.</summary>
    public static TMP_FontAsset GetRankFont()
    {
        if (cachedFont == null)
        {
            cachedFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/GrapeSoda SDF");
        }
        return cachedFont;
    }

    /// <summary>Returns the UI fill colour assigned to the given rank letter (S, A, B, C, or D).</summary>
    public static Color GetRankFillColor(string rank)
    {
        if (string.IsNullOrEmpty(rank))
        {
            return RankDColor;
        }

        return rank.Trim().ToUpperInvariant() switch
        {
            "S" => RankSColor,
            "A" => RankAColor,
            "B" => RankBColor,
            "C" => RankCColor,
            _ => RankDColor
        };
    }

    /// <summary>Styles a TMP_Text with Grape Soda, a thick solid black SDF outline, and the rank's fill colour.</summary>
    public static void ApplyRankStyle(TMP_Text tmp, string rank)
    {
        if (tmp == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(rank))
        {
            tmp.text = string.Empty;
            tmp.gameObject.SetActive(false);
            return;
        }

        string upper = rank.Trim().ToUpperInvariant();
        tmp.gameObject.SetActive(true);

        TMP_FontAsset font = GetRankFont();
        if (font != null)
        {
            tmp.font = font;
            Material mat = GetOrCreateThickBlackOutlineMaterial(font);
            if (mat != null)
            {
                tmp.fontSharedMaterial = mat;
            }
        }

        tmp.text = upper;
        tmp.color = GetRankFillColor(upper);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.extraPadding = true;
    }

    /// <summary>Builds and caches a shared TMP SDF material instance with a thick solid black outline.</summary>
    private static Material GetOrCreateThickBlackOutlineMaterial(TMP_FontAsset font)
    {
        if (font == null || font.material == null)
        {
            return null;
        }

        if (cachedOutlineMat == null)
        {
            ShaderUtilities.GetShaderPropertyIDs();
            cachedOutlineMat = new Material(font.material);
            cachedOutlineMat.name = "GrapeSoda Rank Thick Black Outline";
            cachedOutlineMat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            cachedOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            cachedOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.36f);
            cachedOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.20f);
            cachedOutlineMat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.01f);
        }

        return cachedOutlineMat;
    }
    #endregion
}
