using UnityEngine;

// Hace "respirar" la luz verde del humo radiactivo: la intensidad de la luz y el brillo
// del piso suben y bajan suavemente, con un poco de parpadeo irregular.
public class RadioactiveGlow : MonoBehaviour
{
    [SerializeField] private Light glowLight;
    [SerializeField] private Renderer groundGlow;

    [Header("Pulso")]
    [SerializeField] private float baseIntensity = 2.5f;
    [SerializeField] private float pulseAmount = 0.8f;
    [SerializeField] private float pulseSpeed = 1.6f;
    [SerializeField] private float flicker = 0.25f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;
    private Color groundColor = Color.white;
    private float seed;

    private void Awake()
    {
        seed = Random.value * 100f;
        block = new MaterialPropertyBlock();
        if (groundGlow != null && groundGlow.sharedMaterial != null && groundGlow.sharedMaterial.HasProperty(BaseColorId))
            groundColor = groundGlow.sharedMaterial.GetColor(BaseColorId);
    }

    private void Update()
    {
        float t = Time.time + seed;
        float pulse = Mathf.Sin(t * pulseSpeed) * 0.5f + 0.5f;
        float noise = Mathf.PerlinNoise(t * 6f, seed) - 0.5f;
        float k = Mathf.Clamp01(pulse + noise * flicker * 2f);

        if (glowLight != null) glowLight.intensity = baseIntensity + (k - 0.5f) * 2f * pulseAmount;

        if (groundGlow != null)
        {
            groundGlow.GetPropertyBlock(block);
            Color c = groundColor;
            c.a *= 0.75f + 0.5f * k;
            block.SetColor(BaseColorId, c);
            groundGlow.SetPropertyBlock(block);
        }
    }
}
