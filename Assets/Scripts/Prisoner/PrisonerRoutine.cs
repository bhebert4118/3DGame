using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a prisoner does with his time in his cell: he goes from one stop to the next, stays a
/// while at each, glances about, and moves on. A stop is an empty object marking the spot; it can
/// be somewhere to stand (he faces the way its blue arrow points) or a seat to sit on.
///
/// The idle prisoner does this for the whole level. The one who escapes does it until he is let
/// out; EscapingPrisoner switches this script off at that moment.
/// Switching the component off stops him where he is; switching it back on starts the round again.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PrisonerMover))]
public class PrisonerRoutine : MonoBehaviour
{
    [Serializable]
    public class Stop
    {
        [Tooltip("Where. For standing: a spot on the floor, and he faces the way its blue arrow points. For sitting: the middle of the seat at the height of its top, blue arrow pointing the way he faces once seated.")]
        public Transform spot;
        [Tooltip("He sits here instead of standing.")]
        public bool sit;
        [Tooltip("While seated, how far he leans, in degrees. Positive is forward, negative is back.")]
        public float seatedLean;
        [Tooltip("He stays between this many seconds (x) and this many (y).")]
        public Vector2 staySeconds = new Vector2(8f, 14f);
        [Tooltip("He has a stretch when he gets here.")]
        public bool stretch;
    }

    [Tooltip("The places he spends time at.")]
    [SerializeField] private List<Stop> stops = new List<Stop>();
    [Tooltip("Off: he visits the stops in order, round and round. On: he picks any other stop each time.")]
    [SerializeField] private bool randomOrder;
    [Tooltip("Which stop (counting from 0) he is already at when the level starts.")]
    [SerializeField] private int startAt;
    [Tooltip("Walking speed between stops, m/s.")]
    [SerializeField] private float strollSpeed = 0.85f;

    [Header("Glancing about while he stays")]
    [Tooltip("How far he turns his head to either side, in degrees.")]
    [SerializeField] private float glanceAngle = 45f;
    [Tooltip("He looks somewhere new every x to y seconds.")]
    [SerializeField] private Vector2 glanceEvery = new Vector2(2.5f, 6f);

    /// <summary>Which stop he is at or on his way to (counting from 0), or -1 before he starts.</summary>
    public int CurrentStop { get; private set; } = -1;

    /// <summary>True while he is staying at a stop, false while he is on his way to one.</summary>
    public bool IsStaying { get; private set; }

    private PrisonerMover _mover;
    private PrisonerAnimator _animator;
    private Coroutine _round;
    private bool _started;

    private void Awake()
    {
        _mover = GetComponent<PrisonerMover>();
        _animator = GetComponent<PrisonerAnimator>();
    }

    private void OnEnable() => _round = StartCoroutine(Round());

    private void OnDisable()
    {
        if (_round != null) StopCoroutine(_round);
        _round = null;
        IsStaying = false;
        if (_mover != null) _mover.Halt();
        if (_animator != null) _animator.Look(0f, 0f);
    }

    private IEnumerator Round()
    {
        if (stops.Count == 0) yield break;
        yield return null; // let every script finish starting up (the animator measures the model first)

        int index = Mathf.Clamp(startAt, 0, stops.Count - 1);
        while (true)
        {
            Stop stop = stops[index];
            CurrentStop = index;
            if (stop.spot != null)
            {
                bool atOnce = !_started; // the level opens with him already at his first stop
                _started = true;
                yield return GoTo(stop, atOnce);

                IsStaying = true;
                if (stop.stretch && _animator != null && !atOnce)
                {
                    _animator.Stretch();
                    yield return new WaitForSeconds(_animator.StretchSeconds);
                }
                yield return Stay(Mathf.Max(0.1f, UnityEngine.Random.Range(stop.staySeconds.x, stop.staySeconds.y)));
                IsStaying = false;

                yield return _mover.StandUp();
            }
            else yield return null; // an empty slot in the list: skip it without hanging the game

            index = Next(index);
        }
    }

    private IEnumerator GoTo(Stop stop, bool atOnce)
    {
        if (stop.sit)
        {
            yield return _mover.SitOn(stop.spot, stop.seatedLean, strollSpeed, atOnce);
        }
        else if (atOnce)
        {
            _mover.PlaceAt(stop.spot.position, stop.spot.forward);
        }
        else
        {
            yield return _mover.WalkTo(stop.spot.position, strollSpeed);
            yield return _mover.Face(stop.spot.forward);
        }
    }

    private IEnumerator Stay(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until)
        {
            if (_animator != null)
                _animator.Look(UnityEngine.Random.Range(-glanceAngle, glanceAngle), UnityEngine.Random.Range(-6f, 8f));
            float pause = UnityEngine.Random.Range(glanceEvery.x, glanceEvery.y);
            yield return new WaitForSeconds(Mathf.Clamp(pause, 0.2f, Mathf.Max(0.2f, until - Time.time)));
        }
        if (_animator != null) _animator.Look(0f, 0f);
    }

    private int Next(int index)
    {
        if (stops.Count < 2) return index;
        if (!randomOrder) return (index + 1) % stops.Count;
        int pick = UnityEngine.Random.Range(0, stops.Count - 1);
        return pick >= index ? pick + 1 : pick; // any stop but the one he is at
    }
}
