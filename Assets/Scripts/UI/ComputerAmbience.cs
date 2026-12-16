
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ComputerAmbience : MonoBehaviour
{
    [Header("Gameplay Menus")]
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private GameObject victoryScreen;
    [SerializeField] private GameObject failureScreen;

    private AudioSource ambienceSource;
    private bool hasStarted;
    private bool isPaused;

    private void Awake()
    {
        ambienceSource = GetComponent<AudioSource>();
        ambienceSource.loop = true;
        ambienceSource.playOnAwake = false;
        ambienceSource.spatialBlend = 1f;
    }

    private void LateUpdate()
    {
        bool menuOpen =
            (pauseMenu != null && pauseMenu.activeInHierarchy) ||
            (victoryScreen != null && victoryScreen.activeInHierarchy) ||
            (failureScreen != null && failureScreen.activeInHierarchy);

        bool puzzleOpen =
            AlarmPuzzleLauncher.IsOpen ||
            CellDoorPuzzleLauncher.IsOpen;

        bool gameplayActive =
            Time.timeScale > 0f &&
            !menuOpen &&
            !puzzleOpen;

        if (ambienceSource.clip == null)
            return;

        // Only play computer sounds during gameplay.
        if (gameplayActive)
        {
            if (!hasStarted)
            {
                ambienceSource.Play();
                hasStarted = true;
            }
            else if (isPaused)
            {
                ambienceSource.UnPause();
                isPaused = false;
            }
        }
        else if (hasStarted && !isPaused)
        {
            ambienceSource.Pause();
            isPaused = true;
        }
    }

    private void OnDisable()
    {
        if (ambienceSource != null)
            ambienceSource.Stop();

        hasStarted = false;
        isPaused = false;
    }
}
