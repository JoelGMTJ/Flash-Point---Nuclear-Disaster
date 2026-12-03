using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;

// Conexión con el servidor de simulación (Server/, FastAPI).
//   1. POST /sessions               -> partida nueva (StartGame)
//   2. POST /sessions/{id}/step     -> un turno de un liquidador (Step), repetido hasta que acabe
//
// Para levantar el servidor, desde la carpeta Server/:
//   python -m uvicorn app.main:app --reload
//
// En el Inspector: clic derecho en el componente -> "Partida nueva", "Siguiente paso",
// o activa autoPlay para que juegue solo.
public class ServerConnection : MonoBehaviour
{
    [Header("Servidor")]
    [SerializeField] private string baseUrl = "http://127.0.0.1:8000";
    [Tooltip("Semilla de la partida (-1 = al azar). Con la misma semilla la partida se repite igual")]
    [SerializeField] private int seed = -1;
    [SerializeField, Min(1)] private int timeoutSeconds = 5;

    [Header("Juego")]
    [SerializeField] private ServerStateApplier applier;
    [Tooltip("Crear la partida al darle Play")]
    [SerializeField] private bool startOnPlay = true;
    [Tooltip("Pedir pasos solos hasta que se acabe la partida")]
    [SerializeField] private bool autoPlay = true;
    [Tooltip("Pausa entre un turno y el siguiente")]
    [SerializeField, Min(0)] private float delayBetweenSteps = 0.3f;

    [Header("Estado (solo lectura)")]
    [SerializeField] private string sessionId;
    [SerializeField] private int round;
    [SerializeField] private int turn;
    [SerializeField] private string lastError;

    [Header("Eventos")]
    public UnityEvent<string> onConnectionError;

    private bool busy;
    private bool over;

    public string SessionId => sessionId;
    public bool Connected => !string.IsNullOrEmpty(sessionId);
    public bool AutoPlay { get => autoPlay; set => autoPlay = value; }

    private void Start()
    {
        if (applier == null) applier = FindFirstObjectByType<ServerStateApplier>();
        if (startOnPlay) StartGame();
    }

    private void Update()
    {
        if (autoPlay && Connected && !over && !busy && applier != null && !applier.IsPlaying)
            StartCoroutine(StepAfterDelay());
    }

    // ---------- API ----------

    public void StartGame()
    {
        if (!busy) StartCoroutine(StartGameRoutine());
    }

    public void Step()
    {
        if (!busy && Connected && !over) StartCoroutine(StepRoutine());
    }

    // ---------- Peticiones ----------

    private IEnumerator StartGameRoutine()
    {
        busy = true;
        string body = seed >= 0 ? $"{{\"seed\": {seed}}}" : "{}";
        yield return Post("/sessions", body, json =>
        {
            ServerState s = applier.StartGame(json);
            sessionId = s.sessionId;
            over = s.over;
            round = s.round;
            turn = s.turn;
            Debug.Log($"Conectado al servidor. Partida {sessionId}: {s.liquidators?.Length} liquidadores, " +
                      $"{s.pois?.Length} puntos de interés, {s.radiation?.Length} casillas con radiación.");
        });
        busy = false;
    }

    private IEnumerator StepAfterDelay()
    {
        busy = true;
        if (delayBetweenSteps > 0f) yield return new WaitForSeconds(delayBetweenSteps);
        busy = false;
        yield return StepRoutine();
    }

    private IEnumerator StepRoutine()
    {
        if (busy) yield break;
        busy = true;
        yield return Post($"/sessions/{sessionId}/step", "", json =>
        {
            ServerState s = ServerState.Parse(json);
            over = s.over;
            round = s.round;
            turn = s.turn;
            applier.PlayStep(s);
            if (s.over) Debug.Log($"Partida terminada: {s.result} ({s.reason}). Rescatadas {s.rescued}, perdidas {s.lost}.");
        });
        busy = false;
    }

    private IEnumerator Post(string path, string body, System.Action<string> onSuccess)
    {
        using (var request = new UnityWebRequest(baseUrl + path, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = timeoutSeconds;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                lastError = $"{request.error} ({baseUrl + path})";
                if (request.responseCode == 404) sessionId = null; // el servidor se reinició: la partida ya no existe
                Debug.LogError($"Servidor: {lastError}. ¿Está corriendo? Desde Server/: python -m uvicorn app.main:app --reload");
                autoPlay = false;
                onConnectionError?.Invoke(lastError);
                yield break;
            }
            lastError = "";
            onSuccess(request.downloadHandler.text);
        }
    }

    [ContextMenu("Partida nueva")] private void StartFromMenu() => StartGame();
    [ContextMenu("Siguiente paso")] private void StepFromMenu() => Step();
}
