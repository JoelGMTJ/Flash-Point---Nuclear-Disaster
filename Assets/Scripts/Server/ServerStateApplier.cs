using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Aplica en la escena lo que manda el servidor: radiación, paredes, puertas, liquidadores,
// puntos de interés, víctimas, turno y contadores. Convierte las coordenadas del servidor a las de Unity.
//
// Uso (lo hace ServerConnection):
//   applier.StartGame(json);   // respuesta de POST /sessions: deja el tablero igual que el servidor
//   applier.PlayStep(json);    // respuesta de POST /sessions/{id}/step: reproduce los eventos en orden
public class ServerStateApplier : MonoBehaviour
{
    [Tooltip("Pausa entre eventos al reproducir un paso")]
    [SerializeField, Min(0)] private float eventDelay = 0.12f;
    [Tooltip("Las entradas (E1..E3) en el servidor son huecos siempre abiertos")]
    [SerializeField] private bool openEntrances = true;
    [Tooltip("Texto del número de ronda (UI/UICanva/Turns/TurnNumber). Vacío = no se actualiza")]
    [SerializeField] private TMPro.TMP_Text roundText;
    [Tooltip("Escribir en la consola cada evento recibido")]
    [SerializeField] private bool logEvents = false;

    [Header("Eventos")]
    public UnityEvent<ServerState> onStateApplied;
    public UnityEvent<ServerEvent> onEvent;          // cada evento, ya aplicado
    public UnityEvent<string, string> onGameOver;    // result ("win"/"lose"), reason

    private readonly Dictionary<string, int> carriedBy = new Dictionary<string, int>(); // POI -> liquidador
    private Coroutine playing;
    private bool gameOverSent;

    public bool IsPlaying => playing != null;

    public static ServerState Parse(string json) => ServerState.Parse(json);

    // ---------- Liquidadores ----------

    // Liquidador por su número del servidor (1..6): Firefighter1..Firefighter6
    public static LiquidatorMover Liquidator(int number)
    {
        TurnHighlighter turns = TurnHighlighter.Instance;
        if (turns != null && turns.Get(number - 1) != null) return turns.Get(number - 1);
        GameObject go = GameObject.Find("Firefighter" + number);
        return go != null ? go.GetComponent<LiquidatorMover>() : null;
    }

    // Retrato de la UI de un liquidador (null si no tiene)
    public static LiquidatorPortrait Portrait(int number)
    {
        LiquidatorMover m = Liquidator(number);
        if (m == null) return null;
        foreach (LiquidatorPortrait p in FindObjectsByType<LiquidatorPortrait>(FindObjectsSortMode.None))
            if (p.Liquidator == m) return p;
        return null;
    }

    private static void SetActionPoints(int number, int ap)
    {
        LiquidatorPortrait p = Portrait(number);
        if (p != null) p.SetActionPoints(ap);
    }

    // Eventos que traen los AP que le quedan al liquidador después de la acción
    // ("turn" trae los que tiene al empezar y "save_ap" los que guarda para el siguiente turno)
    private static bool HasActionPoints(string type) =>
        type == "turn" || type == "move" || type == "door_opened" || type == "extract" ||
        type == "save_ap" || type == "irradiated";

    // ---------- Partida nueva ----------

    public ServerState StartGame(string json)
    {
        ServerState s = Parse(json);
        StartGame(s);
        return s;
    }

    public void StartGame(ServerState s)
    {
        if (s == null) return;
        if (playing != null) StopCoroutine(playing);
        playing = null;
        gameOverSent = false;
        carriedBy.Clear();

        PointsOfInterestBoard pois = PointsOfInterestBoard.Instance;
        if (pois != null)
        {
            pois.RevealOnArrival = false; // el servidor dice cuándo y qué se revela
            pois.ClearAll();
        }
        if (BoardBorders.Instance != null)
        {
            BoardBorders.Instance.ResetAll();
            if (openEntrances)
                for (int i = 1; i <= 3; i++) BoardBorders.Instance.ApplyDoor("E" + i, true, false);
        }
        if (VictimCounter.Instance != null) VictimCounter.Instance.ResetCounts();

        if (s.liquidators != null)
            foreach (ServerLiquidator l in s.liquidators)
            {
                LiquidatorMover m = Liquidator(l.id);
                Vector2Int t = BoardGrid.FromServer(l.x, l.y);
                if (m != null) m.Teleport(t.x, t.y);
            }

        if (pois != null && s.pois != null)
            foreach (ServerPoi p in s.pois)
            {
                Vector2Int t = BoardGrid.FromServer(p.x, p.y);
                if (p.kind == "hidden") pois.Place(t.x, t.y);
                else
                {
                    pois.PlaceVictim(t.x, t.y);
                    LiquidatorMover carrier = p.carrier > 0 ? Liquidator(p.carrier) : null;
                    if (carrier != null && pois.PickUpVictim(t.x, t.y, carrier.transform) != null) carriedBy[p.id] = p.carrier;
                }
            }

        ApplyState(s);
    }

    // ---------- Estado completo ----------

    public void ApplyState(ServerState s)
    {
        if (s == null) return;
        ApplyRadiation(s.radiation);
        if (BoardBorders.Instance != null && s.borders != null) BoardBorders.Instance.ApplyAll(s.borders);
        if (VictimCounter.Instance != null) VictimCounter.Instance.SetCounts(s.rescued, s.lost);
        SyncLiquidators(s.liquidators);
        if (roundText != null && s.round > 0) roundText.text = s.round.ToString();
        // Fuera de su turno cada uno muestra los AP que guardó
        if (s.liquidators != null)
            foreach (ServerLiquidator l in s.liquidators) SetActionPoints(l.id, l.savedAp);

        // Resalta a quien juega el siguiente paso
        if (TurnHighlighter.Instance != null && !s.over) TurnHighlighter.Instance.SetCurrent(s.turn - 1);

        onStateApplied?.Invoke(s);
        if (s.over) SendGameOver(s.result, s.reason);
    }

    // El servidor solo manda las casillas con radiación: las demás quedan limpias
    private void ApplyRadiation(ServerRadiationCell[] cells)
    {
        RadiationBoard board = RadiationBoard.Instance;
        if (board == null || cells == null) return;

        var levels = new Dictionary<Vector2Int, int>();
        foreach (ServerRadiationCell c in cells) levels[BoardGrid.FromServer(c.x, c.y)] = c.level;
        foreach (TileRadiation t in board.Tiles)
            t.SetLevel(levels.TryGetValue(new Vector2Int(t.X, t.Y), out int level) ? level : TileRadiation.None);
    }

    // Por si algún movimiento no llegó en los eventos, los pone donde dice el servidor
    private void SyncLiquidators(ServerLiquidator[] list)
    {
        if (list == null) return;
        foreach (ServerLiquidator l in list)
        {
            LiquidatorMover m = Liquidator(l.id);
            if (m == null || m.IsMoving) continue;
            Vector2Int t = BoardGrid.FromServer(l.x, l.y);
            if (m.Tile != t)
            {
                Debug.LogWarning($"Liquidador {l.id}: estaba en {m.TileName}, el servidor dice T{t.x},{t.y}. Se corrige.", m);
                m.Teleport(t.x, t.y);
            }
        }
    }

    private void SendGameOver(string result, string reason)
    {
        if (gameOverSent) return;
        gameOverSent = true;
        if (TurnHighlighter.Instance != null) TurnHighlighter.Instance.Clear();
        onGameOver?.Invoke(result, reason);
    }

    // ---------- Eventos uno por uno ----------

    public void PlayStep(string json) => PlayStep(Parse(json));

    public void PlayStep(ServerState s)
    {
        if (s == null) return;
        if (playing != null) StopCoroutine(playing);
        playing = StartCoroutine(PlayRoutine(s));
    }

    private IEnumerator PlayRoutine(ServerState s)
    {
        if (s.events != null)
        {
            foreach (ServerEvent e in s.events)
            {
                ApplyEvent(e);
                // Dados y explosión: espera a que termine el aviso (aro / bomba que cae)
                if ((e.type == "roll" || e.type == "spike") && BoardEffects.Instance != null)
                {
                    Vector2Int t = BoardGrid.FromServer(e.x, e.y);
                    Coroutine fx = e.type == "roll"
                        ? BoardEffects.Instance.ShowRoll(t.x, t.y)
                        : BoardEffects.Instance.DropBomb(t.x, t.y);
                    if (fx != null) yield return fx;
                }
                // Espera a que el liquidador termine de deslizarse
                else if (e.type == "move")
                {
                    LiquidatorMover m = Liquidator(e.liquidator);
                    while (m != null && m.IsMoving) yield return null;
                }
                else if (eventDelay > 0f && Shows(e.type))
                {
                    yield return new WaitForSeconds(eventDelay);
                }
            }
        }
        ApplyState(s); // el estado final manda
        playing = null;
    }

    // Eventos que vale la pena dejar ver un momento
    private static bool Shows(string type) =>
        type != "save_ap" && type != "roll" && type != "spike" && type != "relay" && type != "extract";

    public void ApplyEvent(ServerEvent e)
    {
        if (e == null) return;
        if (logEvents) Debug.Log($"[Servidor] {e.type} liq={e.liquidator} x={e.x} y={e.y} level={e.level} id={e.id} poi={e.poi} victim={e.victim}");

        PointsOfInterestBoard pois = PointsOfInterestBoard.Instance;
        BoardBorders borders = BoardBorders.Instance;
        Vector2Int t = BoardGrid.FromServer(e.x, e.y);
        LiquidatorMover lq = e.liquidator > 0 ? Liquidator(e.liquidator) : null;

        if (e.liquidator > 0 && HasActionPoints(e.type)) SetActionPoints(e.liquidator, e.ap);

        switch (e.type)
        {
            // --- Liquidadores ---
            case "turn":
                if (TurnHighlighter.Instance != null) TurnHighlighter.Instance.SetCurrent(e.liquidator - 1);
                if (roundText != null && e.round > 0) roundText.text = e.round.ToString();
                break;
            case "move":
                if (lq != null) lq.MoveTo(t);
                break;
            case "irradiated":
                if (lq != null) lq.Teleport(t.x, t.y);
                break;
            case "door_opened":
                if (borders != null) borders.ApplyDoor(e.id, true, false);
                break;
            case "pick_up":
                if (pois != null && lq != null && pois.PickUpVictim(t.x, t.y, lq.transform) != null) carriedBy[e.poi] = e.liquidator;
                break;
            case "drop":
                if (pois != null && lq != null) pois.DropVictim(pois.GetCarriedVictim(lq.transform), t.x, t.y);
                carriedBy.Remove(e.poi);
                break;
            case "victim_rescued":
                if (pois != null && lq != null) pois.RescueCarried(lq.transform);
                carriedBy.Remove(e.poi);
                break;

            // --- Puntos de interés ---
            case "poi_placed":
                if (pois != null) pois.Place(t.x, t.y);
                break;
            case "poi_revealed":
                if (pois != null) pois.Reveal(t.x, t.y, e.victim);
                break;
            case "poi_lost":
                if (pois == null) break;
                if (carriedBy.TryGetValue(e.poi, out int carrier))
                {
                    LiquidatorMover c = Liquidator(carrier);
                    if (c != null) pois.LoseCarried(c.transform);
                    carriedBy.Remove(e.poi);
                }
                else if (!pois.LoseVictim(t.x, t.y))
                {
                    PointOfInterest p = pois.Get(t.x, t.y);
                    if (p != null) p.IsVictim = e.victim; // el servidor dice si era víctima o falsa alarma
                    pois.LosePointOfInterest(t.x, t.y);
                }
                break;

            // --- Radiación y casa ---
            case "radiation":
                if (RadiationBoard.Instance != null) RadiationBoard.Instance.SetLevel(t.x, t.y, e.level);
                break;
            case "wall_damaged":
                if (borders != null) borders.WallDamaged(e.id, e.damage, e.destroyed);
                break;
            case "door_destroyed":
                if (borders != null) borders.DoorDestroyed(e.id);
                break;

            case "end":
                SendGameOver(e.result, e.reason);
                break;
            // "roll" y "spike" se muestran con BoardEffects (aro de los dados y bomba que cae) en PlayRoutine.
            // "save_ap", "relay", "extract" y "poi_removed" no cambian nada visible
            // (lo que cambian llega en otros eventos); se avisan por onEvent por si quieres animarlos
        }
        onEvent?.Invoke(e);
    }
}
