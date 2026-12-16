
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// STAND-IN for the win screen. When the escape is over (EscapingPrisoner.AnyEscaped: the prisoner
/// is out, and the player with him) it shows ESCAPED, stops the game underneath and, a few seconds
/// later, goes back to the title screen, which is the first scene in the build list.
/// To replace it, remove this component and listen to EscapingPrisoner.onEscaped (or AnyEscaped) instead.
/// </summary>
public class EscapedNotice : MonoBehaviour
{
    [Tooltip("Seconds the message stays up.")]
    [SerializeField] private float seconds = 6f;
    [SerializeField] private string title = "ESCAPED";
    [Tooltip("Shown when the prisoner left on his own (Escapes With Player off).")]
    [SerializeField] private string hint = "The prisoner got out.";
    [Tooltip("Shown when the player got out with him.")]
    [SerializeField] private string togetherHint = "You and the prisoner got out.";
    [Tooltip("On: the game stops under the message, and afterwards the title screen (the first scene in the build list) is loaded. Off: the message shows for a few seconds and the level carries on.")]
    [SerializeField] private bool endsTheGame = true;
    [Tooltip("Seconds the screen takes to fade to white when the player has walked out into the light with him. 0: no fade.")]
    [SerializeField] private float whiteOutSeconds = 1f;

    [Header("Custom Victory Screen")]
    [SerializeField] private bool useCustomVictoryScreen = false;
    private bool _restartRequested;

    // Lets the player start another game from the victory screen.
    public void PlayAgain()
    {
        if (_ending) _restartRequested = true;
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    /// <summary>True while the message is on screen.</summary>
    public bool IsShowing => Time.unscaledTime < _until;

    /// <summary>How far the screen has faded to white behind the message, 0 to 1.</summary>
    public float WhiteOut => !_together || !IsShowing || whiteOutSeconds <= 0f ? 0f
        : Mathf.Clamp01((Time.unscaledTime - _shownAt) / whiteOutSeconds);

    private float _until = -1f, _shownAt;
    private bool _together;
    private string _shownHint;
    private bool _ending;
    private GUIStyle _titleStyle, _hintStyle;

    private void OnEnable() => EscapingPrisoner.AnyEscaped += OnEscaped;

    private void OnDisable() => EscapingPrisoner.AnyEscaped -= OnEscaped;

    private void OnEscaped(EscapingPrisoner prisoner)
    {
        _together = prisoner != null && prisoner.EscapesWithPlayer;
        _shownHint = _together ? togetherHint : hint;
        _shownAt = Time.unscaledTime;
        _until = _shownAt + seconds;
        if (endsTheGame && !_ending && isActiveAndEnabled) StartCoroutine(EndTheGame());
    }

    private IEnumerator EndTheGame()
    {
        _ending = true;
        AlarmPuzzleLauncher.Close(); // nothing stays open over the ending
        CellDoorPuzzleLauncher.Close();
        Time.timeScale = 0f;         // guards and player stop under the ESCAPED screen

        if (useCustomVictoryScreen)
        {
            // Disable gameplay input so the player can use the menu buttons.
            foreach (var player in FindObjectsByType<FirstPersonPlayerController>())
                player.enabled = false;
            foreach (var interaction in FindObjectsByType<PlayerInteraction>())
                interaction.enabled = false;
        }
        else
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        while (AlarmPuzzleLauncher.IsOpen || CellDoorPuzzleLauncher.IsOpen) yield return null;

        if (useCustomVictoryScreen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Keep the victory screen open until Play Again is pressed.
            while (!_restartRequested) yield return null;

            Time.timeScale = 1f;
            CellAccessCode.Generate();
            SceneManager.LoadScene(gameObject.scene.name);
            yield break;
        }

        Time.timeScale = 1f;
        _ending = false;
        // Back to the title screen, unless this level is itself the first scene: then it just carries on.
        if (SceneManager.sceneCountInBuildSettings > 0 && gameObject.scene.buildIndex != 0)
        {
            Cursor.lockState = CursorLockMode.None; // the title screen is used with the mouse
            Cursor.visible = true;
            SceneManager.LoadScene(0);
        }
    }

    private void OnGUI()
    {
        if (!IsShowing) return;
        if (useCustomVictoryScreen) return;

        if (_titleStyle == null)
        {
            _titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 64, fontStyle = FontStyle.Bold };
            _titleStyle.normal.textColor = new Color(0.35f, 0.95f, 0.45f);
            _hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
            _hintStyle.normal.textColor = Color.white;
        }

        GUI.depth = -90;
        float white = WhiteOut; // out into the light: the level fades to white behind the message
        if (white > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, white);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
        GUI.color = new Color(0f, 0f, 0f, 0.45f + 0.35f * white);
        GUI.DrawTexture(new Rect(0f, Screen.height * 0.5f - 110f, Screen.width, 180f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(0f, Screen.height * 0.5f - 90f, Screen.width, 90f), title, _titleStyle);
        GUI.Label(new Rect(0f, Screen.height * 0.5f + 10f, Screen.width, 40f), _shownHint ?? hint, _hintStyle);
    }
}
