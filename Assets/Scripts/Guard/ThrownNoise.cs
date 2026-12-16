using System;
using UnityEngine;

/// <summary>
/// On a thrown object: the first thing it hits makes a noise there, which sends nearby guards over
/// to look (GuardController.MakeNoise). The guards are given the object itself, so they end up
/// looking at where it comes to rest and not at where it first hit. Every real hit after that is
/// reported too, for the bounce sound. Then it is just litter, and tidies itself away later.
/// </summary>
public class ThrownNoise : MonoBehaviour
{
    [Tooltip("Guards within this many metres of the impact hear it.")]
    public float radius = 12f;
    [Tooltip("Seconds after landing before the object is removed.")]
    public float lifetime = 30f;
    [Tooltip("After the first landing, a hit softer than this (m/s, measured straight into the surface) is not a bounce: rolling along the floor makes none.")]
    public float softestBounce = 0.7f;

    /// <summary>Raised when any thrown object first lands, with the point it hit.</summary>
    public static event Action<Vector3> AnyLanded;

    /// <summary>
    /// Raised every time any thrown object really hits something, the first landing included: the
    /// point it hit, and how hard in m/s (for the bounce sound).
    /// </summary>
    public static event Action<Vector3, float> AnyBounced;

    private const float ShortestGap = 0.06f; // seconds between two bounces of the same object

    private bool _landed;
    private float _lastBounce = float.NegativeInfinity;

    // If "Enter Play Mode without domain reload" is on, statics survive between play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AnyLanded = null;
        AnyBounced = null;
    }

    private void OnCollisionEnter(Collision collision)
    {
        bool touching = collision.contactCount > 0;
        Vector3 point = touching ? collision.GetContact(0).point : transform.position;
        // How hard it hit, measured straight into the surface. Sliding or rolling onto the next piece
        // of floor also starts a new contact, but with almost no speed into it, so it is not a bounce.
        float speed = touching
            ? Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal))
            : collision.relativeVelocity.magnitude;

        if (!_landed)
        {
            _landed = true;
            AnyLanded?.Invoke(point);
            GuardController.MakeNoise(point, radius, transform);
            Destroy(gameObject, lifetime);
        }
        else if (speed < softestBounce || Time.time - _lastBounce < ShortestGap)
        {
            return;
        }

        _lastBounce = Time.time;
        AnyBounced?.Invoke(point, speed);
    }
}
