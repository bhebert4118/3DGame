using UnityEngine;

/// <summary>
/// The clips and volumes for the alarm siren and for thrown rubbish hitting things.
/// <see cref="GuardSounds"/> plays them. (The doors, the cell, being caught, the confused guard and
/// the footsteps have their own sound scripts and objects in the level.)
///
/// There is one of these: Assets/Scripts/Guard/Resources/GuardSounds.asset. Select it to swap a clip
/// or change a volume in the Inspector. A slot left empty plays nothing.
/// Tools > Guard > Build Guard Sounds makes the file if it is missing and fills empty slots from Assets/Audio.
/// </summary>
public class GuardSoundSet : ScriptableObject
{
    [Header("Alarm")]
    [Tooltip("The siren. It starts when the alarm sends the guards off and keeps going round until they give up waiting and start back. It is heard everywhere at the same volume.")]
    public AudioClip alarmSiren;
    [Range(0f, 1f)] public float alarmSirenVolume = 0.5f;
    [Tooltip("Seconds the siren takes to fade away once the guards start back.")]
    [Range(0f, 5f)] public float alarmSirenFadeOut = 1.5f;
    [Tooltip("The siren clip winds up at its start. Going round again skips this many seconds of it, so the wind-up is heard only when the alarm starts. 0 goes round the whole clip.")]
    [Min(0f)] public float alarmSirenWindUp = 2.5f;

    [Header("Thrown rubbish")]
    [Tooltip("The sound of thrown rubbish hitting something. The clip is a recording of a ball bouncing several times.")]
    public AudioClip thrownObjectLands;
    [Range(0f, 1f)] public float thrownObjectVolume = 1f;
    [Tooltip("On: only the first bounce in the clip is used, played once each time the rubbish really hits something, louder for a harder hit. Off: the whole clip is played once when the rubbish first lands.")]
    public bool oneBouncePerHit = true;
    [Tooltip("A hit at this speed (m/s) or faster plays at the full volume. Softer hits are quieter.")]
    [Min(1f)] public float fullVolumeHitSpeed = 6f;

    [Header("Distance (thrown rubbish)")]
    [Tooltip("Within this many metres of the player the sound plays at its full volume.")]
    [Min(0f)] public float fullVolumeWithin = 4f;
    [Tooltip("From this many metres away it plays at its quietest.")]
    [Min(0f)] public float quietestBeyond = 30f;
    [Tooltip("How loud the quietest is, as a share of the full volume.")]
    [Range(0f, 1f)] public float quietestVolume = 0.25f;
    [Tooltip("How strongly the sound comes from its own side, left or right. 0 plays it in the middle.")]
    [Range(0f, 1f)] public float sideAmount = 0.7f;
}
