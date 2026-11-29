using DG.Tweening;
using UnityEngine;

// Toggles between two UI panel pages with a DOTween scale and opacity entrance animation
public class PanelSwitcher : MonoBehaviour
{
    #region Inspector Settings
    [Header("Panels")]
    [SerializeField] private GameObject page1;
    [SerializeField] private GameObject page2;

    [Header("Page Switch Animation (DOTween)")]
    [SerializeField] private float startScale = 0.70f;
    [SerializeField] private float startAlpha = 0.30f;
    [SerializeField] private float duration = 0.22f;
    #endregion

    #region Page Switching
    /// <summary>Switches active state between page 1 and page 2 and animates the incoming panel in.</summary>
    public void OnPageCycle()
    {
        if (page1 == null || page2 == null)
        {
            return;
        }

        GameObject outgoing = page1.activeSelf ? page1 : page2;
        GameObject incoming = page1.activeSelf ? page2 : page1;

        outgoing.SetActive(false);
        incoming.SetActive(true);
        PlayPagePopIn(incoming);
    }

    /// <summary>Tweens the incoming UI page from 70% scale and 30% opacity up to 100% using unscaled DOTween time.</summary>
    private void PlayPagePopIn(GameObject panel)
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

        tr.localScale = Vector3.one * startScale;
        cg.alpha = startAlpha;

        tr.DOScale(Vector3.one, duration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true)
            .SetLink(panel);

        cg.DOFade(1f, duration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(panel);
    }
    #endregion
}
