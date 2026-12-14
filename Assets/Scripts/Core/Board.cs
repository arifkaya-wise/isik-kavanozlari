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
        /// <summary>Taşınan meyvelerin buz eşikleri (geri almada aynen geri konur).</summary>
        public int[] Ice;
    }

    /// <summary>
    /// Bir bölümün oyun durumu: kavanozlar, hamle kuralları ve geri alma geçmişi.
    /// Kurallar: en üstteki aynı renkli (buzsuz) grup, boş bir kavanoza ya da en üstü aynı
    /// renk olan bir kavanoza, sığdığı kadar uçar. Kilitli kavanoz hamleye katılmaz.
    /// Hamle sınırlı bölümlerde MoveLimit kadar hamle yapılabilir.
    /// </summary>
    public sealed class Board
    {
        private readonly List<Jar> jars;
        private readonly Stack<Move> history = new Stack<Move>();
        public readonly int Capacity;

        /// <summary>Hamle sınırı (0 = sınırsız). Meydan okuma bölümlerinde kullanılır.</summary>
        public int MoveLimit;

        /// <summary>Oyuncunun yaptığı hamle sayısı (kavanoz ekleme sayılmaz, geri alma düşer).</summary>
        public int MovesMade { get; private set; }

        public Board(int capacity, IEnumerable<IEnumerable<int>> contents)
        {
            Capacity = capacity;
            jars = new List<Jar>();
            foreach (var c in contents) jars.Add(new Jar(capacity, c));
        }

        public Board(int capacity, List<Jar> jars)
        {
            Capacity = capacity;
            this.jars = jars;
        }

        public IReadOnlyList<Jar> Jars => jars;
        public int MoveCount => history.Count;
        public bool CanUndo => history.Count > 0;
        public bool LastMoveAddedJar => history.Count > 0 && history.Peek().AddedJar;
        public int MovesLeft => MoveLimit <= 0 ? int.MaxValue : MoveLimit - MovesMade;
        public bool OutOfMoves => MoveLimit > 0 && MovesMade >= MoveLimit && !IsSolved;

        /// <summary>Şu an tamamlanmış kavanoz sayısı (buzları eritir, kilitleri açar).</summary>
        public int CompletedCount
        {
            get
            {
                int n = 0;
                foreach (var j in jars) if (j.IsComplete) n++;
                return n;
            }
        }

        public bool IsLocked(int jar) => jars[jar].LockUntil > CompletedCount;

        /// <summary>Kilidin açılması için daha kaç kavanoz tamamlanmalı?</summary>
        public int LockRemaining(int jar) => System.Math.Max(0, jars[jar].LockUntil - CompletedCount);

        public bool IsFrozen(int jar, int index) => jars[jar].IceAt(index) > CompletedCount;

        /// <summary>Seçilince havalanacak grup (buzlu meyveler yerinde kalır).</summary>
        public int MovableRun(int jar)
        {
            if (IsLocked(jar) || jars[jar].IsComplete) return 0;
            return jars[jar].MovableRun(CompletedCount);
        }

        public bool IsSolved
        {
            get
            {
                foreach (var j in jars)
                    if (!j.IsEmpty && !j.IsComplete) return false;
                return true;
            }
        }

        /// <summary>Bu hamleyle kaç meyve uçar? Geçersizse 0.</summary>
        public int MovableCount(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= jars.Count || to >= jars.Count) return 0;
            if (MoveLimit > 0 && MovesMade >= MoveLimit) return 0;
            var a = jars[from];
            var b = jars[to];
            if (a.IsEmpty || a.IsComplete || b.IsFull) return 0;
            if (!b.IsEmpty && b.Top != a.Top) return 0;
            int done = CompletedCount;
            if (a.LockUntil > done || b.LockUntil > done) return 0;
            int run = a.MovableRun(done);
            return run < b.FreeSpace ? run : b.FreeSpace;
        }

        public bool CanMove(int from, int to) => MovableCount(from, to) > 0;

        public bool TryMove(int from, int to, out Move move)
        {
            int n = MovableCount(from, to);
            move = default;
            if (n == 0) return false;
            int color = jars[from].Top;
            var ice = jars[from].Pop(n);
            jars[to].Push(color, n, ice);
            move = new Move { From = from, To = to, Count = n, Color = color, Ice = ice };
            history.Push(move);
            MovesMade++;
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
            var ice = jars[move.To].Pop(move.Count);
            jars[move.From].Push(move.Color, move.Count, move.Ice ?? ice);
            MovesMade--;
            return true;
        }

        /// <summary>Tıkanan oyuncu için boş bir kavanoz ekler (geri alınabilir).</summary>
        public void AddEmptyJar()
        {
            jars.Add(new Jar(Capacity));
            history.Push(new Move { AddedJar = true });
        }

        /// <summary>Hamle sınırlı bölümde ek hamle hakkı.</summary>
        public void AddMoves(int n) => MoveLimit += n;

        /// <summary>
        /// Karıştır yardımı: tamamlanmamış, kilitsiz kavanozlardaki buzsuz meyveleri yerlerini
        /// değiştirerek karıştırır (her kavanozun doluluğu aynı kalır). Sonuç çözülebilir olana
        /// kadar dener. Geri alma geçmişi temizlenir. Başarırsa true.
        /// </summary>
        public bool Shuffle(System.Random rng, int attempts = 40)
        {
            int done = CompletedCount;
            var slots = new List<(int jar, int index)>();
            var pool = new List<int>();
            for (int j = 0; j < jars.Count; j++)
            {
                var jar = jars[j];
                if (jar.IsComplete || jar.LockUntil > done) continue;
                for (int i = 0; i < jar.Count; i++)
                {
                    if (jar.IceAt(i) > done) continue;
                    slots.Add((j, i));
                    pool.Add(jar.Items[i]);
                }
            }
            if (pool.Count < 2) return false;

            var original = Clone();
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int k = rng.Next(i + 1);
                    int t = pool[i]; pool[i] = pool[k]; pool[k] = t;
                }
                Apply(original, slots, pool);
                if (CompletedCount > done) continue; // karıştırma kendi başına kavanoz tamamlamasın
                var test = Clone();
                test.MoveLimit = 0;
                if (Solver.IsSolvable(test, 60000))
                {
                    history.Clear();
                    return true;
                }
            }
            // Uygun karışım bulunamadı: eski hale dön
            Apply(original, slots, null);
            return false;
        }

        private void Apply(Board source, List<(int jar, int index)> slots, List<int> pool)
        {
            for (int j = 0; j < jars.Count; j++)
            {
                var src = source.jars[j];
                var colors = new List<int>(src.Items);
                var ice = new List<int>();
                for (int i = 0; i < src.Count; i++) ice.Add(src.IceAt(i));
                if (pool != null)
                    for (int s = 0; s < slots.Count; s++)
                        if (slots[s].jar == j) colors[slots[s].index] = pool[s];
                jars[j].Replace(colors, ice);
            }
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
            return new Board(Capacity, copy) { MoveLimit = MoveLimit, MovesMade = MovesMade };
        }
    }
}
