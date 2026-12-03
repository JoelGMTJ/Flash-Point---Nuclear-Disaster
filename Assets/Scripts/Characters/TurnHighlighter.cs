using UnityEngine;
using UnityEngine.Events;

// Lleva el turno de los liquidadores: ilumina al que le toca (anillo y foco) y resalta su retrato.
//
// Uso:
//   TurnHighlighter.Instance.SetCurrent(2);          // le toca al tercero de la lista
//   TurnHighlighter.Instance.SetCurrent(mover);      // o por su LiquidatorMover
//   TurnHighlighter.Instance.Next();                 // siguiente turno
//   TurnHighlighter.Instance.Clear();                // nadie iluminado
public class TurnHighlighter : MonoBehaviour
{
    public static TurnHighlighter Instance { get; private set; }

    [Tooltip("Liquidadores en orden de turno")]
    [SerializeField] private LiquidatorMover[] order;
    [Tooltip("Turno con el que empieza la partida (-1 = nadie)")]
    [SerializeField] private int startIndex = 0;

    [Header("Eventos")]
    public UnityEvent<int> onTurnChanged; // índice del liquidador en turno (-1 = nadie)

    private int current = -1;
    private LiquidatorPortrait[] portraits = new LiquidatorPortrait[0];

    public int CurrentIndex => current;
    public LiquidatorMover Current => current >= 0 && current < order.Length ? order[current] : null;

    public void Setup(LiquidatorMover[] liquidators) => order = liquidators;

    // Liquidador en la posición index del orden de turno (null si no hay)
    public LiquidatorMover Get(int index) => order != null && index >= 0 && index < order.Length ? order[index] : null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un TurnHighlighter en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        portraits = FindObjectsByType<LiquidatorPortrait>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        current = -2; // fuerza a aplicar aunque el índice sea el mismo
        SetCurrent(startIndex);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetCurrent(LiquidatorMover mover) => SetCurrent(System.Array.IndexOf(order, mover));

    public void SetCurrent(int index)
    {
        if (order == null) return;
        if (index < -1 || index >= order.Length) index = -1;
        if (index == current) return;
        current = index;

        for (int i = 0; i < order.Length; i++)
        {
            if (order[i] == null) continue;
            var h = order[i].GetComponent<LiquidatorHighlight>();
            if (h != null) h.SetHighlighted(i == current);
        }
        LiquidatorMover active = Current;
        foreach (LiquidatorPortrait p in portraits)
            if (p != null) p.SetActiveTurn(active != null && p.Liquidator == active);

        onTurnChanged?.Invoke(current);
    }

    public void Next()
    {
        if (order == null || order.Length == 0) return;
        SetCurrent((Mathf.Max(current, -1) + 1) % order.Length);
    }

    public void Clear() => SetCurrent(-1);

    [ContextMenu("Siguiente turno")] private void NextFromMenu() => Next();
}
