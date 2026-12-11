using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Walks a prisoner about: to a point, round to face a direction, down onto a seat and up again.
/// Each of these is a step that another script runs inside a coroutine and waits for
/// (yield return mover.WalkTo(...)). PrisonerRoutine and EscapingPrisoner both drive him this way.
///
/// He is moved by script in straight lines and does not steer round furniture, so the points he is
/// sent between need a clear line between them. He does stop and wait while the player or a guard
/// is standing right in front of him.
/// </summary>
[DisallowMultipleComponent]
public class PrisonerMover : MonoBehaviour
{
    [Tooltip("Degrees per second he turns.")]
    [SerializeField] private float turnSpeed = 220f;
    [Tooltip("Seconds he takes to sit down, and to stand up again.")]
    [SerializeField] private float sitSeconds = 1.2f;
    [Tooltip("He stops and waits when the player or a guard is this close in front of him (metres). Needs a CapsuleCollider on the prisoner.")]
    [SerializeField] private float personalSpace = 0.3f;

    /// <summary>True from the moment he starts to sit down until he has stood up again.</summary>
    public bool IsSeated { get; private set; }

    /// <summary>True while the player or a guard is in his way and he is waiting for them to move.</summary>
    public bool IsBlocked { get; private set; }

    private readonly RaycastHit[] _hits = new RaycastHit[12];
    private PrisonerAnimator _animator;
    private CapsuleCollider _capsule;

    private void Awake()
    {
        _animator = GetComponent<PrisonerAnimator>();
        _capsule = GetComponent<CapsuleCollider>();
    }

    /// <summary>Call after stopping a coroutine that was moving him, so nothing is left half-done.</summary>
    public void Halt() => IsBlocked = false;

    /// <summary>Puts him on a spot at once, facing along <paramref name="facing"/>.</summary>
    public void PlaceAt(Vector3 point, Vector3 facing)
    {
        facing.y = 0f;
        point.y = transform.position.y;
        transform.SetPositionAndRotation(point,
            facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing.normalized, Vector3.up) : transform.rotation);
    }

    /// <summary>Walks in a straight line to <paramref name="point"/> at <paramref name="speed"/> m/s, turning to face the way he goes.</summary>
    public IEnumerator WalkTo(Vector3 point, float speed) => Walk(point, speed, null);

    /// <summary>
    /// The same at a pace that may change on the way, for example from a walk to a run:
    /// <paramref name="pace"/> is asked for his speed, in m/s, every frame he moves.
    /// </summary>
    public IEnumerator WalkTo(Vector3 point, Func<float> pace) => Walk(point, 0f, pace);

    private IEnumerator Walk(Vector3 point, float speed, Func<float> pace)
    {
        point.y = transform.position.y;
        while (true)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            float remaining = to.magnitude;
            if (remaining < 0.02f) break;

            Vector3 direction = to / remaining;
            float off = Vector3.Angle(transform.forward, direction);
            TurnTowards(direction);
            if (off < 50f) // facing far off the way he wants to go, he turns on the spot first
            {
                if (pace != null) speed = Mathf.Max(0f, pace());
                float step = Mathf.Min(speed * Time.deltaTime, remaining);
                IsBlocked = SomeoneAhead(direction, step);
                if (!IsBlocked) transform.position += direction * step;
            }
            yield return null;
        }
        IsBlocked = false;
    }

    /// <summary>Turns on the spot until he faces along <paramref name="direction"/>.</summary>
    public IEnumerator Face(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 1e-6f) yield break;
        direction.Normalize();
        while (Vector3.Angle(transform.forward, direction) > 0.5f)
        {
            TurnTowards(direction);
            yield return null;
        }
    }

    /// <summary>
    /// Walks to a seat, turns his back to it and sits down. <paramref name="seat"/> marks the seat
    /// itself: its position is the middle of the seat at the height of its top, and its forward (blue
    /// arrow) is the way he faces once seated. <paramref name="lean"/> is his seated lean in degrees
    /// (positive forward). With <paramref name="atOnce"/> he is simply put there, already seated.
    /// </summary>
    public IEnumerator SitOn(Transform seat, float lean, float speed, bool atOnce = false)
    {
        Vector3 facing = seat.forward;
        facing.y = 0f;
        facing = facing.sqrMagnitude > 1e-6f ? facing.normalized : transform.forward;
        float height = Mathf.Max(0.05f, seat.position.y - transform.position.y);
        float reach = _animator != null ? _animator.SitReach(height) : 0.25f;
        Vector3 feet = seat.position + facing * reach;

        if (atOnce) PlaceAt(feet, facing);
        else
        {
            yield return WalkTo(feet, speed);
            yield return Face(facing);
        }

        IsSeated = true;
        if (_animator == null) yield break;
        _animator.SeatHeight = height;
        _animator.SeatLean = lean;
        if (atOnce) _animator.SitAmount = 1f;
        else yield return EaseSit(1f);
    }

    /// <summary>Stands up from wherever he is sitting. Does nothing if he is already on his feet.</summary>
    public IEnumerator StandUp()
    {
        if (_animator != null && _animator.SitAmount > 0f) yield return EaseSit(0f);
        IsSeated = false;
    }

    private IEnumerator EaseSit(float target)
    {
        float from = _animator.SitAmount;
        float seconds = Mathf.Max(0.05f, sitSeconds) * Mathf.Abs(target - from);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            _animator.SitAmount = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        _animator.SitAmount = target;
    }

    private void TurnTowards(Vector3 direction)
    {
        Quaternion look = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
    }

    /// <summary>Sweeps his own capsule along the next step and reports whether the player or a guard is in the way.</summary>
    private bool SomeoneAhead(Vector3 direction, float step)
    {
        if (_capsule == null) return false;

        float radius = _capsule.radius * 0.9f;
        float halfSpan = Mathf.Max(0f, _capsule.height * 0.5f - _capsule.radius);
        Vector3 centre = transform.TransformPoint(_capsule.center);
        int count = Physics.CapsuleCastNonAlloc(centre - Vector3.up * halfSpan, centre + Vector3.up * halfSpan, radius,
            direction, _hits, step + personalSpace, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider hit = _hits[i].collider;
            if (hit.transform.IsChildOf(transform)) continue; // himself
            if (hit is CharacterController || hit.GetComponentInParent<GuardController>() != null) return true;
        }
        return false;
    }
}
