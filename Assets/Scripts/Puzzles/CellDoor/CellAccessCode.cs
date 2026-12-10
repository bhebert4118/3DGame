using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>Run-wide randomly generated cell access code and its bulletin-board clue.</summary>
public static class CellAccessCode
{
    private static string current;
    public static string Current => string.IsNullOrEmpty(current) ? Generate() : current;

    public static string Generate()
    {
        current = Random.Range(0, 10000).ToString("D4");
        return current;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallClueHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "PrisonLevel") return;
        CreateClue();
    }

    /// <summary>Can also be called by the level interaction once all scene objects have started.</summary>
    public static void EnsureClue()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name == "PrisonLevel") CreateClue();
    }

    private static void CreateClue()
    {
        Transform board = FindNoticeBoard();
        if (board == null)
        {
            Debug.LogWarning("Cell access clue could not find the notice_board_prison object in PrisonLevel.");
            return;
        }
        if (board.Find("Cell Access Post-it") != null) return;
        Renderer[] boardRenderers = board.GetComponentsInChildren<Renderer>(true);
        if (boardRenderers.Length == 0)
        {
            Debug.LogWarning("Cell access clue found the notice board but it has no renderers.", board);
            return;
        }
        Bounds bounds = boardRenderers[0].bounds;
        for (int i = 1; i < boardRenderers.Length; i++) bounds.Encapsulate(boardRenderers[i].bounds);
        Vector3 towardViewer = Camera.main != null ? Camera.main.transform.position - bounds.center : -board.forward;
        Vector3 normal = board.forward;
        if (Vector3.Dot(normal, towardViewer) < 0f) normal = -normal;
        // The board prefab has a rotated local up axis. Use world-up so the clue
        // reads upright even though the board itself is mounted with a rotation.
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
        if (up.sqrMagnitude < 0.5f) up = Vector3.ProjectOnPlane(board.up, normal).normalized;
        // With a normal facing the player, normal × up points to the player's
        // screen-right. up × normal points the opposite way from this viewpoint.
        Vector3 right = Vector3.Cross(normal, up).normalized;
        float depth = Mathf.Abs(normal.x) * bounds.extents.x + Mathf.Abs(normal.y) * bounds.extents.y + Mathf.Abs(normal.z) * bounds.extents.z;
        Vector3 surface = bounds.center + normal * (depth + 0.015f);
        float width = Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.y) * bounds.extents.y + Mathf.Abs(right.z) * bounds.extents.z;
        float height = Mathf.Abs(up.x) * bounds.extents.x + Mathf.Abs(up.y) * bounds.extents.y + Mathf.Abs(up.z) * bounds.extents.z;
        float noteWidth = Mathf.Clamp(width * .3f, .36f, .5f);
        float noteHeight = Mathf.Clamp(height * .34f, .28f, .38f);
        var note = GameObject.CreatePrimitive(PrimitiveType.Cube);
        note.name = "Cell Access Post-it";
        // Keep the yellow paper in the clear bottom-right space on the board.
        note.transform.position = surface + right * (width * 0.48f) - up * (height * 0.52f);
        note.transform.rotation = Quaternion.LookRotation(normal, up);
        note.transform.localScale = new Vector3(noteWidth, noteHeight, .012f);
        note.transform.SetParent(board, true);
        Object.Destroy(note.GetComponent<Collider>());
        Shader paperShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
        if (paperShader == null) { Object.Destroy(note); return; }
        var paper = new Material(paperShader);
        paper.color = new Color(0.96f, 0.86f, 0.56f);
        note.GetComponent<Renderer>().material = paper;

        var textObject = new GameObject("Post-it Text", typeof(TextMeshPro));
        textObject.transform.SetParent(board, true);
        textObject.transform.position = note.transform.position + normal * .009f;
        textObject.transform.rotation = note.transform.rotation;
        // The board's mounted orientation reverses local horizontal on this face.
        // Mirror only the glyph plane so the text reads normally from the room.
        const float textScale = .05f;
        textObject.transform.localScale = new Vector3(-textScale, textScale, textScale);
        var text = textObject.GetComponent<TextMeshPro>();
        text.text = "Key:\n" + Current;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.enableAutoSizing = true;
        text.fontSize = 20f;
        text.fontSizeMin = 14f;
        text.fontSizeMax = 20f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.18f, 0.18f, 0.16f);
        text.rectTransform.sizeDelta = new Vector2(noteWidth * .8f / textScale, noteHeight * .75f / textScale);
    }

    private static Transform FindNoticeBoard()
    {
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string normalized = new string(go.name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            if (normalized.Contains("noticeboard") || normalized.Contains("bulletinboard"))
                return go.transform;
        }
        return null;
    }
}
