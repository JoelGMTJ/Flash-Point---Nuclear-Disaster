using UnityEngine;

// Ilumina al liquidador que tiene el turno: anillo de luz en el piso y un foco desde arriba.
// Lo controla TurnHighlighter; para probar a mano usa SetHighlighted(true/false).
public class LiquidatorHighlight : MonoBehaviour
{
    [SerializeField] private Renderer ring;
    [SerializeField] private Light spot;
    [Tooltip("Intensidad del foco cuando está iluminado")]
    [SerializeField, Min(0)] private float spotIntensity = 60f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.25f;
    [SerializeField] private bool highlighted;

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private MaterialPropertyBlock block;
    private float current;

    public bool Highlighted => highlighted;

    public void Setup(Renderer ringRenderer, Light spotLight)
    {
        ring = ringRenderer;
        spot = spotLight;
    }

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        current = highlighted ? 1f : 0f;
        Apply();
    }

    public void SetHighlighted(bool value)
    {
        highlighted = value;
        if (!isActiveAndEnabled)
        {
            current = value ? 1f : 0f;
            Apply();
        }
    }

    private void Update()
    {
        float target = highlighted ? 1f : 0f;
        if (Mathf.Approximately(current, target)) return;
        current = Mathf.MoveTowards(current, target, Time.deltaTime / fadeTime);
        Apply();
    }

    private void Apply()
    {
        if (block == null) block = new MaterialPropertyBlock();
        if (ring != null)
        {
            ring.enabled = current > 0f;
            ring.GetPropertyBlock(block);
            block.SetFloat(FadeId, current);
            ring.SetPropertyBlock(block);
        }
        if (spot != null)
        {
            spot.enabled = current > 0f;
            spot.intensity = spotIntensity * current;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            current = highlighted ? 1f : 0f;
            Apply();
        };
    }
#endif
}
