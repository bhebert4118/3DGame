using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The prisoner the player is helping out. He passes the time in his cell (PrisonerRoutine) until
/// something calls <see cref="Release"/>. Then his cell door slides open and he walks out along
/// <see cref="route"/>, through the doors on the way (<see cref="exitDoors"/>). Between the first
/// and the last of those doors, the escape hallway, he runs (<see cref="hallwayRunSpeed"/>).
///
/// The player leaves with him (<see cref="escapesWithPlayer"/>): from the moment he is let out those
/// doors open for the player as well, he waits beyond the last one, and the escape is over
/// (<see cref="onEscaped"/>) when the player is out there too. With that switched off he goes alone
/// and is gone once the last door has shut behind him.
///
/// From the moment he is let out until the escape is over a guard who sees him catches him, which restarts
/// the level (GuardVision -> CaughtRestart). That includes a guard on his way to the distraction
/// room or back (<see cref="caughtByGuardsOnTheMove"/>); only guards inside it see nothing. So he
/// has to be let out while the guards are in there.
///
/// Connecting the cell door puzzle: have it call Release() when it is solved, for example by adding
/// this object's EscapingPrisoner.Release to CellDoorPuzzleController.onPuzzleCompleted, or from code
/// with EscapingPrisoner.ReleaseAll().
/// Connecting the ending: listen to onEscaped here, or to EscapingPrisoner.AnyEscaped from code.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PrisonerMover))]
public class EscapingPrisoner : MonoBehaviour
{
    [Header("His cell door")]
    [Tooltip("Opens when he is released. A GuardDoor that points at the cell door's sliding part.")]
    [SerializeField] private GuardDoor cellDoor;

    [Header("Way out")]
    [Tooltip("The points he walks through, in order. The first is just inside his cell door, where he waits for it to open; the last is where he ends up, beyond the last door. Each needs a clear straight line to the next.")]
    [SerializeField] private List<Transform> route = new List<Transform>();
    [Tooltip("The doors on his way out, in the order he goes through them. Each one opens as he gets near and shuts behind him.")]
    [SerializeField] private List<GuardDoor> exitDoors = new List<GuardDoor>();
    [Tooltip("How close (metres) he gets to one of those doors before it opens.")]
    [SerializeField] private float exitDoorOpenDistance = 2.2f;
    [Tooltip("How fast he walks once he is out, m/s.")]
    [SerializeField] private float escapeSpeed = 1.9f;
    [Tooltip("How fast he runs down the hallway between the first and the last door on the way out, m/s. At or below the walking speed above he walks all the way.")]
    [SerializeField] private float hallwayRunSpeed = 3.4f;

    [Header("The player")]
    [Tooltip("On: once he is let out the doors on the way out open for the player too, he waits beyond the last one, and the escape is only over (On Escaped) when the player is out there with him. Off: he goes alone, the doors stay shut to the player, and he is gone once the last door has shut behind him.")]
    [SerializeField] private bool escapesWithPlayer = true;
    [Tooltip("The player. Left empty, the object with the CharacterController is used.")]
    [SerializeField] private Transform player;
    [Tooltip("How close (metres) the player gets to one of the doors on the way out before it opens for him.")]
    [SerializeField] private float playerDoorOpenDistance = 3f;
    [Tooltip("How far (metres) beyond the last door the player has to be to count as out.")]
    [SerializeField] private float playerOutDistance = 1.5f;

    [Header("Guards")]
    [Tooltip("On: a guard who is on his way to the distraction room or back catches him as well. Off: only guards at their posts or on patrol do.")]
    [SerializeField] private bool caughtByGuardsOnTheMove = true;

    [Header("Events")]
    [Tooltip("Raised when he is let out and his cell door starts to open.")]
    public UnityEvent onReleased;
    [Tooltip("Raised when the escape is over: he is out, and so is the player if Escapes With Player is on. This is the moment for the ending.")]
    public UnityEvent onEscaped;

    /// <summary>The same two moments for code; the prisoner is passed along.</summary>
    public static event Action<EscapingPrisoner> AnyReleased;
    public static event Action<EscapingPrisoner> AnyEscaped;

    private static readonly List<EscapingPrisoner> _all = new List<EscapingPrisoner>();
    public static IReadOnlyList<EscapingPrisoner> All => _all;

    /// <summary>True once he has been let out.</summary>
    public bool IsReleased { get; private set; }

    /// <summary>True once the escape is over: he is out, and so is the player if he leaves with the player.</summary>
    public bool HasEscaped { get; private set; }

    /// <summary>True if the escape only counts once the player is out with him.</summary>
    public bool EscapesWithPlayer => escapesWithPlayer;

    /// <summary>True while he is in the hallway between the first and the last door on the way out, where he runs.</summary>
    public bool IsInHallway => IsReleased && !HasEscaped && InHallway(transform.position);

    private PrisonerMover _mover;
    private PrisonerAnimator _animator;
    private PrisonerRoutine _routine;
    private GuardDetectable _detectable;
    private bool _routeDone;

    // The player, if this prisoner leaves with him; and where "out" begins: the last door and the way he goes on from it.
    private Transform _player;
    private bool _hasLastDoor;
    private Vector3 _lastDoorAt, _outward;

    // The hallway he runs down: from the first door on the way out to the last one. And his speed right now.
    private bool _hasHallway;
    private Vector3 _hallFrom, _hallAlong;
    private float _hallLength;
    private float _pace;

    // The longest he waits at the end of the way out for the doors to shut behind him, when he goes alone.
    private const float DoorWaitSeconds = 4f;
    // How far beyond the last door he has to be himself before the escape can end.
    private const float OwnOutDistance = 1f;
    // "Beyond the last door" reaches this far to either side of the doorway and this far on from it.
    private const float OutHalfWidth = 3f, OutDepth = 15f;
    // Without a door on the way out the player is out when he is this close to the end of the route.
    private const float NoDoorJoinDistance = 3f;
    // He breaks into a run this far (metres) through the first door, and picks up and loses speed this fast (m/s per second).
    private const float RunStartsBeyondDoor = 0.4f, PaceChange = 5f;

    // If "Enter Play Mode without domain reload" is on, statics survive between play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AnyReleased = null;
        AnyEscaped = null;
        _all.Clear();
    }

    private void Awake()
    {
        _mover = GetComponent<PrisonerMover>();
        _animator = GetComponent<PrisonerAnimator>();
        _routine = GetComponent<PrisonerRoutine>();
        _detectable = GetComponent<GuardDetectable>();
    }

    private void OnEnable()
    {
        if (!_all.Contains(this)) _all.Add(this);
    }

    private void OnDisable()
    {
        _all.Remove(this);
        ReleaseExitDoors();
    }

    /// <summary>Lets every prisoner who can escape out of his cell. For code that has no reference to him.</summary>
    public static void ReleaseAll()
    {
        for (int i = _all.Count - 1; i >= 0; i--) _all[i].Release();
    }

    /// <summary>
    /// Opens his cell door and sends him on his way out. UnityEvent-friendly; calling it again does nothing.
    /// </summary>
    [ContextMenu("Release (play mode)")]
    public void Release()
    {
        if (IsReleased || !isActiveAndEnabled) return;
        IsReleased = true;

        if (_routine != null) _routine.enabled = false; // stops him wherever he is
        if (_detectable != null)
        {
            _detectable.SetSuspicious(true);
            _detectable.SetSeenByGuardsOnTheMove(caughtByGuardsOnTheMove);
        }
        if (cellDoor != null) cellDoor.SetOpen(true);
        FindLastDoor();
        FindHallway();
        _pace = escapeSpeed;
        _player = escapesWithPlayer ? FindPlayer() : null;

        onReleased?.Invoke();
        AnyReleased?.Invoke(this);
        StartCoroutine(Escape());
    }

    private void Update()
    {
        if (!IsReleased || HasEscaped) return;

        // Each door on the way out opens for him as he comes up to it and, if the player leaves with him, for the player.
        for (int i = 0; i < exitDoors.Count; i++)
        {
            GuardDoor door = exitDoors[i];
            if (door == null) continue;
            bool open = !_routeDone && IsWithin(transform.position, door, DoorReach());
            if (!open && _player != null) open = IsWithin(_player.position, door, playerDoorOpenDistance);
            door.SetHeldOpen(this, open);
        }

        // Out together. He need not have reached his last point: the player may be standing on it.
        // Nothing ends while the game is stopped (the caught screen).
        if (_player != null && Time.timeScale > 0f && HeIsOut() && PlayerIsOut()) Finish(false);
    }

    /// <summary>How close he gets to a door before it opens. Further when he runs, so the door has the same time to swing clear.</summary>
    private float DoorReach() => exitDoorOpenDistance * Mathf.Max(1f, _pace / Mathf.Max(0.1f, escapeSpeed));

    private static bool IsWithin(Vector3 position, GuardDoor door, float distance)
    {
        Vector3 toDoor = door.transform.position - position;
        toDoor.y = 0f;
        return toDoor.magnitude <= distance;
    }

    private Transform FindPlayer()
    {
        if (player != null) return player;
        CharacterController body = FindFirstObjectByType<CharacterController>();
        if (body == null) Debug.LogWarning("[EscapingPrisoner] No player found (nothing has a CharacterController), so '" + name + "' leaves on his own.", this);
        return body != null ? body.transform : null;
    }

    private void FindLastDoor()
    {
        _hasLastDoor = false;
        Transform end = null;
        for (int i = route.Count - 1; i >= 0 && end == null; i--) end = route[i];
        GuardDoor last = null;
        for (int i = exitDoors.Count - 1; i >= 0 && last == null; i--) last = exitDoors[i];
        if (end == null || last == null) return;

        Vector3 onward = end.position - last.transform.position;
        onward.y = 0f;
        if (onward.magnitude < 0.1f) return;
        _lastDoorAt = last.transform.position;
        _outward = onward.normalized;
        _hasLastDoor = true;
    }

    /// <summary>The hallway is the stretch from the first door on the way out to the last one. With fewer than two doors there is none.</summary>
    private void FindHallway()
    {
        _hasHallway = false;
        GuardDoor first = null, last = null;
        for (int i = 0; i < exitDoors.Count && first == null; i++) first = exitDoors[i];
        for (int i = exitDoors.Count - 1; i >= 0 && last == null; i--) last = exitDoors[i];
        if (first == null || last == null || first == last) return;

        Vector3 along = last.transform.position - first.transform.position;
        along.y = 0f;
        if (along.magnitude < RunStartsBeyondDoor + 1f) return;
        _hallFrom = first.transform.position;
        _hallLength = along.magnitude;
        _hallAlong = along / _hallLength;
        _hasHallway = true;
    }

    private bool InHallway(Vector3 position)
    {
        if (!_hasHallway) return false;
        Vector3 offset = position - _hallFrom;
        offset.y = 0f;
        float along = Vector3.Dot(offset, _hallAlong);
        return along >= RunStartsBeyondDoor && along <= _hallLength;
    }

    /// <summary>His speed for this frame: a walk, and a run down the hallway, easing from one to the other.</summary>
    private float Pace()
    {
        float wanted = InHallway(transform.position) ? Mathf.Max(escapeSpeed, hallwayRunSpeed) : escapeSpeed;
        if (_mover.IsBlocked) _pace = Mathf.Min(_pace, escapeSpeed); // someone was in his way: he sets off again at a walk
        _pace = Mathf.MoveTowards(_pace, wanted, PaceChange * Time.deltaTime);
        return _pace;
    }

    /// <summary>How far a position is beyond the last door, along the way he goes on from it. Negative: not through it, or off to one side.</summary>
    private float BeyondLastDoor(Vector3 position)
    {
        Vector3 offset = position - _lastDoorAt;
        offset.y = 0f;
        float along = Vector3.Dot(offset, _outward);
        float aside = (offset - _outward * along).magnitude;
        return aside <= OutHalfWidth && along <= OutDepth ? along : -1f;
    }

    private bool HeIsOut() => _routeDone || (_hasLastDoor && BeyondLastDoor(transform.position) >= OwnOutDistance);

    private bool PlayerIsOut()
    {
        if (_hasLastDoor) return BeyondLastDoor(_player.position) >= playerOutDistance;
        Transform end = route.Count > 0 ? route[route.Count - 1] : null;
        if (end == null) return true;
        Vector3 toEnd = end.position - _player.position;
        toEnd.y = 0f;
        return toEnd.magnitude <= NoDoorJoinDistance;
    }

    private IEnumerator Escape()
    {
        yield return _mover.StandUp();

        for (int i = 0; i < route.Count; i++)
        {
            if (route[i] == null) continue;
            yield return _mover.WalkTo(route[i].position, Pace);

            if (i == 0)
            {
                // Just inside his door: face the way out and wait for the door to slide clear.
                if (route.Count > 1 && route[1] != null) yield return _mover.Face(route[1].position - transform.position);
                while (cellDoor != null && cellDoor.OpenAmount < 0.9f) yield return null;
            }
        }

        _routeDone = true;

        if (_player != null)
        {
            // Leaving with the player: he turns round and waits. Update ends the escape when the player is out too.
            if (!HasEscaped && _hasLastDoor) yield return _mover.Face(-_outward);
            yield break;
        }

        // On his own: he is gone once the doors have shut behind him, so nobody watches him vanish.
        ReleaseExitDoors();
        for (float waited = 0f; AnyExitDoorOpen() && waited < DoorWaitSeconds; waited += Time.deltaTime) yield return null;
        Finish(true);
    }

    private void Finish(bool vanish)
    {
        if (HasEscaped) return;
        HasEscaped = true;
        ReleaseExitDoors();
        if (_detectable != null) _detectable.SetSuspicious(false);
        onEscaped?.Invoke();
        AnyEscaped?.Invoke(this);
        if (vanish) gameObject.SetActive(false); // out of sight behind the last door
    }

    private void ReleaseExitDoors()
    {
        for (int i = 0; i < exitDoors.Count; i++)
            if (exitDoors[i] != null) exitDoors[i].SetHeldOpen(this, false);
    }

    private bool AnyExitDoorOpen()
    {
        for (int i = 0; i < exitDoors.Count; i++)
            if (exitDoors[i] != null && exitDoors[i].OpenAmount > 0f) return true;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.55f, 0.1f);
        Vector3 lift = Vector3.up * 0.1f;
        Vector3 from = transform.position + lift;
        foreach (Transform point in route)
        {
            if (point == null) continue;
            Gizmos.DrawLine(from, point.position + lift);
            Gizmos.DrawWireSphere(point.position + lift, 0.12f);
            from = point.position + lift;
        }
    }
}
