using System;
using UnityEngine;

// Tracks which timeline is active in the current level and lets other scripts know when it swaps
public class LevelManager : MonoBehaviour
{
    #region Singleton Setup
    private static LevelManager instance;
    public static LevelManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = UnityEngine.Object.FindFirstObjectByType<LevelManager>();
            }
            return instance;
        }
    }

    /// <summary>Sets up the singleton instance and initial timeline.</summary>
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject); // Prevent duplicates
            return;
        }
        instance = this;
        CurrentTimeline = startingTimeline;
    }
    #endregion

    #region Timeline Management
    [SerializeField] private Timeline startingTimeline = Timeline.Future;

    private bool timelineInitialized;
    private Timeline currentTimeline;

    public Timeline CurrentTimeline
    {
        get
        {
            if (!timelineInitialized)
            {
                timelineInitialized = true;
                currentTimeline = startingTimeline;
            }
            return currentTimeline;
        }
        private set
        {
            timelineInitialized = true;
            currentTimeline = value;
        }
    }

    public event Action<Timeline, Timeline> OnTimelineChanged;

    /// <summary>Switches between Past and Future and notifies listening scripts.</summary>
    public void SwapTimeline()
    {
        Timeline previous = CurrentTimeline;
        CurrentTimeline = previous == Timeline.Past ? Timeline.Future : Timeline.Past;

        Debug.Log("Timeline changed: " + previous + " -> " + CurrentTimeline);
        OnTimelineChanged?.Invoke(CurrentTimeline, previous);
    }
    #endregion
}
