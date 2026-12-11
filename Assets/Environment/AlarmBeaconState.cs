using HeyHeyThere.LowPolyPrison;
using UnityEngine;

/// <summary>
/// Controls the prison alarm beacons while the Guard Room guard is away.
/// They turn on after he leaves the Guard Room and turn off after he exits
/// the distraction room on his way back.
/// </summary>
[DisallowMultipleComponent]
public class AlarmBeaconState : MonoBehaviour
{
    [SerializeField] private GuardController guard;
    [SerializeField] private Transform guardRoomExit;
    [SerializeField] private Transform distractionRoomExit;
    [SerializeField, Min(0.05f)] private float triggerDistance = 0.2f;
    [SerializeField] private Machine[] beacons = new Machine[0];
    [SerializeField] private GameObject[] glows = new GameObject[0];

    private bool waitingForGuardRoomExit;
    private bool waitingForDistractionRoomExit;
    private bool active;

    private void Awake()
    {
        if (guard == null) guard = GetComponent<GuardController>();
        SetVisual(false);
    }

    private void OnEnable()
    {
        if (guard == null) guard = GetComponent<GuardController>();
        if (guard != null) guard.StateChanged += OnGuardStateChanged;
    }

    private void OnDisable()
    {
        if (guard != null) guard.StateChanged -= OnGuardStateChanged;
    }

    private void Update()
    {
        if (guard == null) return;

        if (waitingForGuardRoomExit && guard.State == GuardState.Distracted && Reached(guardRoomExit))
        {
            waitingForGuardRoomExit = false;
            SetVisual(true);
        }

        if (waitingForDistractionRoomExit && guard.State == GuardState.Returning && Reached(distractionRoomExit))
        {
            waitingForDistractionRoomExit = false;
            SetVisual(false);
        }
    }

    private void OnGuardStateChanged(GuardState previous, GuardState current)
    {
        if (current == GuardState.Distracted)
        {
            waitingForDistractionRoomExit = false;

            // A repeat alarm while he is already returning should become visible immediately;
            // otherwise wait until he physically reaches the Guard Room exit marker.
            if (previous == GuardState.Returning)
            {
                waitingForGuardRoomExit = false;
                SetVisual(true);
            }
            else
            {
                waitingForGuardRoomExit = true;
            }
        }

        if (previous == GuardState.Investigating && current == GuardState.Returning)
        {
            waitingForGuardRoomExit = false;
            waitingForDistractionRoomExit = true;
        }

        // Reset/restart safety. Normal return-path shutdown happens earlier at the distraction doorway.
        if (current == GuardState.Patrolling || current == GuardState.Idle)
        {
            waitingForGuardRoomExit = false;
            waitingForDistractionRoomExit = false;
            SetVisual(false);
        }
    }

    private bool Reached(Transform marker)
    {
        if (marker == null) return true;
        Vector3 delta = guard.transform.position - marker.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= triggerDistance * triggerDistance;
    }

    private void SetVisual(bool value)
    {
        active = value;

        for (int i = 0; i < beacons.Length; i++)
            if (beacons[i] != null) beacons[i].SetOn(value);

        for (int i = 0; i < glows.Length; i++)
            if (glows[i] != null) glows[i].SetActive(value);
    }
}
