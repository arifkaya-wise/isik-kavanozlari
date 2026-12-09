using System.Collections.Generic;

namespace IsikKavanozlari.Core
{
    /// <summary>
    /// Bölüm üreticinin, oyuncuya asla çözümsüz bir tablo vermemesi için kullandığı
    /// derinlik öncelikli çözücü. Ziyaret edilen durumları hatırlar.
    /// </summary>
    public static class Solver
    {
        /// <summary>
        /// Tahta çözülebilir mi? maxNodes aşılırsa "bilinmiyor" sayılır ve false döner,
        /// böylece üretici yeni bir tablo dener.
        /// </summary>
        public static bool IsSolvable(Board start, int maxNodes = 200000)
        {
            var visited = new HashSet<string>();
            var stack = new Stack<Board>();
            stack.Push(start.Clone());
            int nodes = 0;

            while (stack.Count > 0)
            {
                var b = stack.Pop();
                if (b.IsSolved) return true;
                if (!visited.Add(b.Key())) continue;
                if (++nodes > maxNodes) return false;

                var jars = b.Jars;
                for (int from = 0; from < jars.Count; from++)
                {
                    var a = jars[from];
                    if (a.IsEmpty || a.IsComplete) continue;
                    bool movedToEmpty = false;
                    for (int to = 0; to < jars.Count; to++)
                    {
                        if (!b.CanMove(from, to)) continue;
                        var t = jars[to];
                        if (t.IsEmpty)
                        {
                            // Tek renkli kavanozu boş kavanoza taşımak hiçbir şey kazandırmaz.
                            if (a.IsSingleColor) continue;
                            // Boş kavanozlar birbirinin aynısı: birini denemek yeter.
                            if (movedToEmpty) continue;
                            movedToEmpty = true;
                        }
                        var next = b.Clone();
                        next.TryMove(from, to, out _);
                        stack.Push(next);
                    }
                }
            }
            return false;
        }
    }
}
