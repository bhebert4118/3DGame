
using System.Collections;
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

    [Header("Menu Sound Effects")]
    [SerializeField] private AudioSource menuSFXSource;
    [SerializeField] private AudioClip menuSelectionClip;

    [Header("Game")]
    [SerializeField] private string gameSceneName = "PrisonLevel";

    private bool transitioning;

    // The click itself is over in about a third of a second; its file goes on for 3.9 s of silence,
    // so waiting for the whole file made every button feel stuck.
    private const float SelectionWait = 0.3f;

    // Plays the menu selection sound
    public void PlayMenuSelection()
    {
        if (menuSFXSource != null && menuSelectionClip != null)
        {
            menuSFXSource.PlayOneShot(menuSelectionClip);
        }
    }

    // Starts the game from the title screen
    public void StartGame()
    {
        if (transitioning) return;

        transitioning = true;
        StartCoroutine(StartGameRoutine());
    }

    // Let the sound finish before loading the next scene
    private IEnumerator StartGameRoutine()
    {
        PlayMenuSelection();

        if (menuSFXSource != null && menuSelectionClip != null)
            yield return new WaitForSecondsRealtime(Mathf.Min(menuSelectionClip.length, SelectionWait));

        Time.timeScale = 1f;
        CellAccessCode.Generate();
        SceneManager.LoadScene(gameSceneName);
    }

    // Opens controls from the title screen
    public void ShowTitleControls()
    {
        PlayMenuSelection();
        titleControlsPanel.SetActive(true);
    }

    // Returns to the title screen
    public void HideTitleControls()
    {
        PlayMenuSelection();
        titleControlsPanel.SetActive(false);
    }

    // Opens controls from the pause menu
    public void ShowPauseControls()
    {
        PlayMenuSelection();
        pauseControlsPanel.SetActive(true);
    }

    // Returns to the pause menu
    public void HidePauseControls()
    {
        PlayMenuSelection();
        pauseControlsPanel.SetActive(false);
    }

    // Turns background music on or off
    public void ToggleMusic()
    {
        PlayMenuSelection();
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
        if (transitioning) return;

        transitioning = true;
        StartCoroutine(QuitGameRoutine());
    }

    private IEnumerator QuitGameRoutine()
    {
        PlayMenuSelection();

        if (menuSFXSource != null && menuSelectionClip != null)
            yield return new WaitForSecondsRealtime(Mathf.Min(menuSelectionClip.length, SelectionWait));

        transitioning = false;
        Application.Quit();
    }
}
