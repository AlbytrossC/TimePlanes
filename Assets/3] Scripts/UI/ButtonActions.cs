using UnityEngine;

// Handles button click events on the main menu (Play, Quit, Settings)
public class ButtonActions : MonoBehaviour
{
    #region Main Menu Buttons

    /// <summary>Starts the game when the Play button is clicked.</summary>
    public void OnClickPLAY()
    {
        GameManager.Instance.StartGame();
    }

    /// <summary>Quits the game when the Quit button is clicked.</summary>
    public void OnClickQUIT()
    {
        GameManager.Instance.QuitGame();
    }

    /// <summary>Opens the settings menu when the Settings button is clicked.</summary>
    public void OnClickSETTINGS()
    {
        GameManager.Instance.OpenSettings();
    }

    #endregion
}
