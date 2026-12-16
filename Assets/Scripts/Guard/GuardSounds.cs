using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>The sounds <see cref="GuardSounds"/> plays.</summary>
public enum GuardSound
{
    AlarmSiren,
    ThrownObjectLands,
}

/// <summary>
/// Plays the alarm siren and the sound of thrown rubbish hitting things. The other sounds of the
/// level (doors, cell, caught, confused guard, footsteps) are played by their own scripts and
/// objects in the level.
///
/// Nothing has to be placed in a scene or wired up. It makes itself when the game starts, listens to
/// the code events of the guard scripts (GuardAlarmLink.AnyAlarmSounded, ThrownNoise.AnyBounced and
/// AnyLanded, GuardController.AnyGuardSpotted) and takes its clips and volumes from the
/// <see cref="GuardSoundSet"/> at Assets/Scripts/Guard/Resources/GuardSounds.asset.
///
/// The siren keeps going round for as long as a guard is answering the alarm
/// (GuardController.IsAnsweringAlarm) and fades away when the last one gives up waiting. It is cut
/// off when a guard catches someone, and hushed while the game is frozen (a menu, the end screens).
/// Thrown rubbish makes one bounce sound for each time it really hits something.
/// </summary>
public class GuardSounds : MonoBehaviour
{
    private const string SetName = "GuardSounds"; // the GuardSoundSet's file name in a Resources folder
    private const int MostPlacedSources = 6;

    private const float SilentShare = 0.01f;     // under this share of a clip's loudest moment counts as silence (40 dB down)
    private const float BounceEndsAfter = 0.06f; // seconds of silence that end the first bounce in the clip
    private const float SoftestHitSpeed = 0.7f;  // m/s: a hit this soft plays at the softest volume
    private const float SoftestHitShare = 0.2f;  // the softest volume, as a share of the full one
    private const float SirenJoin = 0.25f;       // seconds over which the siren's end is blended into its start
    private const double SirenLead = 0.05;       // seconds ahead the siren is lined up, so its two parts join exactly
    private const float HushSeconds = 0.3f;      // how quickly the siren is hushed when the game freezes, and comes back

    /// <summary>The one player of these sounds, once the game has started.</summary>
    public static GuardSounds Instance { get; private set; }

    /// <summary>The clips and volumes in use, or null if the file is missing.</summary>
    public GuardSoundSet Set => _set;

    /// <summary>True while the alarm siren is sounding, fading away included.</summary>
    public bool SirenPlaying => _sirenOn;

    /// <summary>True once the alarm is over and the siren is fading away.</summary>
    public bool SirenFadingOut => _sirenOn && _sirenOver;

    /// <summary>How loud the siren is right now, from 0 (off, or hushed while the game is frozen) to 1 (its full volume).</summary>
    public float SirenLevel => _sirenOn ? Mathf.Clamp01(_sirenLevel) : 0f;

    /// <summary>How many times a sound has been started since the game started.</summary>
    public int TimesPlayed(GuardSound sound) => _played[(int)sound];

    /// <summary>Length in seconds of the sound played for one hit of thrown rubbish.</summary>
    public float BounceSeconds
    {
        get
        {
            if (_set == null) return 0f;
            AudioClip clip = _set.oneBouncePerHit ? OneBounce(_set.thrownObjectLands) : _set.thrownObjectLands;
            return clip != null ? clip.length : 0f;
        }
    }

    /// <summary>Length in seconds of the part of the siren that goes round (0 until the siren has been got ready).</summary>
    public float SirenRoundSeconds => _roundClip != null ? _roundClip.length : _sirenFrom != null ? _sirenFrom.length : 0f;

    private GuardSoundSet _set;
    private AudioSource _sirenStart, _sirenRound;
    private readonly List<AudioSource> _placed = new List<AudioSource>();
    private int _nextPlaced;
    private readonly int[] _played = new int[System.Enum.GetValues(typeof(GuardSound)).Length];
    private AudioListener _listener;

    // The first bounce, cut out of the bouncing-ball clip.
    private AudioClip _bounceClip, _bounceFrom;
    // The siren in two parts: its wind-up, played once, and the rest, made to go round without a jump.
    private AudioClip _windUpClip, _roundClip, _sirenFrom;
    private float _sirenWindUpUsed;

    private bool _sirenOn, _sirenOver, _sirenForGuards;
    private float _sirenLevel, _sirenStartedAt, _sirenOnceThrough;

    // If "Enter Play Mode without domain reload" is on, statics survive between play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("GuardSounds");
        DontDestroyOnLoad(go);
        go.AddComponent<GuardSounds>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _set = Resources.Load<GuardSoundSet>(SetName);
        if (_set == null)
            Debug.LogWarning("[GuardSounds] No GuardSoundSet named '" + SetName + "' in a Resources folder, so the siren and the thrown rubbish stay silent. Tools > Guard > Build Guard Sounds makes it.");

        _sirenStart = NewSource("Siren", false);
        _sirenRound = NewSource("SirenRound", false);
    }

    /// <summary>
    /// Gets the two clips ready a frame apart. They are not loaded until first used, which made the
    /// first sound late; and the cutting of the bounce and the siren is done here, not in the middle
    /// of the game.
    /// </summary>
    private IEnumerator Start()
    {
        if (Instance != this || _set == null) yield break;
        yield return null;
        if (_set.oneBouncePerHit) OneBounce(_set.thrownObjectLands);
        else if (_set.thrownObjectLands != null && _set.thrownObjectLands.loadState == AudioDataLoadState.Unloaded) _set.thrownObjectLands.LoadAudioData();
        yield return null;
        PrepareSiren(_set.alarmSiren);
    }

    private void OnEnable()
    {
        if (Instance != this) return;
        GuardAlarmLink.AnyAlarmSounded += OnAlarmSounded;
        ThrownNoise.AnyLanded += OnLanded;
        ThrownNoise.AnyBounced += OnBounced;
        GuardController.AnyGuardSpotted += OnSpotted;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        GuardAlarmLink.AnyAlarmSounded -= OnAlarmSounded;
        ThrownNoise.AnyLanded -= OnLanded;
        ThrownNoise.AnyBounced -= OnBounced;
        GuardController.AnyGuardSpotted -= OnSpotted;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        DestroyMade(ref _bounceClip);
        DestroyMade(ref _windUpClip);
        DestroyMade(ref _roundClip);
    }

    private void Update()
    {
        if (!_sirenOn) return;
        if (_set == null)
        {
            StopSiren();
            return;
        }

        if (!_sirenOver)
        {
            bool answering = AnyGuardAnswering();
            if (answering) _sirenForGuards = true;
            // The alarm is over when the guards it sent off give up waiting and start back. If it sent
            // nobody (no guard was free to go), the siren sounds once through instead.
            _sirenOver = _sirenForGuards ? !answering : Time.unscaledTime - _sirenStartedAt >= _sirenOnceThrough;
        }

        // While the game is frozen (the pause menu, the escape screen) the siren is hushed, and it
        // comes back if the game goes on. Unscaled time, so it still fades while frozen.
        bool frozen = Time.timeScale == 0f;
        float want = _sirenOver || frozen ? 0f : 1f;
        float seconds = _sirenOver ? _set.alarmSirenFadeOut : HushSeconds;
        _sirenLevel = seconds > 0.01f ? Mathf.MoveTowards(_sirenLevel, want, Time.unscaledDeltaTime / seconds) : want;
        if (_sirenOver && _sirenLevel <= 0f)
        {
            StopSiren();
            return;
        }

        ApplySirenVolume(); // every frame, so the volume slider can be tried while the siren is going
    }

    // ------------------------------------------------------------------ the moments

    private void OnAlarmSounded(GuardAlarmLink link)
    {
        if (_set == null || _set.alarmSiren == null) return;
        if (_sirenOn)
        {
            // It is already going: sounding the alarm again keeps it going, and brings it back up if it
            // was fading away. Two never play at once.
            _sirenOver = false;
            _sirenLevel = 1f;
            if (AnyGuardAnswering()) _sirenForGuards = true;
            ApplySirenVolume();
            return;
        }
        StartSiren();
    }

    /// <summary>Thrown rubbish hit something: one bounce, louder the harder it hit.</summary>
    private void OnBounced(Vector3 point, float speed)
    {
        if (_set == null || !_set.oneBouncePerHit) return;
        float hard = Mathf.InverseLerp(SoftestHitSpeed, Mathf.Max(_set.fullVolumeHitSpeed, SoftestHitSpeed + 0.1f), speed);
        float volume = _set.thrownObjectVolume * Mathf.Lerp(SoftestHitShare, 1f, hard);
        PlayAt(GuardSound.ThrownObjectLands, OneBounce(_set.thrownObjectLands), volume, point);
    }

    private void OnLanded(Vector3 point)
    {
        if (_set == null || _set.oneBouncePerHit) return; // each hit has its own sound then (OnBounced)
        PlayAt(GuardSound.ThrownObjectLands, _set.thrownObjectLands, _set.thrownObjectVolume, point);
    }

    /// <summary>A guard has caught someone: the alarm is beside the point now, and the caught sound should be heard on its own.</summary>
    private void OnSpotted(GuardController guard, Transform seen) => StopSiren();

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return; // the puzzles load on top of the level and change nothing here
        StopSiren();
        for (int i = 0; i < _placed.Count; i++) _placed[i].Stop();
        _listener = null;
    }

    private static bool AnyGuardAnswering()
    {
        IReadOnlyList<GuardController> guards = GuardController.All;
        for (int i = 0; i < guards.Count; i++)
            if (guards[i].IsAnsweringAlarm) return true;
        return false;
    }

    // ------------------------------------------------------------------ the siren

    private void StartSiren()
    {
        AudioClip clip = _set.alarmSiren;
        PrepareSiren(clip);

        _sirenStart.Stop();
        _sirenRound.Stop();
        _sirenOn = true;
        _sirenOver = false;
        _sirenLevel = 1f;
        _sirenForGuards = AnyGuardAnswering();
        _sirenStartedAt = Time.unscaledTime;
        _sirenOnceThrough = clip.length;
        ApplySirenVolume();

        if (_windUpClip != null && _roundClip != null)
        {
            // The wind-up once, then the rest round and round. Both are lined up on the audio clock, so
            // the second takes over on the very sample the first ends.
            double at = AudioSettings.dspTime + SirenLead;
            _sirenStart.clip = _windUpClip;
            _sirenStart.loop = false;
            _sirenStart.PlayScheduled(at);
            _sirenRound.clip = _roundClip;
            _sirenRound.loop = true;
            _sirenRound.PlayScheduled(at + (double)_windUpClip.samples / _windUpClip.frequency);
        }
        else
        {
            // The clip could not be cut in two (see PrepareSiren): the whole of it goes round.
            _sirenStart.clip = clip;
            _sirenStart.loop = true;
            _sirenStart.Play();
        }
        _played[(int)GuardSound.AlarmSiren]++;
    }

    private void StopSiren()
    {
        _sirenOn = false;
        _sirenOver = false;
        if (_sirenStart != null) _sirenStart.Stop();
        if (_sirenRound != null) _sirenRound.Stop();
    }

    private void ApplySirenVolume()
    {
        float volume = Mathf.Clamp01(_set.alarmSirenVolume) * Mathf.Clamp01(_sirenLevel);
        _sirenStart.volume = volume;
        _sirenRound.volume = volume;
    }

    /// <summary>
    /// Cuts the siren clip in two: the wind-up at its start, and the rest with its last quarter second
    /// blended into the quarter second before it, so that going round again runs on without a jump.
    /// </summary>
    private void PrepareSiren(AudioClip clip)
    {
        if (_set == null) return;
        if (_sirenFrom == clip && Mathf.Approximately(_sirenWindUpUsed, _set.alarmSirenWindUp)) return;
        DestroyMade(ref _windUpClip);
        DestroyMade(ref _roundClip);
        _sirenFrom = clip;
        _sirenWindUpUsed = _set.alarmSirenWindUp;

        float[] data = Read(clip);
        if (data == null) return;
        int channels = clip.channels, frames = data.Length / channels;
        int from = Mathf.RoundToInt(Mathf.Max(0f, _set.alarmSirenWindUp) * clip.frequency);
        int join = Mathf.RoundToInt(SirenJoin * clip.frequency);
        if (from < join || frames - from < join * 4) return; // no wind-up to skip, or too short a clip

        int roundFrames = frames - from;
        var windUp = new float[from * channels];
        System.Array.Copy(data, 0, windUp, 0, windUp.Length);
        var round = new float[roundFrames * channels];
        System.Array.Copy(data, from * channels, round, 0, round.Length);
        for (int i = 0; i < join; i++)
        {
            float t = (i + 0.5f) / join;
            float keep = Mathf.Cos(t * Mathf.PI * 0.5f), bring = Mathf.Sin(t * Mathf.PI * 0.5f);
            int tail = (roundFrames - join + i) * channels, lead = (from - join + i) * channels;
            for (int c = 0; c < channels; c++) round[tail + c] = round[tail + c] * keep + data[lead + c] * bring;
        }

        _windUpClip = AudioClip.Create(clip.name + " (wind-up)", from, channels, clip.frequency, false);
        _windUpClip.SetData(windUp, 0);
        _roundClip = AudioClip.Create(clip.name + " (round)", roundFrames, channels, clip.frequency, false);
        _roundClip.SetData(round, 0);
    }

    // ------------------------------------------------------------------ playing

    /// <summary>Plays a sound at a place in the level: quieter the further it is from the player, and from its own side.</summary>
    private void PlayAt(GuardSound sound, AudioClip clip, float volume, Vector3 position)
    {
        if (clip == null) return;
        AudioSource source = FreePlacedSource();
        source.Stop();
        source.transform.position = position;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume) * DistanceVolume(position);
        source.spatialBlend = Mathf.Clamp01(_set.sideAmount);
        source.Play();
        _played[(int)sound]++;
    }

    /// <summary>1 close to the player, falling to the set's quietest volume far away.</summary>
    private float DistanceVolume(Vector3 position)
    {
        Transform ears = Ears();
        if (ears == null) return 1f;
        float near = _set.fullVolumeWithin;
        float far = Mathf.Max(_set.quietestBeyond, near + 0.01f);
        float t = Mathf.InverseLerp(near, far, Vector3.Distance(ears.position, position));
        return Mathf.Lerp(1f, Mathf.Clamp01(_set.quietestVolume), t);
    }

    /// <summary>Where the player hears from: the audio listener that is switched on, or failing that the main camera.</summary>
    private Transform Ears()
    {
        if (_listener == null || !_listener.isActiveAndEnabled)
        {
            _listener = null;
            AudioListener[] all = FindObjectsByType<AudioListener>();
            for (int i = 0; i < all.Length && _listener == null; i++)
                if (all[i].isActiveAndEnabled) _listener = all[i];
        }
        if (_listener != null) return _listener.transform;
        return Camera.main != null ? Camera.main.transform : null;
    }

    private AudioSource FreePlacedSource()
    {
        for (int i = 0; i < _placed.Count; i++)
            if (!_placed[i].isPlaying) return _placed[i];
        if (_placed.Count < MostPlacedSources)
        {
            AudioSource made = NewSource("Placed_" + _placed.Count, true);
            _placed.Add(made);
            return made;
        }
        // All busy: take over the next one in turn.
        _nextPlaced = (_nextPlaced + 1) % _placed.Count;
        return _placed[_nextPlaced];
    }

    private AudioSource NewSource(string sourceName, bool placed)
    {
        var go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.dopplerLevel = 0f;
        source.spatialBlend = 0f;
        if (placed)
        {
            // The volume for distance is worked out here (DistanceVolume), so Unity's own fall-off is flat;
            // the place only decides which side the sound comes from.
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
        }
        return source;
    }

    // ------------------------------------------------------------------ reading the clips

    /// <summary>
    /// The first bounce of the bouncing-ball clip, on its own: from where the sound begins (the clip
    /// starts with a moment of silence) to where it first falls silent. If the clip cannot be read,
    /// the whole clip.
    /// </summary>
    private AudioClip OneBounce(AudioClip clip)
    {
        if (clip == null) return null;
        if (_bounceFrom == clip) return _bounceClip != null ? _bounceClip : clip;
        DestroyMade(ref _bounceClip);
        _bounceFrom = clip;

        float[] data = Read(clip);
        if (data == null) return clip;
        int channels = clip.channels, frames = data.Length / channels;
        float silent = Loudest(data) * SilentShare;
        int first = FirstSound(data, channels, silent);
        if (first < 0) return clip;

        int gap = Mathf.Max(1, Mathf.RoundToInt(BounceEndsAfter * clip.frequency));
        int end = frames, quiet = 0;
        for (int f = first; f < frames; f++)
        {
            if (!Quiet(data, f, channels, silent)) quiet = 0;
            else if (++quiet >= gap)
            {
                end = f + 1; // the moment of silence stays on the end, as the bounce's own dying away
                break;
            }
        }

        int start = Mathf.Max(0, first - clip.frequency / 500); // a couple of milliseconds early, so its very start is not clipped off
        int length = end - start;
        var cut = new float[length * channels];
        System.Array.Copy(data, start * channels, cut, 0, cut.Length);
        int fade = Mathf.Min(length, clip.frequency / 100); // the last 10 ms, so the cut cannot click
        for (int i = 0; i < fade; i++)
        {
            float keep = (fade - 1 - i) / (float)fade;
            int at = (length - fade + i) * channels;
            for (int c = 0; c < channels; c++) cut[at + c] *= keep;
        }

        _bounceClip = AudioClip.Create(clip.name + " (one bounce)", length, channels, clip.frequency, false);
        _bounceClip.SetData(cut, 0);
        return _bounceClip;
    }

    /// <summary>
    /// A clip's samples, all channels in turn, or null if they cannot be read (a clip imported to
    /// stream or to stay compressed in memory; the ones in Assets/Audio are neither).
    /// </summary>
    private static float[] Read(AudioClip clip)
    {
        if (clip == null || clip.loadType != AudioClipLoadType.DecompressOnLoad) return null;
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        if (clip.loadState != AudioDataLoadState.Loaded) return null;
        var data = new float[clip.samples * clip.channels];
        return clip.GetData(data, 0) ? data : null;
    }

    private static float Loudest(float[] data)
    {
        float loudest = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float v = data[i] < 0f ? -data[i] : data[i];
            if (v > loudest) loudest = v;
        }
        return loudest;
    }

    private static bool Quiet(float[] data, int frame, int channels, float under)
    {
        int at = frame * channels;
        for (int c = 0; c < channels; c++)
        {
            float v = data[at + c];
            if (v > under || v < -under) return false;
        }
        return true;
    }

    /// <summary>The first frame that is not silent, or -1 if the whole clip is.</summary>
    private static int FirstSound(float[] data, int channels, float under)
    {
        int frames = data.Length / channels;
        for (int f = 0; f < frames; f++)
            if (!Quiet(data, f, channels, under)) return f;
        return -1;
    }

    private static void DestroyMade(ref AudioClip clip)
    {
        if (clip != null) Destroy(clip);
        clip = null;
    }
}
