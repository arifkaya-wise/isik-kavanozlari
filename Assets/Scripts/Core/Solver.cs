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
        /// böylece üretici yeni bir tablo dener. Hamle sınırı dikkate alınmaz.
        /// </summary>
        public static bool IsSolvable(Board start, int maxNodes = 200000)
        {
            var visited = new HashSet<string>();
            var stack = new Stack<Board>();
            var first = start.Clone();
            first.MoveLimit = 0;
            stack.Push(first);
            int nodes = 0;

            while (stack.Count > 0)
            {
                var b = stack.Pop();
                if (b.IsSolved) return true;
                if (!visited.Add(b.Key())) continue;
                if (++nodes > maxNodes) return false;
                foreach (var next in Children(b)) stack.Push(next);
            }
            return false;
        }

        private static IEnumerable<Board> Children(Board b)
        {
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
                    if (t.IsEmpty && !t.Small)
                    {
                        // Tek renkli kavanozu boş kavanoza taşımak hiçbir şey kazandırmaz.
                        if (a.IsSingleColor && !a.HasIce && !a.Small) continue;
                        // Boş kavanozlar birbirinin aynısı: birini denemek yeter.
                        if (movedToEmpty) continue;
                        movedToEmpty = true;
                    }
                    var next = b.Clone();
                    next.TryMove(from, to, out _);
                    yield return next;
                }
            }
        }

        /// <summary>
        /// Kısa bir çözüm arar (en iyi öncelikli arama, tam en kısa olmayabilir) ve hamle
        /// sayısını döner. Bulamazsa -1. Hamle sınırlı bölümlerin sınırını belirlemekte kullanılır.
        /// </summary>
        public static int SolutionLength(Board start, int maxNodes = 60000)
        {
            var first = start.Clone();
            first.MoveLimit = 0;
            var open = new SortedSet<(int f, int id)>();
            var boards = new Dictionary<int, (Board b, int g)>();
            var visited = new HashSet<string>();
            int ids = 0, nodes = 0;
            boards[ids] = (first, 0);
            open.Add((Heuristic(first) * 2, ids++));

            while (open.Count > 0)
            {
                var top = open.Min;
                open.Remove(top);
                var (b, g) = boards[top.id];
                boards.Remove(top.id);
                if (b.IsSolved) return g;
                if (!visited.Add(b.Key())) continue;
                if (++nodes > maxNodes) return -1;
                foreach (var next in Children(b))
                {
                    boards[ids] = (next, g + 1);
                    open.Add((g + 1 + Heuristic(next) * 2, ids++));
                }
            }
            return -1;
        }

        /// <summary>Kabaca kalan iş: kavanoz içindeki renk kırılmaları + bitmemiş kavanozlar.</summary>
        private static int Heuristic(Board b)
        {
            int h = 0;
            foreach (var j in b.Jars)
            {
                if (j.IsEmpty || j.IsComplete) continue;
                h++;
                for (int i = 1; i < j.Count; i++) if (j.Items[i] != j.Items[i - 1]) h++;
                if (j.Small) h++;
            }
            return h;
        }
    }
}
