using UnityEngine;

/// <summary>
/// The guard-room trash can. Pressing E on it hands the player a piece of rubbish to throw
/// (see <see cref="PlayerThrow"/>). The player can carry one at a time and come back for more.
/// Sits on an invisible box placed over the bin prop, like the alarm computer's click target.
///
/// The box follows the bin: when the level starts it moves and sizes itself to cover the prop it
/// points at, so rearranging the room does not leave it behind. The prop itself is never changed.
/// </summary>
public class TrashCanInteractable : Interactable
{
    /// <summary>How much bigger than the prop the box is, so the player's look ray reaches it first.</summary>
    private const float Padding = 0.12f;

    [Tooltip("The bin prop this click target sits on. The target moves onto it when the level starts.")]
    [SerializeField] private Transform bin;

    protected override void Awake()
    {
        FitToBin();
        base.Awake();
    }

    /// <summary>Moves and sizes the click box to cover the bin prop. Returns false if there is no bin to fit.</summary>
    public bool FitToBin()
    {
        if (!TryMeasure(bin, out Bounds bounds)) return false;

        transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
        var box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Vector3 scale = transform.lossyScale;
            Vector3 size = bounds.size + Vector3.one * Padding;
            box.center = Vector3.zero;
            box.size = new Vector3(Divide(size.x, scale.x), Divide(size.y, scale.y), Divide(size.z, scale.z));
        }
        return true;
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

    private static float Divide(float value, float by) => Mathf.Abs(by) > 1e-5f ? value / Mathf.Abs(by) : value;

    protected override void OnInteract()
    {
        PlayerThrow thrower = FindFirstObjectByType<PlayerThrow>();
        if (thrower != null) thrower.PickUp();
        else Debug.LogWarning("[TrashCan] No PlayerThrow on the player, so there is nobody to hand the rubbish to.", this);
    }
}
