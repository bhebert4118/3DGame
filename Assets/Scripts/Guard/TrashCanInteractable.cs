using UnityEngine;

/// <summary>
/// The guard-room trash can. Pressing E on it hands the player a piece of rubbish to throw
/// (see <see cref="PlayerThrow"/>). The player can carry one at a time and come back for more.
/// Sits on the bin itself, like the alarm switch's click target.
///
/// The click target stays with the bin, so rearranging the room does not leave it behind.
/// The bin itself is never moved or resized.
/// </summary>
public class TrashCanInteractable : Interactable
{
    [Tooltip("The bin prop this interaction belongs to. Normally this is the same transform.")]
    [SerializeField] private Transform bin;

    protected override void Awake()
    {
        if (bin == null) bin = transform;
        base.Awake();
    }

    /// <summary>Refreshes the bin's click target. Returns false if it has no collider.</summary>
    public bool FitToBin()
    {
        if (bin == null) bin = transform;
        RefreshVisuals();
        return GetComponentsInChildren<Collider>(true).Length > 0;
    }

    /// <summary>The space the visible parts of <paramref name="prop"/> take up. False if it has none.</summary>
    public static bool TryMeasure(Transform prop, out Bounds bounds)
    {
        bounds = default;
        if (prop == null) return false;
        bool found = false;
        foreach (Renderer part in prop.GetComponentsInChildren<Renderer>(false))
        {
            if (!found) { bounds = part.bounds; found = true; }
            else bounds.Encapsulate(part.bounds);
        }
        return found;
    }

    protected override void OnInteract()
    {
        PlayerThrow thrower = FindFirstObjectByType<PlayerThrow>();
        if (thrower != null) thrower.PickUp();
        else Debug.LogWarning("[TrashCan] No PlayerThrow on the player, so there is nobody to hand the rubbish to.", this);
    }
}
