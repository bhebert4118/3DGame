using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Put this on the guard-room alarm switch in the 3D scene. Call <see cref="Interact"/>
/// from whatever interaction system you use (button press, trigger, UnityEvent...).
/// Opens the alarm puzzle and raises <see cref="onSolved"/> each time the player solves it.
/// </summary>
public class AlarmComputerInteractable : Interactable
{
    [Tooltip("Hook up the alarm / guard reaction here (or subscribe in code). Raised on every solve.")]
    public UnityEvent onSolved;

    protected override void OnInteract()
    {
        // The puzzle can be done again after it is solved, so the alarm can be re-sounded.
        AlarmPuzzleLauncher.Open(onSolved: () => onSolved?.Invoke());
    }
}
