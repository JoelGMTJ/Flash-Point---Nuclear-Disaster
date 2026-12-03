using System.Collections.Generic;
using UnityEngine;

// Paredes y puertas del tablero por su id del servidor ("W1".."W43", "D1".."D6", "E1".."E3").
// Cada pieza se llama igual que su id (lo hace Tools > Flash Point > Alinear y ordenar paredes y puertas).
//
// Lo que manda el servidor y cómo aplicarlo:
//   Estado ("borders": solo las que cambiaron)  ->  BoardBorders.Instance.Apply(border)
//   Evento "wall_damaged" {id, damage, destroyed} -> BoardBorders.Instance.WallDamaged(id, damage, destroyed)
//   Evento "door_destroyed" {id}                  -> BoardBorders.Instance.DoorDestroyed(id)
//
// BorderState tiene los mismos nombres que el JSON del servidor, así que sirve con JsonUtility.
public class BoardBorders : MonoBehaviour
{
    public static BoardBorders Instance { get; private set; }

    public const int WallType = 1;
    public const int DoorType = 2;

    // Un borde como lo manda el servidor
    [System.Serializable]
    public class BorderState
    {
        public string id;
        public int type;        // 1 = pared, 2 = puerta
        public int damage;      // marcas de daño (solo paredes)
        public bool open;       // puerta abierta
        public bool destroyed;  // ya no bloquea el paso
    }

    [Tooltip("Objeto que contiene las paredes y puertas (Environments/Board/Walls). Vacío = este mismo")]
    [SerializeField] private Transform root;

    private readonly Dictionary<string, WallHealth> walls = new Dictionary<string, WallHealth>();
    private readonly Dictionary<string, Door> doors = new Dictionary<string, Door>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un BoardBorders en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Vuelve a leer las piezas (incluye las destruidas, que están desactivadas)
    public void Refresh()
    {
        walls.Clear();
        doors.Clear();
        Transform r = root != null ? root : transform;
        foreach (WallHealth w in r.GetComponentsInChildren<WallHealth>(true)) Add(walls, w.name, w);
        foreach (Door d in r.GetComponentsInChildren<Door>(true)) Add(doors, d.name, d);
    }

    private void Add<T>(Dictionary<string, T> map, string id, T piece) where T : Component
    {
        if (map.ContainsKey(id)) Debug.LogWarning($"Hay dos piezas con el id {id}.", piece);
        else map[id] = piece;
    }

    public WallHealth GetWall(string id)
    {
        walls.TryGetValue(id, out WallHealth w);
        return w;
    }

    public Door GetDoor(string id)
    {
        doors.TryGetValue(id, out Door d);
        return d;
    }

    // Aplica el estado completo de un borde (de la lista "borders" del servidor)
    public bool Apply(BorderState border)
    {
        if (border == null) return false;
        if (border.type == DoorType || doors.ContainsKey(border.id)) return ApplyDoor(border.id, border.open, border.destroyed);
        return WallDamaged(border.id, border.damage, border.destroyed);
    }

    public void ApplyAll(IEnumerable<BorderState> borders)
    {
        foreach (BorderState b in borders) Apply(b);
    }

    // Evento "wall_damaged": damage = marcas que ya tiene la pared (1 = dañada, 2 = destruida)
    public bool WallDamaged(string id, int damage, bool destroyed)
    {
        WallHealth w = GetWall(id);
        if (w == null)
        {
            Debug.LogWarning($"No existe la pared {id}.", this);
            return false;
        }
        w.SetHealth(destroyed ? 0 : w.MaxHealth - damage);
        return true;
    }

    // Evento "door_destroyed"
    public bool DoorDestroyed(string id) => ApplyDoor(id, false, true);

    public bool ApplyDoor(string id, bool open, bool destroyed)
    {
        Door d = GetDoor(id);
        if (d == null)
        {
            Debug.LogWarning($"No existe la puerta {id}.", this);
            return false;
        }
        if (destroyed)
        {
            d.SetHealth(0);
        }
        else
        {
            if (d.IsDestroyed) d.Repair();
            d.SetOpen(open);
        }
        return true;
    }

    // Deja todas las paredes y puertas como al inicio de la partida (para una partida nueva)
    public void ResetAll()
    {
        foreach (WallHealth w in walls.Values) if (w != null) w.Repair();
        foreach (Door d in doors.Values) if (d != null) d.Repair();
    }
}
