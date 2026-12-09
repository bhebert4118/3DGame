using UnityEditor;
using UnityEditor.SceneManagement;

// Makes the Play button always start from the first scene in Build Settings
// (the title screen), no matter which scene is open in the Editor.
// Turn it off with Tools > Play From First Scene when testing a single scene directly.
[InitializeOnLoad]
public static class PlayFromFirstScene
{
    private const string MenuPath = "Tools/Play From First Scene";
    private const string PrefKey = "PlayFromFirstScene.Enabled";

    static PlayFromFirstScene()
    {
        EditorApplication.delayCall += Apply;
        EditorBuildSettings.sceneListChanged += Apply;
    }

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    private static void Apply()
    {
        EditorSceneManager.playModeStartScene = null;
        if (!Enabled) return;

        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (!scene.enabled) continue;
            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path);
            if (asset != null) EditorSceneManager.playModeStartScene = asset;
            return;
        }
    }
}
