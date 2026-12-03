using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Cambia las paredes o puertas seleccionadas en la escena por otra pieza del tablero,
// en la misma posición y rotación (todas las piezas miden lo mismo que una pared).
// Después alinea, renombra y acomoda todo con BoardPiecesOrganizer.
// Uso: selecciona una o varias paredes/puertas en la Hierarchy y usa el menú
// Tools > Flash Point > Reemplazar por...  (también con clic derecho en la Hierarchy:
// GameObject > Flash Point > Reemplazar por...)
public static class WallSwapTool
{
    private const string WallPrefab = "Assets/Prefabs/Board/Wall.prefab";
    private const string DoorInsidePrefab = "Assets/Prefabs/Board/DoorInside.prefab";
    private const string DoorOutsidePrefab = "Assets/Prefabs/Board/DoorOutside.prefab";

    [MenuItem("Tools/Flash Point/Reemplazar por/Puerta interior")]
    [MenuItem("GameObject/Flash Point/Reemplazar por/Puerta interior", false, 0)]
    private static void ToDoorInside() => Replace(DoorInsidePrefab);

    [MenuItem("Tools/Flash Point/Reemplazar por/Puerta exterior")]
    [MenuItem("GameObject/Flash Point/Reemplazar por/Puerta exterior", false, 0)]
    private static void ToDoorOutside() => Replace(DoorOutsidePrefab);

    [MenuItem("Tools/Flash Point/Reemplazar por/Pared")]
    [MenuItem("GameObject/Flash Point/Reemplazar por/Pared", false, 0)]
    private static void ToWall() => Replace(WallPrefab);

    [MenuItem("Tools/Flash Point/Reemplazar por/Puerta interior", true)]
    [MenuItem("Tools/Flash Point/Reemplazar por/Puerta exterior", true)]
    [MenuItem("Tools/Flash Point/Reemplazar por/Pared", true)]
    private static bool HasSelection() => Selection.gameObjects.Length > 0;

    public static List<GameObject> Replace(string prefabPath)
    {
        var created = new List<GameObject>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError($"No se encontró el prefab {prefabPath}");
            return created;
        }

        // El menú de la Hierarchy se llama una vez por objeto seleccionado; solo se procesa la primera
        if (Selection.gameObjects.Length == 0 || IsDuplicateHierarchyCall()) return created;

        var targets = new HashSet<GameObject>();
        foreach (GameObject go in Selection.gameObjects)
        {
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
            targets.Add(root != null ? root : go);
        }

        Undo.SetCurrentGroupName("Reemplazar piezas del tablero");
        int group = Undo.GetCurrentGroup();

        foreach (GameObject old in targets)
        {
            // Si ya es esa pieza, no hace nada
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old) == prefabPath) continue;

            Transform parent = old.transform.parent;
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.scene);
            Undo.RegisterCreatedObjectUndo(piece, "Reemplazar pieza");
            piece.transform.SetParent(parent, false);
            piece.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            piece.name = old.name;

            Undo.DestroyObjectImmediate(old);
            created.Add(piece);
        }

        // Alinea, renombra y acomoda en su carpeta las piezas nuevas
        if (created.Count > 0) BoardPiecesOrganizer.Organize();

        Undo.CollapseUndoOperations(group);
        if (created.Count > 0) Selection.objects = created.ToArray();
        return created;
    }

    private static double lastCall;
    private static bool IsDuplicateHierarchyCall()
    {
        double now = EditorApplication.timeSinceStartup;
        bool duplicate = now - lastCall < 0.2;
        lastCall = now;
        return duplicate;
    }
}
