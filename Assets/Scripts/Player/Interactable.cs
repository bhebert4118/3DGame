using System.Collections.Generic;
using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private Transform promptAnchor;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Collider interactionCollider;

    private Renderer[] renderers;
    private Collider[] colliders;

    public float InteractionDistance => interactionDistance;

    public Vector3 PromptPosition
    {
        get
        {
            if (promptAnchor != null) return promptAnchor.position;
            return VisualBounds.center;
        }
    }

    public Bounds InteractionBounds
    {
        get
        {
            RefreshColliders();
            bool found = false;
            Bounds result = new Bounds(transform.position, Vector3.zero);

            foreach (Collider target in colliders)
            {
                if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
                if (!found) { result = target.bounds; found = true; }
                else result.Encapsulate(target.bounds);
            }

            return found ? result : new Bounds(transform.position, Vector3.one * 0.5f);
        }
    }

    public Bounds VisualBounds
    {
        get
        {
            if (renderers == null || renderers.Length == 0) RefreshVisuals();

            bool found = false;
            Bounds result = new Bounds(transform.position, Vector3.zero);

            foreach (Renderer target in renderers)
            {
                if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
                if (!found) { result = target.bounds; found = true; }
                else result.Encapsulate(target.bounds);
            }

            return found ? result : InteractionBounds;
        }
    }

    public Vector3[] GetOutlineWorldPoints()
    {
        if (renderers == null || renderers.Length == 0) RefreshVisuals();
        var points = new List<Vector3>();

        foreach (Renderer target in renderers)
        {
            if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
            MeshFilter filter = target.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;

            if (mesh != null)
            {
                foreach (Vector3 vertex in mesh.vertices)
                    points.Add(target.transform.TransformPoint(vertex));
            }
            else
            {
                points.AddRange(BoundsCorners(target.bounds));
            }
        }

        return points.Count > 0 ? points.ToArray() : BoundsCorners(InteractionBounds);
    }

    private static Vector3[] BoundsCorners(Bounds bounds)
    {
        Vector3 min = bounds.min, max = bounds.max;
        return new[] {
            new Vector3(min.x,min.y,min.z), new Vector3(max.x,min.y,min.z),
            new Vector3(min.x,max.y,min.z), new Vector3(max.x,max.y,min.z),
            new Vector3(min.x,min.y,max.z), new Vector3(max.x,min.y,max.z),
            new Vector3(min.x,max.y,max.z), new Vector3(max.x,max.y,max.z)
        };
    }

    protected virtual void Awake()
    {
        RefreshVisuals();
    }

    /// <summary>
    /// Refresh the visible meshes and colliders. Some interactables build or
    /// instantiate their visual model at runtime, after Awake has first run.
    /// </summary>
    public void RefreshVisuals()
    {
        // Interactables may sit directly on a visible prop.
        // Use renderers on the prop as outline targets.
        Transform root = visualRoot != null ? visualRoot : transform;
        renderers = root.GetComponentsInChildren<Renderer>(false);
        RefreshColliders();
    }

    private void RefreshColliders()
    {
        if (interactionCollider != null)
        {
            colliders = new[] { interactionCollider };
            return;
        }

        colliders = GetComponentsInChildren<Collider>(false);
    }

    public void SetFocused(bool focused) { }

    public void Interact() => OnInteract();
    protected abstract void OnInteract();
}
