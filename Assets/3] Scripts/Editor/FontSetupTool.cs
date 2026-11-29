using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Builds dynamic TMP SDF font assets for Edit Undo, Edit Undo Line, Jersey 25, and Grape Soda and applies HUD fonts across the open scene
public static class FontSetupTool
{
    private const string FontSourceDir = "Assets/TextMesh Pro/Fonts";
    private const string FontAssetDir = "Assets/TextMesh Pro/Resources/Fonts & Materials";

    /// <summary>Automatically generates any missing custom TMP SDF font assets (including GrapeSoda SDF) after script compilation.</summary>
    [InitializeOnLoadMethod]
    private static void EnsureCustomFontsOnLoad()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetDir + "/GrapeSoda SDF.asset") == null &&
                File.Exists(FontSourceDir + "/GrapeSoda.ttf"))
            {
                GetOrCreateSdf("GrapeSoda.ttf", "GrapeSoda SDF.asset");
            }
        };
    }

    /// <summary>Creates the 4 TMP SDF font assets and assigns Headers (Edit Undo), Labels (Edit Undo Line), and Counters (Jersey 25) across the open scene.</summary>
    [MenuItem("TimePlanes/Build & Apply HUD Fonts")]
    public static void BuildAndApplyHudFonts()
    {
        TMP_FontAsset editUndo = GetOrCreateSdf("editundo.ttf", "EditUndo SDF.asset");
        TMP_FontAsset editUndoLine = GetOrCreateSdf("edunline.ttf", "EditUndoLine SDF.asset");
        TMP_FontAsset jersey25 = GetOrCreateSdf("Jersey25-Regular.ttf", "Jersey25 SDF.asset");
        GetOrCreateSdf("GrapeSoda.ttf", "GrapeSoda SDF.asset");

        if (editUndo == null || editUndoLine == null || jersey25 == null)
        {
            Debug.LogError("FontSetupTool: One or more TTF fonts could not be loaded from " + FontSourceDir);
            return;
        }

        TMP_Text[] allTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int headerCount = 0;
        int labelCount = 0;
        int counterCount = 0;

        for (int i = 0; i < allTexts.Length; i++)
        {
            TMP_Text tmp = allTexts[i];
            if (tmp == null)
            {
                continue;
            }

            TMP_FontAsset target = ClassifyFont(tmp, editUndo, editUndoLine, jersey25);
            Undo.RecordObject(tmp, "Apply HUD Font");
            tmp.font = target;
            EditorUtility.SetDirty(tmp);

            if (target == editUndo)
            {
                headerCount++;
            }
            else if (target == jersey25)
            {
                counterCount++;
            }
            else
            {
                labelCount++;
            }
        }

        EditorSceneManager.MarkAllScenesDirty();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();

        Debug.Log($"FontSetupTool: Applied fonts across {allTexts.Length} TMP texts " +
                  $"(Headers/Buttons [Edit Undo]: {headerCount}, Labels [Edit Undo Line]: {labelCount}, Counters [Jersey 25]: {counterCount}).");
    }

    /// <summary>Loads an existing TMP_FontAsset or builds and saves a new dynamic SDF asset from the given TTF.</summary>
    private static TMP_FontAsset GetOrCreateSdf(string ttfFileName, string assetFileName)
    {
        string assetPath = Path.Combine(FontAssetDir, assetFileName).Replace('\\', '/');
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null)
        {
            return existing;
        }

        string ttfPath = Path.Combine(FontSourceDir, ttfFileName).Replace('\\', '/');
        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        if (sourceFont == null)
        {
            AssetDatabase.ImportAsset(ttfPath, ImportAssetOptions.ForceUpdate);
            sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        }

        if (sourceFont == null)
        {
            Debug.LogError("FontSetupTool: Missing source font at " + ttfPath);
            return null;
        }

        if (!Directory.Exists(FontAssetDir))
        {
            Directory.CreateDirectory(FontAssetDir);
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            90,
            9,
            GlyphRenderMode.SDFAA,
            1024,
            1024,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null)
        {
            Debug.LogError("FontSetupTool: TMP_FontAsset.CreateFontAsset failed for " + ttfPath);
            return null;
        }

        fontAsset.name = Path.GetFileNameWithoutExtension(assetFileName);
        AssetDatabase.CreateAsset(fontAsset, assetPath);

        if (fontAsset.atlasTexture != null)
        {
            fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
        }

        if (fontAsset.material != null)
        {
            fontAsset.material.name = fontAsset.name + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return fontAsset;
    }

    /// <summary>Determines whether a TMP_Text is a Header/Button, Counter/Number, or Label.</summary>
    private static TMP_FontAsset ClassifyFont(TMP_Text tmp, TMP_FontAsset headerFont, TMP_FontAsset labelFont, TMP_FontAsset counterFont)
    {
        string objName = tmp.gameObject.name;
        string text = (tmp.text ?? string.Empty).Trim();

        // Keep Grape Soda rank badges untouched if already created
        if (objName.Contains("Rank"))
        {
            TMP_FontAsset grape = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetDir + "/GrapeSoda SDF.asset");
            if (grape != null)
            {
                return grape;
            }
        }

        // 1. Explicit receipt prefixes
        if (objName.StartsWith("[VAL]"))
        {
            return counterFont;
        }
        if (objName.StartsWith("[LBL]"))
        {
            return labelFont;
        }
        if (objName.StartsWith("[HDR]"))
        {
            return headerFont;
        }

        // 2. Buttons and Titles / Panel Headers -> Edit Undo (Regular)
        if (tmp.GetComponentInParent<Button>(true) != null)
        {
            return headerFont;
        }

        if (objName.Contains("Title") ||
            objName.Contains("Header") ||
            text == "SCORE" ||
            text == "REPORT" ||
            text == "PLAYER" ||
            text == "GEAR" ||
            text == "ITEMS" ||
            (text.StartsWith("[") && text.EndsWith("]")))
        {
            return headerFont;
        }

        // 3. Counters / Numbers (including x3, x99, 0/2, +10, -10, K.I.A./M.I.A. counts, and Gear/Equipment slot counters) -> Jersey 25
        bool isSlotCounter = tmp.transform.parent != null && tmp.transform.parent.name.StartsWith("Icon");
        if (isSlotCounter ||
            Regex.IsMatch(text, @"^[xX\+\-]?\d+(/\d+)?$") ||
            objName.Contains("Value") ||
            objName.Contains("Count"))
        {
            if (!isSlotCounter &&
                (text == "HP" || text == "SHLD" || text == "Fuel" || text == "Lives" ||
                 text == "Pts" || text == "Kills" || text == "Missed" ||
                 text == "K.I.A." || text == "M.I.A."))
            {
                return labelFont;
            }
            return counterFont;
        }

        // 4. Default -> Labels (Edit Undo Line)
        return labelFont;
    }
}
