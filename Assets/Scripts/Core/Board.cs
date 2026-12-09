using System.Collections.Generic;
using System.Text;

namespace IsikKavanozlari.Core
{
    public struct Move
    {
        public int From;
        public int To;
        public int Count;
        public int Color;
        /// <summary>Bu hamle "kavanoz ekle" yardımı mı? Öyleyse From/To kullanılmaz.</summary>
        public bool AddedJar;
    }

    /// <summary>
    /// Bir bölümün oyun durumu: kavanozlar, hamle kuralları ve geri alma geçmişi.
    /// Kurallar: en üstteki aynı renkli grup, boş bir kavanoza ya da en üstü aynı
    /// renk olan bir kavanoza, sığdığı kadar uçar. Süre ve kaybetme yoktur.
    /// </summary>
    public sealed class Board
    {
        private readonly List<Jar> jars;
        private readonly Stack<Move> history = new Stack<Move>();
        public readonly int Capacity;

        public Board(int capacity, IEnumerable<IEnumerable<int>> contents)
        {
            Capacity = capacity;
            jars = new List<Jar>();
            foreach (var c in contents) jars.Add(new Jar(capacity, c));
        }

        private Board(int capacity, List<Jar> jars)
        {
            Capacity = capacity;
            this.jars = jars;
        }

        public IReadOnlyList<Jar> Jars => jars;
        public int MoveCount => history.Count;
        public bool CanUndo => history.Count > 0;

        public bool IsSolved
        {
            get
            {
                foreach (var j in jars)
                    if (!j.IsEmpty && !j.IsComplete) return false;
                return true;
            }
        }

        /// <summary>Bu hamleyle kaç böcek uçar? Geçersizse 0.</summary>
        public int MovableCount(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= jars.Count || to >= jars.Count) return 0;
            var a = jars[from];
            var b = jars[to];
            if (a.IsEmpty || a.IsComplete || b.IsFull) return 0;
            if (!b.IsEmpty && b.Top != a.Top) return 0;
            int run = a.TopRunLength();
            return run < b.FreeSpace ? run : b.FreeSpace;
        }

        public bool CanMove(int from, int to) => MovableCount(from, to) > 0;

        public bool TryMove(int from, int to, out Move move)
        {
            int n = MovableCount(from, to);
            move = default;
            if (n == 0) return false;
            int color = jars[from].Top;
            jars[from].Pop(n);
            jars[to].Push(color, n);
            move = new Move { From = from, To = to, Count = n, Color = color };
            history.Push(move);
            return true;
        }

        /// <summary>Son hamleyi geri alır ve neyin geri alındığını döner.</summary>
        public bool Undo(out Move move)
        {
            move = default;
            if (history.Count == 0) return false;
            move = history.Pop();
            if (move.AddedJar)
            {
                jars.RemoveAt(jars.Count - 1);
                return true;
            }
            jars[move.To].Pop(move.Count);
            jars[move.From].Push(move.Color, move.Count);
            return true;
        }

        /// <summary>Tıkanan oyuncu için boş bir kavanoz ekler (geri alınabilir).</summary>
        public void AddEmptyJar()
        {
            jars.Add(new Jar(Capacity));
            history.Push(new Move { AddedJar = true });
        }

        /// <summary>Kavanoz sırasından bağımsız durum anahtarı (çözücü için).</summary>
        public string Key()
        {
            var parts = new List<string>(jars.Count);
            foreach (var j in jars) parts.Add(j.ToString());
            parts.Sort(System.StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (var p in parts) sb.Append(p).Append('|');
            return sb.ToString();
        }

        public Board Clone()
        {
            var copy = new List<Jar>(jars.Count);
            foreach (var j in jars) copy.Add(j.Clone());
            return new Board(Capacity, copy);
        }
    }
}
