using UnityEngine;
using TMPro;

public class MenuUIController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject controlsPanel;

    [Header("Music")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private TMP_Text musicButtonText;

    // Opens the controls screen
    public void ShowControls()
    {
        controlsPanel.SetActive(true);
    }

    // Returns to the main title screen
    public void HideControls()
    {
        controlsPanel.SetActive(false);
    }

    // Turns the background music on or off
    public void ToggleMusic()
    {
        musicSource.mute = !musicSource.mute;
        UpdateMusicButtonText();
    }

    // Keeps the music button text synced with the music state
    private void UpdateMusicButtonText()
    {
        if (musicSource.mute)
        {
            musicButtonText.text = "MUSIC: OFF";
        }
        else
        {
            musicButtonText.text = "MUSIC: ON";
        }
    }

    // Quits the game
    public void QuitGame()
    {
        Application.Quit();
    }
}