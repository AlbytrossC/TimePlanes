using UnityEngine;
using UnityEngine.UI;

// Pins the solid-black left/right HUD backdrops and pause strip to the exact play area edges
public class LevelFrameUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private RectTransform leftPanel;
    [SerializeField] private RectTransform rightPanel;
    [SerializeField] private RectTransform stripPanel;
    [SerializeField] private RectTransform[] extraStripPanels;

    [Header("References")]
    [SerializeField] private Camera viewCamera;

    /// <summary>Auto-wires the left and right panels if unassigned.</summary>
    private void Awake()
    {
        if (leftPanel == null)
        {
            leftPanel = transform.Find("Left Black Box") as RectTransform;
        }
        if (rightPanel == null)
        {
            rightPanel = transform.Find("Right Black Box") as RectTransform;
        }
    }

    /// <summary>Finds the camera if unassigned.</summary>
    private void Start()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
    }

    /// <summary>Aligns the UI panels to the exact left and right edges of the play area each frame.</summary>
    private void LateUpdate()
    {
        if (viewCamera == null || LevelScroller.Instance == null)
        {
            return;
        }

        Rect area = LevelScroller.Instance.GetPlayArea();
        float camY = viewCamera.transform.position.y;

        float left = Mathf.Clamp01(viewCamera.WorldToViewportPoint(new Vector3(area.xMin, camY, 0f)).x);
        float right = Mathf.Clamp01(viewCamera.WorldToViewportPoint(new Vector3(area.xMax, camY, 0f)).x);

        Pin(leftPanel, 0f, left);
        Pin(rightPanel, right, 1f);
        Pin(stripPanel, left, right);

        if (extraStripPanels != null)
        {
            for (int i = 0; i < extraStripPanels.Length; i++)
            {
                Pin(extraStripPanels[i], left, right);
            }
        }
    }

    /// <summary>Sets a RectTransform's horizontal anchors and clears horizontal offsets.</summary>
    private static void Pin(RectTransform panel, float anchorXMin, float anchorXMax)
    {
        if (panel == null)
        {
            return;
        }
        panel.anchorMin = new Vector2(anchorXMin, 0f);
        panel.anchorMax = new Vector2(anchorXMax, 1f);
        panel.offsetMin = new Vector2(0f, panel.offsetMin.y);
        panel.offsetMax = new Vector2(0f, panel.offsetMax.y);
    }
}
