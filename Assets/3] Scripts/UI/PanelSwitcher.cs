using UnityEngine;

// Toggles between two UI panel pages
public class PanelSwitcher : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject page1;
    [SerializeField] private GameObject page2;

    /// <summary>Switches active state between page 1 and page 2.</summary>
    public void OnPageCycle()
    {
        if (page1 == null || page2 == null)
        {
            return;
        }

        if (page1.activeSelf)
        {
            page1.SetActive(false);
            page2.SetActive(true);
        }
        else
        {
            page1.SetActive(true);
            page2.SetActive(false);
        }
    }
}
