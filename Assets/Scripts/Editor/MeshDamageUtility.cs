using System.Collections.Generic;
using UnityEngine;

// Herramientas compartidas para generar versiones dañadas de las puertas:
// abolladuras y hoyos que atraviesan la hoja.
// Trabaja en el espacio del tablero: x = ancho, y = alto, z = grosor.
public static class MeshDamageUtility
{
    public class MeshData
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

        public Mesh ToMesh(Mesh mesh, string name)
        {
            mesh.Clear();
            mesh.name = name;
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // holes: (x, y, radio). dents: (x, y, radio). centerZ: plano medio de la hoja;
    // las abolladuras hunden cada cara hacia ese plano.
    public static MeshData Damage(MeshData source, Vector3[] holes, Vector3[] dents, float dentDepth, float centerZ)
    {
        // Subdivide para que los hoyos y las abolladuras no se vean cuadrados ni como astillas
        MeshData m = Refine(source, MaxEdge, (a, b, c) => NearDamage(holes, dents, a, b, c));

        var result = new MeshData();
        for (int i = 0; i < m.verts.Count; i++)
        {
            Vector3 p = m.verts[i];
            Vector3 n = m.normals[i];
            float side = p.z >= centerZ ? 1f : -1f;

            // Hunde la superficie y ajusta la normal según la pendiente
            float d = DentAt(dents, dentDepth, p.x, p.y);
            const float e = 0.01f;
            float dx = (DentAt(dents, dentDepth, p.x + e, p.y) - DentAt(dents, dentDepth, p.x - e, p.y)) / (2f * e);
            float dy = (DentAt(dents, dentDepth, p.x, p.y + e) - DentAt(dents, dentDepth, p.x, p.y - e)) / (2f * e);
            p.z -= side * d;
            n = (n + new Vector3(dx, dy, 0f) * side).normalized;

            result.Add(p, n, m.uvs[i]);
        }

        for (int t = 0; t < m.tris.Count; t += 3)
        {
            Vector3 c = (m.verts[m.tris[t]] + m.verts[m.tris[t + 1]] + m.verts[m.tris[t + 2]]) / 3f;
            if (InHole(holes, c.x, c.y)) continue;
            result.tris.Add(m.tris[t]);
            result.tris.Add(m.tris[t + 1]);
            result.tris.Add(m.tris[t + 2]);
        }
        return result;
    }

    // true si el triángulo toca algún hoyo o abolladura (solo ahí hace falta subdividir)
    private static bool NearDamage(Vector3[] holes, Vector3[] dents, Vector3 a, Vector3 b, Vector3 c)
    {
        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
        float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
        foreach (Vector3 h in holes)
            if (Overlaps(minX, maxX, minY, maxY, h.x, h.y, h.z * 1.5f)) return true;
        foreach (Vector3 d in dents)
            if (Overlaps(minX, maxX, minY, maxY, d.x, d.y, d.z)) return true;
        return false;
    }

    private static bool Overlaps(float minX, float maxX, float minY, float maxY, float cx, float cy, float r)
    {
        float dx = cx - Mathf.Clamp(cx, minX, maxX);
        float dy = cy - Mathf.Clamp(cy, minY, maxY);
        return dx * dx + dy * dy < r * r;
    }

    private static float DentAt(Vector3[] dents, float depth, float x, float y)
    {
        float d = 0f;
        foreach (Vector3 dent in dents)
        {
            float r2 = ((x - dent.x) * (x - dent.x) + (y - dent.y) * (y - dent.y)) / (dent.z * dent.z);
            d += depth * Mathf.Exp(-r2 * 2f);
        }
        return d;
    }

    private static bool InHole(Vector3[] holes, float x, float y)
    {
        foreach (Vector3 h in holes)
        {
            // Orilla irregular para que el hoyo no sea un círculo perfecto
            float angle = Mathf.Atan2(y - h.y, x - h.x);
            float radius = h.z * (1f + 0.25f * Mathf.Sin(angle * 5f + h.x * 10f) + 0.15f * Mathf.Sin(angle * 9f));
            if ((x - h.x) * (x - h.x) + (y - h.y) * (y - h.y) < radius * radius) return true;
        }
        return false;
    }

    // Largo máximo de las orillas de los triángulos después de subdividir (metros)
    private const float MaxEdge = 0.07f;

    // Parte los triángulos por su orilla más larga hasta que ninguna mida más de maxEdge
    public static MeshData Refine(MeshData m, float maxEdge, System.Func<Vector3, Vector3, Vector3, bool> shouldRefine = null)
    {
        var r = new MeshData();
        var stack = new Stack<(Vector3 p, Vector3 n, Vector2 uv)[]>();
        for (int t = 0; t < m.tris.Count; t += 3)
        {
            stack.Push(new[]
            {
                (m.verts[m.tris[t]], m.normals[m.tris[t]], m.uvs[m.tris[t]]),
                (m.verts[m.tris[t + 1]], m.normals[m.tris[t + 1]], m.uvs[m.tris[t + 1]]),
                (m.verts[m.tris[t + 2]], m.normals[m.tris[t + 2]], m.uvs[m.tris[t + 2]]),
            });

            while (stack.Count > 0)
            {
                var tri = stack.Pop();
                int longest = -1;
                float longestLen = maxEdge * maxEdge;
                for (int e = 0; e < 3; e++)
                {
                    float len = (tri[(e + 1) % 3].p - tri[e].p).sqrMagnitude;
                    if (len > longestLen) { longestLen = len; longest = e; }
                }

                if (longest >= 0 && shouldRefine != null && !shouldRefine(tri[0].p, tri[1].p, tri[2].p))
                    longest = -1;

                if (longest < 0)
                {
                    int s = r.verts.Count;
                    for (int k = 0; k < 3; k++) r.Add(tri[k].p, tri[k].n, tri[k].uv);
                    r.tris.Add(s); r.tris.Add(s + 1); r.tris.Add(s + 2);
                    continue;
                }

                var a = tri[longest];
                var b = tri[(longest + 1) % 3];
                var c = tri[(longest + 2) % 3];
                var mid = ((a.p + b.p) * 0.5f, (a.n + b.n).normalized, (a.uv + b.uv) * 0.5f);
                stack.Push(new[] { a, mid, c });
                stack.Push(new[] { mid, b, c });
            }
        }
        return r;
    }

    // Divide cada triángulo en 4
    public static MeshData Subdivide(MeshData m)
    {
        var r = new MeshData();
        for (int t = 0; t < m.tris.Count; t += 3)
        {
            int a = m.tris[t], b = m.tris[t + 1], c = m.tris[t + 2];
            int s = r.verts.Count;
            r.Add(m.verts[a], m.normals[a], m.uvs[a]);
            r.Add(m.verts[b], m.normals[b], m.uvs[b]);
            r.Add(m.verts[c], m.normals[c], m.uvs[c]);
            r.Add((m.verts[a] + m.verts[b]) * 0.5f, (m.normals[a] + m.normals[b]).normalized, (m.uvs[a] + m.uvs[b]) * 0.5f);
            r.Add((m.verts[b] + m.verts[c]) * 0.5f, (m.normals[b] + m.normals[c]).normalized, (m.uvs[b] + m.uvs[c]) * 0.5f);
            r.Add((m.verts[c] + m.verts[a]) * 0.5f, (m.normals[c] + m.normals[a]).normalized, (m.uvs[c] + m.uvs[a]) * 0.5f);
            int ab = s + 3, bc = s + 4, ca = s + 5;
            r.tris.AddRange(new[] { s, ab, ca, ab, s + 1, bc, ca, bc, s + 2, ab, bc, ca });
        }
        return r;
    }
}
