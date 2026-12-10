using UnityEngine;
using TMPro;

/// <summary>
/// World interaction target for the cell keypad. Press E to open the mouse-operated keypad.
///
/// Sits on an invisible box over the button, like the other click targets.
/// </summary>
public class CellReleaseSwitch : Interactable
{
    [Tooltip("The prisoner this lets out.")]
    [SerializeField] private EscapingPrisoner prisoner;
    [Tooltip("The casing on the wall.")]
    [SerializeField] private Renderer casing;
    [Tooltip("The button on it. Red until pressed, green afterwards.")]
    [SerializeField] private Renderer button;
    [Tooltip("Low-poly prison keypad model shown on the wall.")]
    [SerializeField] private Transform keypadPrefab;

    private static readonly Color OpenColour = new Color(0.15f, 0.8f, 0.25f);

    private MaterialPropertyBlock _tint;

    private void Start()
    {
        if (casing != null) casing.enabled = false;
        if (button != null) button.enabled = false;
        if (keypadPrefab != null)
        {
            Transform keypad = Instantiate(keypadPrefab, transform, false);
            keypad.gameObject.name = "Cell Door Keypad Model";
            // This imported mesh is only 20 cm tall at scale 1, and its pivot is
            // 1.3 m below its visible center. Scale it to the wall-mounted size,
            // then compensate for that pivot so the face stays centered on Click.
            // The authored +Z face contains the buttons and is the side visible
            // from the cell approach. Keep the prefab's authored rotation and
            // place its back against the wall. Negative scale mirrors the labels.
            keypad.transform.localPosition = new Vector3(0f, -3.9f, -.192f);
            keypad.transform.localRotation = Quaternion.identity;
            keypad.transform.localScale = Vector3.one * 3f;
        }
        else
        {
            CreateKeypadVisual();
        }
        CellAccessCode.EnsureClue();
    }

    protected override void OnInteract()
    {
        if (prisoner != null && prisoner.IsReleased) return;
        CellDoorPuzzleLauncher.Open(() =>
        {
            if (prisoner != null) prisoner.Release();
        });
    }

    /// <summary>Colours one part without making a new material for it.</summary>
    private void Tint(Renderer part, Color colour)
    {
        if (part == null) return;
        if (_tint == null) _tint = new MaterialPropertyBlock();
        part.GetPropertyBlock(_tint);
        _tint.SetColor("_BaseColor", colour); // URP Lit
        _tint.SetColor("_Color", colour);     // built-in shaders
        part.SetPropertyBlock(_tint);
    }

    private void CreateKeypadVisual()
    {
        // Use an unlit shader so the small keys remain readable in the dim cell block.
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (shader == null) { Debug.LogWarning("No supported shader found for the cell keypad visual.", this); return; }
        Material body = new Material(shader); body.color = new Color(.12f, .15f, .17f);
        Material key = new Material(shader); key.color = new Color(.78f, .79f, .73f);
        Material clearKey = new Material(shader); clearKey.color = new Color(.68f, .18f, .15f);
        Material enterKey = new Material(shader); enterKey.color = new Color(.13f, .52f, .24f);
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "Cell Keypad Panel"; panel.transform.SetParent(transform, false);
        panel.transform.localPosition = new Vector3(0f, 0f, .025f); panel.transform.localScale = new Vector3(.46f, .6f, .06f);
        panel.GetComponent<Renderer>().material = body;
        Object.Destroy(panel.GetComponent<Collider>());
        string[] labels = { "1","2","3","4","5","6","7","8","9","CLEAR","0","ENTER" };
        for (int i = 0; i < labels.Length; i++)
        {
            int row = i / 3, col = i % 3;
            var button = GameObject.CreatePrimitive(PrimitiveType.Cube);
            button.name = "Key " + labels[i]; button.transform.SetParent(transform, false);
            button.transform.localPosition = new Vector3((col - 1) * .13f, .21f - row * .135f, .072f);
            button.transform.localScale = new Vector3(.1f, .095f, .025f);
            button.GetComponent<Renderer>().material = i == 9 ? clearKey : i == 11 ? enterKey : key;
            Object.Destroy(button.GetComponent<Collider>());
            var textObject = new GameObject("Label " + labels[i], typeof(TextMeshPro));
            // Keep labels out of the scaled button hierarchy. Parenting them to a thin
            // primitive shrinks both their size and their offset, hiding them inside it.
            textObject.transform.SetParent(transform, false);
            textObject.transform.localPosition = new Vector3((col - 1) * .13f, .21f - row * .135f, .087f);
            textObject.transform.localScale = Vector3.one * .055f;
            var text = textObject.GetComponent<TextMeshPro>();
            text.text = labels[i]; text.fontSize = i == 9 || i == 11 ? 5 : 12; text.alignment = TextAlignmentOptions.Center;
            text.color = i == 9 || i == 11 ? Color.white : new Color(.1f,.1f,.1f);
            text.rectTransform.sizeDelta = new Vector2(3.5f, 1.4f);
        }
    }
}
