using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Genera el modelo de pared con puerta para el tablero a partir del asset importado
// (WallDoor/kremnica_stena_final.obj). Ese modelo es un escaneo de 3 casillas de ancho y
// solo tiene cara frontal, así que aquí:
//  1. Se recorta la franja de la puerta al ancho de una pared del tablero.
//  2. Se escala a la altura y grosor de las paredes del tablero.
//  3. Se refleja para que la puerta también se vea desde el otro lado, y se tapan
//     la parte de arriba y los costados.
// Se vuelve a generar desde el menú Tools > Flash Point > Generar pared con puerta.
public static class DoorWallGenerator
{
    public const string SourcePath = "Assets/Environment/Imports/WallDoor/source/final/kremnica_stena_final.obj";
    public const string MeshPath = "Assets/Environment/Board/DoorWall.asset";

    // Medidas de las paredes del tablero (en metros del mundo)
    private const float WallWidth = 2.585f;
    private const float WallHeight = 3.59f;
    private const float WallThickness = 0.25f;

    // Profundidad (z del modelo original) donde se refleja la cara frontal para hacer la trasera
    private const float MirrorZ = 8.9f;

    [MenuItem("Tools/Flash Point/Generar pared con puerta")]
    public static Mesh Generate()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(SourcePath);
        bool wasReadable = importer.isReadable;
        if (!wasReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        try
        {
            Mesh src = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath).GetComponentInChildren<MeshFilter>().sharedMesh;
            return Build(src);
        }
        finally
        {
            if (!wasReadable)
            {
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }
    }

    private static Mesh Build(Mesh src)
    {
        Vector3[] sv = src.vertices;
        Vector3[] sn = src.normals;
        Vector2[] su = src.uv;
        int[] st = src.triangles;
        Bounds b = src.bounds;

        // La puerta está metida hacia adentro (z menor que la cara de la pared)
        float frontZ = b.max.z;
        float doorMinX = float.MaxValue, doorMaxX = float.MinValue;
        for (int i = 0; i < sv.Length; i++)
        {
            if (sv[i].z < 12.7f && sv[i].z > MirrorZ && sv[i].y > b.min.y + 5f)
            {
                doorMinX = Mathf.Min(doorMinX, sv[i].x);
                doorMaxX = Mathf.Max(doorMaxX, sv[i].x);
            }
        }
        float doorCenter = (doorMinX + doorMaxX) * 0.5f;

        float scale = WallHeight / b.size.y;
        float halfStrip = WallWidth * 0.5f / scale;
        float clipMin = doorCenter - halfStrip;
        float clipMax = doorCenter + halfStrip;

        // Cara frontal típica de la pared (sin contar salientes), para el grosor
        float wallFaceZ = 16.6f;
        float zScale = (WallThickness * 0.5f) / ((wallFaceZ - MirrorZ) * scale);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        float topY = float.MinValue;
        Vector2 capUV = Vector2.zero;
        float capUVBest = float.MinValue;

        // 1) Recorte de la franja de la puerta
        var poly = new List<Vert>(8);
        var tmp = new List<Vert>(8);
        for (int t = 0; t < st.Length; t += 3)
        {
            poly.Clear();
            for (int k = 0; k < 3; k++)
            {
                int i = st[t + k];
                poly.Add(new Vert(sv[i], sn[i], su[i]));
            }

            ClipAxis(poly, tmp, clipMin, true);
            ClipAxis(tmp, poly, clipMax, false);
            if (poly.Count < 3) continue;

            int start = verts.Count;
            foreach (Vert v in poly)
            {
                Vector3 p = Transform(v.pos, doorCenter, b.min.y, scale, zScale);
                verts.Add(p);
                norms.Add(new Vector3(v.normal.x, v.normal.y, v.normal.z / zScale).normalized);
                uvs.Add(v.uv);
                topY = Mathf.Max(topY, p.y);

                // Guarda una zona de la textura de la pared (arriba, lejos de la puerta) para las tapas
                if (v.pos.z > 13.7f && v.pos.y > capUVBest)
                {
                    capUVBest = v.pos.y;
                    capUV = v.uv;
                }
            }
            for (int k = 1; k < poly.Count - 1; k++)
            {
                tris.Add(start); tris.Add(start + k); tris.Add(start + k + 1);
            }
        }

        // 2) Cara trasera: copia de la frontal girada 180° en Y (el giro conserva el orden
        //    de los triángulos, así que la copia ya mira hacia atrás)
        int frontVerts = verts.Count;
        int frontTris = tris.Count;
        for (int i = 0; i < frontVerts; i++)
        {
            Vector3 p = verts[i];
            verts.Add(new Vector3(-p.x, p.y, -p.z));
            Vector3 n = norms[i];
            norms.Add(new Vector3(-n.x, n.y, -n.z));
            uvs.Add(uvs[i]);
        }
        for (int i = 0; i < frontTris; i += 3)
        {
            tris.Add(tris[i] + frontVerts);
            tris.Add(tris[i + 1] + frontVerts);
            tris.Add(tris[i + 2] + frontVerts);
        }

        // 3) Tapas (arriba y costados) con un pedazo liso de la textura de la pared
        float hw = WallWidth * 0.5f;
        float hz = WallThickness * 0.5f;
        Vector2 uvA = capUV, uvB = capUV + new Vector2(0.01f, 0f), uvC = capUV + new Vector2(0.01f, -0.01f), uvD = capUV + new Vector2(0f, -0.01f);
        AddQuad(verts, norms, uvs, tris, Vector3.up,
            new Vector3(-hw, topY, -hz), new Vector3(hw, topY, -hz), new Vector3(hw, topY, hz), new Vector3(-hw, topY, hz),
            uvA, uvB, uvC, uvD);
        AddQuad(verts, norms, uvs, tris, Vector3.right,
            new Vector3(hw, 0f, -hz), new Vector3(hw, topY, -hz), new Vector3(hw, topY, hz), new Vector3(hw, 0f, hz),
            uvA, uvB, uvC, uvD);
        AddQuad(verts, norms, uvs, tris, Vector3.left,
            new Vector3(-hw, 0f, -hz), new Vector3(-hw, topY, -hz), new Vector3(-hw, topY, hz), new Vector3(-hw, 0f, hz),
            uvA, uvB, uvC, uvD);

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "DoorWall";
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, MeshPath);
        else EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();

        Debug.Log($"Pared con puerta generada en {MeshPath} ({verts.Count} vértices, alto {topY:F2})");
        return mesh;
    }

    // Pasa del espacio del modelo original a metros, con la puerta centrada en x = 0,
    // la base en y = 0 y el grosor centrado en z = 0.
    private static Vector3 Transform(Vector3 p, float centerX, float minY, float scale, float zScale)
    {
        return new Vector3((p.x - centerX) * scale, (p.y - minY) * scale, (p.z - MirrorZ) * scale * zScale);
    }

    private struct Vert
    {
        public Vector3 pos;
        public Vector3 normal;
        public Vector2 uv;
        public Vert(Vector3 p, Vector3 n, Vector2 u) { pos = p; normal = n; uv = u; }

        public static Vert Lerp(Vert a, Vert b, float t)
        {
            return new Vert(Vector3.Lerp(a.pos, b.pos, t), Vector3.Lerp(a.normal, b.normal, t).normalized, Vector2.Lerp(a.uv, b.uv, t));
        }
    }

    // Recorte Sutherland-Hodgman contra el plano x = limit (keepAbove: se queda con x >= limit)
    private static void ClipAxis(List<Vert> input, List<Vert> output, float limit, bool keepAbove)
    {
        output.Clear();
        int n = input.Count;
        for (int i = 0; i < n; i++)
        {
            Vert a = input[i];
            Vert b = input[(i + 1) % n];
            bool aIn = keepAbove ? a.pos.x >= limit : a.pos.x <= limit;
            bool bIn = keepAbove ? b.pos.x >= limit : b.pos.x <= limit;

            if (aIn) output.Add(a);
            if (aIn != bIn)
            {
                float t = (limit - a.pos.x) / (b.pos.x - a.pos.x);
                output.Add(Vert.Lerp(a, b, t));
            }
        }
    }

    private static void AddQuad(List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int> t, Vector3 normal,
                                Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                                Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int s = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        for (int i = 0; i < 4; i++) n.Add(normal);
        u.Add(ua); u.Add(ub); u.Add(uc); u.Add(ud);
        AddTri(v, t, s, s + 1, s + 2, normal);
        AddTri(v, t, s, s + 2, s + 3, normal);
    }

    private static void AddTri(List<Vector3> v, List<int> t, int a, int b, int c, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), normal) < 0f)
        {
            (b, c) = (c, b);
        }
        t.Add(a); t.Add(b); t.Add(c);
    }
}
