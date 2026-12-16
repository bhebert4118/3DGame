
using UnityEngine;

public class NPCFootstepAudio : MonoBehaviour
{
    [Header("Footstep Audio")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioClip[] footstepClips;

    [Header("Pitch Settings")]
    [SerializeField] private float minimumPitch = 0.95f;
    [SerializeField] private float maximumPitch = 1.05f;

    private int lastClipIndex = -1;

    public void PlayFootstep()
    {
        if (Time.timeScale == 0f ||
            footstepSource == null ||
            footstepClips == null ||
            footstepClips.Length == 0)
            return;

        int clipIndex;

        // Avoid repeating the same footstep sound.
        do
        {
            clipIndex = Random.Range(0, footstepClips.Length);
        }
        while (footstepClips.Length > 1 &&
               clipIndex == lastClipIndex);

        lastClipIndex = clipIndex;

        if (footstepClips[clipIndex] == null)
            return;

        footstepSource.pitch =
            Random.Range(minimumPitch, maximumPitch);

        // One step per call. A footstep file can hold more than one step, and seconds of silence after it.
        footstepSource.PlayOneShot(SoundCuts.OnePiece(footstepClips[clipIndex]));
    }
}
