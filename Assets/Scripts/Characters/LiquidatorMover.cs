using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Mueve a un liquidador por el tablero: gira hacia la casilla destino y se desliza hasta ella.
// No usa animaciones. Si se piden varios movimientos seguidos se hacen en orden.
// Si hay varios liquidadores en la misma casilla se acomodan para no encimarse.
//
// Uso (casillas con la convención de Unity, TX,Y):
//   mover.MoveTo(3, 2);
//   mover.MoveAlong(new[] { new Vector2Int(2, 2), new Vector2Int(3, 2) });  // camino casilla por casilla
//   mover.Teleport(2, 1);                                                   // sin animación
// Desde el servidor (x = columna, y = fila):
//   mover.MoveTo(BoardGrid.FromServer(x, y));
public class LiquidatorMover : MonoBehaviour
{
    [Header("Casilla actual (misma convención que TX,Y)")]
    [SerializeField] private int x = 1;
    [SerializeField] private int y = 1;

    [Header("Movimiento")]
    [Tooltip("Grados por segundo al girar")]
    [SerializeField, Min(1)] private float turnSpeed = 1080f;
    [Tooltip("Unidades por segundo al deslizarse (una casilla mide 2.5)")]
    [SerializeField, Min(0.1f)] private float moveSpeed = 8f;
    [Tooltip("Si es menor a este ángulo ya no gira antes de avanzar")]
    [SerializeField, Range(0, 45)] private float facingTolerance = 2f;

    [Header("Eventos")]
    public UnityEvent<int, int> onArrived; // Llegó a una casilla (x, y)

    // Liquidadores en cada casilla, para acomodarlos cuando comparten casilla
    private static readonly Dictionary<Vector2Int, List<LiquidatorMover>> occupants =
        new Dictionary<Vector2Int, List<LiquidatorMover>>();

    private readonly Queue<Vector2Int> pending = new Queue<Vector2Int>();
    private Coroutine routine;
    private Coroutine settleRoutine;
    private bool registered;

    public int X => x;
    public int Y => y;
    public Vector2Int Tile => new Vector2Int(x, y);
    public string TileName => $"T{x},{y}";
    public bool IsMoving => routine != null;

    private void Start()
    {
        Register(Tile);
        SettleAll(Tile, instant: true);
    }

    private void OnDisable()
    {
        Unregister();
        routine = null;
        settleRoutine = null;
        pending.Clear();
    }

    // ---------- API ----------

    public void MoveTo(Vector2Int tile) => MoveTo(tile.x, tile.y);

    // Gira hacia la casilla y se desliza hasta ella (se forma en la fila si ya se está moviendo)
    public void MoveTo(int tileX, int tileY)
    {
        if (BoardGrid.Instance == null || !BoardGrid.Instance.Exists(tileX, tileY))
        {
            Debug.LogWarning($"{name}: no existe la casilla T{tileX},{tileY}.", this);
            return;
        }
        pending.Enqueue(new Vector2Int(tileX, tileY));
        if (routine == null) routine = StartCoroutine(ProcessQueue());
    }

    // Recorre un camino casilla por casilla
    public void MoveAlong(IEnumerable<Vector2Int> path)
    {
        foreach (Vector2Int t in path) MoveTo(t);
    }

    // Lo pone en la casilla al instante (para el inicio de la partida)
    public void Teleport(int tileX, int tileY)
    {
        StopMoving();
        Unregister();
        Vector2Int old = Tile;
        x = tileX;
        y = tileY;
        Register(Tile);
        SettleAll(old, instant: true);
        SettleAll(Tile, instant: true);
    }

    // Lo voltea a ver hacia una casilla sin moverse
    public void FaceTile(int tileX, int tileY)
    {
        if (BoardGrid.Instance == null) return;
        Vector3 dir = BoardGrid.Instance.TileCenter(tileX, tileY) - BoardGrid.Instance.TileCenter(x, y);
        dir.y = 0f;
        if (dir.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(dir);
    }

    public void StopMoving()
    {
        pending.Clear();
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }

    // ---------- Movimiento ----------

    private IEnumerator ProcessQueue()
    {
        while (pending.Count > 0)
        {
            Vector2Int target = pending.Dequeue();
            if (target == Tile) continue;

            // Sale de su casilla: los que se quedan se reacomodan
            Vector2Int from = Tile;
            Unregister();
            SettleAll(from, instant: false);

            x = target.x;
            y = target.y;
            Register(target);
            Vector3 end = SlotPosition(target, this);

            yield return TurnTowards(end);
            yield return SlideTo(end);

            SettleAll(target, instant: false); // hace espacio con los que ya estaban
            onArrived?.Invoke(x, y);
        }
        routine = null;
    }

    private IEnumerator TurnTowards(Vector3 point)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) yield break;

        Quaternion goal = Quaternion.LookRotation(dir);
        while (Quaternion.Angle(transform.rotation, goal) > facingTolerance)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, turnSpeed * Time.deltaTime);
            yield return null;
        }
        transform.rotation = goal;
    }

    private IEnumerator SlideTo(Vector3 point)
    {
        while ((transform.position - point).sqrMagnitude > 1e-6f)
        {
            transform.position = Vector3.MoveTowards(transform.position, point, moveSpeed * Time.deltaTime);
            yield return null;
        }
        transform.position = point;
    }

    // ---------- Acomodo dentro de la casilla ----------

    private void Register(Vector2Int tile)
    {
        if (registered) return;
        if (!occupants.TryGetValue(tile, out List<LiquidatorMover> list))
        {
            list = new List<LiquidatorMover>();
            occupants[tile] = list;
        }
        list.Add(this);
        registered = true;
    }

    private void Unregister()
    {
        if (!registered) return;
        if (occupants.TryGetValue(Tile, out List<LiquidatorMover> list)) list.Remove(this);
        registered = false;
    }

    // Lugar de un liquidador dentro de la casilla según cuántos hay en ella
    private static Vector3 SlotPosition(Vector2Int tile, LiquidatorMover who)
    {
        BoardGrid grid = BoardGrid.Instance;
        Vector3 center = grid != null ? grid.TileCenter(tile.x, tile.y) : who.transform.position;
        if (!occupants.TryGetValue(tile, out List<LiquidatorMover> list) || list.Count <= 1) return center;

        int index = Mathf.Max(0, list.IndexOf(who));
        float size = grid != null ? grid.TileSize : 2.5f;
        float radius = size * (list.Count == 2 ? 0.22f : 0.28f);
        float angle = (45f + 360f * index / list.Count) * Mathf.Deg2Rad;
        return center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }

    // Acomoda a los que están quietos en la casilla
    private static void SettleAll(Vector2Int tile, bool instant)
    {
        if (!occupants.TryGetValue(tile, out List<LiquidatorMover> list)) return;
        foreach (LiquidatorMover m in list)
        {
            if (m.IsMoving && m.Tile == tile && !instant) continue; // va en camino; ya llegará a su lugar
            Vector3 p = SlotPosition(tile, m);
            if (instant || !m.isActiveAndEnabled) m.transform.position = p;
            else
            {
                if (m.settleRoutine != null) m.StopCoroutine(m.settleRoutine);
                m.settleRoutine = m.StartCoroutine(m.Settle(p));
            }
        }
    }

    // Pequeño deslizamiento para hacer espacio (sin girar)
    private IEnumerator Settle(Vector3 point)
    {
        yield return SlideTo(point);
        settleRoutine = null;
    }

#if UNITY_EDITOR
    // Para probar desde el Inspector (clic derecho en el componente)
    [ContextMenu("Probar: mover a la casilla de la derecha (Y + 1)")] private void TestRight() => MoveTo(x, y + 1);
    [ContextMenu("Probar: mover a la casilla de la izquierda (Y - 1)")] private void TestLeft() => MoveTo(x, y - 1);
    [ContextMenu("Probar: mover a la casilla de abajo (X + 1)")] private void TestDown() => MoveTo(x + 1, y);
    [ContextMenu("Probar: mover a la casilla de arriba (X - 1)")] private void TestUp() => MoveTo(x - 1, y);
#endif
}
