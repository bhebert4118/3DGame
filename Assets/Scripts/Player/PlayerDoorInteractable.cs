using UnityEngine;

[DisallowMultipleComponent]
public class PlayerDoorInteractable : Interactable
{
    [SerializeField] private GuardDoor guardDoor;

    protected override void OnInteract()
    {
        if (guardDoor == null)
        {
            Debug.LogError("PlayerDoorInteractable has no GuardDoor assigned.", this);
            return;
        }

        // Press E once to open, and again to close.
        guardDoor.SetHeldOpen(this, !guardDoor.IsOpen);
    }
}
