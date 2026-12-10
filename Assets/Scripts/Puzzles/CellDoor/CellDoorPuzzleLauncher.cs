using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Loads the keypad UI over the level and gives the mouse to its buttons.</summary>
public static class CellDoorPuzzleLauncher
{
    public const string SceneName = "CellDoorPuzzle";
    public static bool IsOpen { get; private set; }
    private static Runner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { IsOpen = false; runner = null; }

    public static void Open(Action onSolved = null)
    {
        if (IsOpen) return;
        IsOpen = true;
        if (runner == null)
        {
            var host = new GameObject("CellDoorPuzzleLauncher");
            UnityEngine.Object.DontDestroyOnLoad(host);
            runner = host.AddComponent<Runner>();
        }
        runner.StartCoroutine(runner.Run(onSolved));
    }

    public static void Close() { if (runner != null) runner.RequestClose(); }

    private sealed class Runner : MonoBehaviour
    {
        private bool closeRequested;
        public void RequestClose() => closeRequested = true;
        public IEnumerator Run(Action onSolved)
        {
            closeRequested = false;
            var load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            if (load == null) { Debug.LogError("CellDoorPuzzle is missing from Build Settings."); IsOpen = false; yield break; }
            yield return load;
            Scene scene = SceneManager.GetSceneByName(SceneName);
            CellDoorPuzzleController controller = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                controller = root.GetComponentInChildren<CellDoorPuzzleController>(true);
                if (controller != null) break;
            }
            if (controller == null)
            {
                Debug.LogError("CellDoorPuzzleController was not found.");
                yield return SceneManager.UnloadSceneAsync(scene);
                IsOpen = false;
                yield break;
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
                foreach (var events in root.GetComponentsInChildren<EventSystem>(true))
                    foreach (var other in FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (other.gameObject.scene != scene) { events.gameObject.SetActive(false); break; }
            }
            controller.SetCode(CellAccessCode.Current);
            bool solved = false;
            controller.PuzzleCompleted += () => solved = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            while (!solved && !closeRequested && (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)) yield return null;
            if (solved) yield return new WaitForSecondsRealtime(0.75f);
            yield return SceneManager.UnloadSceneAsync(scene);
            // Hand control back to first-person gameplay immediately. Restoring the
            // cursor state captured before opening can preserve an unlocked state
            // left by Escape, forcing the player to click the Game view again.
            yield return null;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            IsOpen = false;
            if (solved) onSolved?.Invoke();
        }
    }
}
