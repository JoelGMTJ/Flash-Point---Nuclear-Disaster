using TMPro;
using UnityEngine;

// Aguja del medidor Geiger: indica el daño de la casa (0 a 24).
// El slider "Daño" mueve la aguja (y el número, si hay); en juego lo controla HouseHealth automáticamente.
// La aguja gira alrededor de su pivote (el punto amarillo del sprite) y en 0° apunta a la derecha.
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class GeigerNeedle : MonoBehaviour
{
    public const int MaxValue = 24;

    [Header("Valor")]
    [Tooltip("Daño de la casa que marca la aguja")]
    [SerializeField, Range(0, MaxValue)] private int damage = 0;

    [Header("Control")]
    [Tooltip("Vida de la casa que controla la aguja. Vacío = se busca HouseHealth.Instance")]
    [SerializeField] private HouseHealth houseHealth;
    [Tooltip("Si está activo, en juego la aguja sigue el daño de la casa")]
    [SerializeField] private bool followHouseHealth = true;

    [Header("Ángulos (grados, 0 = apuntando a la derecha)")]
    [Tooltip("Ángulo con daño 0 (inicio de la zona verde)")]
    [SerializeField] private float minAngle = 160f;
    [Tooltip("Ángulo con daño 24 (final de la zona roja)")]
    [SerializeField] private float maxAngle = 20f;

    [Header("Número")]
    [Tooltip("Texto donde se muestra el número (esquina del medidor). Vacío = sin número")]
    [SerializeField] private TMP_Text valueText;
    [Tooltip("Activo: muestra la vida que le queda a la casa (24 - daño). Inactivo: muestra el daño, igual que la aguja")]
    [SerializeField] private bool showRemaining = false;

    [Header("Movimiento")]
    [Tooltip("Qué tan rápido llega la aguja al valor nuevo (0 = instantáneo)")]
    [SerializeField, Min(0)] private float smoothTime = 0.25f;
    [Tooltip("Temblor de la aguja, como un Geiger real (grados). Aumenta con el daño")]
    [SerializeField, Min(0)] private float jitter = 1.5f;

    private RectTransform rect;
    private float currentAngle;
    private float velocity;
    private HouseHealth subscribed;
    private int shownValue = -1;

    public int Damage => damage;

    private void OnEnable()
    {
        rect = (RectTransform)transform;
        currentAngle = TargetAngle();
        ApplyAngle(currentAngle);
    }

    private void Start()
    {
        if (!Application.isPlaying || !followHouseHealth) return;

        if (houseHealth == null) houseHealth = HouseHealth.Instance;
        if (houseHealth == null)
        {
            Debug.LogWarning("GeigerNeedle no encontró un HouseHealth en la escena.", this);
            return;
        }
        subscribed = houseHealth;
        subscribed.onDamageChanged.AddListener(SetDamage);
        SetDamage(subscribed.Damage);
    }

    private void OnDestroy()
    {
        if (subscribed != null) subscribed.onDamageChanged.RemoveListener(SetDamage);
    }

    public void SetDamage(int value)
    {
        damage = Mathf.Clamp(value, 0, MaxValue);
    }

    private float TargetAngle() => Mathf.Lerp(minAngle, maxAngle, (float)damage / MaxValue);

    private void Update()
    {
        if (rect == null) return;
        UpdateText();
        float target = TargetAngle();

        if (!Application.isPlaying)
        {
            // En el editor la aguja va directo al valor del slider
            currentAngle = target;
            ApplyAngle(currentAngle);
            return;
        }

        currentAngle = smoothTime > 0f
            ? Mathf.SmoothDampAngle(currentAngle, target, ref velocity, smoothTime)
            : target;

        float shake = 0f;
        if (jitter > 0f)
        {
            float k = 0.3f + 0.7f * damage / (float)MaxValue;
            shake = (Mathf.PerlinNoise(Time.time * 8f, 0.37f) - 0.5f) * 2f * jitter * k;
        }
        ApplyAngle(currentAngle + shake);
    }

    private void UpdateText()
    {
        if (valueText == null) return;
        int value = showRemaining ? MaxValue - damage : damage;
        if (value == shownValue && valueText.text.Length > 0) return;
        shownValue = value;
        valueText.text = value.ToString();
    }

    private void ApplyAngle(float angle)
    {
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    [ContextMenu("Probar: daño 0")] private void Test0() => SetDamage(0);
    [ContextMenu("Probar: daño 12")] private void Test12() => SetDamage(12);
    [ContextMenu("Probar: daño 24")] private void Test24() => SetDamage(24);
}
