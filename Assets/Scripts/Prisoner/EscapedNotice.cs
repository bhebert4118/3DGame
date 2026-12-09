using UnityEngine;

/// <summary>
/// STAND-IN for the win screen. When the prisoner gets away (EscapingPrisoner.AnyEscaped) it shows
/// ESCAPED on screen for a few seconds, so there is something to see until the real ending exists.
/// To replace it, remove this component and listen to EscapingPrisoner.onEscaped (or AnyEscaped) instead.
/// </summary>
public class EscapedNotice : MonoBehaviour
{
    [Tooltip("Seconds the message stays up.")]
    [SerializeField] private float seconds = 6f;
    [SerializeField] private string title = "ESCAPED";
    [SerializeField] private string hint = "The prisoner got out.";

    /// <summary>True while the message is on screen.</summary>
    public bool IsShowing => Time.unscaledTime < _until;

    private float _until = -1f;
    private GUIStyle _titleStyle, _hintStyle;

    private void OnEnable() => EscapingPrisoner.AnyEscaped += OnEscaped;

    private void OnDisable() => EscapingPrisoner.AnyEscaped -= OnEscaped;

    private void OnEscaped(EscapingPrisoner prisoner) => _until = Time.unscaledTime + seconds;

    private void OnGUI()
    {
        if (!IsShowing) return;

        if (_titleStyle == null)
        {
            _titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 64, fontStyle = FontStyle.Bold };
            _titleStyle.normal.textColor = new Color(0.35f, 0.95f, 0.45f);
            _hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
            _hintStyle.normal.textColor = Color.white;
        }

        GUI.depth = -90;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0f, Screen.height * 0.5f - 110f, Screen.width, 180f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(0f, Screen.height * 0.5f - 90f, Screen.width, 90f), title, _titleStyle);
        GUI.Label(new Rect(0f, Screen.height * 0.5f + 10f, Screen.width, 40f), hint, _hintStyle);
    }
}
