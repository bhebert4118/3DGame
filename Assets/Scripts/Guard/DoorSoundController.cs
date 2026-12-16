
using System.Collections.Generic;
using UnityEngine;

public class DoorSoundController : MonoBehaviour
{
    [Header("Door Sounds")]
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;
    [SerializeField] private AudioClip prisonCellClip;

    [Header("Prison Cell")]
    [SerializeField] private GuardDoor prisonCellDoor;

    [Header("Audio Settings")]
    [SerializeField] private float volume = 0.5f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 15f;

    private Dictionary<GuardDoor, AudioSource> sources =
        new Dictionary<GuardDoor, AudioSource>();

    private void OnEnable()
    {
        GuardDoor.AnyDoorOpened += PlayOpenSound;
        GuardDoor.AnyDoorShut += PlayCloseSound;
    }

    private void OnDisable()
    {
        GuardDoor.AnyDoorOpened -= PlayOpenSound;
        GuardDoor.AnyDoorShut -= PlayCloseSound;
    }

    private void PlayOpenSound(GuardDoor door)
    {
        AudioClip clip = door == prisonCellDoor &&
                         prisonCellClip != null
            ? prisonCellClip
            : doorOpenClip;

        PlaySound(door, clip);
    }

    private void PlayCloseSound(GuardDoor door)
    {
        PlaySound(door, doorCloseClip);
    }

    private void PlaySound(GuardDoor door, AudioClip clip)
    {
        if (door == null || clip == null)
            return;

        // Give each door its own 3D audio source.
        if (!sources.TryGetValue(door, out AudioSource source)
            || source == null)
        {
            GameObject audioObject = new GameObject("DoorAudio");
            audioObject.transform.SetParent(door.transform, false);

            source = audioObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;

            sources[door] = source;
        }

        source.volume = volume;
        source.PlayOneShot(clip);
    }
}
