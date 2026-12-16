using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Guard > Build Guard Sounds
///
/// Makes Assets/Scripts/Guard/Resources/GuardSounds.asset (the GuardSoundSet that GuardSounds plays
/// from) if it is missing, and fills its empty clip slots from Assets/Audio. Slots that already
/// have a clip, and the volumes, are left as they are, so it is safe to run again.
/// </summary>
public static class GuardSoundsBuilder
{
    public const string Folder = "Assets/Scripts/Guard/Resources";
    public const string AssetPath = Folder + "/GuardSounds.asset";

    [MenuItem("Tools/Guard/Build Guard Sounds")]
    public static void Build()
    {
        GuardSoundSet set = AssetDatabase.LoadAssetAtPath<GuardSoundSet>(AssetPath);
        bool made = set == null;
        if (made)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scripts/Guard", "Resources");
            set = ScriptableObject.CreateInstance<GuardSoundSet>();
            AssetDatabase.CreateAsset(set, AssetPath);
        }

        int filled = 0;
        filled += Fill(ref set.alarmSiren, "Assets/Audio/Alarm/Alarm_Siren.wav");
        filled += Fill(ref set.thrownObjectLands, "Assets/Audio/Guard/Ball_Distraction.wav");

        if (made || filled > 0)
        {
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }
        Debug.Log("[GuardSounds] " + (made ? "Made " : "Checked ") + AssetPath + ": " + filled + " clip slot(s) filled, " + EmptySlots(set) + " still empty.");
    }

    private static int Fill(ref AudioClip slot, string path)
    {
        if (slot != null) return 0;
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null)
        {
            Debug.LogWarning("[GuardSounds] No audio clip at " + path + ", so that sound stays silent until a clip is put in its slot.");
            return 0;
        }
        slot = clip;
        return 1;
    }

    /// <summary>How many of the two clip slots have nothing in them.</summary>
    public static int EmptySlots(GuardSoundSet set)
    {
        int empty = 0;
        if (set.alarmSiren == null) empty++;
        if (set.thrownObjectLands == null) empty++;
        return empty;
    }
}
