using UnityEngine;
using UnityEngine.Events;

// Puerta del tablero.
//  - Cerrada / abierta: cambia de modelo al instante (sin animación). Abierta, la reja
//    de metal desaparece y queda solo el marco.
//  - Vida (igual que las paredes):
//      Vida completa (2): puerta normal.
//      Vida 1: la reja se ve abollada y con hoyos (si está cerrada).
//      Vida 0: la puerta desaparece.
public class Door : MonoBehaviour
{
    [Header("Estado")]
    [SerializeField] private bool isOpen = false;

    [Header("Vida")]
    [SerializeField, Min(1)] private int maxHealth = 2;
    [SerializeField, Min(0)] private int health = 2;

    [Header("Modelos")]
    [Tooltip("Renderers de la puerta cerrada")]
    [SerializeField] private Renderer[] closedRenderers;
    [Tooltip("Renderers de la puerta cerrada y dañada (vida 1)")]
    [SerializeField] private Renderer[] damagedRenderers;
    [Tooltip("Renderers de la puerta abierta")]
    [SerializeField] private Renderer[] openRenderers;

    [Header("Eventos")]
    public UnityEvent<bool> onOpenChanged; // Recibe true si quedó abierta
    public UnityEvent<int> onHealthChanged; // Recibe la vida nueva
    public UnityEvent onDamaged;            // La puerta quedó dañada (vida 1)
    public UnityEvent onDestroyed;          // La puerta se destruyó (vida 0)

    public bool IsOpen => isOpen;
    public int Health => health;
    public int MaxHealth => maxHealth;
    public bool IsDamaged => health == 1;
    public bool IsDestroyed => health <= 0;

    private void Awake()
    {
        health = Mathf.Clamp(health, 0, maxHealth);
        UpdateVisuals();
    }

    // Para que al cambiar "isOpen" o la vida en el Inspector se vea el cambio en el editor
    private void OnValidate()
    {
        health = Mathf.Clamp(health, 0, maxHealth);
        UpdateRenderers();
    }

    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);
    public void Toggle() => SetOpen(!isOpen);

    public void SetOpen(bool open)
    {
        if (IsDestroyed || isOpen == open) return;

        isOpen = open;
        UpdateVisuals();
        onOpenChanged?.Invoke(isOpen);
    }

    // Quita vida a la puerta (por defecto 1)
    public void TakeDamage(int amount = 1)
    {
        if (amount <= 0 || IsDestroyed) return;
        SetHealth(health - amount);
    }

    // Regresa la puerta a su vida máxima y cerrada (y la vuelve a mostrar si estaba destruida)
    public void Repair()
    {
        isOpen = false;
        SetHealth(maxHealth);
        UpdateVisuals();
    }

    public void SetHealth(int value)
    {
        int previous = health;
        health = Mathf.Clamp(value, 0, maxHealth);
        if (health == previous) return;

        UpdateVisuals();
        onHealthChanged?.Invoke(health);

        if (health == 1 && previous > 1) onDamaged?.Invoke();
        if (health == 0) onDestroyed?.Invoke();
    }

    private void UpdateVisuals()
    {
        UpdateRenderers();

        // Con vida 0 la puerta desaparece. Se desactiva en lugar de destruirse
        // para poder repararla o consultarla después.
        gameObject.SetActive(!IsDestroyed);
    }

    private void UpdateRenderers()
    {
        bool damaged = health == 1;
        SetEnabled(openRenderers, isOpen);
        SetEnabled(closedRenderers, !isOpen && !damaged);
        SetEnabled(damagedRenderers, !isOpen && damaged);
    }

    private static void SetEnabled(Renderer[] renderers, bool enabled)
    {
        if (renderers == null) return;
        foreach (Renderer rend in renderers)
        {
            if (rend != null) rend.enabled = enabled;
        }
    }

    // Para probar desde el Inspector (clic derecho en el componente)
    [ContextMenu("Abrir o cerrar")]
    private void ToggleFromMenu() => Toggle();

    [ContextMenu("Dañar (-1 vida)")]
    private void DamageFromMenu() => TakeDamage();

    [ContextMenu("Reparar")]
    private void RepairFromMenu() => Repair();
}
