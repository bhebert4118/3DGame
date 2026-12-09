using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The prisoner the player is helping out. He passes the time in his cell (PrisonerRoutine) until
/// something calls <see cref="Release"/>. Then his cell door slides open, he walks out along
/// <see cref="route"/>, through the exit door, and is gone: <see cref="onEscaped"/> is raised.
///
/// From the moment he is let out until he is gone a guard who sees him catches him, which restarts
/// the level (GuardVision -> CaughtRestart). So he has to be let out while the guards are away.
///
/// Connecting the cell door puzzle: have it call Release() when it is solved, for example by adding
/// this object's EscapingPrisoner.Release to CellDoorPuzzleController.onPuzzleCompleted, or from code
/// with EscapingPrisoner.ReleaseAll().
/// Connecting the win screen: listen to onEscaped here, or to EscapingPrisoner.AnyEscaped from code.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PrisonerMover))]
public class EscapingPrisoner : MonoBehaviour
{
    [Header("His cell door")]
    [Tooltip("Opens when he is released. A GuardDoor that points at the cell door's sliding part.")]
    [SerializeField] private GuardDoor cellDoor;

    [Header("Way out")]
    [Tooltip("The points he walks through, in order. The first is just inside his cell door, where he waits for it to open; the last is where he is gone. Each needs a clear straight line to the next.")]
    [SerializeField] private List<Transform> route = new List<Transform>();
    [Tooltip("The door at the end of the way out. It opens as he gets near and shuts behind him.")]
    [SerializeField] private GuardDoor exitDoor;
    [Tooltip("How close (metres) he gets to the exit door before it opens.")]
    [SerializeField] private float exitDoorOpenDistance = 2.2f;
    [Tooltip("How fast he goes once he is out, m/s.")]
    [SerializeField] private float escapeSpeed = 1.9f;

    [Header("Events")]
    [Tooltip("Raised when he is let out and his cell door starts to open.")]
    public UnityEvent onReleased;
    [Tooltip("Raised when he has got away. This is the moment for the win screen.")]
    public UnityEvent onEscaped;

    /// <summary>The same two moments for code; the prisoner is passed along.</summary>
    public static event Action<EscapingPrisoner> AnyReleased;
    public static event Action<EscapingPrisoner> AnyEscaped;

    private static readonly List<EscapingPrisoner> _all = new List<EscapingPrisoner>();
    public static IReadOnlyList<EscapingPrisoner> All => _all;

    /// <summary>True once he has been let out.</summary>
    public bool IsReleased { get; private set; }

    /// <summary>True once he has got away.</summary>
    public bool HasEscaped { get; private set; }

    private PrisonerMover _mover;
    private PrisonerAnimator _animator;
    private PrisonerRoutine _routine;
    private GuardDetectable _detectable;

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
        if (exitDoor != null) exitDoor.SetHeldOpen(this, false);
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
        if (_detectable != null) _detectable.SetSuspicious(true);
        if (cellDoor != null) cellDoor.SetOpen(true);

        onReleased?.Invoke();
        AnyReleased?.Invoke(this);
        StartCoroutine(Escape());
    }

    private void Update()
    {
        if (!IsReleased || HasEscaped || exitDoor == null) return;
        Vector3 toDoor = exitDoor.transform.position - transform.position;
        toDoor.y = 0f;
        exitDoor.SetHeldOpen(this, toDoor.magnitude <= exitDoorOpenDistance);
    }

    private IEnumerator Escape()
    {
        yield return _mover.StandUp();

        for (int i = 0; i < route.Count; i++)
        {
            if (route[i] == null) continue;
            yield return _mover.WalkTo(route[i].position, escapeSpeed);

            if (i == 0)
            {
                // Just inside his door: face the way out and wait for the door to slide clear.
                if (route.Count > 1 && route[1] != null) yield return _mover.Face(route[1].position - transform.position);
                while (cellDoor != null && cellDoor.OpenAmount < 0.9f) yield return null;
            }
        }

        HasEscaped = true;
        if (_detectable != null) _detectable.SetSuspicious(false);
        if (exitDoor != null) exitDoor.SetHeldOpen(this, false);
        onEscaped?.Invoke();
        AnyEscaped?.Invoke(this);
        gameObject.SetActive(false); // out of sight behind the exit door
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
