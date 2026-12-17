using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The look of the rubbish the player takes from the bin and throws: a ball of crumpled paper.
/// The shape is made in code (a small ball of flat facets, pushed in unevenly so it looks creased),
/// so there is no model file to import or wire up.
/// </summary>
public static class PaperBall
{
    public const string MeshName = "PaperBall";
    // Three shades of the same paper: the outside of the ball, the sides of its folds, and deep in the creases.
    // The creases are darker in the paint itself, so the ball still looks crumpled in flat or very bright light.
    public static readonly Color[] PaperColours =
    {
        new Color(1.00f, 0.98f, 0.93f),
        new Color(0.88f, 0.86f, 0.82f),
        new Color(0.70f, 0.68f, 0.65f),
    };

    private const int Seed = 583;
    private const float DeepestCrease = 0.36f;   // how far in the deepest fold goes, as a share of the radius
    private const float Skew = 0.16f;            // how far facets are pushed sideways, to break up the even pattern
    private const float DarkShare = 0.16f;       // share of the facets painted as deep crease
    private const float MidShare = 0.30f;        // share painted as the side of a fold

    private static Mesh _mesh;
    private static Material[] _paper;

    /// <summary>The crumpled-ball mesh, 1 unit across like Unity's own sphere, so the sphere collider still fits it.</summary>
    public static Mesh Mesh
    {
        get
        {
            if (_mesh == null) _mesh = Build();
            return _mesh;
        }
    }

    /// <summary>
    /// Makes a paper ball of the given width in metres. It starts as Unity's sphere, so it comes with a
    /// sphere collider; the shape and the material are replaced.
    /// </summary>
    public static GameObject Create(string name, float diameter)
    {
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = name;
        ball.transform.localScale = Vector3.one * diameter;
        ball.GetComponent<MeshFilter>().sharedMesh = Mesh;

        Renderer renderer = ball.GetComponent<Renderer>();
        if (_paper == null || _paper[0] == null)
        {
            // Made once and shared by every ball.
            _paper = new Material[PaperColours.Length];
            for (int i = 0; i < _paper.Length; i++)
            {
                Material paper = NewPaper(renderer);
                paper.name = "Paper_" + i;
                paper.hideFlags = HideFlags.HideAndDontSave;
                paper.color = PaperColours[i];
                if (paper.HasProperty("_Smoothness")) paper.SetFloat("_Smoothness", 0.05f);   // paper is matt
                if (paper.HasProperty("_Metallic")) paper.SetFloat("_Metallic", 0f);
                _paper[i] = paper;
            }
        }
        renderer.sharedMaterials = _paper;
        return ball;
    }

    // The shaders the paper can use, best first. They are asked for by name because the sphere's own
    // material cannot be trusted: in the editor Unity gives its sphere the project's (URP) default
    // material, but in a built game it gives it the built-in one, which URP cannot draw, and the ball
    // came out bright purple in the exe. URP/Lit is in every build of this game, because the level's
    // own materials use it.
    private static readonly string[] PaperShaders =
    {
        "Universal Render Pipeline/Lit",
        "Universal Render Pipeline/Simple Lit",
        "Universal Render Pipeline/Unlit",
    };

    private static Material NewPaper(Renderer sphere)
    {
        foreach (string shaderName in PaperShaders)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null && shader.isSupported) return new Material(shader);
        }
        return new Material(sphere.sharedMaterial);   // not a URP project: the sphere's own material is the right one
    }

    private static Mesh Build()
    {
        // A ball made of 320 triangles: a 20-sided shape with every side split in four, twice.
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var points = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;
        var faces = new List<int>
        {
            0, 11, 5,  0, 5, 1,  0, 1, 7,  0, 7, 10,  0, 10, 11,
            1, 5, 9,  5, 11, 4,  11, 10, 2,  10, 7, 6,  7, 1, 8,
            3, 9, 4,  3, 4, 2,  3, 2, 6,  3, 6, 8,  3, 8, 9,
            4, 9, 5,  2, 4, 11,  6, 2, 10,  8, 6, 7,  9, 8, 1,
        };
        for (int pass = 0; pass < 2; pass++)
        {
            var halfway = new Dictionary<long, int>();
            var split = new List<int>(faces.Count * 4);
            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                int ab = Halfway(points, halfway, a, b), bc = Halfway(points, halfway, b, c), ca = Halfway(points, halfway, c, a);
                split.AddRange(new[] { a, ab, ca,  b, bc, ab,  c, ca, bc,  ab, bc, ca });
            }
            faces = split;
        }

        // Crumple it: nudge every corner sideways and push it in by a different amount. The same seed
        // every time, so the ball looks the same in every run.
        var random = new System.Random(Seed);
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 nudge = new Vector3(Next(random) - 0.5f, Next(random) - 0.5f, Next(random) - 0.5f) * (2f * Skew);
            Vector3 direction = (points[i] + nudge).normalized;
            float fold = Next(random);
            points[i] = direction * (0.5f * (1f - DeepestCrease * fold * fold));
        }

        // Each triangle gets corners of its own, so every facet is flat and catches the light differently.
        int facetCount = faces.Count / 3;
        var vertices = new Vector3[faces.Count];
        for (int i = 0; i < faces.Count; i++) vertices[i] = points[faces[i]];

        // Shade each facet by how creased it is: deep in the ball, or tilted steeply away from the outside.
        var creased = new float[facetCount];
        var order = new int[facetCount];
        for (int f = 0; f < facetCount; f++)
        {
            Vector3 a = vertices[f * 3], b = vertices[f * 3 + 1], c = vertices[f * 3 + 2];
            Vector3 middle = (a + b + c) / 3f;
            Vector3 facing = Vector3.Cross(b - a, c - a).normalized;
            float depth = (0.5f - middle.magnitude) / (0.5f * DeepestCrease);
            float tilt = 1f - Mathf.Abs(Vector3.Dot(facing, middle.normalized));
            creased[f] = depth + tilt * 2.5f;
            order[f] = f;
        }
        System.Array.Sort(order, (x, y) => creased[y].CompareTo(creased[x]));   // most creased first
        int darkCount = Mathf.RoundToInt(facetCount * DarkShare), midCount = Mathf.RoundToInt(facetCount * MidShare);
        var shades = new[] { new List<int>(), new List<int>(), new List<int>() };
        for (int rank = 0; rank < facetCount; rank++)
        {
            int f = order[rank];
            List<int> shade = shades[rank < darkCount ? 2 : rank < darkCount + midCount ? 1 : 0];
            shade.Add(f * 3); shade.Add(f * 3 + 1); shade.Add(f * 3 + 2);
        }

        var mesh = new Mesh { name = MeshName, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices;
        mesh.subMeshCount = shades.Length;
        for (int i = 0; i < shades.Length; i++) mesh.SetTriangles(shades[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static float Next(System.Random random) => (float)random.NextDouble();

    private static int Halfway(List<Vector3> points, Dictionary<long, int> known, int a, int b)
    {
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        if (known.TryGetValue(key, out int index)) return index;
        points.Add(((points[a] + points[b]) * 0.5f).normalized);
        known[key] = points.Count - 1;
        return points.Count - 1;
    }
}
