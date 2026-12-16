using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// UI for the prisoner cell-door keypad. Forwards button presses to
/// <see cref="CellDoorPuzzleLogic"/> and shows the entry and status messages.
///
/// The keypad is usable immediately and never displays the correct code; the clue
/// lives elsewhere in the 3D room and is independent of this class.
///
/// 3D-game integration: subscribe to <see cref="PuzzleCompleted"/>, hook up
/// <see cref="onPuzzleCompleted"/> in the Inspector, or poll <see cref="IsSolved"/>.
/// </summary>
public class CellDoorPuzzleController : MonoBehaviour
{
    [Header("Puzzle Setup")]
    [Tooltip("Correct code (digits only). Test default: 7394.")]
    [SerializeField] private string correctCode = "0000";
    [Tooltip("How many digits the keypad accepts. Should match the code's length.")]
    [SerializeField, Min(1)] private int codeLength = 4;

    [Header("UI References")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text displayText;
    [SerializeField] private TMP_Text statusText;
    [Tooltip("Buttons for digits 0-9: element N is the button for digit N.")]
    [SerializeField] private Button[] digitButtons = new Button[10];
    [SerializeField] private Button enterButton;
    [SerializeField] private Button clearButton;

    [Header("Appearance")]
    [Tooltip("Show '_' for digits not typed yet (reveals only the code length).")]
    [SerializeField] private bool showPlaceholders = true;
    [SerializeField] private Color normalTextColor = new Color(0.75f, 0.85f, 0.75f);
    [SerializeField] private Color errorTextColor = new Color(1f, 0.35f, 0.3f);
    [SerializeField] private Color successTextColor = new Color(0.4f, 1f, 0.5f);

    [Header("Messages")]
    [SerializeField] private string titleMessage = "CELL DOOR CONTROL";
    [SerializeField] private string promptMessage = "ENTER ACCESS CODE";
    [SerializeField] private string incorrectMessage = "INCORRECT CODE.";
    [SerializeField] private string successMessage = "CELL DOOR UNLOCKED.";

    [Header("Audio")]
    [SerializeField] private AudioClip puzzleCompleteClip;
    [SerializeField] private AudioClip puzzleFailClip;

    [Header("Events")]
    [Tooltip("Fired once when the correct code is entered.")]
    public UnityEvent onPuzzleCompleted;

    /// <summary>C# event equivalent of onPuzzleCompleted for code subscribers.</summary>
    public event Action PuzzleCompleted;

    private CellDoorPuzzleLogic _logic;
    private AudioSource _audioSource;

    public bool IsSolved => _logic != null && _logic.IsSolved;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = false;
        _audioSource.spatialBlend = 0f;

        _logic = new CellDoorPuzzleLogic(correctCode, codeLength);
        _logic.EntryChanged += RefreshDisplay;
        _logic.Submitted += OnSubmitted;
        _logic.Completed += OnCompleted;

        // Each digit button forwards its own digit; any new input also resets the status line.
        for (int i = 0; i < digitButtons.Length; i++)
        {
            if (digitButtons[i] == null) continue;
            int digit = i;
            digitButtons[i].onClick.AddListener(() =>
            {
                if (_logic.PressDigit(digit)) SetStatus(promptMessage, normalTextColor);
            });
        }
        if (enterButton != null) enterButton.onClick.AddListener(() => _logic.Submit());
        if (clearButton != null) clearButton.onClick.AddListener(() =>
        {
            _logic.Clear();
            SetStatus(promptMessage, normalTextColor);
        });
        ArrangeKeys();
        if (clearButton != null) SetButtonLabel(clearButton, "CLEAR");
        CreateCloseButton();

        if (titleText != null) titleText.text = titleMessage;
        RefreshDisplay();
        SetStatus(promptMessage, normalTextColor);
    }

    /// <summary>
    /// Changes the correct code at runtime (e.g. when the 3D game generates it) and
    /// restarts the keypad. Digits only.
    /// </summary>
    public void SetCode(string code)
    {
        correctCode = code;
        codeLength = code.Length;
        _logic.Configure(correctCode, codeLength);
        SetKeypadInteractable(true);
        SetStatus(promptMessage, normalTextColor);
    }

    private void OnSubmitted(CellDoorSubmitResult result)
    {
        // On a wrong code the logic has already cleared the entry; just report it.
        if (result == CellDoorSubmitResult.Incorrect)
        {
            SetStatus(incorrectMessage, errorTextColor);

            if (_audioSource != null && puzzleFailClip != null)
                _audioSource.PlayOneShot(puzzleFailClip);
        }
    }

    private void OnCompleted()
    {
        SetStatus(successMessage, successTextColor);
        SetKeypadInteractable(false); // lock the keypad after solving

        if (_audioSource != null && puzzleCompleteClip != null)
            _audioSource.PlayOneShot(puzzleCompleteClip, 0.6f); // a bit quieter than the clip's own level

        PuzzleCompleted?.Invoke();
        onPuzzleCompleted?.Invoke();
    }

    private void SetKeypadInteractable(bool value)
    {
        foreach (var b in digitButtons) if (b != null) b.interactable = value;
        if (enterButton != null) enterButton.interactable = value;
        if (clearButton != null) clearButton.interactable = value;
    }

    private void RefreshDisplay()
    {
        if (displayText == null) return;
        var sb = new StringBuilder(_logic.Entry);
        if (showPlaceholders)
            for (int i = sb.Length; i < _logic.MaxLength; i++) sb.Append('_');
        // Spaced out so it reads like a keypad readout.
        displayText.text = string.Join(" ", sb.ToString().ToCharArray());
    }

    private void ArrangeKeys()
    {
        const float sx = 130f, sy = 92f;
        foreach (Button b in digitButtons) NormalizeKey(b);
        NormalizeKey(clearButton);
        NormalizeKey(enterButton);
        for (int digit = 1; digit <= 9; digit++)
        {
            int index = digit - 1;
            SetKeyPosition(digitButtons[digit], (index % 3 - 1) * sx, (1 - index / 3) * sy);
            SetButtonLabel(digitButtons[digit], digit.ToString());
        }
        SetKeyPosition(clearButton, -sx, -2f * sy);
        SetKeyPosition(digitButtons[0], 0f, -2f * sy);
        SetKeyPosition(enterButton, sx, -2f * sy);
        SetButtonLabel(digitButtons[0], "0");
        SetButtonLabel(enterButton, "ENTER");
        Image clearImage = clearButton != null ? clearButton.GetComponent<Image>() : null;
        if (clearImage != null) clearImage.color = new Color(.66f,.2f,.16f);
        Image enterImage = enterButton != null ? enterButton.GetComponent<Image>() : null;
        if (enterImage != null) enterImage.color = new Color(.15f,.55f,.27f);
    }

    private static void NormalizeKey(Button button)
    {
        RectTransform rt = button != null ? button.transform as RectTransform : null;
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
        rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(110f, 78f);
    }

    private static void SetKeyPosition(Button button, float x, float y)
    {
        if (button != null) (button.transform as RectTransform).anchoredPosition = new Vector2(x, y);
    }

    private static void SetButtonLabel(Button button, string label)
    {
        TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (text != null) text.text = label;
    }

    private void CreateCloseButton()
    {
        // The puzzle scene is also loaded additively, so provide an explicit close
        // control just like the alarm puzzle. Escape remains supported as well.
        var closeObject = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
        closeObject.transform.SetParent(transform, false);
        var rect = (RectTransform)closeObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-14f, -14f);
        rect.sizeDelta = new Vector2(48f, 48f);

        var image = closeObject.GetComponent<Image>();
        image.color = new Color(.62f, .12f, .12f, 1f);
        var button = closeObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(CellDoorPuzzleLauncher.Close);

        var labelObject = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(closeObject.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        var label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "X";
        label.fontSize = 30f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    private void SetStatus(string message, Color color)
    {
        if (statusText == null) return;
        statusText.text = message;
        statusText.color = color;
    }

    // Keep the Inspector values consistent (digits only, length matches the code).
    private void OnValidate()
    {
        var digits = new StringBuilder();
        foreach (char c in correctCode ?? "") if (c >= '0' && c <= '9') digits.Append(c);
        if (digits.Length == 0) digits.Append("0000");
        correctCode = digits.ToString();
        codeLength = correctCode.Length;
    }
}