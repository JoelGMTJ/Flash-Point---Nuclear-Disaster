using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Genera los modelos de pared con puerta para el tablero a partir del asset importado
// (WallDoor/kremnica_stena_final.obj). Ese modelo es un escaneo de 3 casillas de ancho y
// solo tiene cara frontal, así que aquí:
//  1. Se recorta la franja de la puerta al ancho de una pared del tablero.
//  2. Se escala a la altura y grosor de las paredes del tablero.
//  3. Se copia girada 180° para que la puerta también se vea desde el otro lado, y se tapan
//     la parte de arriba y los costados.
// Genera dos modelos:
//  - DoorWall.asset: puerta cerrada.
//  - DoorWallOpen.asset: solo el marco con el hueco (la reja de metal desaparece).
//  - DoorWallDamaged.asset: puerta cerrada con la reja abollada y con hoyos (vida 1).
// Se vuelven a generar desde el menú Tools > Flash Point > Generar pared con puerta.
public static class DoorWallGenerator
{
    public const string SourcePath = "Assets/Environment/Imports/WallDoor/source/final/kremnica_stena_final.obj";
    public const string ClosedMeshPath = "Assets/Environment/Board/DoorWall.asset";
    public const string OpenMeshPath = "Assets/Environment/Board/DoorWallOpen.asset";
    public const string DamagedMeshPath = "Assets/Environment/Board/DoorWallDamaged.asset";

    // Medidas de las paredes del tablero (en metros del mundo)
    private const float WallWidth = 2.585f;
    private const float WallHeight = 3.59f;
    private const float WallThickness = 0.25f;

    // Medidas dentro del modelo original (sus unidades)
    private const float MirrorZ = 8.9f;      // Profundidad que queda en el centro del grosor
    private const float WallFaceZ = 16.6f;   // Cara frontal típica de la pared
    private const float RecessMaxZ = 12.5f;  // Lo que está más atrás de esto es el hueco de la puerta
    private static readonly Rect PanelArea = Rect.MinMaxRect(-21f, -41f, 49f, 37f); // Hoja de metal (x, y)
    private static readonly Rect DebrisArea = Rect.MinMaxRect(-5f, -45f, 15f, -31f); // Basura al pie de la puerta

    // Si es true, la puerta abierta muestra la reja girada sobre su bisagra.
    // Si es false, la reja simplemente desaparece y queda el marco limpio.
    private static readonly bool AddOpenLeaf = false;
    private const float LeafOpenAngle = 90f;

    [MenuItem("Tools/Flash Point/Generar pared con puerta")]
    public static void Generate()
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
            Build(src);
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

    private enum Part { Wall, Panel, Leaf }

    private static void Build(Mesh src)
    {
        Vector3[] sv = src.vertices;
        Vector3[] sn = src.normals;
        Vector2[] su = src.uv;
        int[] st = src.triangles;
        Bounds b = src.bounds;

        // Centro de la puerta: lo que está metido hacia adentro (z menor que la cara de la pared)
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
        float zScale = (WallThickness * 0.5f) / ((WallFaceZ - MirrorZ) * scale);

        var wall = new MeshData();   // Todo menos la hoja
        var panel = new MeshData();  // Hoja y lo que está en el hueco (solo puerta cerrada)
        var leaf = new MeshData();   // Hoja de metal (para ponerla abierta)

        float topY = float.MinValue;
        Vector2 capUV = Vector2.zero;
        float capUVBest = float.MinValue;

        var poly = new List<Vert>(8);
        var tmp = new List<Vert>(8);
        for (int t = 0; t < st.Length; t += 3)
        {
            Vector3 a = sv[st[t]], bb = sv[st[t + 1]], c = sv[st[t + 2]];
            Part part = Classify(a, bb, c);

            poly.Clear();
            for (int k = 0; k < 3; k++)
            {
                int i = st[t + k];
                poly.Add(new Vert(sv[i], sn[i], su[i]));
            }
            ClipAxis(poly, tmp, clipMin, true);
            ClipAxis(tmp, poly, clipMax, false);
            if (poly.Count < 3) continue;

            MeshData target = part == Part.Wall ? wall : panel;
            int start = target.verts.Count;
            int leafStart = leaf.verts.Count;
            foreach (Vert v in poly)
            {
                Vector3 p = ToBoard(v.pos, doorCenter, b.min.y, scale, zScale);
                Vector3 n = new Vector3(v.normal.x, v.normal.y, v.normal.z / zScale).normalized;
                target.Add(p, n, v.uv);
                if (part == Part.Leaf) leaf.Add(p, n, v.uv);
                topY = Mathf.Max(topY, p.y);

                // Zona de la textura de la pared (arriba) para las tapas
                if (v.pos.z > 13.7f && v.pos.y > capUVBest)
                {
                    capUVBest = v.pos.y;
                    capUV = v.uv;
                }
            }
            for (int k = 1; k < poly.Count - 1; k++)
            {
                target.tris.Add(start); target.tris.Add(start + k); target.tris.Add(start + k + 1);
                if (part == Part.Leaf)
                {
                    leaf.tris.Add(leafStart); leaf.tris.Add(leafStart + k); leaf.tris.Add(leafStart + k + 1);
                }
            }
        }

        // Puerta cerrada: pared + hoja, con su copia trasera y tapas
        var closed = new MeshData();
        closed.Append(wall);
        closed.Append(panel);
        closed.AppendRotated180(closed);
        AddCaps(closed, topY, capUV);

        // Puerta abierta: solo el marco; la reja de metal desaparece
        var open = new MeshData();
        open.Append(wall);
        open.AppendRotated180(open);
        AddCaps(open, topY, capUV);
        if (AddOpenLeaf) open.Append(BuildOpenLeaf(leaf));

        // Puerta dañada (vida 1): la reja abollada y con hoyos
        var damagedPanel = new MeshData();
        damagedPanel.Append(panel);
        damagedPanel.AppendRotated180(panel);
        var damaged = new MeshData();
        damaged.Append(wall);
        damaged.AppendRotated180(wall);
        AddCaps(damaged, topY, capUV);
        damaged.Append(DamagePanel(damagedPanel));

        Save(closed, ClosedMeshPath, "DoorWall");
        Save(open, OpenMeshPath, "DoorWallOpen");
        Save(damaged, DamagedMeshPath, "DoorWallDamaged");
        Debug.Log($"Pared con puerta generada: {ClosedMeshPath}, {OpenMeshPath} y {DamagedMeshPath}");
    }

    // Hoyos en la reja (x, y del centro y radio, en metros; x = 0 es el centro de la puerta)
    private static readonly Vector3[] Holes =
    {
        new Vector3( 0.28f, 1.60f, 0.27f),
        new Vector3(-0.45f, 1.05f, 0.18f),
        new Vector3( 0.62f, 0.72f, 0.20f),
        new Vector3(-0.25f, 2.00f, 0.13f),
        new Vector3( 0.05f, 0.55f, 0.12f),
        new Vector3(-0.60f, 1.85f, 0.10f),
    };

    // Abolladuras en la reja (x, y del centro, radio; la profundidad está en DentDepth)
    private static readonly Vector3[] Dents =
    {
        new Vector3( 0.10f, 1.25f, 0.35f),
        new Vector3(-0.55f, 1.70f, 0.25f),
        new Vector3( 0.55f, 0.40f, 0.25f),
        new Vector3(-0.30f, 0.60f, 0.20f),
    };
    private const float DentDepth = 0.06f;

    private static MeshData DamagePanel(MeshData panel)
    {
        var src = new MeshDamageUtility.MeshData();
        for (int i = 0; i < panel.verts.Count; i++) src.Add(panel.verts[i], panel.normals[i], panel.uvs[i]);
        src.tris.AddRange(panel.tris);

        MeshDamageUtility.MeshData damaged = MeshDamageUtility.Damage(src, Holes, Dents, DentDepth, 0f);

        var result = new MeshData();
        for (int i = 0; i < damaged.verts.Count; i++) result.Add(damaged.verts[i], damaged.normals[i], damaged.uvs[i]);
        result.tris.AddRange(damaged.tris);
        return result;
    }

    // Decide a qué parte pertenece un triángulo del modelo original
    private static Part Classify(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 center = (a + b + c) / 3f;
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        var xy = new Vector2(center.x, center.y);

        bool inRecess = center.z < RecessMaxZ && PanelArea.Contains(xy);
        if (!inRecess) return Part.Wall;

        // El piso del hueco (umbral) se queda con la pared
        if (normal.y > 0.7f && center.y < -40f) return Part.Wall;

        // La cara de la hoja de metal (sin la basura que está al pie)
        if (normal.z > 0.5f && center.z > 8.5f && !DebrisArea.Contains(xy)) return Part.Leaf;

        return Part.Panel;
    }

    // Hoja de dos caras girada sobre la bisagra (orilla izquierda), abriendo hacia +Z
    private static MeshData BuildOpenLeaf(MeshData leafFront)
    {
        var result = new MeshData();
        if (leafFront.verts.Count == 0) return result;

        float minX = float.MaxValue, maxZ = float.MinValue;
        foreach (Vector3 p in leafFront.verts)
        {
            minX = Mathf.Min(minX, p.x);
            maxZ = Mathf.Max(maxZ, p.z);
        }

        // Cara trasera de la hoja: reflejo en Z (con el orden de triángulos invertido),
        // separada un poco para darle grosor
        const float leafThickness = 0.03f;
        var twoSided = new MeshData();
        twoSided.Append(leafFront);
        int n = leafFront.verts.Count;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = leafFront.verts[i];
            Vector3 nm = leafFront.normals[i];
            twoSided.Add(new Vector3(p.x, p.y, 2f * maxZ - p.z - leafThickness), new Vector3(nm.x, nm.y, -nm.z), leafFront.uvs[i]);
        }
        for (int i = 0; i < leafFront.tris.Count; i += 3)
        {
            twoSided.tris.Add(leafFront.tris[i] + n);
            twoSided.tris.Add(leafFront.tris[i + 2] + n);
            twoSided.tris.Add(leafFront.tris[i + 1] + n);
        }

        // Giro sobre la bisagra: +X pasa a +Z
        var hinge = new Vector3(minX, 0f, maxZ);
        Quaternion rot = Quaternion.Euler(0f, -LeafOpenAngle, 0f);
        for (int i = 0; i < twoSided.verts.Count; i++)
        {
            result.Add(hinge + rot * (twoSided.verts[i] - hinge), rot * twoSided.normals[i], twoSided.uvs[i]);
        }
        result.tris.AddRange(twoSided.tris);
        return result;
    }

    private static void AddCaps(MeshData m, float topY, Vector2 capUV)
    {
        float hw = WallWidth * 0.5f;
        float hz = WallThickness * 0.5f;
        Vector2 uvA = capUV, uvB = capUV + new Vector2(0.01f, 0f), uvC = capUV + new Vector2(0.01f, -0.01f), uvD = capUV + new Vector2(0f, -0.01f);
        m.AddQuad(Vector3.up,
            new Vector3(-hw, topY, -hz), new Vector3(hw, topY, -hz), new Vector3(hw, topY, hz), new Vector3(-hw, topY, hz),
            uvA, uvB, uvC, uvD);
        m.AddQuad(Vector3.right,
            new Vector3(hw, 0f, -hz), new Vector3(hw, topY, -hz), new Vector3(hw, topY, hz), new Vector3(hw, 0f, hz),
            uvA, uvB, uvC, uvD);
        m.AddQuad(Vector3.left,
            new Vector3(-hw, 0f, -hz), new Vector3(-hw, topY, -hz), new Vector3(-hw, topY, hz), new Vector3(-hw, 0f, hz),
            uvA, uvB, uvC, uvD);
    }

    private static void Save(MeshData data, string path, string name)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        mesh.indexFormat = data.verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(data.verts);
        mesh.SetNormals(data.normals);
        mesh.SetUVs(0, data.uvs);
        mesh.SetTriangles(data.tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();
    }

    // Pasa del espacio del modelo original a metros, con la puerta centrada en x = 0,
    // la base en y = 0 y el grosor centrado en z = 0.
    private static Vector3 ToBoard(Vector3 p, float centerX, float minY, float scale, float zScale)
    {
        return new Vector3((p.x - centerX) * scale, (p.y - minY) * scale, (p.z - MirrorZ) * scale * zScale);
    }

    private class MeshData
    {
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> tris = new List<int>();

        public void Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            verts.Add(p); normals.Add(n); uvs.Add(uv);
        }

        public void Append(MeshData other)
        {
            int offset = verts.Count;
            int count = other.verts.Count;
            int triCount = other.tris.Count;
            for (int i = 0; i < count; i++) Add(other.verts[i], other.normals[i], other.uvs[i]);
            for (int i = 0; i < triCount; i++) tris.Add(other.tris[i] + offset);
        }

        // Agrega una copia girada 180° en Y (el giro conserva el orden de los triángulos,
        // así que la copia ya mira hacia atrás)
        public void AppendRotated180(MeshData source)
        {
            int offset = verts.Count;
            int count = source.verts.Count;
            int triCount = source.tris.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = source.verts[i];
                Vector3 n = source.normals[i];
                Add(new Vector3(-p.x, p.y, -p.z), new Vector3(-n.x, n.y, -n.z), source.uvs[i]);
            }
            for (int i = 0; i < triCount; i++) tris.Add(source.tris[i] + offset);
        }

        public void AddQuad(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int s = verts.Count;
            Add(a, normal, ua); Add(b, normal, ub); Add(c, normal, uc); Add(d, normal, ud);
            AddTri(s, s + 1, s + 2, normal);
            AddTri(s, s + 2, s + 3, normal);
        }

        private void AddTri(int a, int b, int c, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), normal) < 0f)
            {
                (b, c) = (c, b);
            }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }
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
}
