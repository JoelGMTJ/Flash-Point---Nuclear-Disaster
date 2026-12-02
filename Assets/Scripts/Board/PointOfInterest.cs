using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Punto de interés (la "?" del juego original): un sonar animado sobre una casilla.
// Cuando un rescatador llega a la casilla se llama Reveal() y el sonar se desvanece;
// si era una víctima, PointsOfInterestBoard pone su ficha en la casilla.
// Normalmente no se usa directo: PointsOfInterestBoard.Instance.Place(x, y) / Reveal(x, y).
public class PointOfInterest : MonoBehaviour
{
    [Header("Casilla (misma convención que TX,Y)")]
    [SerializeField] private int x;
    [SerializeField] private int y;

    [Header("Qué hay escondido")]
    [Tooltip("true = víctima, false = falsa alarma")]
    [SerializeField] private bool isVictim = true;

    [Header("Sonar")]
    [SerializeField] private Renderer sonar;
    [SerializeField] private float fadeOutTime = 0.35f;

    [Header("Eventos")]
    public UnityEvent onRevealed;

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int TimeOffsetId = Shader.PropertyToID("_TimeOffset");
    private MaterialPropertyBlock block;
    private bool revealed;

    public int X => x;
    public int Y => y;
    public bool Revealed => revealed;
    public bool IsVictim { get => isVictim; set => isVictim = value; }
    public string TileName => $"T{x},{y}";

    public void Setup(int tileX, int tileY)
    {
        x = tileX;
        y = tileY;
    }

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        // Cada sonar empieza en un momento distinto para que no giren todos sincronizados
        SetProperties(1f, Random.value * 10f);
    }

    // El rescatador llegó: se desvanece y se destruye
    public void Reveal()
    {
        if (revealed) return;
        revealed = true;
        onRevealed?.Invoke();

        if (isActiveAndEnabled && fadeOutTime > 0f) StartCoroutine(FadeOut());
        else Destroy(gameObject);
    }

    private IEnumerator FadeOut()
    {
        Vector3 startScale = transform.localScale;
        for (float t = 0f; t < fadeOutTime; t += Time.deltaTime)
        {
            float k = 1f - t / fadeOutTime;
            SetFade(k);
            transform.localScale = startScale * (1f + (1f - k) * 0.25f);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void SetFade(float value)
    {
        if (sonar == null) return;
        sonar.GetPropertyBlock(block);
        block.SetFloat(FadeId, value);
        sonar.SetPropertyBlock(block);
    }

    private void SetProperties(float fade, float timeOffset)
    {
        if (sonar == null) return;
        sonar.GetPropertyBlock(block);
        block.SetFloat(FadeId, fade);
        block.SetFloat(TimeOffsetId, timeOffset);
        sonar.SetPropertyBlock(block);
    }

    [ContextMenu("Revelar (el rescatador llegó)")]
    private void RevealFromMenu()
    {
        // Por el tablero, para que aparezca la víctima si la hay
        if (PointsOfInterestBoard.Instance != null && PointsOfInterestBoard.Instance.Get(x, y) == this)
            PointsOfInterestBoard.Instance.Reveal(x, y);
        else
            Reveal();
    }
}
