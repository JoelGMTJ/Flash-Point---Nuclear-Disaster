using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Alinea todas las paredes y puertas del tablero con la cuadrícula de casillas, las
// acomoda en carpetas y les pone un nombre según las casillas que separan.
//
// - Cada pieza queda sobre la orilla entre dos casillas, centrada en su casilla, con la
//   rotación redondeada a múltiplos de 90°.
// - Las piezas del perímetro (entre el anillo exterior y la casa) quedan un poco hacia
//   afuera (PerimeterOffset), como las paredes exteriores originales.
// - Carpetas: Walls/OuterWalls, Walls/InnerWalls, Walls/Doors/OutsideDoors y
//   Walls/Doors/InsideDoors.
// - Nombre: el id del servidor ("W12", "D3", "E1"; ver ServerBorders), según las dos casillas
//   que separa la pieza. Si una pieza no existe en el servidor queda como "<Tipo> TX,Y-TX,Y".
//
// Menú: Tools > Flash Point > Alinear y ordenar paredes y puertas
public static class BoardPiecesOrganizer
{
    private const string BoardPath = "Environments/Board";
    private const string WallPrefab = "Assets/Prefabs/Board/Wall.prefab";
    private const string DoorInsidePrefab = "Assets/Prefabs/Board/DoorInside.prefab";
    private const string DoorOutsidePrefab = "Assets/Prefabs/Board/DoorOutside.prefab";

    private const int Rows = 8;      // X de TX,Y
    private const int Columns = 10;  // Y de TX,Y
    private const float PieceBaseY = 1.95f;
    private const float PerimeterOffset = 0.10f;

    // Nombres para las piezas que no están en el servidor
    private const string WallName = "Wall";
    private const string DoorInsideName = "DoorIn";
    private const string DoorOutsideName = "DoorOut";

    [MenuItem("Tools/Flash Point/Alinear y ordenar paredes y puertas")]
    private static void OrganizeMenu()
    {
        Debug.Log(Organize());
    }

    private class Piece
    {
        public GameObject go;
        public string prefab;
        public bool alongZ;   // La pieza va a lo largo de Z (separa casillas con distinta X)
        public int line;      // Orilla: entre la fila/columna line y line + 1
        public int cell;      // Casilla en la que está centrada
        public bool perimeter;
        public string name;
        public string sortKey;
    }

    public static string Organize()
    {
        var report = new StringBuilder();
        GameObject boardGO = GameObject.Find(BoardPath);
        if (boardGO == null) return $"No se encontró {BoardPath}";
        Transform board = boardGO.transform;

        // Centros de las casillas: xs[X] y zs[Y]
        var xs = new float[Rows + 1];
        var zs = new float[Columns + 1];
        var nx = new int[Rows + 1];
        var nz = new int[Columns + 1];
        Transform tiles = board.Find("Tiles");
        foreach (Transform column in tiles)
        {
            foreach (Transform tile in column)
            {
                Match m = Regex.Match(tile.name, @"^T(\d+),(\d+)$");
                if (!m.Success) continue;
                int x = int.Parse(m.Groups[1].Value), y = int.Parse(m.Groups[2].Value);
                if (x < 1 || x > Rows || y < 1 || y > Columns) continue;
                Vector3 c = tile.GetComponent<Renderer>().bounds.center;
                xs[x] += c.x; nx[x]++;
                zs[y] += c.z; nz[y]++;
            }
        }
        for (int i = 1; i <= Rows; i++) xs[i] /= Mathf.Max(1, nx[i]);
        for (int i = 1; i <= Columns; i++) zs[i] /= Mathf.Max(1, nz[i]);

        // Carpetas
        Transform walls = GetOrCreate(board, "Walls");
        Transform outerWalls = GetOrCreate(walls, "OuterWalls");
        Transform innerWalls = GetOrCreate(walls, "InnerWalls");
        Transform doors = GetOrCreate(walls, "Doors");
        Transform outsideDoors = GetOrCreate(doors, "OutsideDoors");
        Transform insideDoors = GetOrCreate(doors, "InsideDoors");

        // Todas las paredes y puertas de la escena, estén donde estén
        var pieces = new List<Piece>();
        var seen = new HashSet<GameObject>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.gameObject.scene != boardGO.scene) continue;
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            if (root == null || !seen.Add(root)) continue;
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            if (path != WallPrefab && path != DoorInsidePrefab && path != DoorOutsidePrefab) continue;
            pieces.Add(new Piece { go = root, prefab = path });
        }

        Undo.SetCurrentGroupName("Alinear y ordenar paredes y puertas");
        int undoGroup = Undo.GetCurrentGroup();

        var used = new Dictionary<string, Piece>();
        int moved = 0;
        foreach (Piece p in pieces)
        {
            Transform t = p.go.transform;
            Vector3 pos = t.position;
            float yaw = Mathf.Repeat(Mathf.Round(t.eulerAngles.y / 90f) * 90f, 360f);
            p.alongZ = Mathf.Approximately(yaw, 90f) || Mathf.Approximately(yaw, 270f);

            Vector3 target;
            string tileA, tileB;
            if (p.alongZ)
            {
                p.line = NearestBoundary(xs, Rows, pos.x);
                p.cell = NearestCenter(zs, Columns, pos.z);
                float x = (xs[p.line] + xs[p.line + 1]) * 0.5f;
                p.perimeter = p.line == 1 || p.line == Rows - 1;
                if (p.perimeter) x += Mathf.Sign(p.line == 1 ? xs[1] - xs[2] : xs[Rows] - xs[Rows - 1]) * PerimeterOffset;
                target = new Vector3(x, PieceBaseY, zs[p.cell]);
                tileA = $"T{p.line},{p.cell}";
                tileB = $"T{p.line + 1},{p.cell}";
            }
            else
            {
                p.line = NearestBoundary(zs, Columns, pos.z);
                p.cell = NearestCenter(xs, Rows, pos.x);
                float z = (zs[p.line] + zs[p.line + 1]) * 0.5f;
                p.perimeter = p.line == 1 || p.line == Columns - 1;
                if (p.perimeter) z += Mathf.Sign(p.line == 1 ? zs[1] - zs[2] : zs[Columns] - zs[Columns - 1]) * PerimeterOffset;
                target = new Vector3(xs[p.cell], PieceBaseY, z);
                tileA = $"T{p.cell},{p.line}";
                tileB = $"T{p.cell},{p.line + 1}";
            }

            string prefix = p.prefab == WallPrefab ? WallName : p.prefab == DoorInsidePrefab ? DoorInsideName : DoorOutsideName;
            string serverId = ServerBorders.IdBetween(TileOf(tileA), TileOf(tileB));
            p.name = serverId ?? $"{prefix} {tileA}-{tileB}";
            if (serverId == null) report.AppendLine($"Aviso: '{p.name}' no existe en el servidor.");
            else if ((prefix == WallName) != serverId.StartsWith("W"))
                report.AppendLine($"Aviso: '{prefix} {tileA}-{tileB}' es {serverId} en el servidor (otro tipo de pieza).");
            p.sortKey = serverId != null
                ? $"0_{ServerBorders.Number(serverId):D3}"
                : $"1_{(p.alongZ ? 0 : 1)}_{p.line:D2}_{p.cell:D2}";

            string slot = $"{(p.alongZ ? "Z" : "X")}{p.line}_{p.cell}";
            if (used.TryGetValue(slot, out Piece other))
            {
                report.AppendLine($"Aviso: '{p.name}' y '{other.go.name}' quedan en la misma orilla ({tileA} - {tileB}).");
                p.name += " (duplicada)";
            }
            else
            {
                used[slot] = p;
            }

            Undo.RecordObject(t, "Alinear pieza");
            Undo.RecordObject(p.go, "Renombrar pieza");
            if ((t.position - target).sqrMagnitude > 0.0001f || Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.y, yaw)) > 0.01f) moved++;
            t.SetPositionAndRotation(target, Quaternion.Euler(0f, yaw, 0f));
            p.go.name = p.name;

            Transform container = p.prefab == WallPrefab
                ? (p.perimeter ? outerWalls : innerWalls)
                : (p.prefab == DoorOutsidePrefab ? outsideDoors : insideDoors);
            if (t.parent != container) Undo.SetTransformParent(t, container, "Ordenar pieza");
        }

        // Orden dentro de cada carpeta: primero las que van a lo largo de Z, luego las de X,
        // por orilla y por casilla
        foreach (Transform container in new[] { outerWalls, innerWalls, outsideDoors, insideDoors })
        {
            var list = pieces.FindAll(p => p.go.transform.parent == container);
            list.Sort((a, b) => string.CompareOrdinal(a.sortKey, b.sortKey));
            for (int i = 0; i < list.Count; i++) list[i].go.transform.SetSiblingIndex(i);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(boardGO.scene);

        report.Insert(0,
            $"Piezas: {pieces.Count} (movidas/giradas: {moved}). " +
            $"OuterWalls: {outerWalls.childCount}, InnerWalls: {innerWalls.childCount}, " +
            $"OutsideDoors: {outsideDoors.childCount}, InsideDoors: {insideDoors.childCount}\n");
        return report.ToString();
    }

    // Índice k de la orilla (entre centers[k] y centers[k + 1]) más cercana a value
    private static int NearestBoundary(float[] centers, int count, float value)
    {
        int best = 1;
        float bestDist = float.MaxValue;
        for (int k = 1; k < count; k++)
        {
            float d = Mathf.Abs((centers[k] + centers[k + 1]) * 0.5f - value);
            if (d < bestDist) { bestDist = d; best = k; }
        }
        return best;
    }

    private static int NearestCenter(float[] centers, int count, float value)
    {
        int best = 1;
        float bestDist = float.MaxValue;
        for (int k = 1; k <= count; k++)
        {
            float d = Mathf.Abs(centers[k] - value);
            if (d < bestDist) { bestDist = d; best = k; }
        }
        return best;
    }

    private static Transform GetOrCreate(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) return t;
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Crear carpeta");
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    // "T3,4" -> (3, 4)
    private static Vector2Int TileOf(string tile)
    {
        Match m = Regex.Match(tile, @"^T(\d+),(\d+)$");
        return new Vector2Int(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
    }
}
