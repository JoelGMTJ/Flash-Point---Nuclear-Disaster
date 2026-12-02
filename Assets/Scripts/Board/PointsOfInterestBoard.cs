using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// Pone y quita los puntos de interés (sonares) en las casillas por coordenadas (X, Y),
// con la misma convención que los nombres de las casillas "TX,Y".
//
// Uso típico al recibir datos del servidor:
//   PointsOfInterestBoard.Instance.Place(3, 5);   // aparece un sonar en T3,5
//   PointsOfInterestBoard.Instance.Reveal(3, 5);  // el rescatador llegó: desaparece
//   bool hay = PointsOfInterestBoard.Instance.Has(3, 5);
public class PointsOfInterestBoard : MonoBehaviour
{
    public static PointsOfInterestBoard Instance { get; private set; }

    [SerializeField] private PointOfInterest prefab;
    [Tooltip("Objeto que contiene las casillas TX,Y (Environments/Board/Tiles)")]
    [SerializeField] private Transform tilesRoot;
    [Tooltip("Altura sobre la casilla para que el sonar no se pelee con el piso")]
    [SerializeField] private float heightOffset = 0.03f;

    private readonly Dictionary<Vector2Int, Vector3> tileCenters = new Dictionary<Vector2Int, Vector3>();
    private readonly Dictionary<Vector2Int, PointOfInterest> points = new Dictionary<Vector2Int, PointOfInterest>();

    public IReadOnlyCollection<PointOfInterest> Points => points.Values;

    public void Setup(PointOfInterest poiPrefab, Transform tiles)
    {
        prefab = poiPrefab;
        tilesRoot = tiles;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un PointsOfInterestBoard en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Vuelve a leer las casillas y los puntos que ya estén puestos en la escena
    public void Refresh()
    {
        tileCenters.Clear();
        if (tilesRoot != null)
        {
            foreach (Renderer r in tilesRoot.GetComponentsInChildren<Renderer>(true))
            {
                Match m = Regex.Match(r.name, @"^T(\d+),(\d+)$");
                if (!m.Success) continue;
                var key = new Vector2Int(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
                Bounds b = r.bounds;
                tileCenters[key] = new Vector3(b.center.x, b.max.y, b.center.z);
            }
        }

        points.Clear();
        foreach (PointOfInterest p in GetComponentsInChildren<PointOfInterest>(true))
            if (!p.Revealed) points[new Vector2Int(p.X, p.Y)] = p;
    }

    public bool Has(int x, int y) => Get(x, y) != null;

    public PointOfInterest Get(int x, int y)
    {
        points.TryGetValue(new Vector2Int(x, y), out PointOfInterest p);
        return p;
    }

    // Pone un sonar en la casilla. Si ya hay uno, regresa ese.
    public PointOfInterest Place(int x, int y)
    {
        var key = new Vector2Int(x, y);
        PointOfInterest existing = Get(x, y);
        if (existing != null) return existing;

        if (prefab == null)
        {
            Debug.LogWarning("PointsOfInterestBoard no tiene prefab asignado.", this);
            return null;
        }
        if (!tileCenters.TryGetValue(key, out Vector3 center))
        {
            Debug.LogWarning($"No existe la casilla T{x},{y} para poner un punto de interés.");
            return null;
        }

        PointOfInterest p = Instantiate(prefab, center + Vector3.up * heightOffset, Quaternion.identity, transform);
        p.name = $"POI T{x},{y}";
        p.Setup(x, y);
        points[key] = p;
        return p;
    }

    // El rescatador llegó a la casilla: el sonar desaparece. Regresa false si no había.
    public bool Reveal(int x, int y)
    {
        var key = new Vector2Int(x, y);
        if (!points.TryGetValue(key, out PointOfInterest p) || p == null)
        {
            points.Remove(key);
            return false;
        }
        points.Remove(key);
        p.Reveal();
        return true;
    }

    // Quita todos los sonares
    public void ClearAll()
    {
        foreach (PointOfInterest p in points.Values)
            if (p != null) Destroy(p.gameObject);
        points.Clear();
    }
}
