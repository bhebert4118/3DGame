using UnityEngine;

/// <summary>
/// STAND-IN for the cell door puzzle. A button on the wall by the target cell: pressing E on it
/// lets the prisoner out (EscapingPrisoner.Release), so the escape can be played before the keypad
/// puzzle is connected. Once the puzzle calls Release() itself, delete the CellSwitch_StandIn
/// object from the level and this script can go too.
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

    private static readonly Color CasingColour = new Color(0.16f, 0.18f, 0.2f);
    private static readonly Color LockedColour = new Color(0.85f, 0.12f, 0.1f);
    private static readonly Color OpenColour = new Color(0.15f, 0.8f, 0.25f);

    private MaterialPropertyBlock _tint;

    private void Start()
    {
        Tint(casing, CasingColour);
        Tint(button, prisoner != null && prisoner.IsReleased ? OpenColour : LockedColour);
    }

    protected override void OnInteract()
    {
        if (prisoner == null) return;
        prisoner.Release();
        Tint(button, OpenColour);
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
}
