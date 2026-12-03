using UnityEngine;
using UnityEngine.Events;

// Nivel de radiación de una casilla del tablero.
//  0 = sin radiación (no se ve nada)
//  1 = nivel bajo (humo gris verdoso)
//  2 = nivel alto (humo verde denso con luz)
// Los dos efectos ya están en la casilla, apagados; solo se activa el del nivel actual.
// Para cambiarlo desde código usa SetLevel(), o RadiationBoard.Instance.SetLevel(x, y, nivel).
public class TileRadiation : MonoBehaviour
{
    public const int None = 0;
    public const int Low = 1;
    public const int High = 2;

    [Header("Casilla (misma convención que TX,Y)")]
    [SerializeField] private int x;
    [SerializeField] private int y;

    [Header("Nivel de radiación (0 = nada, 1 = bajo, 2 = alto)")]
    [SerializeField, Range(None, High)] private int level = None;

    [Header("Efectos")]
    [SerializeField] private GameObject lowEffect;
    [SerializeField] private GameObject highEffect;

    [Header("Eventos")]
    public UnityEvent<int> onLevelChanged; // Recibe el nivel nuevo

    public int X => x;
    public int Y => y;
    public int Level => level;
    public string TileName => $"T{x},{y}";

    private void Awake()
    {
        ApplyVisuals();
    }

    public void SetLevel(int value)
    {
        value = Mathf.Clamp(value, None, High);
        if (value == level) return;

        level = value;
        ApplyVisuals();
        onLevelChanged?.Invoke(level);
    }

    // Sube un nivel (0 -> 1 -> 2)
    public void Increase() => SetLevel(level + 1);

    // Quita la radiación de la casilla
    public void Clear() => SetLevel(None);

    // Lo usa el generador del editor para conectar la casilla con sus efectos
    public void Setup(int tileX, int tileY, GameObject low, GameObject high)
    {
        x = tileX;
        y = tileY;
        lowEffect = low;
        highEffect = high;
        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        if (lowEffect != null) lowEffect.SetActive(level == Low);
        if (highEffect != null) highEffect.SetActive(level == High);
    }

#if UNITY_EDITOR
    // Al cambiar el nivel en el Inspector se actualiza la casilla en la escena.
    // (Se hace un momento después porque Unity no deja activar objetos dentro de OnValidate.)
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) ApplyVisuals();
        };
    }
#endif

    // Para probar desde el Inspector (clic derecho en el componente)
    [ContextMenu("Nivel 0 (sin radiación)")] private void LevelNoneFromMenu() => SetLevel(None);
    [ContextMenu("Nivel 1 (bajo)")] private void LevelLowFromMenu() => SetLevel(Low);
    [ContextMenu("Nivel 2 (alto)")] private void LevelHighFromMenu() => SetLevel(High);
}
