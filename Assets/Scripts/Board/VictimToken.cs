using System.Collections;
using UnityEngine;

// Ficha de una víctima: aparece en la casilla cuando se revela un punto de interés.
// Está acostada en el piso como una ficha de juego de mesa. Si un liquidador la carga
// (Follow), flota sobre su cabeza mirando a la cámara hasta que la suelte (Drop) o la rescate (Rescue).
// Normalmente se usa desde PointsOfInterestBoard.
public class VictimToken : MonoBehaviour
{
    [Header("Ícono")]
    [SerializeField] private SpriteRenderer icon;
    [Tooltip("Caras posibles (hombres y mujeres)")]
    [SerializeField] private Sprite[] faces;

    [Header("Animación")]
    [SerializeField, Min(0.01f)] private float popTime = 0.35f;
    [Tooltip("Altura sobre la cabeza del liquidador cuando la carga")]
    [SerializeField] private float carriedHeight = 3.4f;
    [SerializeField] private float carriedScale = 0.6f;

    [Header("Casilla (misma convención que TX,Y)")]
    [SerializeField] private int x;
    [SerializeField] private int y;

    private Transform carrier;
    private Vector3 baseScale = Vector3.one;
    private Coroutine scaleRoutine;

    public int X => x;
    public int Y => y;
    public bool IsCarried => carrier != null;
    public Transform Carrier => carrier;
    public int FaceCount => faces != null ? faces.Length : 0;
    public Sprite Face => icon != null ? icon.sprite : null;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    // La pone en su casilla con una cara (-1 = al azar) y la hace aparecer
    public void Show(int tileX, int tileY, int face = -1)
    {
        x = tileX;
        y = tileY;
        SetFace(face);
        LieOnFloor();
        PlayScale(0f, 1f);
    }

    public void SetFace(int face)
    {
        if (icon == null || faces == null || faces.Length == 0) return;
        if (face < 0 || face >= faces.Length) face = Random.Range(0, faces.Length);
        icon.sprite = faces[face];
    }

    // Un liquidador la carga: la ficha lo sigue sobre su cabeza
    public void Follow(Transform liquidator)
    {
        carrier = liquidator;
        PlayScale(transform.localScale.x / baseScale.x, carriedScale);
    }

    // La suelta en una casilla
    public void Drop(int tileX, int tileY)
    {
        carrier = null;
        x = tileX;
        y = tileY;
        LieOnFloor();
        PlayScale(carriedScale, 1f);
    }

    // Rescatada: se encoge y desaparece
    public void Rescue()
    {
        carrier = null;
        if (scaleRoutine != null) StopCoroutine(scaleRoutine);
        StartCoroutine(ShrinkAndDestroy());
    }

    // Murió: se pinta de rojo, se encoge y desaparece
    public void Die()
    {
        carrier = null;
        if (scaleRoutine != null) StopCoroutine(scaleRoutine);
        if (icon != null) icon.color = new Color(1f, 0.25f, 0.2f, 1f);
        StartCoroutine(ShrinkAndDestroy());
    }

    private void LateUpdate()
    {
        // En el piso: la cara sigue derecha aunque la cámara gire alrededor del tablero
        if (carrier == null)
        {
            if (Camera.main != null) transform.rotation = FloorRotation();
            return;
        }
        transform.position = carrier.position + Vector3.up * carriedHeight;
        Camera cam = Camera.main;
        // El ícono es hijo acostado: su cara mira hacia el "arriba" de este objeto,
        // así que ese "arriba" debe apuntar hacia la cámara
        if (cam != null) transform.rotation = Quaternion.LookRotation(cam.transform.up, -cam.transform.forward);
    }

    private void LieOnFloor()
    {
        BoardGrid grid = BoardGrid.Instance;
        if (grid != null && grid.TryGetCenter(x, y, out Vector3 c)) transform.position = c + Vector3.up * 0.04f;
        transform.rotation = FloorRotation();
    }

    // El ícono está acostado (hijo rotado 90°); la parte de arriba de la cara apunta lejos de la cámara
    private static Quaternion FloorRotation()
    {
        Camera cam = Camera.main;
        Vector3 up = cam != null ? cam.transform.up : Vector3.forward;
        up.y = 0f;
        if (up.sqrMagnitude < 1e-4f) up = Vector3.forward;
        return Quaternion.LookRotation(up.normalized, Vector3.up);
    }

    private void PlayScale(float from, float to)
    {
        if (scaleRoutine != null) StopCoroutine(scaleRoutine);
        if (!isActiveAndEnabled) { transform.localScale = baseScale * to; return; }
        scaleRoutine = StartCoroutine(ScaleRoutine(from, to));
    }

    private IEnumerator ScaleRoutine(float from, float to)
    {
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            float k = t / popTime;
            // Rebote: se pasa un poco y regresa
            float s = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            transform.localScale = baseScale * Mathf.LerpUnclamped(from, to, s);
            yield return null;
        }
        transform.localScale = baseScale * to;
        scaleRoutine = null;
    }

    private IEnumerator ShrinkAndDestroy()
    {
        Vector3 start = transform.localScale;
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            transform.localScale = Vector3.Lerp(start, Vector3.zero, t / popTime);
            yield return null;
        }
        Destroy(gameObject);
    }
}
