// Lo que manda el servidor (Server/app/model.py -> state()), con los mismos nombres del JSON
// para leerlo con JsonUtility. Usa ServerState.Parse(json): arregla dos detalles del JSON que
// JsonUtility no entiende (ver Parse).
// Sirve tanto para POST /sessions (trae además "sessionId" y "board") como para POST /sessions/{id}/step.
//
// OJO: las coordenadas x, y del servidor son (columna, fila). En Unity las casillas TX,Y son
// (fila, columna). ServerStateApplier ya hace la conversión con BoardGrid.FromServer.

using System.Text.RegularExpressions;
using UnityEngine;

[System.Serializable]
public class ServerState
{
    public string sessionId;
    public int tick;
    public int round;
    public int turn;               // número del liquidador que juega el siguiente paso (1..6)
    public bool over;
    public string result;          // null, "win" o "lose"
    public string reason;          // null, "rescued", "victims_lost" o "collapse"
    public int rescued;
    public int lost;
    public int deck;               // puntos de interés que quedan en el mazo
    public int houseDamage;
    public BoardBorders.BorderState[] borders;   // solo las paredes/puertas que cambiaron
    public ServerRadiationCell[] radiation;      // solo las casillas con radiación (las demás están limpias)
    public ServerPoi[] pois;                     // puntos de interés y víctimas en el tablero
    public ServerLiquidator[] liquidators;
    public ServerEvent[] events;                 // lo que pasó en este paso, en orden

    public static ServerState Parse(string json)
    {
        // 1. En el evento "relay", "victim" es un id ("P3"); en los demás es true/false.
        //    Se renombra el de "relay" a "victimId" para que no choquen los tipos.
        json = Regex.Replace(json, "\"victim\"\\s*:\\s*\"", "\"victimId\": \"");
        // 2. "carrier": null (nadie la carga) -> 0, porque JsonUtility no sabe poner null en un int
        json = Regex.Replace(json, "\"carrier\"\\s*:\\s*null", "\"carrier\": 0");
        return JsonUtility.FromJson<ServerState>(json);
    }
}

[System.Serializable]
public class ServerRadiationCell
{
    public int x;
    public int y;
    public int level;   // 0 limpia, 1 baja, 2 alta (igual que TileRadiation)
}

[System.Serializable]
public class ServerPoi
{
    public string id;       // "P1", "P2"...
    public int x;
    public int y;
    public string kind;     // "hidden" (sonar) o "victim" (ya revelada)
    public int carrier;     // liquidador que la carga (0 = nadie)
}

[System.Serializable]
public class ServerLiquidator
{
    public int id;          // 1..6, en orden de turno
    public int x;
    public int y;
    public int savedAp;
    public string carrying; // id del POI que carga, o null
    public string task;     // "poi", "relay", "rescue" o "extract"
}

// Un evento. Cada tipo usa solo algunos campos ("liquidator" = número del liquidador):
//   "turn"            liquidator, round, ap         empieza el turno de un liquidador
//   "move"            liquidator, x, y, ap          se mueve una casilla
//   "door_opened"     liquidator, id, ap            abre una puerta
//   "extract"         liquidator, x, y, ap          quita radiación (llega después un "radiation")
//   "pick_up"         liquidator, poi, x, y         carga a una víctima
//   "drop"            liquidator, poi, x, y         la suelta
//   "irradiated"      liquidator, x, y              lo manda a una zona de descontaminación
//   "save_ap"         liquidator, ap                guarda AP para el siguiente turno
//   "relay"           liquidator, helper, victimId, poi   le pasa una víctima a otro
//   "victim_rescued"  liquidator, poi, x, y         sacó a una víctima de la casa
//   "poi_placed"      poi, x, y                     aparece un punto de interés
//   "poi_revealed"    poi, x, y, victim             se revela (victim = true / false)
//   "poi_removed"     poi, x, y                     se quita una falsa alarma
//   "poi_lost"        poi, x, y, victim             la radiación alcanzó un POI
//   "roll"            x, y                          los dados eligieron una casilla
//   "radiation"       x, y, level, cause            cambió la radiación
//   "spike"           x, y                          explosión en una casilla con radiación alta
//   "wall_damaged"    id, damage, destroyed         marca de daño en una pared
//   "door_destroyed"  id                            una puerta se destruyó
//   "end"             result, reason                se acabó la partida
[System.Serializable]
public class ServerEvent
{
    public string type;
    public int liquidator;
    public int helper;
    public int x;
    public int y;
    public int level;
    public string cause;
    public string id;
    public int damage;
    public bool destroyed;
    public int ap;
    public int round;
    public string poi;
    public bool victim;
    public string victimId;
    public string result;
    public string reason;
}
