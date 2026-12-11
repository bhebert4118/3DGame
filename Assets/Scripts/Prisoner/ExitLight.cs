using UnityEngine;

/// <summary>
/// The bright way out beyond the last door. White panels hide the room behind the door, so that the
/// door opens onto plain light, and a light floods into the hallway as it opens. This component
/// fades that light with the door, so nothing shines through while the door is shut.
///
/// Built by Tools > Prisoner > Build Prisoners In Open Scene: the "ExitLight" object under Prisoners.
/// </summary>
[DisallowMultipleComponent]
public class ExitLight : MonoBehaviour
{
    [Tooltip("The door the light comes through. Left empty, the light is always on.")]
    [SerializeField] private GuardDoor door;
    [Tooltip("The light that floods into the hallway.")]
    [SerializeField] private Light spill;
    [Tooltip("How bright that light is with the door fully open.")]
    [SerializeField] private float brightness = 8f;

    /// <summary>How much of the light is coming through: 0 with the door shut, 1 with it fully open.</summary>
    public float Amount => door != null ? door.OpenAmount : 1f;

    private void OnEnable() => Apply();

    private void LateUpdate() => Apply();

    private void Apply()
    {
        if (spill == null) return;
        float amount = Amount;
        spill.intensity = brightness * amount;
        spill.enabled = amount > 0f;
    }
}
