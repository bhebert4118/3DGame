using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Prisoner > Build Prisoners In Open Scene
///
/// Sets up the two prisoners in PrisonLevel in one click. Everything it creates lives under one
/// root object called "Prisoners". It does not change the cells, doors or puzzles other people own;
/// its own objects only point at them:
///   - "Prisoner_Idle" in the decoy cell: sits on the stool by his desk, stands at the bars, has a
///     stretch, perches on his bunk, in any order, for the whole level (PrisonerRoutine)
///   - "Prisoner_Escapee" in the target cell: waits at his door and paces, until something calls
///     EscapingPrisoner.Release(). Then his door slides open and he walks out through the escape door
///   - each prisoner's model from Assets/ThirdParty/06_Prisoner (scaled to 1.78 m), PrisonerAnimator,
///     PrisonerMover, and a CapsuleCollider + kinematic Rigidbody on the prisoner root
///   - "Spots": the places they stand and sit. Move these to change where they go
///   - "WayOut": the points the escapee walks through. Move these to change his way out
///   - "Doors": two GuardDoor objects, one pointing at the target cell's sliding door and one at the
///     escape door, so those open for him
///   - "CellSwitch_StandIn": a button on the lobby wall beside the target cell door that lets him out, standing
///     in for the cell door puzzle until that is connected
///   - EscapedNotice on the root: shows ESCAPED when he gets away, standing in for the win screen
///
/// Safe to run again: it reuses what is already there and leaves spots that were moved where they are.
/// The two stand-ins are only made the first time, so once they are deleted they stay deleted.
/// If the scene ever conflicts in git, take the other version and just run this again.
/// </summary>
public static class PrisonerSceneBuilder
{
    private const string RootName = "Prisoners";
    private const string SpotHolderName = "Spots";
    private const string RouteHolderName = "WayOut";
    private const string DoorHolderName = "Doors";
    private const string IdleName = "Prisoner_Idle";
    private const string EscapeeName = "Prisoner_Escapee";
    private const string SwitchName = "CellSwitch_StandIn";

    private const string ModelPath = "Assets/ThirdParty/06_Prisoner/low-poly-prisoner.glb";
    private const string ModelHolderName = "Model";
    private const float PrisonerHeight = 1.78f;  // metres
    private const float PrisonerRadius = 0.25f;  // metres, about the width of the body

    // Level objects this tool points at. It never changes them.
    private const string DecoyCellName = "DecoyCell_Set";     // the furniture of the idle prisoner's cell
    private const string TargetCellName = "TargetCell_Set";   // the furniture of the escapee's cell
    private const string TargetCellDoorName = "CellDoor_Target";
    private const string CellDoorLeafName = "cell_door_leaf"; // the part of a cell door that slides
    private const string ExitBlockerName = "escapeDoor";      // invisible blocker in the escape doorway
    private const string ExitVisualName = "Real_Escape_Door"; // the door model you can see

    // Used only if the cell furniture can't be found by name (centres of the two cell floors in the greybox).
    private static readonly Vector3 DecoyCellFallback = new Vector3(3.5f, 0f, -29f);
    private static readonly Vector3 TargetCellFallback = new Vector3(-3.5f, 0f, -29f);

    // Places inside a cell, measured from the middle of its floor. Both cells are furnished the same
    // way: bunk on the west wall, desk and stool on the east wall, door in the north wall.
    private static readonly Vector3 StoolSeat = new Vector3(2.25f, 0.46f, 0.16f);   // top of the stool by the desk
    private static readonly Vector3 BunkSeat = new Vector3(-2.14f, 0.57f, -2f);     // outer edge of the lower mattress
    private static readonly Vector3 AtTheBars = new Vector3(-0.47f, 0f, 2.5f);      // just inside the sliding half of the door
    private static readonly Vector3 MiddleOfCell = new Vector3(0.3f, 0f, -0.3f);
    private static readonly Vector3 BackOfCell = new Vector3(0.4f, 0f, -1.8f);

    private const float CellDoorSeconds = 1.8f;  // the sliding door takes this long to open
    private const float ExitDoorSeconds = 1f;

    [MenuItem("Tools/Prisoner/Build Prisoners In Open Scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        GameObject decoySet = GameObject.Find(DecoyCellName);
        GameObject targetSet = GameObject.Find(TargetCellName);
        GameObject cellDoorObject = GameObject.Find(TargetCellDoorName);
        if (decoySet == null && targetSet == null && cellDoorObject == null)
        {
            Report("Couldn't find the cells ('" + DecoyCellName + "', '" + TargetCellName + "') in the open scene.\n\nOpen Assets/Scenes/PrisonLevel first.");
            return;
        }

        Undo.SetCurrentGroupName("Build Prisoners");
        int undoGroup = Undo.GetCurrentGroup();
        var notes = new List<string>();

        Vector3 decoy = decoySet != null ? decoySet.transform.position : DecoyCellFallback;
        Vector3 target = targetSet != null ? targetSet.transform.position : TargetCellFallback;
        if (decoySet == null) notes.Add("'" + DecoyCellName + "' not found: used the greybox position for the idle prisoner's cell.");
        if (targetSet == null) notes.Add("'" + TargetCellName + "' not found: used the greybox position for the escapee's cell.");

        GameObject rootObject = GameObject.Find(RootName);
        if (rootObject == null)
        {
            rootObject = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(rootObject, "Create Prisoners root");
            // The stand-in for the win screen. Only added with a new root, so that once it has been
            // removed in favour of the real ending, running this tool again does not bring it back.
            Undo.AddComponent<EscapedNotice>(rootObject);
        }
        Transform root = rootObject.transform;

        // --- The idle prisoner's spots (decoy cell) ----------------------------------
        Transform spots = FindOrCreateChild(root, SpotHolderName, Vector3.zero);
        Transform idleStool = FindOrCreateChild(spots, "Idle_Seat_Stool", decoy + StoolSeat, 270f); // back to the desk, facing the room
        Transform idleBars = FindOrCreateChild(spots, "Idle_Stand_Bars", decoy + AtTheBars, 0f);    // looking out at the lobby
        Transform idleMiddle = FindOrCreateChild(spots, "Idle_Stand_Middle", decoy + MiddleOfCell, 25f);
        Transform idleBunk = FindOrCreateChild(spots, "Idle_Seat_Bunk", decoy + BunkSeat, 90f);     // facing into the room

        // --- The escapee's door, spots and way out (target cell) ---------------------
        Transform doors = FindOrCreateChild(root, DoorHolderName, Vector3.zero);

        Animation cellDoorAnimation = cellDoorObject != null ? cellDoorObject.GetComponentInChildren<Animation>(true) : null;
        Collider cellDoorLeaf = FindLeaf(cellDoorAnimation);
        GuardDoor cellDoor = EnsureDoor(doors, "Door_TargetCell", cellDoorAnimation, cellDoorLeaf, CellDoorSeconds,
            "the target cell's sliding door ('" + TargetCellDoorName + "')", notes);

        GameObject exitBlocker = GameObject.Find(ExitBlockerName);
        GameObject exitVisual = GameObject.Find(ExitVisualName);
        GuardDoor exitDoor = EnsureDoor(doors, "Door_Escape",
            exitVisual != null ? exitVisual.GetComponentInChildren<Animation>(true) : null,
            exitBlocker != null ? exitBlocker.GetComponent<Collider>() : null, ExitDoorSeconds,
            "the escape door ('" + ExitBlockerName + "' / '" + ExitVisualName + "')", notes);

        // He goes through the gap the sliding half leaves, which is a little off the middle of the doorway.
        Vector3 doorway = cellDoorLeaf != null
            ? new Vector3(cellDoorLeaf.bounds.center.x - 0.04f, target.y, cellDoorLeaf.bounds.center.z)
            : target + new Vector3(AtTheBars.x, 0f, 3.1f);
        Vector3 insideDoor = doorway + new Vector3(0f, 0f, -0.7f);
        Vector3 exit = exitBlocker != null
            ? new Vector3(exitBlocker.transform.position.x, target.y, exitBlocker.transform.position.z - 0.1f)
            : new Vector3(target.x - 3.1f, target.y, doorway.z + 1.85f);
        float outward = exit.x < doorway.x ? -1f : 1f; // which way along the lobby the exit is

        Transform escapeeBars = FindOrCreateChild(spots, "Escapee_Stand_Bars", insideDoor, 0f);
        Transform escapeeBack = FindOrCreateChild(spots, "Escapee_Stand_Back", target + BackOfCell, 200f);

        Transform wayOut = FindOrCreateChild(root, RouteHolderName, Vector3.zero);
        var route = new List<Transform>
        {
            FindOrCreateChild(wayOut, "Out_1_InsideCellDoor", insideDoor, 0f),
            FindOrCreateChild(wayOut, "Out_2_Lobby", doorway + new Vector3(0f, 0f, 0.95f), 0f),
            FindOrCreateChild(wayOut, "Out_3_TowardExit", new Vector3(doorway.x + outward * 1.1f, target.y, exit.z), 0f),
            FindOrCreateChild(wayOut, "Out_4_ThroughExit", exit + new Vector3(outward * 1f, 0f, 0f), 0f),
            FindOrCreateChild(wayOut, "Out_5_Gone", exit + new Vector3(outward * 2.8f, 0f, 0f), 0f),
        };

        // --- The two prisoners --------------------------------------------------------
        // He starts on the floor in front of his stool; when the level starts he is seated on it at once.
        Vector3 idleStart = new Vector3(decoy.x + StoolSeat.x - 0.27f, decoy.y, decoy.z + StoolSeat.z);
        GameObject idle = EnsurePrisoner(root, IdleName, idleStart, 270f, out bool idleIsNew);
        notes.Add(IdleName + ": " + AttachModel(idle.transform));
        var idleRoutine = idle.GetComponent<PrisonerRoutine>();
        if (idleIsNew || NeedsStops(idleRoutine))
            SetStops(idleRoutine, true,
                (idleStool, true, -6f, new Vector2(18f, 30f), false),
                (idleBars, false, 0f, new Vector2(9f, 16f), false),
                (idleMiddle, false, 0f, new Vector2(3f, 6f), true),
                (idleBunk, true, 24f, new Vector2(14f, 24f), false));

        GameObject escapeeObject = EnsurePrisoner(root, EscapeeName, insideDoor, 0f, out bool escapeeIsNew);
        notes.Add(EscapeeName + ": " + AttachModel(escapeeObject.transform));
        var escapee = escapeeObject.GetComponent<EscapingPrisoner>();
        if (escapee == null) escapee = Undo.AddComponent<EscapingPrisoner>(escapeeObject);
        if (escapeeObject.GetComponent<GuardDetectable>() == null) Undo.AddComponent<GuardDetectable>(escapeeObject);
        var escapeeRoutine = escapeeObject.GetComponent<PrisonerRoutine>();
        if (escapeeIsNew || NeedsStops(escapeeRoutine))
            SetStops(escapeeRoutine, false,
                (escapeeBars, false, 0f, new Vector2(14f, 24f), false),
                (escapeeBack, false, 0f, new Vector2(2f, 4f), false));

        var escapeeSettings = new SerializedObject(escapee);
        escapeeSettings.FindProperty("cellDoor").objectReferenceValue = cellDoor;
        escapeeSettings.FindProperty("exitDoor").objectReferenceValue = exitDoor;
        SetList(escapeeSettings.FindProperty("route"), route);
        escapeeSettings.ApplyModifiedProperties();

        // --- Stand-in for the cell door puzzle ----------------------------------------
        // On the lobby side of the cell wall, beside the fixed half of the target cell's door.
        // Made together with a new escapee, and repaired if it is there. Once it has been deleted in
        // favour of the real puzzle, running this tool again does not bring it back.
        Vector3 switchAt = new Vector3(doorway.x + 1.82f, target.y + 1.3f, doorway.z + 0.045f);
        bool hasSwitch = root.Find(SwitchName) != null;
        if (escapeeIsNew || hasSwitch) EnsureSwitch(root, switchAt, escapee);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        notes.Add("The idle prisoner starts on the stool in the decoy cell. The escapee waits at his door in the target cell.");
        if (root.Find(SwitchName) != null)
            notes.Add("To let him out before the cell door puzzle is connected: press E on the red button on the lobby wall, just left of his cell door as you face it.");
        else
            notes.Add("The stand-in button is not in the level, so something has to call EscapingPrisoner.Release() to let him out.");
        Report("Prisoners are set up under '" + RootName + "'.\n\n- " + string.Join("\n- ", notes) + "\n\nSave the scene (Ctrl+S) to keep them.");
    }

    private static void Report(string message)
    {
        Debug.Log("[PrisonerBuilder] " + message);
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Prisoner Builder", message, "OK");
    }

    // ------------------------------------------------------------------ prisoners

    private static GameObject EnsurePrisoner(Transform root, string name, Vector3 position, float yaw, out bool isNew)
    {
        Transform existing = root.Find(name);
        isNew = existing == null;
        GameObject go;
        if (isNew)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }
        else go = existing.gameObject;

        // One body for physics: a capsule on the root, with a kinematic Rigidbody because he is moved by script.
        if (go.GetComponent<CapsuleCollider>() == null)
        {
            var capsule = Undo.AddComponent<CapsuleCollider>(go);
            capsule.direction = 1; // upright (Y axis)
            capsule.height = PrisonerHeight;
            capsule.radius = PrisonerRadius;
            capsule.center = new Vector3(0f, PrisonerHeight * 0.5f, 0f);
        }
        var body = go.GetComponent<Rigidbody>();
        if (body == null) body = Undo.AddComponent<Rigidbody>(go);
        Undo.RecordObject(body, "Set up prisoner body");
        body.isKinematic = true;
        body.useGravity = false;

        if (go.GetComponent<PrisonerAnimator>() == null) Undo.AddComponent<PrisonerAnimator>(go);
        if (go.GetComponent<PrisonerMover>() == null) Undo.AddComponent<PrisonerMover>(go);
        if (go.GetComponent<PrisonerRoutine>() == null) Undo.AddComponent<PrisonerRoutine>(go);
        return go;
    }

    /// <summary>
    /// Puts the prisoner model under the prisoner (in a child called "Model"), turned to face his
    /// forward, scaled to <see cref="PrisonerHeight"/> with its feet on the floor.
    /// </summary>
    private static string AttachModel(Transform root)
    {
        if (root.Find(ModelHolderName) != null) return "model in place.";

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (asset == null)
            return "NO MODEL at " + ModelPath + " (is the glTFast package installed?), so he can't be seen.";

        var holder = new GameObject(ModelHolderName);
        Undo.RegisterCreatedObjectUndo(holder, "Attach prisoner model");
        holder.transform.SetParent(root, false);

        var model = PrefabUtility.InstantiatePrefab(asset, holder.transform) as GameObject;
        if (model == null) model = Object.Instantiate(asset, holder.transform);

        // Turn the model to face the prisoner's forward. Its own forward is where its nose is, so
        // this holds whichever way the importer happens to orient the file.
        Transform nose = GuardLimbAnimator.FindJoint(model.transform, "Nose");
        Transform head = GuardLimbAnimator.FindJoint(model.transform, "Head");
        if (nose != null && head != null && TryGetBounds(nose.gameObject, out Bounds noseBox) && TryGetBounds(head.gameObject, out Bounds headBox))
        {
            Vector3 front = Vector3.ProjectOnPlane(noseBox.center - headBox.center, Vector3.up);
            if (front.sqrMagnitude > 1e-6f)
                holder.transform.Rotate(Vector3.up, Vector3.SignedAngle(front, root.forward, Vector3.up), Space.World);
        }

        // The file is authored about 5.3 units tall; bring it to a person's height, feet on the floor.
        if (TryGetBounds(holder, out Bounds bounds) && bounds.size.y > 0.001f)
        {
            holder.transform.localScale *= PrisonerHeight / bounds.size.y;
            if (TryGetBounds(holder, out bounds))
                holder.transform.position += Vector3.up * (root.position.y - bounds.min.y);
        }
        return "model attached.";
    }

    private static bool NeedsStops(PrisonerRoutine routine)
    {
        SerializedProperty stops = new SerializedObject(routine).FindProperty("stops");
        if (stops.arraySize == 0) return true;
        for (int i = 0; i < stops.arraySize; i++)
            if (stops.GetArrayElementAtIndex(i).FindPropertyRelative("spot").objectReferenceValue == null) return true;
        return false;
    }

    private static void SetStops(PrisonerRoutine routine, bool randomOrder,
        params (Transform spot, bool sit, float lean, Vector2 stay, bool stretch)[] stops)
    {
        var so = new SerializedObject(routine);
        SerializedProperty list = so.FindProperty("stops");
        list.arraySize = stops.Length;
        for (int i = 0; i < stops.Length; i++)
        {
            SerializedProperty stop = list.GetArrayElementAtIndex(i);
            stop.FindPropertyRelative("spot").objectReferenceValue = stops[i].spot;
            stop.FindPropertyRelative("sit").boolValue = stops[i].sit;
            stop.FindPropertyRelative("seatedLean").floatValue = stops[i].lean;
            stop.FindPropertyRelative("staySeconds").vector2Value = stops[i].stay;
            stop.FindPropertyRelative("stretch").boolValue = stops[i].stretch;
        }
        so.FindProperty("randomOrder").boolValue = randomOrder;
        so.FindProperty("startAt").intValue = 0;
        so.ApplyModifiedProperties();
    }

    // ------------------------------------------------------------------ doors

    /// <summary>The collider of the sliding part of a cell door: the one named for it, or failing that the tallest one that moves with the door.</summary>
    private static Collider FindLeaf(Animation doorAnimation)
    {
        if (doorAnimation == null) return null;
        Collider tallest = null;
        foreach (Collider part in doorAnimation.GetComponentsInChildren<Collider>(true))
        {
            if (part.isTrigger) continue;
            if (part.name == CellDoorLeafName) return part;
            if (tallest == null || part.bounds.size.y > tallest.bounds.size.y) tallest = part;
        }
        return tallest;
    }

    /// <summary>
    /// A GuardDoor of our own standing in a doorway. It points at the door model that is already there
    /// (its "open" animation) and at the collider that blocks the way, and changes neither in the scene.
    /// </summary>
    private static GuardDoor EnsureDoor(Transform holder, string doorName, Animation doorAnimation, Collider blocker,
        float openSeconds, string what, List<string> notes)
    {
        Transform mine = holder.Find(doorName);
        if (blocker == null)
        {
            notes.Add(doorName + ": couldn't find " + what + ", so the prisoner will walk straight through it.");
            return mine != null ? mine.GetComponent<GuardDoor>() : null;
        }

        bool isNew = mine == null;
        if (isNew)
        {
            var go = new GameObject(doorName);
            Undo.RegisterCreatedObjectUndo(go, "Create " + doorName);
            go.transform.SetParent(holder, false);
            mine = go.transform;
        }
        // It stands in the doorway, because the prisoner opens the exit by how close he is to this object.
        Vector3 at = blocker.bounds.center;
        mine.position = new Vector3(at.x, blocker.bounds.min.y, at.z);

        var door = mine.GetComponent<GuardDoor>();
        if (door == null) door = Undo.AddComponent<GuardDoor>(mine.gameObject);

        var so = new SerializedObject(door);
        so.FindProperty("blocker").objectReferenceValue = blocker;
        SerializedProperty animationProp = so.FindProperty("doorAnimation");
        if (animationProp.objectReferenceValue == null) animationProp.objectReferenceValue = doorAnimation;
        if (isNew) so.FindProperty("openSeconds").floatValue = openSeconds;
        so.ApplyModifiedProperties();

        notes.Add(doorName + (animationProp.objectReferenceValue != null
            ? ": connected to " + what + "."
            : ": found the blocker of " + what + " but no door model to animate, so it will only stop blocking."));
        return door;
    }

    // ------------------------------------------------------------------ stand-in switch

    /// <summary>
    /// A small wall button that lets the prisoner out. The click target is a child of a holder that
    /// contains only the button's own parts, because a click target outlines everything under its parent.
    /// </summary>
    private static void EnsureSwitch(Transform root, Vector3 position, EscapingPrisoner prisoner)
    {
        Transform holder = root.Find(SwitchName);
        if (holder == null)
        {
            var go = new GameObject(SwitchName);
            Undo.RegisterCreatedObjectUndo(go, "Create " + SwitchName);
            go.transform.SetParent(root, false);
            go.transform.position = position;
            holder = go.transform;
        }

        Renderer casing = EnsurePart(holder, "Casing", Vector3.zero, new Vector3(0.16f, 0.22f, 0.05f));
        Renderer button = EnsurePart(holder, "Button", new Vector3(0f, 0.02f, 0.035f), new Vector3(0.07f, 0.07f, 0.03f));

        Transform click = holder.Find("Click");
        if (click == null)
        {
            var go = new GameObject("Click");
            Undo.RegisterCreatedObjectUndo(go, "Create switch click target");
            go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.3f, 0.36f, 0.2f); // bigger than the button, so the player's look ray finds it easily
            click = go.transform;
        }
        var release = click.GetComponent<CellReleaseSwitch>();
        if (release == null) release = Undo.AddComponent<CellReleaseSwitch>(click.gameObject);

        var so = new SerializedObject(release);
        so.FindProperty("prisoner").objectReferenceValue = prisoner;
        so.FindProperty("casing").objectReferenceValue = casing;
        so.FindProperty("button").objectReferenceValue = button;
        so.ApplyModifiedProperties();
    }

    private static Renderer EnsurePart(Transform holder, string name, Vector3 localPosition, Vector3 size)
    {
        Transform part = holder.Find(name);
        if (part == null)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Undo.RegisterCreatedObjectUndo(cube, "Create switch " + name);
            Object.DestroyImmediate(cube.GetComponent<Collider>()); // the click target is the only collider
            cube.transform.SetParent(holder, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localScale = size;
            part = cube.transform;
        }
        return part.GetComponent<Renderer>();
    }

    // ------------------------------------------------------------------ helpers

    private static bool TryGetBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    private static Transform FindOrCreateChild(Transform parent, string name, Vector3 worldPos, float yaw = 0f)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing;
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
        return go.transform;
    }

    private static void SetList<T>(SerializedProperty prop, List<T> items) where T : Object
    {
        prop.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
