using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Genera los modelos de la puerta interior (DoorInside) a partir del asset de Assets/Doors
// (door_frame.prefab y door.prefab):
//  - DoorInsideFrame.asset: el marco (siempre visible).
//  - DoorInsideLeaf.asset: la hoja de la puerta (se esconde cuando la puerta está abierta).
//  - DoorInsideLeafDamaged.asset: la hoja abollada y con hoyos (vida 1).
// Todo queda escalado al hueco de una pared del tablero (ancho, alto y grosor), con la base
// en y = 0 y centrado en x y z, igual que el modelo de la puerta exterior.
// Se vuelven a generar desde el menú Tools > Flash Point > Generar puerta interior.
public static class InsideDoorGenerator
{
    public const string FramePrefabPath = "Assets/Doors/Prefabs/door_frame.prefab";
    public const string LeafPrefabPath = "Assets/Doors/Prefabs/door.prefab";

    public const string FrameMeshPath = "Assets/Environment/Board/DoorInsideFrame.asset";
    public const string LeafMeshPath = "Assets/Environment/Board/DoorInsideLeaf.asset";
    public const string DamagedLeafMeshPath = "Assets/Environment/Board/DoorInsideLeafDamaged.asset";

    // Medidas de las paredes del tablero (en metros del mundo)
    private const float WallWidth = 2.585f;
    private const float WallHeight = 3.59f;
    private const float WallThickness = 0.25f;

    // Hoyos en la hoja (x, y del centro y radio, en metros; x = 0 es el centro de la puerta)
    private static readonly Vector3[] Holes =
    {
        new Vector3( 0.30f, 2.30f, 0.27f),
        new Vector3(-0.50f, 1.55f, 0.18f),
        new Vector3( 0.62f, 1.05f, 0.20f),
        new Vector3(-0.30f, 2.95f, 0.13f),
        new Vector3( 0.05f, 0.70f, 0.12f),
        new Vector3(-0.70f, 2.60f, 0.10f),
    };

    // Abolladuras en la hoja (x, y del centro, radio)
    private static readonly Vector3[] Dents =
    {
        new Vector3( 0.10f, 1.80f, 0.45f),
        new Vector3(-0.60f, 2.40f, 0.30f),
        new Vector3( 0.60f, 0.60f, 0.30f),
        new Vector3(-0.35f, 0.90f, 0.25f),
    };
    private const float DentDepth = 0.05f;

    [MenuItem("Tools/Flash Point/Generar puerta interior")]
    public static void Generate()
    {
        GameObject framePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FramePrefabPath);
        GameObject leafPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeafPrefabPath);
        MeshFilter frameFilter = framePrefab.GetComponentInChildren<MeshFilter>();
        MeshFilter leafFilter = leafPrefab.GetComponentInChildren<MeshFilter>();

        // Medidas del marco ya rotado como en su prefab
        Matrix4x4 frameMatrix = frameFilter.transform.localToWorldMatrix;
        Matrix4x4 leafMatrix = leafFilter.transform.localToWorldMatrix;
        Bounds frameBounds = WorldBounds(frameFilter.sharedMesh, frameMatrix);

        var origin = new Vector3(frameBounds.center.x, frameBounds.min.y, frameBounds.center.z);
        var scale = new Vector3(
            WallWidth / frameBounds.size.x,
            WallHeight / frameBounds.size.y,
            WallThickness / frameBounds.size.z);

        MeshDamageUtility.MeshData frame = ToBoard(frameFilter.sharedMesh, frameMatrix, origin, scale);
        MeshDamageUtility.MeshData leaf = ToBoard(leafFilter.sharedMesh, leafMatrix, origin, scale);

        float minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (Vector3 p in leaf.verts)
        {
            minZ = Mathf.Min(minZ, p.z);
            maxZ = Mathf.Max(maxZ, p.z);
        }
        MeshDamageUtility.MeshData damagedLeaf = MeshDamageUtility.Damage(leaf, Holes, Dents, DentDepth, (minZ + maxZ) * 0.5f);

        Save(frame, FrameMeshPath, "DoorInsideFrame");
        Save(leaf, LeafMeshPath, "DoorInsideLeaf");
        Save(damagedLeaf, DamagedLeafMeshPath, "DoorInsideLeafDamaged");
        AssetDatabase.SaveAssets();

        Debug.Log($"Puerta interior generada: {FrameMeshPath}, {LeafMeshPath} y {DamagedLeafMeshPath}");
    }

    private static Bounds WorldBounds(Mesh mesh, Matrix4x4 matrix)
    {
        Vector3[] v = mesh.vertices;
        var b = new Bounds(matrix.MultiplyPoint3x4(v[0]), Vector3.zero);
        for (int i = 1; i < v.Length; i++) b.Encapsulate(matrix.MultiplyPoint3x4(v[i]));
        return b;
    }

    // Pasa la malla a metros del tablero (con la rotación de su prefab y la escala del hueco)
    private static MeshDamageUtility.MeshData ToBoard(Mesh mesh, Matrix4x4 matrix, Vector3 origin, Vector3 scale)
    {
        Vector3[] v = mesh.vertices;
        Vector3[] n = mesh.normals;
        Vector2[] uv = mesh.uv;
        int[] t = mesh.triangles;

        var result = new MeshDamageUtility.MeshData();
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 w = matrix.MultiplyPoint3x4(v[i]) - origin;
            Vector3 wn = matrix.MultiplyVector(n[i]);
            result.Add(Vector3.Scale(w, scale),
                       new Vector3(wn.x / scale.x, wn.y / scale.y, wn.z / scale.z).normalized,
                       uv.Length > i ? uv[i] : Vector2.zero);
        }

        // Si la rotación del prefab invierte la malla, se corrige el orden de los triángulos
        bool flip = matrix.determinant < 0f;
        for (int i = 0; i < t.Length; i += 3)
        {
            result.tris.Add(t[i]);
            result.tris.Add(flip ? t[i + 2] : t[i + 1]);
            result.tris.Add(flip ? t[i + 1] : t[i + 2]);
        }
        return result;
    }

    private static void Save(MeshDamageUtility.MeshData data, string path, string name)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        data.ToMesh(mesh, name);
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
    }
}
