using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Tools > Prisoner > Build Prisoners In Open Scene
///
/// Sets up the two prisoners in PrisonLevel in one click. Everything it creates lives under one
/// root object called "Prisoners". It does not change the cells, doors or puzzles other people own;
/// its own objects only point at them:
///   - "Prisoner_Idle" in the decoy cell: sits on the stool by his desk, stands at the bars, has a
///     stretch, perches on his bunk, in any order, for the whole level (PrisonerRoutine)
///   - "Prisoner_Escapee" in the target cell: waits at his door and paces, until something calls
///     EscapingPrisoner.Release(). Then his door slides open and he walks out through the escape
///     door, down the escape hallway and out through the door at its far end
///   - each prisoner's model from Assets/ThirdParty/06_Prisoner (scaled to 1.78 m), PrisonerAnimator,
///     PrisonerMover, and a CapsuleCollider + kinematic Rigidbody on the prisoner root
///   - "Spots": the places they stand and sit. Move these to change where they go
///   - "WayOut": the points the escapee walks through. Move these to change his way out
///   - "Doors": GuardDoor objects that open the doors on his way. "Door_TargetCell" points at the
///     target cell's sliding door. "Door_Escape" (the door in the lobby wall) and "Door_EscapeFar"
///     (the door at the far end of the escape hallway) each stand in their doorway with an invisible
///     blocker of their own, which keeps the doorway shut to the player until the door opens
///   - "ExitLight": the bright way out beyond the far door. White panels hide the room behind the
///     door, so it opens onto plain light, and a light floods into the hallway as the door opens
///   - "CellSwitch_StandIn": the press-E spot on the lobby wall beside the target cell door. It
///     began as a stand-in button; the cell-door keypad puzzle now opens from it
///   - EscapedNotice on the root: shows ESCAPED and ends the game when he and the player are out,
///     standing in for the win screen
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
    private const string ExitLightName = "ExitLight";
    private const string ExitLightMaterialPath = "Assets/Materials/Prisoner_ExitLight_MAT.mat";

    private const string ModelPath = "Assets/ThirdParty/06_Prisoner/low-poly-prisoner.glb";
    private const string ModelHolderName = "Model";
    private const float PrisonerHeight = 1.78f;  // metres
    private const float PrisonerRadius = 0.25f;  // metres, about the width of the body

    // Level objects this tool points at. It never changes them.
    private const string DecoyCellName = "DecoyCell_Set";     // the furniture of the idle prisoner's cell
    private const string TargetCellName = "TargetCell_Set";   // the furniture of the escapee's cell
    private const string TargetCellDoorName = "CellDoor_Target";
    private const string CellDoorLeafName = "cell_door_leaf"; // the part of a cell door that slides
    private const string ExitVisualName = "Real_Escape_Door"; // the door model you can see: one in the lobby wall, one at the far end of the hallway
    private const string HallwayName = "EscapeHallway";       // the corridor beyond the lobby's escape door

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
    private const float DoorBlockerThickness = 0.3f; // metres, of the invisible blocker in an escape doorway
    private const float GoneBeyondFarDoor = 4f;      // metres past the far door: far enough that it has shut behind him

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

        // The level has two doors called Real_Escape_Door: the one in the lobby wall, and the one at
        // the far end of the escape hallway. They are told apart by whether they are inside the hallway.
        Transform exitModel = FindNamed(ExitVisualName, HallwayName, false);
        Transform farModel = FindNamed(ExitVisualName, HallwayName, true);
        GuardDoor exitDoor = EnsureHingedDoor(doors, "Door_Escape", exitModel, ExitDoorSeconds,
            "the escape door in the lobby wall ('" + ExitVisualName + "')", notes);
        GuardDoor farDoor = farModel == null ? null : EnsureHingedDoor(doors, "Door_EscapeFar", farModel, ExitDoorSeconds,
            "the door at the far end of the escape hallway ('" + HallwayName + "/" + ExitVisualName + "')", notes);
        if (farModel == null) notes.Add("No '" + HallwayName + "' with a door at its far end in this level, so he is gone just beyond the escape door.");

        // He goes through the gap the sliding half leaves, which is a little off the middle of the doorway.
        Vector3 doorway = cellDoorLeaf != null
            ? new Vector3(cellDoorLeaf.bounds.center.x - 0.04f, target.y, cellDoorLeaf.bounds.center.z)
            : target + new Vector3(AtTheBars.x, 0f, 3.1f);
        Vector3 insideDoor = doorway + new Vector3(0f, 0f, -0.7f);
        Vector3 exit = exitDoor != null
            ? new Vector3(exitDoor.transform.position.x, target.y, exitDoor.transform.position.z - 0.1f)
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
        };
        if (farDoor != null)
        {
            // Down the hallway, through the door at its far end, and on until that door has shut behind him.
            Vector3 farExit = new Vector3(farDoor.transform.position.x, target.y, farDoor.transform.position.z - 0.1f);
            Vector3 goneAt = farExit + new Vector3(outward * GoneBeyondFarDoor, 0f, 0f);

            // A level set up before the hallway was built has its last point just beyond the first door.
            Transform oldGone = wayOut.Find("Out_5_Gone");
            if (oldGone != null && wayOut.Find("Out_6_Gone") == null)
            {
                Undo.RecordObject(oldGone.gameObject, "Rename the last point of the way out");
                oldGone.name = "Out_6_Gone";
            }
            route.Add(FindOrCreateChild(wayOut, "Out_5_ThroughFarDoor", farExit + new Vector3(outward * 1f, 0f, 0f), 0f));
            Transform gone = FindOrCreateChild(wayOut, "Out_6_Gone", goneAt, 0f);
            if ((gone.position.x - farExit.x) * outward < 1f) // not beyond the far door yet
            {
                Undo.RecordObject(gone, "Move the last point of the way out");
                gone.position = goneAt;
                notes.Add("Moved 'Out_6_Gone', the last point of his way out, beyond the door at the far end of the hallway.");
            }
            gone.SetAsLastSibling();
            route.Add(gone);

            EnsureExitLight(root, farDoor, new Vector3(outward, 0f, 0f), notes);
        }
        else route.Add(FindOrCreateChild(wayOut, "Out_5_Gone", exit + new Vector3(outward * 2.8f, 0f, 0f), 0f));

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
        var exitDoors = new List<GuardDoor>();
        if (exitDoor != null) exitDoors.Add(exitDoor);
        if (farDoor != null) exitDoors.Add(farDoor);
        SetList(escapeeSettings.FindProperty("exitDoors"), exitDoors);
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
            notes.Add("To let him out: press E on the keypad on the lobby wall, just left of his cell door as you face it, and enter the code.");
        else
            notes.Add("'" + SwitchName + "' is not in the level, so something has to call EscapingPrisoner.Release() to let him out.");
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

    /// <summary>
    /// A GuardDoor of our own in the doorway of a hinged door model, with an invisible blocker of its
    /// own: the model has no collider, so this is what keeps the doorway shut to the player until the
    /// door opens. It points at the model's "open" animation and changes nothing on the model.
    /// </summary>
    private static GuardDoor EnsureHingedDoor(Transform holder, string doorName, Transform doorModel, float openSeconds,
        string what, List<string> notes)
    {
        Transform mine = holder.Find(doorName);
        Animation doorAnimation = doorModel != null ? doorModel.GetComponentInChildren<Animation>(true) : null;
        if (doorModel == null || !TryGetBounds(doorModel.gameObject, out Bounds shape))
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
        // It stands in the doorway, on the floor, because the prisoner opens a door by how close he is to this object.
        Undo.RecordObject(mine, "Place " + doorName);
        mine.SetPositionAndRotation(new Vector3(doorModel.position.x, shape.min.y, doorModel.position.z), Quaternion.identity);

        // The blocker fills the doorway: as wide and as tall as the door with its frame.
        var box = mine.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(mine.gameObject);
        Undo.RecordObject(box, "Size the blocker of " + doorName);
        float height = Centimetres(shape.size.y);
        float width = Centimetres(Mathf.Max(shape.size.x, shape.size.z));
        bool wallRunsAlongZ = shape.size.x < shape.size.z; // the shut door is thin along x
        box.size = wallRunsAlongZ ? new Vector3(DoorBlockerThickness, height, width) : new Vector3(width, height, DoorBlockerThickness);
        box.center = new Vector3(0f, height * 0.5f, 0f);
        box.isTrigger = false;

        var door = mine.GetComponent<GuardDoor>();
        if (door == null) door = Undo.AddComponent<GuardDoor>(mine.gameObject);

        var so = new SerializedObject(door);
        so.FindProperty("blocker").objectReferenceValue = box; // its own; an earlier version of this tool pointed at a blocker of the level's
        SerializedProperty animationProp = so.FindProperty("doorAnimation");
        var current = animationProp.objectReferenceValue as Animation;
        if (current == null || !current.transform.IsChildOf(doorModel)) animationProp.objectReferenceValue = doorAnimation;
        if (isNew) so.FindProperty("openSeconds").floatValue = openSeconds;
        so.ApplyModifiedProperties();

        notes.Add(doorName + (animationProp.objectReferenceValue != null
            ? ": connected to " + what + ", with its own blocker in the doorway."
            : ": found " + what + " but no animation on it, so the doorway will only stop blocking."));
        return door;
    }

    /// <summary>
    /// The object called <paramref name="name"/> that is somewhere inside an object called
    /// <paramref name="ancestor"/> (<paramref name="inside"/> true) or is not inside one (false).
    /// </summary>
    private static Transform FindNamed(string name, string ancestor, bool inside)
    {
        foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (candidate.name != name) continue;
            bool isInside = false;
            for (Transform parent = candidate.parent; parent != null && !isInside; parent = parent.parent)
                isInside = parent.name == ancestor;
            if (isInside == inside) return candidate;
        }
        return null;
    }

    private static float Centimetres(float metres) => Mathf.Round(metres * 100f) / 100f;

    private static void SetIfPresent(Material material, string property, float value)
    {
        if (material.HasProperty(property)) material.SetFloat(property, value);
    }

    // ------------------------------------------------------------------ the bright way out

    /// <summary>
    /// What is beyond the far door is a small closed room. This lines it with plain white panels of
    /// our own, so that the door opens onto bright light instead, and puts a light there that floods
    /// into the hallway as the door opens (ExitLight fades it with the door). The room is measured
    /// from its walls, so the panels follow if the hallway is rebuilt. Nothing here is solid.
    /// </summary>
    private static void EnsureExitLight(Transform root, GuardDoor farDoor, Vector3 outward, List<string> notes)
    {
        Material white = ExitLightMaterial(notes);

        // Our own object on the floor of the far doorway, its blue arrow pointing out through the door.
        Transform holder = root.Find(ExitLightName);
        bool isNew = holder == null;
        if (isNew)
        {
            var go = new GameObject(ExitLightName);
            Undo.RegisterCreatedObjectUndo(go, "Create " + ExitLightName);
            go.transform.SetParent(root, false);
            holder = go.transform;
        }
        Undo.RecordObject(holder, "Place " + ExitLightName);
        holder.SetPositionAndRotation(farDoor.transform.position, Quaternion.LookRotation(outward));
        holder.localScale = Vector3.one;

        // How big the room beyond the door is, measured from a point 1.2 m in and 1.2 m up.
        const float In = 1.2f, Up = 1.2f;
        Physics.SyncTransforms();
        Vector3 across = holder.right;
        Vector3 probe = holder.position + outward * In + Vector3.up * Up;
        float depth = In + Reach(probe, outward, 30f, 3.8f);     // doorway to the wall at the end
        float right = Reach(probe, across, 10f, 1.85f);          // middle of the doorway to each side wall
        float left = Reach(probe, -across, 10f, 1.85f);
        float top = Up + Reach(probe, Vector3.up, 6f, 1.8f);      // ceiling, above the doorway's floor
        float bottom = Up - Reach(probe, Vector3.down, 3f, Up);   // floor
        // Where the wall with the door in it ends on this side: looked for beside the doorway, not through it.
        float start = In - Reach(probe + across * (right - 0.2f), -outward, 3f, In - 0.1f);

        const float Thin = 0.01f, Gap = 0.005f; // panel thickness, and how far each stands off the surface behind it
        float nearZ = start, farZ = depth - Gap;
        float minX = -left + Gap, maxX = right - Gap, minY = bottom + Gap, maxY = top - Gap;
        float midX = (minX + maxX) * 0.5f, midY = (minY + maxY) * 0.5f, midZ = (nearZ + farZ) * 0.5f;
        float width = maxX - minX, height = maxY - minY, length = farZ - nearZ;
        EnsurePanel(holder, "Light_Floor", new Vector3(midX, minY + Thin * 0.5f, midZ), new Vector3(width, Thin, length), white);
        EnsurePanel(holder, "Light_Ceiling", new Vector3(midX, maxY - Thin * 0.5f, midZ), new Vector3(width, Thin, length), white);
        EnsurePanel(holder, "Light_Left", new Vector3(minX + Thin * 0.5f, midY, midZ), new Vector3(Thin, height, length), white);
        EnsurePanel(holder, "Light_Right", new Vector3(maxX - Thin * 0.5f, midY, midZ), new Vector3(Thin, height, length), white);
        EnsurePanel(holder, "Light_End", new Vector3(midX, midY, farZ - Thin * 0.5f), new Vector3(width, height, Thin), white);

        // The light that floods into the hallway: just inside, a little above head height.
        Transform spillHolder = holder.Find("Spill");
        if (spillHolder == null)
        {
            var go = new GameObject("Spill");
            Undo.RegisterCreatedObjectUndo(go, "Create the exit light");
            go.transform.SetParent(holder, false);
            spillHolder = go.transform;
        }
        Undo.RecordObject(spillHolder, "Place the exit light");
        spillHolder.localPosition = new Vector3(0f, Mathf.Min(2f, maxY - 0.3f), Mathf.Min(1.5f, depth * 0.5f));
        spillHolder.localRotation = Quaternion.identity;
        var spill = spillHolder.GetComponent<Light>();
        bool newLight = spill == null;
        if (newLight) spill = Undo.AddComponent<Light>(spillHolder.gameObject);
        var exitLight = holder.GetComponent<ExitLight>();
        if (exitLight == null) exitLight = Undo.AddComponent<ExitLight>(holder.gameObject);
        var so = new SerializedObject(exitLight);
        if (newLight)
        {
            // Set once: afterwards its colour, reach and brightness are the level designer's to change.
            spill.type = LightType.Point;
            spill.color = new Color(1f, 0.98f, 0.93f);
            spill.range = 14f;
            spill.shadows = LightShadows.Soft; // the door and its frame shape the light as it opens
            spill.intensity = so.FindProperty("brightness").floatValue;
            spill.GetUniversalAdditionalLightData();
        }
        so.FindProperty("door").objectReferenceValue = farDoor;
        so.FindProperty("spill").objectReferenceValue = spill;
        so.ApplyModifiedProperties();

        notes.Add(ExitLightName + ": the door at the far end of the hallway opens onto bright light ("
            + Centimetres(width).ToString("0.##") + " m wide, " + Centimetres(length).ToString("0.##") + " m deep)."
            + (white == null ? " The white material could not be made, so the panels are grey." : ""));
    }

    /// <summary>How far it is from a point to the nearest solid thing in a direction, or a fallback if there is nothing.</summary>
    private static float Reach(Vector3 from, Vector3 direction, float furthest, float fallback) =>
        Physics.Raycast(from, direction, out RaycastHit hit, furthest, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : fallback;

    /// <summary>A thin white panel with no collider, placed in the holder's own coordinates.</summary>
    private static void EnsurePanel(Transform holder, string name, Vector3 localCentre, Vector3 size, Material material)
    {
        Transform panel = holder.Find(name);
        if (panel == null)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Undo.RegisterCreatedObjectUndo(cube, "Create " + name);
            Object.DestroyImmediate(cube.GetComponent<Collider>()); // light is not solid
            cube.transform.SetParent(holder, false);
            panel = cube.transform;
        }
        Undo.RecordObject(panel, "Place " + name);
        panel.localPosition = localCentre;
        panel.localRotation = Quaternion.identity;
        panel.localScale = size;

        var renderer = panel.GetComponent<MeshRenderer>();
        Undo.RecordObject(renderer, "Set up " + name);
        if (material != null) renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    /// <summary>
    /// The plain white, unlit material of the panels. Made the first time, then reused.
    /// It is set up as a transparent material that happens to be fully solid white. That keeps the
    /// panels out of the level's corner shading (ambient occlusion), which would otherwise draw grey
    /// lines where they meet and show that the light is a room.
    /// </summary>
    private static Material ExitLightMaterial(List<string> notes)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(ExitLightMaterialPath);
        if (material != null) return material;

        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit == null) return null;
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        material = new Material(unlit) { name = "Prisoner_ExitLight_MAT" };
        material.SetColor("_BaseColor", Color.white);
        SetIfPresent(material, "_Surface", 1f); // transparent
        SetIfPresent(material, "_Blend", 0f);   // ordinary alpha blending; the colour's alpha is 1
        SetIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetIfPresent(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        SetIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.One);
        SetIfPresent(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        SetIfPresent(material, "_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(material, ExitLightMaterialPath);
        AssetDatabase.SaveAssetIfDirty(material);
        notes.Add("Made the material '" + ExitLightMaterialPath + "'.");
        return material;
    }

    // ------------------------------------------------------------------ stand-in switch

    /// <summary>
    /// A small wall keypad that lets the prisoner out. The click target contains only
    /// the keypad's own parts, so the outline is drawn round the keypad itself.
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

        Transform keypadRoot = holder.Find("CellDoorKeypad");
        if (keypadRoot == null) keypadRoot = holder.Find("Click");

        if (keypadRoot == null)
        {
            var go = new GameObject("CellDoorKeypad");
            Undo.RegisterCreatedObjectUndo(go, "Create cell-door keypad interaction root");
            go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            keypadRoot = go.transform;
        }
        else
        {
            Undo.RecordObject(keypadRoot.gameObject, "Rename cell-door keypad interaction root");
            keypadRoot.name = "CellDoorKeypad";
        }

        BoxCollider oldBox = keypadRoot.GetComponent<BoxCollider>();
        if (oldBox != null) Undo.DestroyObjectImmediate(oldBox);

        var release = keypadRoot.GetComponent<CellReleaseSwitch>();
        if (release == null) release = Undo.AddComponent<CellReleaseSwitch>(keypadRoot.gameObject);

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
            Object.DestroyImmediate(cube.GetComponent<Collider>()); // the stand-in parts are visual only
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
