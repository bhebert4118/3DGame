using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Moves the prisoner model (Assets/ThirdParty/06_Prisoner). That model has no joints and no
/// animation clips: it is 45 loose parts in one standing pose with the hands in the pockets.
/// When the level starts this groups the parts under joints it makes itself (hips, upper body, head,
/// and for each leg a thigh, shin and foot) and gives each trouser leg a knee so it can bend.
/// After that it poses the joints every frame:
///   - walking: the legs swing and bend at the knee, the feet stay level, the shoulders sway;
///   - running: longer, higher steps, a lean forward, and the arms pump;
///   - standing: slow breathing and shifting of weight;
///   - sitting: as SitAmount goes to 1 he lowers himself onto a seat behind him of the height in
///     SeatHeight, with his feet staying where they are;
///   - on request: turning his head (Look) and a stretch (Stretch).
/// The hands stay in the pockets except at a run.
///
/// His pace is measured from how the object moves, so whatever moves the prisoner (PrisonerMover)
/// gets matching steps without telling this script anything.
/// </summary>
[DisallowMultipleComponent]
public class PrisonerAnimator : MonoBehaviour
{
    [Header("Walking")]
    [Tooltip("Speed (m/s) at which he takes full-size steps. Slower than this the steps shrink; faster, they lengthen a little.")]
    [SerializeField] private float fullStrideSpeed = 1.2f;
    [Tooltip("How far each leg swings forward and back, in degrees.")]
    [SerializeField] private float legSwing = 24f;
    [Tooltip("Knee bend while the leg comes forward, in degrees.")]
    [SerializeField] private float kneeBend = 34f;
    [Tooltip("Metres covered by one full cycle (two steps) at full stride.")]
    [SerializeField] private float strideLength = 0.95f;
    [Tooltip("How far the shoulders turn with each step, in degrees.")]
    [SerializeField] private float shoulderSway = 5f;

    [Header("Running")]
    [Tooltip("Speed (m/s) at which he is fully running. From twice the full-stride walking speed up to this, the walk turns into the run and his hands come out of his pockets.")]
    [SerializeField] private float runSpeed = 3.4f;
    [Tooltip("How far each leg swings forward and back at a run, in degrees.")]
    [SerializeField] private float runLegSwing = 38f;
    [Tooltip("Knee bend while the leg comes forward at a run, in degrees.")]
    [SerializeField] private float runKneeBend = 75f;
    [Tooltip("Metres covered by one full cycle (two steps) at a run.")]
    [SerializeField] private float runStrideLength = 2.2f;
    [Tooltip("How far he leans forward at a run, in degrees.")]
    [SerializeField] private float runLean = 10f;
    [Tooltip("How far each arm swings forward and back at a run, in degrees.")]
    [SerializeField] private float runArmSwing = 34f;
    [Tooltip("How far the elbows bend at a run, in degrees.")]
    [SerializeField] private float runElbowBend = 65f;

    [Header("Standing and sitting still")]
    [Tooltip("Rise and fall of the chest, in degrees.")]
    [SerializeField] private float breathing = 1f;
    [Tooltip("Slow lean from one foot to the other while standing, in degrees.")]
    [SerializeField] private float weightShift = 1.8f;

    [Header("Head")]
    [Tooltip("Degrees per second the head turns toward where he was told to look.")]
    [SerializeField] private float headTurnSpeed = 80f;

    [Header("Stretch")]
    [Tooltip("Seconds one stretch takes.")]
    [SerializeField] private float stretchSeconds = 3f;
    [Tooltip("How far he leans back at the top of the stretch, in degrees.")]
    [SerializeField] private float stretchLean = 11f;
    [Tooltip("How far the head tips back at the top of the stretch, in degrees.")]
    [SerializeField] private float stretchHeadTilt = 26f;

    [Header("Events (for sound)")]
    [Tooltip("Raised each time a foot comes down while he walks.")]
    public UnityEvent onFootstep;

    /// <summary>The same moment for every prisoner at once; the animator is passed along, e.g. for its position.</summary>
    public static event Action<PrisonerAnimator> AnyFootstep;

    /// <summary>False when no prisoner model was found under this object, so there is nothing to pose.</summary>
    public bool IsReady { get; private set; }

    /// <summary>0 = standing, 1 = seated. Whoever moves him eases this up and down.</summary>
    public float SitAmount { get; set; }

    /// <summary>Top of the seat he sits on, in metres above the floor he stands on.</summary>
    public float SeatHeight { get; set; } = 0.45f;

    /// <summary>How far he leans while seated, in degrees. Positive is forward, negative is back.</summary>
    public float SeatLean { get; set; }

    /// <summary>How fast he is moving over the floor, in m/s, smoothed.</summary>
    public float Speed { get; private set; }

    /// <summary>0 = walking or standing, 1 = running flat out. Follows <see cref="Speed"/>.</summary>
    public float RunAmount { get; private set; }

    public float StretchSeconds => stretchSeconds;
    public bool IsStretching => _stretch >= 0f;

    private const float TwoPi = Mathf.PI * 2f;
    // At a run the forearms turn out by this many degrees, so the fists point ahead and not across his body.
    private const float RunForearmOut = 20f;
    private static readonly string[] HeadParts =
        { "Head", "Hair", "Brow_L", "Brow_R", "Ear_L", "Ear_R", "Eye_L", "Eye_R", "Mouth", "Nose" };
    private static readonly string[] FootParts = { "Laces_", "ShoeHeel_", "ShoeToe_", "Sole_" };
    private static readonly string[] UpperArmParts = { "UpperArm_", "Elbow_" };
    private static readonly string[] ForearmParts = { "Forearm_", "SleeveCuff_", "Wrist_", "PocketHand_" };

    // One bending copy of each trouser-leg mesh, shared by every prisoner.
    private static readonly Dictionary<Mesh, Mesh> BendingLegs = new Dictionary<Mesh, Mesh>();

    private Transform _rig;                 // the model's own root; all its parts started out directly under it
    private Transform _hips, _torso, _head;
    private Transform _thighLeft, _shinLeft, _footLeft, _thighRight, _shinRight, _footRight;
    private Transform _armLeft, _forearmLeft, _armRight, _forearmRight;
    private bool _armsSwing;                // false if the model's arms can't be found: they then stay as they are
    private Vector3 _hipsRest;
    private float _thigh, _shin;            // hip to knee and knee to ankle, in the model's own units
    private float _ankleHeight;             // ankle above the floor, model units
    private float _seatPad;                 // hip joint above the seat he sits on, model units
    private float _leftSide = -1f;          // which side of the model its left leg is on (-1 or 1 along x)
    private bool _kneesBend;

    private Vector3 _lastPosition;
    private float _phase, _idleTime;
    private int _lastHalfCycle = -1;
    private float _lookYaw, _lookPitch, _headYaw, _headPitch;
    private float _stretch = -1f;           // 0..1 through a stretch, below 0 when not stretching

    // If "Enter Play Mode without domain reload" is on, statics survive between play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => AnyFootstep = null;

    private void Awake() => BuildRig();

    private void OnEnable() => _lastPosition = transform.position;

    // ------------------------------------------------------------------ public API

    /// <summary>Turns his head: <paramref name="yaw"/> degrees to his right (negative = left), <paramref name="pitch"/> degrees down (negative = up).</summary>
    public void Look(float yaw, float pitch)
    {
        _lookYaw = Mathf.Clamp(yaw, -75f, 75f);
        _lookPitch = Mathf.Clamp(pitch, -35f, 35f);
    }

    /// <summary>Leans back and looks at the ceiling for a moment (takes StretchSeconds).</summary>
    public void Stretch()
    {
        if (_stretch < 0f) _stretch = 0f;
    }

    /// <summary>
    /// How far in front of a seat his feet must be for him to sit down onto it: the seat's height
    /// decides how far his thighs fold, and so how far back his hips go. In metres.
    /// </summary>
    public float SitReach(float seatHeight) =>
        IsReady ? _thigh * Mathf.Sin(SitAngle(seatHeight) * Mathf.Deg2Rad) * _rig.lossyScale.y : 0.25f;

    // ------------------------------------------------------------------ building the joints

    private void BuildRig()
    {
        Transform body = GuardLimbAnimator.FindJoint(transform, "Body");
        Transform legLeft = GuardLimbAnimator.FindJoint(transform, "Leg_L");
        Transform legRight = GuardLimbAnimator.FindJoint(transform, "Leg_R");
        Transform headPart = GuardLimbAnimator.FindJoint(transform, "Head");
        if (body == null || legLeft == null || legRight == null || headPart == null) return; // no model: nothing to pose
        if (!TryRigBounds(body.parent, legLeft, out Bounds left) || !TryRigBounds(body.parent, legRight, out Bounds right)
            || !TryRigBounds(body.parent, headPart, out Bounds headBox)) return;

        _rig = body.parent;
        var parts = new List<Transform>();
        foreach (Transform part in _rig) parts.Add(part);

        // Where the joints go, read off the model: the hip a little below the top of the trouser
        // leg, the knee just under halfway down it, the ankle at its bottom.
        float legLength = left.size.y;
        float hipY = left.max.y - 0.06f * legLength;
        float kneeY = left.min.y + 0.47f * legLength;
        float ankleY = left.min.y;
        float floorY = _rig.InverseTransformPoint(transform.position).y;
        _thigh = hipY - kneeY;
        _shin = kneeY - ankleY;
        _ankleHeight = ankleY - floorY;
        _seatPad = left.size.z * 0.46f;
        _leftSide = left.center.x < right.center.x ? -1f : 1f;

        _hips = MakeJoint("Joint_Hips", _rig, new Vector3((left.center.x + right.center.x) * 0.5f, hipY, left.center.z));
        _torso = MakeJoint("Joint_Torso", _hips, _hips.localPosition);
        _head = MakeJoint("Joint_Head", _torso,
            new Vector3(headBox.center.x, headBox.min.y + 0.07f * headBox.size.y, headBox.center.z));
        _thighLeft = MakeJoint("Joint_Thigh_L", _hips, new Vector3(left.center.x, hipY, left.center.z));
        _shinLeft = MakeJoint("Joint_Shin_L", _thighLeft, new Vector3(left.center.x, kneeY, left.center.z));
        _footLeft = MakeJoint("Joint_Foot_L", _shinLeft, new Vector3(left.center.x, ankleY, left.center.z));
        _thighRight = MakeJoint("Joint_Thigh_R", _hips, new Vector3(right.center.x, hipY, right.center.z));
        _shinRight = MakeJoint("Joint_Shin_R", _thighRight, new Vector3(right.center.x, kneeY, right.center.z));
        _footRight = MakeJoint("Joint_Foot_R", _shinRight, new Vector3(right.center.x, ankleY, right.center.z));
        _hipsRest = _hips.localPosition;

        // Arms: a joint at each shoulder and each elbow, read off the model's own shoulder and elbow parts.
        if (TryPartBounds("Shoulder_L", out Bounds shoulderLeft) && TryPartBounds("Elbow_L", out Bounds elbowLeft)
            && TryPartBounds("Shoulder_R", out Bounds shoulderRight) && TryPartBounds("Elbow_R", out Bounds elbowRight))
        {
            _armLeft = MakeJoint("Joint_Arm_L", _torso, shoulderLeft.center);
            _forearmLeft = MakeJoint("Joint_Forearm_L", _armLeft, elbowLeft.center);
            _armRight = MakeJoint("Joint_Arm_R", _torso, shoulderRight.center);
            _forearmRight = MakeJoint("Joint_Forearm_R", _armRight, elbowRight.center);
            _armsSwing = true;
        }

        _kneesBend = true;
        foreach (Transform part in parts)
        {
            bool leftPart = part.name.EndsWith("_L");
            if (part == legLeft || part == legRight)
            {
                Transform thigh = part == legLeft ? _thighLeft : _thighRight;
                Transform shin = part == legLeft ? _shinLeft : _shinRight;
                if (!GiveKnee(part, thigh, shin, kneeY, 0.1f * legLength)) _kneesBend = false;
                part.SetParent(thigh, true);
            }
            else if (part.name.StartsWith("Cuff_")) part.SetParent(leftPart ? _shinLeft : _shinRight, true);
            else if (StartsWithAny(part.name, FootParts)) part.SetParent(leftPart ? _footLeft : _footRight, true);
            else if (Array.IndexOf(HeadParts, part.name) >= 0) part.SetParent(_head, true);
            else if (_armsSwing && StartsWithAny(part.name, UpperArmParts)) part.SetParent(leftPart ? _armLeft : _armRight, true);
            else if (_armsSwing && StartsWithAny(part.name, ForearmParts)) part.SetParent(leftPart ? _forearmLeft : _forearmRight, true);
            else part.SetParent(_torso, true); // body, collar, shoulders, pockets
        }

        if (!_kneesBend)
            Debug.LogWarning("[PrisonerAnimator] The prisoner's leg meshes can't be read, so his knees won't bend.", this);
        IsReady = true;
    }

    /// <summary>Makes an empty joint at a position given in the model's own space, then hangs it under its parent joint.</summary>
    private Transform MakeJoint(string jointName, Transform parent, Vector3 rigPosition)
    {
        Transform joint = new GameObject(jointName).transform;
        joint.SetParent(_rig, false);
        joint.localPosition = rigPosition;
        if (parent != _rig) joint.SetParent(parent, true);
        return joint;
    }

    /// <summary>
    /// Swaps a one-piece trouser leg for a copy that follows two joints: everything above the knee
    /// goes with the thigh, everything below with the shin, blending across the knee.
    /// Returns false (and leaves the leg stiff) if the mesh can't be read.
    /// </summary>
    private bool GiveKnee(Transform part, Transform thigh, Transform shin, float kneeY, float blend)
    {
        var filter = part.GetComponent<MeshFilter>();
        var solid = part.GetComponent<MeshRenderer>();
        Mesh source = filter != null ? filter.sharedMesh : null;
        if (source == null || solid == null || !source.isReadable) return false;

        Matrix4x4 toRig = _rig.worldToLocalMatrix * part.localToWorldMatrix;
        if (!BendingLegs.TryGetValue(source, out Mesh bending) || bending == null)
        {
            bending = Instantiate(source);
            bending.name = source.name + "_Bending";
            bending.hideFlags = HideFlags.HideAndDontSave;

            Vector3[] vertices = bending.vertices;
            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                float below = Mathf.InverseLerp(kneeY + blend, kneeY - blend, toRig.MultiplyPoint3x4(vertices[i]).y);
                weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - below, boneIndex1 = 1, weight1 = below };
            }
            bending.boneWeights = weights;
            bending.bindposes = new[]
            {
                thigh.worldToLocalMatrix * part.localToWorldMatrix,
                shin.worldToLocalMatrix * part.localToWorldMatrix,
            };
            BendingLegs[source] = bending;
        }

        var holder = new GameObject(part.name + "_Bending");
        holder.transform.SetParent(part, false);
        var skinned = holder.AddComponent<SkinnedMeshRenderer>();
        skinned.sharedMesh = bending;
        skinned.bones = new[] { thigh, shin };
        skinned.rootBone = thigh;
        skinned.sharedMaterials = solid.sharedMaterials;
        skinned.updateWhenOffscreen = true; // the bones move it, so let Unity keep its bounds right
        solid.enabled = false;
        return true;
    }

    /// <summary>The space one of the model's parts takes up, by the part's name. False if there is no such part.</summary>
    private bool TryPartBounds(string partName, out Bounds bounds)
    {
        bounds = default;
        Transform part = GuardLimbAnimator.FindJoint(transform, partName);
        return part != null && TryRigBounds(_rig, part, out bounds);
    }

    /// <summary>The space a part's mesh takes up, measured in the model root's own space.</summary>
    private static bool TryRigBounds(Transform rig, Transform part, out Bounds bounds)
    {
        bounds = default;
        var filter = part.GetComponent<MeshFilter>();
        if (rig == null || filter == null || filter.sharedMesh == null) return false;

        Matrix4x4 toRig = rig.worldToLocalMatrix * part.localToWorldMatrix;
        Bounds mesh = filter.sharedMesh.bounds;
        bounds = new Bounds(toRig.MultiplyPoint3x4(mesh.center), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            var offset = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
            bounds.Encapsulate(toRig.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, offset)));
        }
        return true;
    }

    private static bool StartsWithAny(string text, string[] starts)
    {
        foreach (string start in starts)
            if (text.StartsWith(start)) return true;
        return false;
    }

    // ------------------------------------------------------------------ posing

    private void LateUpdate()
    {
        if (!IsReady) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // the game is frozen (caught screen)

        Vector3 moved = transform.position - _lastPosition;
        _lastPosition = transform.position;
        moved.y = 0f;
        // The cap keeps a jump to a new spot from showing up as a burst of sprinting.
        float measured = Mathf.Min(moved.magnitude / dt, Mathf.Max(fullStrideSpeed * 3f, runSpeed * 1.3f));
        Speed = Mathf.Lerp(Speed, measured, 1f - Mathf.Exp(-10f * dt));

        float hurry = Mathf.InverseLerp(fullStrideSpeed, fullStrideSpeed * 2f, Speed);
        // Above a hurried walk the run takes over.
        float runFrom = fullStrideSpeed * 2f;
        RunAmount = runSpeed > runFrom ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(runFrom, runSpeed, Speed)) : 0f;
        float stride = Mathf.Max(0.1f, Mathf.Lerp(strideLength * Mathf.Lerp(1f, 1.35f, hurry), runStrideLength, RunAmount));
        _phase = Mathf.Repeat(_phase + Speed / stride * TwoPi * dt, TwoPi);
        _idleTime += dt;

        // A foot comes down each time the cycle passes a quarter or three-quarter turn.
        int halfCycle = Mathf.FloorToInt(Mathf.Repeat(_phase - Mathf.PI * 0.5f, TwoPi) / Mathf.PI);
        if (halfCycle != _lastHalfCycle)
        {
            if (_lastHalfCycle >= 0 && Speed > 0.2f)
            {
                onFootstep?.Invoke();
                AnyFootstep?.Invoke(this);
            }
            _lastHalfCycle = halfCycle;
        }

        _headYaw = Mathf.MoveTowards(_headYaw, _lookYaw, headTurnSpeed * dt);
        _headPitch = Mathf.MoveTowards(_headPitch, _lookPitch, headTurnSpeed * dt);

        if (_stretch >= 0f)
        {
            _stretch += dt / Mathf.Max(0.2f, stretchSeconds);
            if (_stretch >= 1f) _stretch = -1f;
        }

        Pose(hurry);
    }

    /// <summary>
    /// Sets every joint for this moment. Angles are around his left-right axis; for a limb that hangs
    /// down a positive angle swings it backwards, and for the upper body a positive angle leans it forward.
    /// </summary>
    private void Pose(float hurry)
    {
        float moving = Mathf.Clamp01(Speed / Mathf.Max(0.01f, fullStrideSpeed)); // 0 standing .. 1 walking
        float run = RunAmount;                                                    // 0 walking .. 1 running
        float still = 1f - moving;
        float sit = Mathf.Clamp01(SitAmount);
        float s = Mathf.Sin(_phase);
        float c = Mathf.Cos(_phase);

        // Walking: the legs swing in opposite directions, and a knee bends while its leg comes forward.
        // Running is the same with a longer swing and the heel kicking up behind.
        float swing = Mathf.Lerp(legSwing * moving * Mathf.Lerp(1f, 1.2f, hurry), runLegSwing, run);
        float bend = _kneesBend ? Mathf.Lerp(kneeBend * moving, runKneeBend, run) : 0f;
        float leftThigh = -swing * s, leftKnee = bend * Mathf.Max(0f, c);
        float rightThigh = swing * s, rightKnee = bend * Mathf.Max(0f, -c);
        // Lower the hips until the leg that reaches further down has its ankle back at standing height.
        // At a run only most of the way, so that between steps both feet are just off the floor.
        float walkDrop = (_thigh + _shin - Mathf.Max(LegReach(leftThigh, leftKnee), LegReach(rightThigh, rightKnee)))
            * Mathf.Lerp(1f, 0.7f, run);

        // Sitting: the thighs fold forward and the shins stay upright, so the feet stay planted
        // while the hips go back and down onto the seat.
        float fold = _kneesBend ? SitAngle(SeatHeight) * sit : 0f;
        float foldRadians = fold * Mathf.Deg2Rad;
        Vector3 seatShift = new Vector3(0f, -_thigh * (1f - Mathf.Cos(foldRadians)), -_thigh * Mathf.Sin(foldRadians));

        _hips.localPosition = _hipsRest + seatShift + Vector3.down * walkDrop;

        Turn(_thighLeft, leftThigh - fold);
        Turn(_shinLeft, leftKnee + fold);
        // The feet undo the leg's tilt so the soles stay flat. At a run the foot that kicks up behind trails toes-down.
        float footFollows = 1f - 0.45f * run;
        Turn(_footLeft, -(leftThigh + leftKnee * footFollows));
        Turn(_thighRight, rightThigh - fold);
        Turn(_shinRight, rightKnee + fold);
        Turn(_footRight, -(rightThigh + rightKnee * footFollows));

        // Arms: in the pockets, as modelled, until he runs. Then the elbows bend and each arm swings opposite its own leg.
        if (_armsSwing)
        {
            float pump = runArmSwing * run * s;
            float elbow = runElbowBend * run;
            float outward = RunForearmOut * run * _leftSide; // modelled, the forearms angle in towards the pockets
            Turn(_armLeft, pump);
            _forearmLeft.localRotation = Quaternion.Euler(-elbow, outward, 0f);
            Turn(_armRight, -pump);
            _forearmRight.localRotation = Quaternion.Euler(-elbow, -outward, 0f);
        }

        // Upper body: the seated lean (with an extra bow forward while getting down or up), a slight
        // lean into a hurried walk, breathing, and the stretch.
        float stretch = _stretch >= 0f ? Mathf.Sin(_stretch * Mathf.PI) : 0f;
        stretch *= stretch;
        float breath = Mathf.Sin(_idleTime * TwoPi * 0.22f) * breathing * still;
        float lean = SeatLean * sit + 18f * Mathf.Sin(sit * Mathf.PI) + 5f * hurry * moving + runLean * run + breath - stretchLean * stretch;
        float twist = shoulderSway * Mathf.Lerp(1f, 1.6f, run) * s * moving * _leftSide; // the shoulder opposite the leading leg comes forward
        float roll = Mathf.Sin(_idleTime * TwoPi * 0.08f) * weightShift * still * (1f - sit);
        _torso.localRotation = Quaternion.Euler(lean, twist, roll);

        // The head undoes most of the body's lean so he keeps looking ahead, then looks where he was told.
        _head.localRotation = Quaternion.Euler(
            _headPitch - (lean - breath) * 0.8f - stretchHeadTilt * stretch, _headYaw - twist, -roll * 0.5f);
    }

    private static void Turn(Transform joint, float angle) => joint.localRotation = Quaternion.Euler(angle, 0f, 0f);

    /// <summary>How far below the hip the ankle is for the given thigh and knee angles (degrees), in model units.</summary>
    private float LegReach(float thigh, float knee) =>
        _thigh * Mathf.Cos(thigh * Mathf.Deg2Rad) + _shin * Mathf.Cos((thigh + knee) * Mathf.Deg2Rad);

    /// <summary>
    /// How far the thighs fold forward (degrees from hanging straight down) to sit on a seat of this
    /// height with the shins upright and the feet flat on the floor. A low seat folds them almost
    /// level; on a high one, such as the edge of a bunk, he only perches.
    /// </summary>
    private float SitAngle(float seatHeight)
    {
        float hip = seatHeight / Mathf.Max(0.001f, _rig.lossyScale.y) + _seatPad; // hip joint above the floor, model units
        float cos = (hip - _ankleHeight - _shin) / Mathf.Max(0.001f, _thigh);
        return Mathf.Clamp(Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg, 15f, 85f);
    }
}
