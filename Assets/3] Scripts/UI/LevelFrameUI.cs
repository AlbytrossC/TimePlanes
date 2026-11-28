using UnityEngine;
using UnityEngine.UI;

// Pins the left/right HUD panels and pause strip to the level area edges and swaps their colour per timeline
public class LevelFrameUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private RectTransform leftPanel;
    [SerializeField] private RectTransform rightPanel;
    [SerializeField] private RectTransform stripPanel;

    [Header("Side Panel Colours")]
    [SerializeField] private Color pastColor = new Color(0.06f, 0.16f, 0.08f, 1f);
    [SerializeField] private Color futureColor = new Color(0.05f, 0.09f, 0.20f, 1f);

    [Header("References")]
    [SerializeField] private Camera viewCamera;

    private Image leftImage;
    private Image rightImage;
    private bool subscribed;

    /// <summary>Finds the side panels if unassigned and caches their Image components.</summary>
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

        if (leftPanel != null)
        {
            leftImage = leftPanel.GetComponent<Image>();
        }
        if (rightPanel != null)
        {
            rightImage = rightPanel.GetComponent<Image>();
        }
    }

    /// <summary>Subscribes to timeline changes when enabled.</summary>
    private void OnEnable()
    {
        if (LevelManager.Instance != null)
        {
            Subscribe();
        }
    }

    /// <summary>Finds the camera and ensures timeline subscription is hooked up.</summary>
    private void Start()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (!subscribed && LevelManager.Instance != null)
        {
            Subscribe();
        }
    }

    /// <summary>Unsubscribes from timeline changes when disabled.</summary>
    private void OnDisable()
    {
        if (subscribed && LevelManager.Instance != null)
        {
            LevelManager.Instance.OnTimelineChanged -= HandleTimelineChanged;
            subscribed = false;
        }
    }

    /// <summary>Hooks into LevelManager and applies the starting timeline colour.</summary>
    private void Subscribe()
    {
        LevelManager.Instance.OnTimelineChanged += HandleTimelineChanged;
        subscribed = true;
        ApplyTimelineColor(LevelManager.Instance.CurrentTimeline);
    }

    /// <summary>Called when the active timeline swaps.</summary>
    private void HandleTimelineChanged(Timeline newTimeline, Timeline previousTimeline)
    {
        ApplyTimelineColor(newTimeline);
    }

    /// <summary>Sets both side panels to the Past or Future background colour.</summary>
    private void ApplyTimelineColor(Timeline timeline)
    {
        Color targetColor = timeline == Timeline.Past ? pastColor : futureColor;
        if (leftImage != null)
        {
            leftImage.color = targetColor;
        }
        if (rightImage != null)
        {
            rightImage.color = targetColor;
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
