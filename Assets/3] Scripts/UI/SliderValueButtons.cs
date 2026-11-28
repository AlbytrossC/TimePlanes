using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Steps a UI slider up or down using buttons and keeps its text label in sync
public class SliderValueButtons : MonoBehaviour
{
    public Slider slider;
    private TMP_Text label;

    /// <summary>Finds the slider and label components and sets the starting text.</summary>
    void Start()
    {
        if (slider == null)
        {
            slider = GetComponent<Slider>();
        }
        label = GetComponentInChildren<TMP_Text>();
        label.text = slider.value.ToString();
    }

    /// <summary>Adjusts the slider value by direction, clamps it, and updates the label.</summary>
    public void AdjustValue(int direction)
    {
        slider.value += direction;
        slider.value = Mathf.Clamp(slider.value, slider.minValue, slider.maxValue); // Ensure the value stays within bounds
        slider.onValueChanged.Invoke(slider.value); // Trigger the slider's value changed event
        label.text = slider.value.ToString();
    }
}
