using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Put this on the guard-room alarm switch in the 3D scene. Call <see cref="Interact"/>
/// from whatever interaction system you use (button press, trigger, UnityEvent...).
/// The first press opens the alarm puzzle and raises <see cref="onSolved"/> when the player solves it.
/// The wires only need cutting once: after that, every press raises <see cref="onSolved"/> straight away.
/// </summary>
public class AlarmComputerInteractable : Interactable
{
    [Tooltip("Hook up the alarm / guard reaction here (or subscribe in code). Raised when the puzzle is solved, and on every press after that.")]
    public UnityEvent onSolved;

    /// <summary>True once the wire puzzle has been solved. It starts false again when the level reloads.</summary>
    public bool WiresCut { get; private set; }

    protected override void OnInteract()
    {
        // With the wires already cut there is nothing left to solve: a press re-sounds the alarm.
        if (WiresCut)
        {
            onSolved?.Invoke();
            return;
        }

        AlarmPuzzleLauncher.Open(onSolved: () =>
        {
            // The switch can have more than one part to press (each with this script): cutting the
            // wires at one counts for all of them.
            foreach (AlarmComputerInteractable part in FindObjectsByType<AlarmComputerInteractable>(FindObjectsInactive.Include))
                part.WiresCut = true;
            onSolved?.Invoke();
        });
    }
}
