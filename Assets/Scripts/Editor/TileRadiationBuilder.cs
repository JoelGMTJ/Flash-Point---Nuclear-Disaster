using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pone el efecto de radiación (humo bajo y alto, apagados) en todas las casillas del tablero.
// Crea Environments/Board/Radiation con un RadiationBoard y, por cada casilla TX,Y, un objeto
// "Radiation TX,Y" con su TileRadiation y los efectos "Low" y "High".
// Se puede volver a correr: actualiza lo que ya existe y agrega lo que falte.
// Menú: Tools > Flash Point > Crear radiación en las casillas
public static class TileRadiationBuilder
{
    private const string BoardPath = "Environments/Board";
    private const string LowPrefab = "Assets/Prefabs/Efects/RadioactiveSmokeLow.prefab";
    private const string HighPrefab = "Assets/Prefabs/Efects/RadioactiveSmokeHigh.prefab";

    [MenuItem("Tools/Flash Point/Crear radiación en las casillas")]
    public static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        GameObject boardGO = GameObject.Find(BoardPath);
        if (boardGO == null) return $"No se encontró {BoardPath}";
        Transform board = boardGO.transform;
        Transform tiles = board.Find("Tiles");

        var low = AssetDatabase.LoadAssetAtPath<GameObject>(LowPrefab);
        var high = AssetDatabase.LoadAssetAtPath<GameObject>(HighPrefab);
        if (low == null || high == null) return "Faltan los prefabs de humo; corre Tools > Flash Point > Generar humo radiactivo";

        Undo.SetCurrentGroupName("Crear radiación en las casillas");
        int group = Undo.GetCurrentGroup();

        Transform container = board.Find("Radiation");
        if (container == null)
        {
            var go = new GameObject("Radiation");
            Undo.RegisterCreatedObjectUndo(go, "Crear radiación");
            go.transform.SetParent(board, false);
            container = go.transform;
        }
        if (container.GetComponent<RadiationBoard>() == null) Undo.AddComponent<RadiationBoard>(container.gameObject);

        int created = 0, updated = 0;
        foreach (Transform column in tiles)
        {
            foreach (Transform tile in column)
            {
                Match m = Regex.Match(tile.name, @"^T(\d+),(\d+)$");
                if (!m.Success) continue;
                int x = int.Parse(m.Groups[1].Value), y = int.Parse(m.Groups[2].Value);
                Vector3 center = tile.GetComponent<Renderer>().bounds.center;

                string name = $"Radiation T{x},{y}";
                Transform cell = container.Find(name);
                if (cell == null)
                {
                    var go = new GameObject(name);
                    Undo.RegisterCreatedObjectUndo(go, "Crear radiación");
                    go.transform.SetParent(container, false);
                    cell = go.transform;
                    created++;
                }
                else
                {
                    updated++;
                }
                Undo.RecordObject(cell, "Colocar radiación");
                cell.position = center;
                cell.rotation = Quaternion.identity;

                GameObject lowGO = GetOrCreateEffect(cell, "Low", low);
                GameObject highGO = GetOrCreateEffect(cell, "High", high);

                TileRadiation tr = cell.GetComponent<TileRadiation>();
                if (tr == null) tr = Undo.AddComponent<TileRadiation>(cell.gameObject);
                Undo.RecordObject(tr, "Configurar radiación");
                tr.Setup(x, y, lowGO, highGO);
                EditorUtility.SetDirty(tr);
            }
        }

        // Orden: por columna (Y) y luego por fila (X), como las casillas
        var cells = container.GetComponentsInChildren<TileRadiation>(true);
        System.Array.Sort(cells, (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        for (int i = 0; i < cells.Length; i++) cells[i].transform.SetSiblingIndex(i);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(boardGO.scene);
        return $"Radiación en casillas: {created} nuevas, {updated} actualizadas (total {cells.Length}).";
    }

    private static GameObject GetOrCreateEffect(Transform cell, string name, GameObject prefab)
    {
        Transform t = cell.Find(name);
        if (t == null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cell);
            Undo.RegisterCreatedObjectUndo(go, "Crear efecto");
            go.name = name;
            t = go.transform;
        }
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        return t.gameObject;
    }
}
