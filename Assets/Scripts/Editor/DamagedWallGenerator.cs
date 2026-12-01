using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Genera el modelo de la pared dañada (vida = 1) con las mismas medidas, material y
// atlas de UVs que la pared original (Modular_Stained_Pillar_Kit_vlvnbdcdw_Mid):
// una pared partida con la parte de arriba rota y algunos escombros en el piso.
// Se vuelve a generar desde el menú Tools > Flash Point > Generar pared dañada.
public static class DamagedWallGenerator
{
    public const string MeshPath = "Assets/Environment/Board/DamagedWall.asset";

    // Medidas de la malla original (espacio local)
    private const float HalfWidth = 0.39f;
    private const float FrontZ = 0.155f;
    private const float BackZ = -0.157f;

    // Escala con la que se usan las paredes en el tablero. Se usa para que los
    // escombros no salgan estirados al aplicarles la escala de la pared.
    private static readonly Vector3 WallScale = new Vector3(3.232f, 1.434f, 0.78f);

    // Silueta de la pared rota vista de frente (en sentido antihorario).
    private static readonly Vector2[] Profile =
    {
        new Vector2(-HalfWidth, 0f),
        new Vector2( HalfWidth, 0f),
        new Vector2( HalfWidth, 0.95f),
        new Vector2( 0.31f, 1.04f),
        new Vector2( 0.25f, 0.86f),
        new Vector2( 0.19f, 1.10f),
        new Vector2( 0.11f, 1.30f),
        new Vector2( 0.05f, 1.21f),
        new Vector2(-0.02f, 1.47f),
        new Vector2(-0.09f, 1.39f),
        new Vector2(-0.15f, 1.66f),
        new Vector2(-0.21f, 1.57f),
        new Vector2(-0.27f, 1.86f),
        new Vector2(-0.33f, 1.79f),
        new Vector2(-HalfWidth, 2.06f),
    };

    // Mapeo de las caras frontal y trasera dentro del atlas de la textura original
    private static Vector2 FrontUV(float x, float y) => new Vector2(0.3695f - 0.305f * x, 0.305f * y);
    private static Vector2 BackUV(float x, float y) => new Vector2(0.121f - 0.305f * x, 0.768f - 0.305f * y);

    [MenuItem("Tools/Flash Point/Generar pared dañada")]
    public static Mesh Generate()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        BuildBrokenSlab(verts, uvs, tris);
        BuildRubble(verts, uvs, tris, new System.Random(7));

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();

        mesh.Clear();
        mesh.name = "DamagedWall";
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, MeshPath);
        else EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();

        Debug.Log($"Pared dañada generada en {MeshPath} ({verts.Count} vértices)");
        return mesh;
    }

    // Losa con la silueta rota, extruida al grosor de la pared
    private static void BuildBrokenSlab(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        List<int> ears = Triangulate(Profile);
        int n = Profile.Length;

        // Cara frontal
        int b = verts.Count;
        foreach (Vector2 p in Profile)
        {
            verts.Add(new Vector3(p.x, p.y, FrontZ));
            uvs.Add(FrontUV(p.x, p.y));
        }
        for (int i = 0; i < ears.Count; i += 3)
            AddTri(verts, tris, b + ears[i], b + ears[i + 1], b + ears[i + 2], Vector3.forward);

        // Cara trasera
        b = verts.Count;
        foreach (Vector2 p in Profile)
        {
            verts.Add(new Vector3(p.x, p.y, BackZ));
            uvs.Add(BackUV(p.x, p.y));
        }
        for (int i = 0; i < ears.Count; i += 3)
            AddTri(verts, tris, b + ears[i], b + ears[i + 1], b + ears[i + 2], Vector3.back);

        // Bordes (incluye los bordes rotos de arriba)
        float u0 = 0.27f;
        float u1 = u0 + 0.305f * (FrontZ - BackZ);
        for (int i = 0; i < n; i++)
        {
            Vector2 p = Profile[i];
            Vector2 q = Profile[(i + 1) % n];
            Vector2 d = q - p;
            Vector3 normal = new Vector3(d.y, -d.x, 0f).normalized;
            float v1 = 0.05f + 0.305f * d.magnitude;

            int s = verts.Count;
            verts.Add(new Vector3(p.x, p.y, FrontZ)); uvs.Add(new Vector2(u1, 0.05f));
            verts.Add(new Vector3(q.x, q.y, FrontZ)); uvs.Add(new Vector2(u1, v1));
            verts.Add(new Vector3(q.x, q.y, BackZ));  uvs.Add(new Vector2(u0, v1));
            verts.Add(new Vector3(p.x, p.y, BackZ));  uvs.Add(new Vector2(u0, 0.05f));
            AddQuad(verts, tris, s, s + 1, s + 2, s + 3, normal);
        }
    }

    // Pedazos de concreto tirados a los lados de la pared
    private static void BuildRubble(List<Vector3> verts, List<Vector2> uvs, List<int> tris, System.Random rng)
    {
        const int count = 10;
        for (int i = 0; i < count; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float size = 0.10f + 0.16f * Rand(rng);
            // Posición en unidades del mundo, relativas a la base de la pared
            float x = Mathf.Lerp(-1.15f, 1.15f, (i + Rand(rng)) / count);
            float z = side * (0.17f + 0.28f * Rand(rng));
            AddChunk(verts, uvs, tris, new Vector3(x, 0.06f, z), size, rng);
        }
    }

    private static void AddChunk(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
                                 Vector3 basePos, float size, System.Random rng)
    {
        float angle = Rand(rng) * 360f;
        Quaternion rot = Quaternion.Euler(0f, angle, 0f);
        float height = size * (0.45f + 0.4f * Rand(rng));

        // 8 esquinas deformadas de una caja (bit0 = x, bit1 = y, bit2 = z)
        var corners = new Vector3[8];
        for (int c = 0; c < 8; c++)
        {
            float sx = (c & 1) == 0 ? -1f : 1f;
            float sy = (c & 2) == 0 ? 0f : 1f;
            float sz = (c & 4) == 0 ? -1f : 1f;
            Vector3 local = new Vector3(
                sx * size * 0.5f * (0.7f + 0.6f * Rand(rng)),
                sy * height * (0.6f + 0.6f * Rand(rng)),
                sz * size * 0.5f * (0.7f + 0.6f * Rand(rng)));
            corners[c] = basePos + rot * local;
        }

        Vector3 center = Vector3.zero;
        foreach (Vector3 c in corners) center += c;
        center /= 8f;

        int[][] faces =
        {
            new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 },
            new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 },
            new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 },
        };

        foreach (int[] f in faces)
        {
            Vector3 faceCenter = (corners[f[0]] + corners[f[1]] + corners[f[2]] + corners[f[3]]) / 4f;
            Vector3 normal = (faceCenter - center).normalized;

            // Proyección plana para las UVs, en unidades del mundo
            Vector3 axisA = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.7f ? Vector3.forward : Vector3.up).normalized;
            Vector3 axisB = Vector3.Cross(normal, axisA);

            int s = verts.Count;
            foreach (int idx in f)
            {
                Vector3 w = corners[idx];
                verts.Add(new Vector3(w.x / WallScale.x, w.y / WallScale.y, w.z / WallScale.z));
                Vector3 rel = w - faceCenter;
                uvs.Add(new Vector2(0.30f + 0.305f * Vector3.Dot(rel, axisA), 0.30f + 0.305f * Vector3.Dot(rel, axisB)));
            }

            Vector3 localNormal = new Vector3(normal.x * WallScale.x, normal.y * WallScale.y, normal.z * WallScale.z);
            AddQuad(verts, tris, s, s + 1, s + 2, s + 3, localNormal);
        }
    }

    private static float Rand(System.Random rng) => (float)rng.NextDouble();

    private static void AddQuad(List<Vector3> v, List<int> t, int a, int b, int c, int d, Vector3 normal)
    {
        AddTri(v, t, a, b, c, normal);
        AddTri(v, t, a, c, d, normal);
    }

    // Agrega un triángulo orientado para que su cara visible apunte hacia "normal"
    private static void AddTri(List<Vector3> v, List<int> t, int a, int b, int c, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), normal) < 0f)
        {
            (b, c) = (c, b);
        }
        t.Add(a); t.Add(b); t.Add(c);
    }

    // Triangulación por "ear clipping" de un polígono simple en sentido antihorario
    private static List<int> Triangulate(Vector2[] p)
    {
        var idx = new List<int>();
        for (int i = 0; i < p.Length; i++) idx.Add(i);
        var result = new List<int>();

        int guard = 0;
        while (idx.Count > 3 && guard++ < 1000)
        {
            bool clipped = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int a = idx[(i + idx.Count - 1) % idx.Count];
                int b = idx[i];
                int c = idx[(i + 1) % idx.Count];
                if (Cross(p[b] - p[a], p[c] - p[b]) <= 0f) continue; // vértice cóncavo

                bool inside = false;
                foreach (int j in idx)
                {
                    if (j == a || j == b || j == c) continue;
                    if (PointInTriangle(p[j], p[a], p[b], p[c])) { inside = true; break; }
                }
                if (inside) continue;

                result.Add(a); result.Add(b); result.Add(c);
                idx.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break;
        }

        if (idx.Count == 3) result.AddRange(idx);
        return result;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        return Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;
    }
}
