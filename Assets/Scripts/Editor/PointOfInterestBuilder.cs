using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Crea el punto de interés (sonar animado) y lo deja listo en la escena:
//  - Material Assets/Environment/Effects/Sonar/Sonar.mat (shader FlashPoint/Sonar)
//  - Prefab Assets/Prefabs/Efects/PointOfInterest.prefab
//  - Environments/Board/PointsOfInterest con un PointsOfInterestBoard
// Se puede volver a correr: actualiza lo que ya existe.
// Menú: Tools > Flash Point > Crear puntos de interés (sonar)
public static class PointOfInterestBuilder
{
    private const string BoardPath = "Environments/Board";
    private const string Folder = "Assets/Environment/Effects/Sonar";
    private const string MaterialPath = Folder + "/Sonar.mat";
    private const string PrefabPath = "Assets/Prefabs/Efects/PointOfInterest.prefab";

    // Lado del sonar respecto a la casilla (las casillas miden 2.5)
    private const float SonarSize = 2.1f;

    [MenuItem("Tools/Flash Point/Crear puntos de interés (sonar)")]
    public static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        Shader shader = Shader.Find("FlashPoint/Sonar");
        if (shader == null) return "No se encontró el shader FlashPoint/Sonar";

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        mat.shader = shader;
        EditorUtility.SetDirty(mat);

        PointOfInterest prefab = BuildPrefab(mat);

        GameObject boardGO = GameObject.Find(BoardPath);
        if (boardGO == null) return $"Prefab creado, pero no se encontró {BoardPath} en la escena";
        Transform board = boardGO.transform;

        Transform container = board.Find("PointsOfInterest");
        if (container == null)
        {
            var go = new GameObject("PointsOfInterest");
            Undo.RegisterCreatedObjectUndo(go, "Crear puntos de interés");
            go.transform.SetParent(board, false);
            container = go.transform;
        }
        var poiBoard = container.GetComponent<PointsOfInterestBoard>();
        if (poiBoard == null) poiBoard = Undo.AddComponent<PointsOfInterestBoard>(container.gameObject);
        Undo.RecordObject(poiBoard, "Configurar puntos de interés");
        poiBoard.Setup(prefab, board.Find("Tiles"));
        EditorUtility.SetDirty(poiBoard);

        EditorSceneManager.MarkSceneDirty(boardGO.scene);
        AssetDatabase.SaveAssets();
        return "Puntos de interés listos: prefab, material y PointsOfInterestBoard en la escena.";
    }

    private static PointOfInterest BuildPrefab(Material mat)
    {
        var root = new GameObject("PointOfInterest");
        var poi = root.AddComponent<PointOfInterest>();

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Sonar";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // acostado, mirando hacia arriba
        quad.transform.localScale = Vector3.one * SonarSize;

        var rend = quad.GetComponent<MeshRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        var so = new SerializedObject(poi);
        so.FindProperty("sonar").objectReferenceValue = rend;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return saved.GetComponent<PointOfInterest>();
    }
}
