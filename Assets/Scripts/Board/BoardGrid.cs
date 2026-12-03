using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// Posición en el mundo de cada casilla "TX,Y" del tablero.
//
// OJO con las coordenadas: en Unity las casillas se llaman TX,Y con X = fila (1..8)
// y Y = columna (1..10). El servidor usa (x, y) con x = columna y y = fila, o sea al revés.
// Para convertir lo que manda el servidor usa BoardGrid.FromServer(x, y).
//
// Uso:
//   Vector3 centro = BoardGrid.Instance.TileCenter(2, 1);
//   Vector2Int casilla = BoardGrid.FromServer(1, 2);   // (1, 2) del servidor = T2,1
public class BoardGrid : MonoBehaviour
{
    public static BoardGrid Instance { get; private set; }

    [Tooltip("Objeto que contiene las casillas TX,Y (Environments/Board/Tiles). Vacío = hijo \"Tiles\"")]
    [SerializeField] private Transform tilesRoot;

    private readonly Dictionary<Vector2Int, Vector3> centers = new Dictionary<Vector2Int, Vector3>();
    private float tileSize = 2.5f;

    public float TileSize => tileSize;

    // Convierte una casilla del servidor (x = columna, y = fila) a la de Unity (TX,Y)
    public static Vector2Int FromServer(int serverX, int serverY) => new Vector2Int(serverY, serverX);

    // Convierte una casilla de Unity (TX,Y) a la del servidor
    public static Vector2Int ToServer(int x, int y) => new Vector2Int(y, x);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un BoardGrid en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Vuelve a leer las casillas
    public void Refresh()
    {
        centers.Clear();
        Transform root = tilesRoot != null ? tilesRoot : transform.Find("Tiles");
        if (root == null)
        {
            Debug.LogWarning("BoardGrid no encontró las casillas.", this);
            return;
        }
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Match m = Regex.Match(r.name, @"^T(\d+),(\d+)$");
            if (!m.Success) continue;
            Bounds b = r.bounds;
            centers[new Vector2Int(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value))] =
                new Vector3(b.center.x, b.max.y, b.center.z);
            tileSize = Mathf.Max(b.size.x, b.size.z);
        }
    }

    public bool Exists(int x, int y) => centers.ContainsKey(new Vector2Int(x, y));

    public bool TryGetCenter(int x, int y, out Vector3 center) => centers.TryGetValue(new Vector2Int(x, y), out center);

    // Centro de la casilla, a la altura del piso
    public Vector3 TileCenter(int x, int y)
    {
        if (TryGetCenter(x, y, out Vector3 c)) return c;
        Debug.LogWarning($"No existe la casilla T{x},{y}.");
        return Vector3.zero;
    }
}
