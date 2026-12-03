using System.Collections;
using UnityEngine;

// Avisos visuales en el tablero para los eventos de la radiación:
//   - ShowRoll(x, y): los dados eligieron esta casilla -> un aro rojo parpadea sobre ella.
//   - DropBomb(x, y): explosión (spike) en esta casilla -> una bomba cae desde arriba y desaparece al tocar el piso.
// Las dos regresan una corrutina para que ServerStateApplier espere a que terminen.
// Casillas con la convención de Unity (TX,Y).
public class BoardEffects : MonoBehaviour
{
    public static BoardEffects Instance { get; private set; }

    [Header("Dados (casilla elegida)")]
    [SerializeField] private GameObject rollMarkerPrefab;
    [SerializeField, Min(0.1f)] private float rollTime = 0.45f;
    [SerializeField, Min(1)] private int rollBlinks = 2;

    [Header("Explosión (bomba)")]
    [SerializeField] private GameObject bombPrefab;
    [Tooltip("Altura desde la que cae la bomba")]
    [SerializeField] private float dropHeight = 10f;
    [Tooltip("Aceleración de la caída")]
    [SerializeField] private float gravity = 120f;
    [Tooltip("Vueltas por segundo que da al caer")]
    [SerializeField] private float spin = 0.6f;

    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    public void Setup(GameObject rollMarker, GameObject bomb)
    {
        rollMarkerPrefab = rollMarker;
        bombPrefab = bomb;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Hay más de un BoardEffects en la escena; se usa el primero.", this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Dados ----------

    public Coroutine ShowRoll(int x, int y)
    {
        if (rollMarkerPrefab == null || !TryCenter(x, y, out Vector3 c)) return null;
        return StartCoroutine(RollRoutine(c));
    }

    private IEnumerator RollRoutine(Vector3 center)
    {
        GameObject marker = Instantiate(rollMarkerPrefab, center + Vector3.up * 0.06f, Quaternion.identity, transform);
        Renderer r = marker.GetComponentInChildren<Renderer>();
        var block = new MaterialPropertyBlock();
        for (float t = 0f; t < rollTime; t += Time.deltaTime)
        {
            // Parpadea rollBlinks veces y se apaga
            float k = t / rollTime;
            float fade = Mathf.Abs(Mathf.Sin(k * rollBlinks * Mathf.PI));
            if (r != null)
            {
                r.GetPropertyBlock(block);
                block.SetFloat(FadeId, fade);
                r.SetPropertyBlock(block);
            }
            yield return null;
        }
        Destroy(marker);
    }

    // ---------- Explosión ----------

    public Coroutine DropBomb(int x, int y)
    {
        if (bombPrefab == null || !TryCenter(x, y, out Vector3 c)) return null;
        return StartCoroutine(BombRoutine(c));
    }

    private IEnumerator BombRoutine(Vector3 ground)
    {
        GameObject bomb = Instantiate(bombPrefab, ground + Vector3.up * dropHeight, Quaternion.identity, transform);
        float speed = 0f;
        float yaw = Random.Range(0f, 360f);
        while (bomb.transform.position.y > ground.y)
        {
            speed += gravity * Time.deltaTime;
            yaw += spin * 360f * Time.deltaTime;
            Vector3 p = bomb.transform.position;
            p.y = Mathf.Max(ground.y, p.y - speed * Time.deltaTime);
            bomb.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            yield return null;
        }
        Destroy(bomb); // sin efecto de explosión: al tocar el piso desaparece
    }

    private static bool TryCenter(int x, int y, out Vector3 center)
    {
        center = Vector3.zero;
        return BoardGrid.Instance != null && BoardGrid.Instance.TryGetCenter(x, y, out center);
    }

    [ContextMenu("Probar: bomba en T4,5")] private void TestBomb() => DropBomb(4, 5);
    [ContextMenu("Probar: dados en T4,5")] private void TestRoll() => ShowRoll(4, 5);
}
