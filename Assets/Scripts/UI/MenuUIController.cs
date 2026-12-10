using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MenuUIController : MonoBehaviour
{
    [Header("Controls Panels")]
    [SerializeField] private GameObject titleControlsPanel;
    [SerializeField] private GameObject pauseControlsPanel;

    [Header("Music")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private TMP_Text musicButtonText;

    [Header("Game")]
    [SerializeField] private string gameSceneName = "PrisonLevel";

    // Starts the game from the title screen
    public void StartGame()
    {
        Time.timeScale = 1f;
        CellAccessCode.Generate();
        SceneManager.LoadScene(gameSceneName);
    }

    // Opens controls from the title screen
    public void ShowTitleControls()
    {
        titleControlsPanel.SetActive(true);
    }

    // Returns to the title screen
    public void HideTitleControls()
    {
        titleControlsPanel.SetActive(false);
    }

    // Opens controls from the pause menu
    public void ShowPauseControls()
    {
        pauseControlsPanel.SetActive(true);
    }

    // Returns to the pause menu
    public void HidePauseControls()
    {
        pauseControlsPanel.SetActive(false);
    }

    // Turns background music on or off
    public void ToggleMusic()
    {
        musicSource.mute = !musicSource.mute;
        UpdateMusicButtonText();
    }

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

    // Quits the built game
    public void QuitGame()
    {
        Application.Quit();
    }
}
