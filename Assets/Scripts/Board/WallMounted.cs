using UnityEngine;

// Para props colgados en una pared (letreros, etc.).
// Escucha la vida de la pared y esconde el prop cuando la pared se daña, para que no se
// quede flotando cuando la pared se rompe o desaparece. Si la pared se repara, el prop
// vuelve a aparecer.
[DisallowMultipleComponent]
public class WallMounted : MonoBehaviour
{
    [Tooltip("Pared en la que está colgado el prop")]
    [SerializeField] private WallHealth wall;

    [Tooltip("Si está activo, el prop desaparece en cuanto la pared se daña (vida 1). " +
             "Si no, solo desaparece cuando la pared se destruye (vida 0).")]
    [SerializeField] private bool hideWhenDamaged = true;

    private Renderer[] renderers;
    private Collider[] colliders;
    private bool subscribed;

    public WallHealth Wall
    {
        get => wall;
        set
        {
            Unsubscribe();
            wall = value;
            if (isActiveAndEnabled) Subscribe();
            Refresh();
        }
    }

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
    }

    private void OnEnable()
    {
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Subscribe()
    {
        if (wall == null || subscribed) return;
        wall.onHealthChanged.AddListener(OnWallHealthChanged);
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (wall == null || !subscribed) return;
        wall.onHealthChanged.RemoveListener(OnWallHealthChanged);
        subscribed = false;
    }

    private void OnWallHealthChanged(int health) => Refresh();

    // Muestra u oculta el prop según la vida actual de la pared
    public void Refresh()
    {
        bool visible = wall == null || (hideWhenDamaged ? wall.Health >= wall.MaxHealth : wall.Health > 0);

        if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
        if (colliders == null) colliders = GetComponentsInChildren<Collider>(true);
        foreach (Renderer r in renderers) if (r != null) r.enabled = visible;
        foreach (Collider c in colliders) if (c != null) c.enabled = visible;
    }
}
