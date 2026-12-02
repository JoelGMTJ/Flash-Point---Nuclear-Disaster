using UnityEngine;
using UnityEngine.UI;

// Retrato de un liquidador en la UI. Si hay una víctima en su misma casilla
// (o la va cargando), su ícono aparece en la esquina superior derecha del retrato.
public class LiquidatorPortrait : MonoBehaviour
{
    [Tooltip("Liquidador de este retrato")]
    [SerializeField] private LiquidatorMover liquidator;
    [Tooltip("Imagen de la esquina donde se muestra la víctima")]
    [SerializeField] private Image victimBadge;
    [SerializeField, Min(0.01f)] private float popTime = 0.2f;

    private Sprite shown;
    private float popT = 1f;

    public LiquidatorMover Liquidator => liquidator;

    public void Setup(LiquidatorMover mover, Image badge)
    {
        liquidator = mover;
        victimBadge = badge;
    }

    private void Awake()
    {
        if (victimBadge != null) victimBadge.enabled = false;
    }

    private void Update()
    {
        if (victimBadge == null) return;

        Sprite face = CurrentVictimFace();
        if (face != shown)
        {
            shown = face;
            victimBadge.enabled = face != null;
            if (face != null)
            {
                victimBadge.sprite = face;
                popT = 0f;
            }
        }

        // Pequeño rebote al aparecer
        if (popT < 1f)
        {
            popT = Mathf.Min(1f, popT + Time.deltaTime / popTime);
            float k = popT - 1f;
            victimBadge.rectTransform.localScale = Vector3.one * (1f + 2.2f * k * k * k + 1.2f * k * k);
        }
    }

    private Sprite CurrentVictimFace()
    {
        PointsOfInterestBoard board = PointsOfInterestBoard.Instance;
        if (liquidator == null || board == null) return null;

        // La que va cargando
        VictimToken v = board.GetCarriedVictim(liquidator.transform);
        // La que está en su casilla (solo cuando ya llegó, no mientras camina)
        if (v == null && !liquidator.IsMoving) v = board.GetVictim(liquidator.X, liquidator.Y);
        return v != null ? v.Face : null;
    }
}
