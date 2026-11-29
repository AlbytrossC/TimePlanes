using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Persistent singleton that smoothly fades to black (1s), loads the target scene, and fades back in (1s) using DOTween
public class SceneTransitionManager : MonoBehaviour
{
    #region Singleton Setup
    private static SceneTransitionManager instance;

    /// <summary>Returns the persistent SceneTransitionManager, auto-creating it on first use.</summary>
    public static SceneTransitionManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<SceneTransitionManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("SceneTransitionManager");
                    instance = go.AddComponent<SceneTransitionManager>();
                }
            }
            return instance;
        }
    }

    /// <summary>Resets cached singleton reference when entering Play Mode (supports disabled Domain Reload).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    /// <summary>Ensures persistence across scenes and creates the full-screen black fade overlay.</summary>
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        BuildFadeOverlay();
    }
    #endregion

    #region Settings & State
    private const float FadeOutDuration = 1f;
    private const float FadeInDuration = 1f;

    private Canvas fadeCanvas;
    private Image fadeImage;
    private bool isTransitioning;
    #endregion

    #region Public API
    /// <summary>Smoothly fades to black over 1s, loads sceneName, and fades back in over 1s.</summary>
    public static void LoadScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            return;
        }

        Instance.TransitionToScene(sceneName);
    }

    /// <summary>Starts the fade-out, scene load, and fade-in coroutine if not already transitioning.</summary>
    public void TransitionToScene(string sceneName)
    {
        if (isTransitioning)
        {
            return;
        }

        StartCoroutine(TransitionRoutine(sceneName));
    }
    #endregion

    #region Transition Implementation
    /// <summary>Executes the smoothed 1s fade to black, async scene load, and smoothed 1s fade from black.</summary>
    private IEnumerator TransitionRoutine(string sceneName)
    {
        isTransitioning = true;

        if (fadeCanvas != null)
        {
            fadeCanvas.gameObject.SetActive(true);
        }

        if (fadeImage != null)
        {
            fadeImage.DOKill();
            fadeImage.raycastTarget = true;
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;

            Tween fadeOut = fadeImage.DOFade(1f, FadeOutDuration)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true);

            yield return fadeOut.WaitForCompletion();
        }

        Time.timeScale = 1f;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op != null)
        {
            while (!op.isDone)
            {
                yield return null;
            }
        }
        else
        {
            SceneManager.LoadScene(sceneName);
            yield return null;
        }

        // Wait one frame so the new scene's UI/camera initializes cleanly behind black
        yield return null;

        if (fadeImage != null)
        {
            fadeImage.DOKill();
            Tween fadeIn = fadeImage.DOFade(0f, FadeInDuration)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true);

            yield return fadeIn.WaitForCompletion();
            fadeImage.raycastTarget = false;
        }

        if (fadeCanvas != null)
        {
            fadeCanvas.gameObject.SetActive(false);
        }

        isTransitioning = false;
    }

    /// <summary>Builds a top-most ScreenSpaceOverlay Canvas with a full-screen black Image for scene fades.</summary>
    private void BuildFadeOverlay()
    {
        GameObject canvasObj = new GameObject("FadeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.transform.SetParent(transform, false);

        fadeCanvas = canvasObj.GetComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = 32767;

        GameObject imgObj = new GameObject("FadeOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imgObj.transform.SetParent(canvasObj.transform, false);

        RectTransform rt = imgObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        fadeImage = imgObj.GetComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;

        canvasObj.SetActive(false);
    }
    #endregion
}
