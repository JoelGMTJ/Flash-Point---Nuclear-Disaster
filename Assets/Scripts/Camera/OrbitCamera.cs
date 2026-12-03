using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Cámara orbital: gira alrededor del centro del tablero, siempre mirándolo.
//   - Arrastrar con el clic izquierdo o derecho: girar alrededor del tablero.
//   - Rueda del mouse: acercar / alejar.
// Nunca baja del piso: el ángulo vertical se queda entre minPitch y maxPitch.
// Arranca desde donde está la cámara en la escena (misma altura e inclinación).
[RequireComponent(typeof(Camera))]
public class OrbitCamera : MonoBehaviour
{
    [Header("Centro")]
    [Tooltip("Punto alrededor del que gira. Vacío = centro de las casillas del tablero")]
    [SerializeField] private Transform target;
    [Tooltip("Objeto con las casillas, para calcular el centro (Environments/Board/Tiles)")]
    [SerializeField] private Transform tilesRoot;

    [Header("Mouse")]
    [Tooltip("Grados por píxel arrastrado")]
    [SerializeField] private float rotateSpeed = 0.25f;
    [Tooltip("Qué tanto acerca cada paso de la rueda (0.1 = 10 %)")]
    [SerializeField, Range(0.01f, 0.5f)] private float zoomStep = 0.1f;
    [SerializeField] private bool invertVertical = false;

    [Header("Límites")]
    [Tooltip("Ángulo mínimo sobre el piso (0 = a ras del piso)")]
    [SerializeField, Range(1f, 89f)] private float minPitch = 15f;
    [Tooltip("Ángulo máximo (90 = viendo directo desde arriba)")]
    [SerializeField, Range(1f, 89.9f)] private float maxPitch = 88f;
    [SerializeField, Min(1f)] private float minDistance = 10f;
    [SerializeField, Min(1f)] private float maxDistance = 40f;

    [Header("Suavizado")]
    [Tooltip("Tiempo para alcanzar el movimiento del mouse (0 = instantáneo)")]
    [SerializeField, Min(0f)] private float smoothTime = 0.08f;

    private Vector3 pivot;
    private float yaw, pitch, distance;           // a donde va
    private float curYaw, curPitch, curDistance;  // donde está
    private float yawVel, pitchVel, distVel;
    private bool dragging;
    private float startYaw, startPitch, startDistance;

    private void Start()
    {
        pivot = target != null ? target.position : BoardCenter();

        // Mismo ángulo y altura que tiene la cámara en la escena, pero mirando al centro
        Vector3 forward = transform.forward;
        pitch = Mathf.Clamp(Mathf.Asin(-forward.y) * Mathf.Rad2Deg, minPitch, maxPitch);
        yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        float height = Mathf.Max(0.1f, transform.position.y - pivot.y);
        distance = Mathf.Clamp(height / Mathf.Sin(pitch * Mathf.Deg2Rad), minDistance, maxDistance);

        startYaw = yaw; startPitch = pitch; startDistance = distance;
        curYaw = yaw; curPitch = pitch; curDistance = distance;
        Apply();
    }

    private Vector3 BoardCenter()
    {
        Transform tiles = tilesRoot;
        if (tiles == null)
        {
            GameObject t = GameObject.Find("Environments/Board/Tiles");
            if (t != null) tiles = t.transform;
        }
        Renderer[] rs = tiles != null ? tiles.GetComponentsInChildren<Renderer>() : new Renderer[0];
        if (rs.Length == 0) return Vector3.zero;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    private void LateUpdate()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null) ReadMouse(mouse);

        if (smoothTime > 0f)
        {
            curYaw = Mathf.SmoothDampAngle(curYaw, yaw, ref yawVel, smoothTime);
            curPitch = Mathf.SmoothDamp(curPitch, pitch, ref pitchVel, smoothTime);
            curDistance = Mathf.SmoothDamp(curDistance, distance, ref distVel, smoothTime);
        }
        else
        {
            curYaw = yaw; curPitch = pitch; curDistance = distance;
        }
        Apply();
    }

    private void ReadMouse(Mouse mouse)
    {
        bool pressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
        bool held = mouse.leftButton.isPressed || mouse.rightButton.isPressed;

        // No girar si el clic empezó sobre la UI (por ejemplo, el botón de volver a jugar)
        if (pressed) dragging = !PointerOverUI();
        if (!held) dragging = false;

        if (dragging)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * rotateSpeed;
            pitch += (invertVertical ? delta.y : -delta.y) * rotateSpeed;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f && !PointerOverUI())
            // Según el sistema cada paso de la rueda vale 1 o 120: solo importa la dirección
            distance = Mathf.Clamp(distance * (1f - Mathf.Sign(scroll) * zoomStep), minDistance, maxDistance);
    }

    private static bool PointerOverUI() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private void Apply()
    {
        Quaternion rot = Quaternion.Euler(curPitch, curYaw, 0f);
        transform.SetPositionAndRotation(pivot - rot * Vector3.forward * curDistance, rot);
    }

    // Regresa a la vista con la que empezó
    [ContextMenu("Regresar a la vista inicial")]
    public void ResetView()
    {
        yaw = startYaw; pitch = startPitch; distance = startDistance;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (maxPitch < minPitch) maxPitch = minPitch;
        if (maxDistance < minDistance) maxDistance = minDistance;
    }
#endif
}
