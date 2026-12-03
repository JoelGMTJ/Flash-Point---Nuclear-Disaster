using UnityEngine;
using UnityEngine.Events;

// Vida de una pared del tablero.
//  - Vida completa (2): se ve el modelo intacto.
//  - Vida 1: se oculta el modelo intacto y se muestra el modelo dañado.
//  - Vida 0: la pared desaparece (se desactiva el GameObject).
public class WallHealth : MonoBehaviour
{
    [Header("Vida")]
    [SerializeField, Min(1)] private int maxHealth = 2;
    [SerializeField, Min(0)] private int health = 2;

    [Header("Modelos")]
    [Tooltip("Renderers del modelo intacto (se ven mientras la vida sea mayor a 1)")]
    [SerializeField] private Renderer[] intactRenderers;
    [Tooltip("Objeto con el modelo dañado (se ve cuando la vida es 1)")]
    [SerializeField] private GameObject damagedModel;

    [Header("Eventos")]
    public UnityEvent<int> onHealthChanged; // Recibe la vida nueva
    public UnityEvent onDamaged;            // La pared quedó dañada (vida 1)
    public UnityEvent onDestroyed;          // La pared se destruyó (vida 0)

    public int Health => health;
    public int MaxHealth => maxHealth;
    public bool IsDamaged => health == 1;
    public bool IsDestroyed => health <= 0;

    private void Awake()
    {
        health = Mathf.Clamp(health, 0, maxHealth);
        UpdateVisuals();
    }

    // Quita vida a la pared (por defecto 1)
    public void TakeDamage(int amount = 1)
    {
        if (amount <= 0 || IsDestroyed) return;
        SetHealth(health - amount);
    }

    // Regresa la pared a su vida máxima (y la vuelve a mostrar si estaba destruida)
    public void Repair()
    {
        SetHealth(maxHealth);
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
        bool showIntact = health > 1;
        bool showDamaged = health == 1;

        foreach (Renderer rend in intactRenderers)
        {
            if (rend != null) rend.enabled = showIntact;
        }

        if (damagedModel != null) damagedModel.SetActive(showDamaged);

        // Con vida 0 la pared desaparece. Se desactiva en lugar de destruirse
        // para poder repararla o consultarla después.
        gameObject.SetActive(health > 0);
    }

    // Para probar desde el Inspector (clic derecho en el componente)
    [ContextMenu("Dañar (-1 vida)")]
    private void DamageFromMenu() => TakeDamage();

    [ContextMenu("Reparar")]
    private void RepairFromMenu() => Repair();
}
