
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerFootstepAudio : MonoBehaviour
{
    [Header("Footstep Audio")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioClip[] footstepClips;

    [Header("Settings")]
    [SerializeField] private float stepDistance = 1.6f;
    [SerializeField] private float minimumSpeed = 0.15f;
    [SerializeField] private float minimumPitch = 0.95f;
    [SerializeField] private float maximumPitch = 1.05f;

    private CharacterController characterController;
    private FirstPersonPlayerController playerController;

    private float distanceWalked;
    private int lastClipIndex = -1;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        playerController = GetComponent<FirstPersonPlayerController>();
    }

    private void LateUpdate()
    {
        // Stop footsteps when gameplay or player input is disabled.
        if (Time.timeScale == 0f ||
            playerController == null ||
            !playerController.enabled ||
            AlarmPuzzleLauncher.IsOpen ||
            CellDoorPuzzleLauncher.IsOpen)
        {
            distanceWalked = 0f;

            if (footstepSource != null && footstepSource.isPlaying)
                footstepSource.Stop();

            return;
        }

        // Only count horizontal movement while on the ground.
        Vector3 velocity = characterController.velocity;
        velocity.y = 0f;

        float speed = velocity.magnitude;

        if (!characterController.isGrounded ||
            speed < minimumSpeed)
        {
            distanceWalked = 0f;
            return;
        }

        distanceWalked += speed * Time.deltaTime;

        if (distanceWalked >= stepDistance)
        {
            PlayFootstep();
            distanceWalked -= stepDistance;
        }
    }

    private void PlayFootstep()
    {
        if (footstepSource == null ||
            footstepClips == null ||
            footstepClips.Length == 0)
            return;

        int clipIndex;

        // Avoid playing the same footstep twice in a row.
        do
        {
            clipIndex = Random.Range(0, footstepClips.Length);
        }
        while (footstepClips.Length > 1 &&
               clipIndex == lastClipIndex);

        lastClipIndex = clipIndex;

        if (footstepClips[clipIndex] == null)
            return;

        // Small pitch changes make the footsteps less repetitive.
        footstepSource.pitch =
            Random.Range(minimumPitch, maximumPitch);

        footstepSource.PlayOneShot(footstepClips[clipIndex]);
    }
}
