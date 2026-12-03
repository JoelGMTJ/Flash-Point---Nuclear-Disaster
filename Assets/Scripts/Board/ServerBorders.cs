using System.Collections.Generic;
using UnityEngine;

// Ids de las paredes y puertas tal como las manda el servidor (Server/app/map_data.py).
//   - "W1".."W43": paredes (primero INNER_WALLS y luego OUTER_WALLS, en ese orden).
//   - "D1".."D6": puertas interiores (DOORS).
//   - "E1".."E3": entradas (ENTRANCES). En el servidor NO son bordes: son huecos siempre abiertos,
//     así que nunca llegan en "borders" ni en los eventos. El id solo es para nombrarlas en Unity.
//
// Las casillas están en la convención de Unity (TX,Y: X = fila, Y = columna).
// Generado a partir de Server/app/map_data.py (entrada izquierda en la fila 3). Si tu compañero cambia el
// orden de las paredes en el servidor, hay que volver a generar esta tabla.
public static class ServerBorders
{
    public readonly struct Entry
    {
        public readonly string Id;
        public readonly Vector2Int A;
        public readonly Vector2Int B;

        public Entry(string id, Vector2Int a, Vector2Int b)
        {
            Id = id;
            A = a;
            B = b;
        }
    }

    public static readonly Entry[] All =
    {
        new Entry("W1", new Vector2Int(2, 2), new Vector2Int(3, 2)),   // wall T2,2-T3,2
        new Entry("W2", new Vector2Int(2, 3), new Vector2Int(3, 3)),   // wall T2,3-T3,3
        new Entry("W3", new Vector2Int(3, 4), new Vector2Int(4, 4)),   // wall T3,4-T4,4
        new Entry("W4", new Vector2Int(3, 5), new Vector2Int(4, 5)),   // wall T3,5-T4,5
        new Entry("W5", new Vector2Int(3, 7), new Vector2Int(4, 7)),   // wall T3,7-T4,7
        new Entry("W6", new Vector2Int(2, 5), new Vector2Int(2, 6)),   // wall T2,5-T2,6
        new Entry("W7", new Vector2Int(3, 5), new Vector2Int(3, 6)),   // wall T3,5-T3,6
        new Entry("W8", new Vector2Int(2, 6), new Vector2Int(2, 7)),   // wall T2,6-T2,7
        new Entry("W9", new Vector2Int(3, 6), new Vector2Int(3, 7)),   // wall T3,6-T3,7
        new Entry("W10", new Vector2Int(4, 8), new Vector2Int(5, 8)),   // wall T4,8-T5,8
        new Entry("W11", new Vector2Int(4, 9), new Vector2Int(5, 9)),   // wall T4,9-T5,9
        new Entry("W12", new Vector2Int(4, 4), new Vector2Int(4, 5)),   // wall T4,4-T4,5
        new Entry("W13", new Vector2Int(6, 4), new Vector2Int(6, 5)),   // wall T6,4-T6,5
        new Entry("W14", new Vector2Int(5, 5), new Vector2Int(6, 5)),   // wall T5,5-T6,5
        new Entry("W15", new Vector2Int(5, 6), new Vector2Int(6, 6)),   // wall T5,6-T6,6
        new Entry("W16", new Vector2Int(6, 6), new Vector2Int(6, 7)),   // wall T6,6-T6,7
        new Entry("W17", new Vector2Int(6, 8), new Vector2Int(7, 8)),   // wall T6,8-T7,8
        new Entry("W18", new Vector2Int(6, 9), new Vector2Int(7, 9)),   // wall T6,9-T7,9
        new Entry("W19", new Vector2Int(1, 2), new Vector2Int(2, 2)),   // wall T1,2-T2,2
        new Entry("W20", new Vector2Int(2, 1), new Vector2Int(2, 2)),   // wall T2,1-T2,2
        new Entry("W21", new Vector2Int(1, 3), new Vector2Int(2, 3)),   // wall T1,3-T2,3
        new Entry("W22", new Vector2Int(1, 4), new Vector2Int(2, 4)),   // wall T1,4-T2,4
        new Entry("W23", new Vector2Int(1, 5), new Vector2Int(2, 5)),   // wall T1,5-T2,5
        new Entry("W24", new Vector2Int(1, 6), new Vector2Int(2, 6)),   // wall T1,6-T2,6
        new Entry("W25", new Vector2Int(1, 7), new Vector2Int(2, 7)),   // wall T1,7-T2,7
        new Entry("W26", new Vector2Int(1, 9), new Vector2Int(2, 9)),   // wall T1,9-T2,9
        new Entry("W27", new Vector2Int(2, 9), new Vector2Int(2, 10)),   // wall T2,9-T2,10
        new Entry("W28", new Vector2Int(3, 9), new Vector2Int(3, 10)),   // wall T3,9-T3,10
        new Entry("W29", new Vector2Int(4, 1), new Vector2Int(4, 2)),   // wall T4,1-T4,2
        new Entry("W30", new Vector2Int(4, 9), new Vector2Int(4, 10)),   // wall T4,9-T4,10
        new Entry("W31", new Vector2Int(5, 1), new Vector2Int(5, 2)),   // wall T5,1-T5,2
        new Entry("W32", new Vector2Int(5, 9), new Vector2Int(5, 10)),   // wall T5,9-T5,10
        new Entry("W33", new Vector2Int(6, 1), new Vector2Int(6, 2)),   // wall T6,1-T6,2
        new Entry("W34", new Vector2Int(6, 9), new Vector2Int(6, 10)),   // wall T6,9-T6,10
        new Entry("W35", new Vector2Int(7, 2), new Vector2Int(8, 2)),   // wall T7,2-T8,2
        new Entry("W36", new Vector2Int(7, 1), new Vector2Int(7, 2)),   // wall T7,1-T7,2
        new Entry("W37", new Vector2Int(7, 3), new Vector2Int(8, 3)),   // wall T7,3-T8,3
        new Entry("W38", new Vector2Int(7, 4), new Vector2Int(8, 4)),   // wall T7,4-T8,4
        new Entry("W39", new Vector2Int(7, 5), new Vector2Int(8, 5)),   // wall T7,5-T8,5
        new Entry("W40", new Vector2Int(7, 6), new Vector2Int(8, 6)),   // wall T7,6-T8,6
        new Entry("W41", new Vector2Int(7, 7), new Vector2Int(8, 7)),   // wall T7,7-T8,7
        new Entry("W42", new Vector2Int(7, 8), new Vector2Int(8, 8)),   // wall T7,8-T8,8
        new Entry("W43", new Vector2Int(7, 9), new Vector2Int(8, 9)),   // wall T7,9-T8,9
        new Entry("D1", new Vector2Int(3, 3), new Vector2Int(3, 4)),   // door T3,3-T3,4
        new Entry("D2", new Vector2Int(3, 6), new Vector2Int(4, 6)),   // door T3,6-T4,6
        new Entry("D3", new Vector2Int(4, 7), new Vector2Int(4, 8)),   // door T4,7-T4,8
        new Entry("D4", new Vector2Int(5, 4), new Vector2Int(5, 5)),   // door T5,4-T5,5
        new Entry("D5", new Vector2Int(7, 4), new Vector2Int(7, 5)),   // door T7,4-T7,5
        new Entry("D6", new Vector2Int(6, 7), new Vector2Int(7, 7)),   // door T6,7-T7,7
        new Entry("E1", new Vector2Int(3, 1), new Vector2Int(3, 2)),   // entrance T3,1-T3,2
        new Entry("E2", new Vector2Int(1, 8), new Vector2Int(2, 8)),   // entrance T1,8-T2,8
        new Entry("E3", new Vector2Int(7, 9), new Vector2Int(7, 10)),   // entrance T7,9-T7,10
    };

    private static Dictionary<(Vector2Int, Vector2Int), string> byTiles;

    // Id del borde entre dos casillas vecinas (en cualquier orden), o null si no hay
    public static string IdBetween(Vector2Int a, Vector2Int b)
    {
        if (byTiles == null)
        {
            byTiles = new Dictionary<(Vector2Int, Vector2Int), string>();
            foreach (Entry e in All) byTiles[Key(e.A, e.B)] = e.Id;
        }
        byTiles.TryGetValue(Key(a, b), out string id);
        return id;
    }

    // Número del id ("W12" -> 12), para ordenar
    public static int Number(string id)
    {
        return id != null && id.Length > 1 && int.TryParse(id.Substring(1), out int n) ? n : int.MaxValue;
    }

    private static (Vector2Int, Vector2Int) Key(Vector2Int a, Vector2Int b)
    {
        bool aFirst = a.x < b.x || (a.x == b.x && a.y < b.y);
        return aFirst ? (a, b) : (b, a);
    }
}
