using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cuts a recording into the separate sounds in it.
///
/// The files in Assets/Audio are all about four seconds long: the sound, then silence. A footstep
/// file can also hold more than one step. Played whole, one call gives two steps, and the steps of
/// one call run into those of the next. <see cref="OnePiece"/> gives a single one of the sounds
/// instead, from where it begins to where it falls silent.
///
/// The cutting is done once per recording, the first time it is asked for, and kept.
/// </summary>
public static class SoundCuts
{
    private const float SilentShare = 0.01f;    // under this share of the recording's loudest moment counts as silence (40 dB down)
    private const float PieceEndsAfter = 0.04f; // seconds of silence that end a piece
    private const float ShortestPiece = 0.03f;  // anything shorter is a click or a stray tail, not a sound of its own

    private static readonly Dictionary<AudioClip, AudioClip[]> Cut = new Dictionary<AudioClip, AudioClip[]>();
    private static readonly AudioClip[] None = new AudioClip[0];

    // If "Enter Play Mode without domain reload" is on, statics survive between play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Cut.Clear();

    /// <summary>
    /// One of the sounds in a recording, picked at random when it holds more than one.
    /// The recording itself if it cannot be read (see <see cref="Pieces"/>).
    /// </summary>
    public static AudioClip OnePiece(AudioClip recording)
    {
        AudioClip[] pieces = Pieces(recording);
        if (pieces.Length == 0) return recording;
        return pieces[pieces.Length == 1 ? 0 : Random.Range(0, pieces.Length)];
    }

    /// <summary>
    /// The separate sounds in a recording, in order. Empty if it has none or cannot be read: only a
    /// clip imported as "Decompress On Load" can be, which the ones in Assets/Audio are.
    /// </summary>
    public static AudioClip[] Pieces(AudioClip recording)
    {
        if (recording == null) return None;
        if (Cut.TryGetValue(recording, out AudioClip[] known) && StillThere(known)) return known;
        AudioClip[] made = Make(recording, out bool forGood);
        if (forGood) Cut[recording] = made; // a recording that was still loading is tried again next time
        return made;
    }

    private static bool StillThere(AudioClip[] pieces)
    {
        for (int i = 0; i < pieces.Length; i++)
            if (pieces[i] == null) return false; // destroyed when Play mode was last left
        return true;
    }

    /// <param name="forGood">False if the recording was not loaded yet, so the answer may differ later.</param>
    private static AudioClip[] Make(AudioClip recording, out bool forGood)
    {
        forGood = true;
        if (recording.loadType != AudioClipLoadType.DecompressOnLoad) return None;
        if (recording.loadState == AudioDataLoadState.Unloaded) recording.LoadAudioData();
        if (recording.loadState == AudioDataLoadState.Failed) return None;
        if (recording.loadState != AudioDataLoadState.Loaded)
        {
            forGood = false;
            return None;
        }
        int channels = recording.channels, frames = recording.samples, rate = recording.frequency;
        var data = new float[frames * channels];
        if (!recording.GetData(data, 0)) return None;

        float loudest = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float v = data[i] < 0f ? -data[i] : data[i];
            if (v > loudest) loudest = v;
        }
        if (loudest <= 0f) return None;
        float silent = loudest * SilentShare;
        int gap = Mathf.Max(1, Mathf.RoundToInt(PieceEndsAfter * rate));
        int shortest = Mathf.RoundToInt(ShortestPiece * rate);

        var pieces = new List<AudioClip>();
        int frame = 0;
        while (frame < frames)
        {
            while (frame < frames && Quiet(data, frame, channels, silent)) frame++;
            if (frame >= frames) break;

            // A piece runs from here to the last frame with sound before a long enough silence.
            int first = frame, lastSound = frame, quiet = 0;
            for (; frame < frames; frame++)
            {
                if (!Quiet(data, frame, channels, silent))
                {
                    quiet = 0;
                    lastSound = frame;
                }
                else if (++quiet >= gap) break;
            }
            if (lastSound - first + 1 < shortest) continue;

            int start = Mathf.Max(0, first - rate / 500);              // a couple of milliseconds early, so its very start is kept
            int end = Mathf.Min(frames, lastSound + 1 + rate / 100);   // and a moment of its dying away after it
            int length = end - start;
            var cut = new float[length * channels];
            System.Array.Copy(data, start * channels, cut, 0, cut.Length);
            int fade = Mathf.Min(length, rate / 100); // the last 10 ms fade out, so the cut cannot click
            for (int i = 0; i < fade; i++)
            {
                float keep = (fade - 1 - i) / (float)fade;
                int at = (length - fade + i) * channels;
                for (int c = 0; c < channels; c++) cut[at + c] *= keep;
            }

            AudioClip piece = AudioClip.Create(recording.name + " (" + (pieces.Count + 1) + ")", length, channels, rate, false);
            piece.SetData(cut, 0);
            pieces.Add(piece);
        }
        return pieces.ToArray();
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
}
