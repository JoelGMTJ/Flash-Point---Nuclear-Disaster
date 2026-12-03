using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Retrato de un liquidador en la UI.
//  - Si hay una víctima en su misma casilla (o la va cargando), su ícono aparece en la
//    esquina superior derecha del retrato.
//  - Cuando es su turno (TurnHighlighter) el retrato crece un poco y su marco se pinta.
//  - Abajo muestra sus puntos de acción (AP): en su turno, los que le quedan; fuera de su
//    turno, los que tiene guardados para el siguiente.
public class LiquidatorPortrait : MonoBehaviour
{
    [Tooltip("Liquidador de este retrato")]
    [SerializeField] private LiquidatorMover liquidator;
    [Tooltip("Imagen de la esquina donde se muestra la víctima")]
    [SerializeField] private Image victimBadge;
    [SerializeField, Min(0.01f)] private float popTime = 0.2f;

    [Header("Turno")]
    [Tooltip("Marco del retrato")]
    [SerializeField] private Image frame;
    [SerializeField] private Color frameColor = Color.white;
    [SerializeField] private Color activeFrameColor = new Color(1f, 0.82f, 0.2f, 1f);
    [SerializeField] private float activeScale = 1.12f;
    [SerializeField, Min(0.01f)] private float turnFadeTime = 0.2f;

    [Header("Puntos de acción")]
    [SerializeField] private TMP_Text apText;
    [SerializeField] private Color apActiveColor = new Color(1f, 0.82f, 0.2f, 1f);
    [SerializeField] private Color apIdleColor = new Color(0.75f, 0.76f, 0.72f, 1f);

    private Sprite shown;
    private int ap = -1;
    private float popT = 1f;
    private bool activeTurn;
    private float turnT;

    public LiquidatorMover Liquidator => liquidator;

    public void Setup(LiquidatorMover mover, Image badge, Image frameImage)
    {
        liquidator = mover;
        victimBadge = badge;
        frame = frameImage;
    }

    public int ActionPoints => ap;

    public void SetApText(TMP_Text text)
    {
        apText = text;
        RefreshAp();
    }

    // Lo llama TurnHighlighter
    public void SetActiveTurn(bool value)
    {
        activeTurn = value;
        RefreshAp();
    }

    // Puntos de acción que tiene ahora (los manda el servidor en cada acción)
    public void SetActionPoints(int value)
    {
        if (value == ap) return;
        bool show = ap >= 0;
        ap = Mathf.Max(0, value);
        RefreshAp();
        if (show && apText != null && isActiveAndEnabled) StartCoroutine(PopAp());
    }

    private void RefreshAp()
    {
        if (apText == null) return;
        apText.text = $"{Mathf.Max(0, ap)}<size=60%> AP</size>";
        apText.color = activeTurn ? apActiveColor : apIdleColor;
    }

    private System.Collections.IEnumerator PopAp()
    {
        RectTransform t = apText.rectTransform;
        const float time = 0.25f;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(e / time * Mathf.PI));
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    private void Awake()
    {
        if (victimBadge != null) victimBadge.enabled = false;
        RefreshAp();
    }

    private void Update()
    {
        UpdateTurn();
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

    private void UpdateTurn()
    {
        float target = activeTurn ? 1f : 0f;
        if (Mathf.Approximately(turnT, target)) return;
        turnT = Mathf.MoveTowards(turnT, target, Time.deltaTime / turnFadeTime);
        transform.localScale = Vector3.one * Mathf.Lerp(1f, activeScale, turnT);
        if (frame != null) frame.color = Color.Lerp(frameColor, activeFrameColor, turnT);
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
