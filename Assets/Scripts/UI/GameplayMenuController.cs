
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public class GameplayMenuController : MonoBehaviour
{
    [Header("Menus")]
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject pauseControlsPanel;
    [SerializeField] private GameObject victoryScreen;
    [SerializeField] private GameObject failureScreen;

    [Header("Player")]
    [SerializeField] private FirstPersonPlayerController playerController;
    [SerializeField] private PlayerInteraction playerInteraction;
    [SerializeField] private PlayerThrow playerThrow;

    [Header("Audio")]
    [SerializeField] private AudioSource menuSFXSource;
    [SerializeField] private AudioClip menuSelectionClip;

    [Header("End Game")]
    [SerializeField] private CaughtRestart caughtRestart;
    [SerializeField] private EscapedNotice escapedNotice;

    // The click itself is over in about a third of a second; its file goes on for 3.9 s of silence,
    // so waiting for the whole file made every button feel stuck.
    private const float SelectionWait = 0.3f;

    private bool isPaused;
    private bool transitioning;
    private bool puzzleWasOpen;

    private bool movementWasEnabled;
    private bool interactionWasEnabled;
    private bool throwWasEnabled;

    private void Update()
    {
        bool puzzleOpen = AlarmPuzzleLauncher.IsOpen ||
                          CellDoorPuzzleLauncher.IsOpen;

        bool ending = (victoryScreen != null && victoryScreen.activeInHierarchy) ||
                      (failureScreen != null && failureScreen.activeInHierarchy);

        if (ending && isPaused)
        {
            pauseMenu.SetActive(false);
            isPaused = false;
        }

        // Escape closes puzzles instead of opening the pause menu.
        if (!puzzleOpen && !puzzleWasOpen && !ending && !transitioning)
        {
            if (Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (isPaused)
                    ResumeGame();
                else if (Time.timeScale > 0f)
                    PauseGame();
            }
        }

        puzzleWasOpen = puzzleOpen;
    }

    public void PlayMenuSelection()
    {
        if (menuSFXSource != null && menuSelectionClip != null)
            menuSFXSource.PlayOneShot(menuSelectionClip);
    }

    public void PauseGame()
    {
        if (isPaused || transitioning || Time.timeScale == 0f)
            return;

        PlayMenuSelection();

        isPaused = true;
        Time.timeScale = 0f;

        // Disable player input while the menu is open.
        if (playerController != null)
        {
            movementWasEnabled = playerController.enabled;
            playerController.enabled = false;
        }

        if (playerInteraction != null)
        {
            interactionWasEnabled = playerInteraction.enabled;
            playerInteraction.enabled = false;
        }

        if (playerThrow != null)
        {
            throwWasEnabled = playerThrow.enabled;
            playerThrow.enabled = false;
        }

        pauseControlsPanel.SetActive(false);
        pauseMenu.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        if (!isPaused || transitioning)
            return;

        PlayMenuSelection();

        pauseControlsPanel.SetActive(false);
        pauseMenu.SetActive(false);

        Time.timeScale = 1f;
        isPaused = false;

        if (playerController != null)
            playerController.enabled = movementWasEnabled;

        if (playerInteraction != null)
            playerInteraction.enabled = interactionWasEnabled;

        if (playerThrow != null)
            playerThrow.enabled = throwWasEnabled;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void ShowControls()
    {
        PlayMenuSelection();
        pauseControlsPanel.SetActive(true);
    }

    public void HideControls()
    {
        PlayMenuSelection();
        pauseControlsPanel.SetActive(false);
    }

    public void RestartGame()
    {
        if (transitioning) return;

        transitioning = true;
        StartCoroutine(RestartRoutine());
    }

    private IEnumerator RestartRoutine()
    {
        yield return PlaySelectionAndWait();

        Time.timeScale = 1f;
        CellAccessCode.Generate();
        SceneManager.LoadScene(gameObject.scene.name);
    }

    public void RestartAfterFailure()
    {
        if (transitioning) return;

        transitioning = true;
        StartCoroutine(FailureRestartRoutine());
    }

    private IEnumerator FailureRestartRoutine()
    {
        yield return PlaySelectionAndWait();

        if (caughtRestart != null)
            caughtRestart.RequestRestart();

        transitioning = false;
    }

    public void RestartAfterVictory()
    {
        if (transitioning) return;

        transitioning = true;
        StartCoroutine(VictoryRestartRoutine());
    }

    private IEnumerator VictoryRestartRoutine()
    {
        yield return PlaySelectionAndWait();

        if (escapedNotice != null)
            escapedNotice.PlayAgain();

        transitioning = false;
    }

    public void QuitGame()
    {
        if (transitioning) return;

        transitioning = true;
        StartCoroutine(QuitRoutine());
    }

    private IEnumerator QuitRoutine()
    {
        yield return PlaySelectionAndWait();

        transitioning = false;
        Application.Quit();
    }

    // Use real time so audio can finish while gameplay is paused.
    private IEnumerator PlaySelectionAndWait()
    {
        PlayMenuSelection();

        if (menuSFXSource != null && menuSelectionClip != null)
            yield return new WaitForSecondsRealtime(Mathf.Min(menuSelectionClip.length, SelectionWait));
    }
}
