using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Acceso a la radiación de todas las casillas del tablero por coordenadas (X, Y),
// con la misma convención que los nombres de las casillas "TX,Y".
//
// Uso típico al recibir datos del servidor:
//   RadiationBoard.Instance.SetLevel(3, 5, TileRadiation.High);
//   int nivel = RadiationBoard.Instance.GetLevel(3, 5);
//   RadiationBoard.Instance.ClearAll();
public class RadiationBoard : MonoBehaviour
{
    public static RadiationBoard Instance { get; private set; }

    [System.Serializable]
    public class TileLevelEvent : UnityEvent<int, int, int> { } // x, y, nivel

    [Tooltip("Se llama cada vez que cambia el nivel de cualquier casilla (x, y, nivel)")]
    public TileLevelEvent onTileLevelChanged;

    private readonly Dictionary<Vector2Int, TileRadiation> tiles = new Dictionary<Vector2Int, TileRadiation>();

    public IReadOnlyCollection<TileRadiation> Tiles => tiles.Values;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un RadiationBoard en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Vuelve a buscar todas las casillas con TileRadiation (por si se agregan en ejecución)
    public void Refresh()
    {
        foreach (TileRadiation t in tiles.Values)
            if (t != null) t.onLevelChanged.RemoveListener(OnTileChanged(t));

        tiles.Clear();
        listeners.Clear();
        foreach (TileRadiation t in GetComponentsInChildren<TileRadiation>(true))
        {
            var key = new Vector2Int(t.X, t.Y);
            if (tiles.ContainsKey(key))
            {
                Debug.LogWarning($"La casilla {t.TileName} tiene más de un TileRadiation.", t);
                continue;
            }
            tiles[key] = t;
            t.onLevelChanged.AddListener(OnTileChanged(t));
        }
    }

    public TileRadiation Get(int x, int y)
    {
        tiles.TryGetValue(new Vector2Int(x, y), out TileRadiation t);
        return t;
    }

    // Cambia el nivel de una casilla. Regresa false si la casilla no existe.
    public bool SetLevel(int x, int y, int level)
    {
        TileRadiation t = Get(x, y);
        if (t == null)
        {
            Debug.LogWarning($"No existe la casilla T{x},{y} para poner radiación.");
            return false;
        }
        t.SetLevel(level);
        return true;
    }

    // Nivel de una casilla (0 si no existe)
    public int GetLevel(int x, int y)
    {
        TileRadiation t = Get(x, y);
        return t != null ? t.Level : TileRadiation.None;
    }

    // Sube un nivel la casilla (0 -> 1 -> 2)
    public bool Increase(int x, int y)
    {
        TileRadiation t = Get(x, y);
        if (t == null) return false;
        t.Increase();
        return true;
    }

    // Quita la radiación de todas las casillas
    public void ClearAll()
    {
        foreach (TileRadiation t in tiles.Values) t.Clear();
    }

    // --- Avisa con las coordenadas cuando cambia una casilla
    private readonly Dictionary<TileRadiation, UnityAction<int>> listeners = new Dictionary<TileRadiation, UnityAction<int>>();

    private UnityAction<int> OnTileChanged(TileRadiation t)
    {
        if (!listeners.TryGetValue(t, out UnityAction<int> action))
        {
            action = level => onTileLevelChanged?.Invoke(t.X, t.Y, level);
            listeners[t] = action;
        }
        return action;
    }
}
