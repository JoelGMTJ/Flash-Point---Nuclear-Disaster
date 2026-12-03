using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Events;

// Pone y quita los puntos de interés (sonares) y las víctimas en las casillas por coordenadas (X, Y),
// con la misma convención que los nombres de las casillas "TX,Y".
//
// Cuando un liquidador llega a una casilla con sonar, el punto se revela solo:
//   - víctima: el sonar desaparece y aparece la ficha con su cara.
//   - falsa alarma: el sonar solo desaparece.
//
// Uso típico al recibir datos del servidor:
//   PointsOfInterestBoard.Instance.Place(3, 5);                    // sonar con víctima en T3,5
//   PointsOfInterestBoard.Instance.Place(4, 2, isVictim: false);   // sonar con falsa alarma
//   PointsOfInterestBoard.Instance.Reveal(3, 5);                   // revelar a mano
//   PointsOfInterestBoard.Instance.Reveal(3, 5, isVictim: false);  // revelar diciendo qué era
//   VictimToken v = PointsOfInterestBoard.Instance.GetVictim(3, 5);
//   PointsOfInterestBoard.Instance.RescueVictim(3, 5);             // la víctima salió de la casa
//   PointsOfInterestBoard.Instance.PickUpVictim(3, 5, liquidador.transform);  // la carga
//   PointsOfInterestBoard.Instance.RescueCarried(liquidador.transform);       // la que carga, rescatada
//   PointsOfInterestBoard.Instance.LoseVictim(3, 5);                          // la víctima murió
public class PointsOfInterestBoard : MonoBehaviour
{
    public static PointsOfInterestBoard Instance { get; private set; }

    [SerializeField] private PointOfInterest prefab;
    [SerializeField] private VictimToken victimPrefab;
    [Tooltip("Objeto que contiene las casillas TX,Y (Environments/Board/Tiles)")]
    [SerializeField] private Transform tilesRoot;
    [Tooltip("Altura sobre la casilla para que el sonar no se pelee con el piso")]
    [SerializeField] private float heightOffset = 0.03f;
    [Tooltip("Revelar el punto cuando un liquidador llega a su casilla")]
    [SerializeField] private bool revealOnArrival = true;

    [Header("Eventos")]
    public UnityEvent<int, int, bool> onRevealed; // x, y, ¿era víctima?
    public UnityEvent onVictimRescued;            // una víctima salió de la casa
    public UnityEvent onVictimLost;               // una víctima murió

    private readonly Dictionary<Vector2Int, Vector3> tileCenters = new Dictionary<Vector2Int, Vector3>();
    private readonly Dictionary<Vector2Int, PointOfInterest> points = new Dictionary<Vector2Int, PointOfInterest>();
    private readonly Dictionary<Vector2Int, VictimToken> victims = new Dictionary<Vector2Int, VictimToken>();
    private readonly Dictionary<Transform, VictimToken> carried = new Dictionary<Transform, VictimToken>();
    private LiquidatorMover[] liquidators = new LiquidatorMover[0];

    public IReadOnlyCollection<PointOfInterest> Points => points.Values;
    public IReadOnlyCollection<VictimToken> Victims => victims.Values;

    public void Setup(PointOfInterest poiPrefab, Transform tiles)
    {
        prefab = poiPrefab;
        tilesRoot = tiles;
    }

    public void SetVictimPrefab(VictimToken victim) => victimPrefab = victim;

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

    // Con el servidor conectado se apaga: el servidor dice cuándo se revela y qué era
    public bool RevealOnArrival { get => revealOnArrival; set => revealOnArrival = value; }

    private void Start()
    {
        liquidators = FindObjectsByType<LiquidatorMover>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (LiquidatorMover m in liquidators) m.onArrived.AddListener(OnLiquidatorArrived);
    }

    private void OnDestroy()
    {
        foreach (LiquidatorMover m in liquidators)
            if (m != null) m.onArrived.RemoveListener(OnLiquidatorArrived);
        if (Instance == this) Instance = null;
    }

    private void OnLiquidatorArrived(int x, int y)
    {
        if (revealOnArrival && Has(x, y)) Reveal(x, y);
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

    // ---------- Puntos de interés (sonares) ----------

    public bool Has(int x, int y) => Get(x, y) != null;

    public PointOfInterest Get(int x, int y)
    {
        points.TryGetValue(new Vector2Int(x, y), out PointOfInterest p);
        return p;
    }

    // Pone un sonar en la casilla. Si ya hay uno, regresa ese.
    public PointOfInterest Place(int x, int y, bool isVictim = true)
    {
        var key = new Vector2Int(x, y);
        PointOfInterest existing = Get(x, y);
        if (existing != null)
        {
            existing.IsVictim = isVictim;
            return existing;
        }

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
        p.IsVictim = isVictim;
        points[key] = p;
        return p;
    }

    // Revela el punto con lo que se dijo al ponerlo. Regresa false si no había.
    public bool Reveal(int x, int y)
    {
        PointOfInterest p = Get(x, y);
        return p != null && Reveal(x, y, p.IsVictim);
    }

    // Revela el punto diciendo qué era (por si el servidor lo decide al revelarlo)
    public bool Reveal(int x, int y, bool isVictim, int face = -1)
    {
        var key = new Vector2Int(x, y);
        if (!points.TryGetValue(key, out PointOfInterest p) || p == null)
        {
            points.Remove(key);
            return false;
        }
        points.Remove(key);
        p.IsVictim = isVictim;
        p.Reveal();
        if (isVictim) PlaceVictim(x, y, face);
        onRevealed?.Invoke(x, y, isVictim);
        return true;
    }

    // Quita todos los sonares y víctimas
    public void ClearAll()
    {
        foreach (PointOfInterest p in points.Values)
            if (p != null) Destroy(p.gameObject);
        points.Clear();
        foreach (VictimToken v in victims.Values)
            if (v != null) Destroy(v.gameObject);
        victims.Clear();
        foreach (VictimToken v in carried.Values)
            if (v != null) Destroy(v.gameObject);
        carried.Clear();
    }

    // ---------- Víctimas ----------

    public VictimToken GetVictim(int x, int y)
    {
        victims.TryGetValue(new Vector2Int(x, y), out VictimToken v);
        return v;
    }

    // Pone una víctima en la casilla directamente (cara -1 = al azar)
    public VictimToken PlaceVictim(int x, int y, int face = -1)
    {
        var key = new Vector2Int(x, y);
        if (victims.TryGetValue(key, out VictimToken existing) && existing != null) return existing;
        if (victimPrefab == null)
        {
            Debug.LogWarning("PointsOfInterestBoard no tiene prefab de víctima asignado.", this);
            return null;
        }
        VictimToken v = Instantiate(victimPrefab, transform);
        v.name = $"Victim T{x},{y}";
        v.Show(x, y, face);
        victims[key] = v;
        return v;
    }

    // Un liquidador carga a la víctima de su casilla; la ficha lo sigue
    public VictimToken PickUpVictim(int x, int y, Transform liquidator)
    {
        var key = new Vector2Int(x, y);
        if (liquidator == null || GetCarriedVictim(liquidator) != null) return null; // ya carga a alguien
        if (!victims.TryGetValue(key, out VictimToken v) || v == null) return null;
        victims.Remove(key);
        carried[liquidator] = v;
        v.Follow(liquidator);
        return v;
    }

    // Víctima que carga un liquidador (null si no carga a nadie)
    public VictimToken GetCarriedVictim(Transform liquidator)
    {
        if (liquidator == null) return null;
        if (carried.TryGetValue(liquidator, out VictimToken v) && v != null && v.Carrier == liquidator) return v;
        carried.Remove(liquidator);
        return null;
    }

    // Suelta una víctima cargada en una casilla
    public void DropVictim(VictimToken v, int x, int y)
    {
        if (v == null) return;
        if (v.Carrier != null) carried.Remove(v.Carrier);
        v.Drop(x, y);
        victims[new Vector2Int(x, y)] = v;
    }

    // La víctima que carga el liquidador fue rescatada
    public bool RescueCarried(Transform liquidator)
    {
        VictimToken v = GetCarriedVictim(liquidator);
        if (v == null) return false;
        carried.Remove(liquidator);
        v.Rescue();
        onVictimRescued?.Invoke();
        return true;
    }

    // La víctima de la casilla fue rescatada: desaparece
    public bool RescueVictim(int x, int y)
    {
        var key = new Vector2Int(x, y);
        if (!victims.TryGetValue(key, out VictimToken v) || v == null) return false;
        victims.Remove(key);
        v.Rescue();
        onVictimRescued?.Invoke();
        return true;
    }

    // La víctima de la casilla murió (la alcanzó la radiación alta): desaparece en rojo
    public bool LoseVictim(int x, int y)
    {
        var key = new Vector2Int(x, y);
        if (!victims.TryGetValue(key, out VictimToken v) || v == null) return false;
        victims.Remove(key);
        v.Die();
        onVictimLost?.Invoke();
        return true;
    }

    // Un punto de interés con víctima que la radiación alcanzó antes de revelarlo:
    // en el juego original esa víctima se pierde
    public bool LosePointOfInterest(int x, int y)
    {
        PointOfInterest p = Get(x, y);
        if (p == null) return false;
        points.Remove(new Vector2Int(x, y));
        bool wasVictim = p.IsVictim;
        p.Reveal();
        if (wasVictim) onVictimLost?.Invoke();
        return wasVictim;
    }

    // La víctima que cargaba el liquidador murió (la radiación lo alcanzó)
    public bool LoseCarried(Transform liquidator)
    {
        VictimToken v = GetCarriedVictim(liquidator);
        if (v == null) return false;
        carried.Remove(liquidator);
        v.Die();
        onVictimLost?.Invoke();
        return true;
    }

    // Quita un sonar sin revelarlo ni contar nada (para sincronizar con el servidor)
    public bool RemovePoint(int x, int y)
    {
        var key = new Vector2Int(x, y);
        if (!points.TryGetValue(key, out PointOfInterest p)) return false;
        points.Remove(key);
        if (p != null) Destroy(p.gameObject);
        return true;
    }
}
