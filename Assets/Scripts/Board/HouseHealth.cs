using UnityEngine;
using UnityEngine.Events;

// Vida de la casa: suma el daño de todas las paredes del tablero.
// Cada punto de vida que pierde una pared es 1 de daño (pared dañada = 1, destruida = 2),
// igual que los cubos de daño del juego original. Con 24 de daño la casa colapsa.
//
// Uso:
//   int dano = HouseHealth.Instance.Damage;
//   HouseHealth.Instance.onDamageChanged.AddListener(d => ...);
public class HouseHealth : MonoBehaviour
{
    public static HouseHealth Instance { get; private set; }

    [Header("Paredes")]
    [Tooltip("Objeto que contiene todas las paredes (Environments/Board/Walls). Vacío = este mismo objeto")]
    [SerializeField] private Transform wallsRoot;
    [Tooltip("Si está activo, el daño de las puertas también cuenta")]
    [SerializeField] private bool countDoors = false;

    [Header("Daño")]
    [SerializeField, Min(1)] private int maxDamage = 24;
    [Tooltip("Solo lectura: daño actual de la casa")]
    [SerializeField] private int damage;

    [Header("Eventos")]
    public UnityEvent<int> onDamageChanged; // Recibe el daño nuevo
    public UnityEvent onCollapsed;          // Se llegó al daño máximo

    private WallHealth[] walls = new WallHealth[0];
    private Door[] doors = new Door[0];

    public int Damage => damage;
    public int MaxDamage => maxDamage;
    public int RemainingHealth => Mathf.Max(0, maxDamage - damage);
    public float Damage01 => Mathf.Clamp01((float)damage / maxDamage);
    public bool IsCollapsed => damage >= maxDamage;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un HouseHealth en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
        Refresh();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (Instance == this) Instance = null;
    }

    // Vuelve a buscar las paredes (incluye las destruidas, que están desactivadas)
    public void Refresh()
    {
        Unsubscribe();
        Transform root = wallsRoot != null ? wallsRoot : transform;
        walls = root.GetComponentsInChildren<WallHealth>(true);
        doors = root.GetComponentsInChildren<Door>(true);

        foreach (WallHealth w in walls) w.onHealthChanged.AddListener(OnPieceChanged);
        foreach (Door d in doors) d.onHealthChanged.AddListener(OnPieceChanged);

        Recalculate();
    }

    private void Unsubscribe()
    {
        foreach (WallHealth w in walls) if (w != null) w.onHealthChanged.RemoveListener(OnPieceChanged);
        foreach (Door d in doors) if (d != null) d.onHealthChanged.RemoveListener(OnPieceChanged);
    }

    private void OnPieceChanged(int _) => Recalculate();

    // Suma el daño de todas las piezas
    public void Recalculate()
    {
        int total = 0;
        foreach (WallHealth w in walls) if (w != null) total += w.MaxHealth - w.Health;
        if (countDoors)
            foreach (Door d in doors) if (d != null) total += d.MaxHealth - d.Health;

        // Sin tope: igual que el servidor, el último golpe puede pasar de 24 (la aguja se queda en 24)
        if (total == damage) return;

        bool wasCollapsed = IsCollapsed;
        damage = total;
        onDamageChanged?.Invoke(damage);
        if (IsCollapsed && !wasCollapsed) onCollapsed?.Invoke();
    }

    // Para probar desde el Inspector (clic derecho en el componente)
    [ContextMenu("Dañar una pared al azar")]
    private void DamageRandomWall()
    {
        var alive = System.Array.FindAll(walls, w => w != null && !w.IsDestroyed);
        if (alive.Length > 0) alive[Random.Range(0, alive.Length)].TakeDamage();
    }

    [ContextMenu("Reparar todas las paredes")]
    private void RepairAll()
    {
        foreach (WallHealth w in walls) if (w != null) w.Repair();
        foreach (Door d in doors) if (d != null) d.Repair();
    }
}
