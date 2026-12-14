using System;
using System.Collections.Generic;

namespace IsikKavanozlari.Core
{
    /// <summary>Bölümü farklı kılan özel kural.</summary>
    public enum LevelRule { None, SmallJars, Ice, Lock, Challenge }

    public struct LevelSpec
    {
        public int Colors;
        public int Capacity;
        public int EmptyJars;
        public LevelRule Rule;
        /// <summary>Tek meyve alan küçük kavanoz sayısı.</summary>
        public int SmallJars;
        /// <summary>Buzlu meyve sayısı.</summary>
        public int Frozen;
        /// <summary>Kilitli kavanoz sayısı.</summary>
        public int Locked;
        /// <summary>Hamle sınırlı meydan okuma bölümü mü?</summary>
        public bool Challenge;
    }

    /// <summary>
    /// Bölüm numarasından tekrarlanabilir (aynı numara = aynı tablo) ve
    /// çözülebilirliği doğrulanmış tablolar üretir.
    /// </summary>
    public static class LevelGenerator
    {
        public const int MaxColors = 10;

        /// <summary>Tasarım belgesindeki zorluk eğrisi ve ara ara gelen özel kurallar.</summary>
        public static LevelSpec SpecFor(int level)
        {
            if (level < 1) level = 1;
            int colors;
            if (level <= 3) colors = 3;
            else if (level <= 10) colors = 4;
            else if (level <= 60) colors = 5 + (level - 11) * 3 / 50;   // 5 → 7
            else colors = Math.Min(MaxColors, 8 + (level - 61) / 20);   // 8 → 10

            var spec = new LevelSpec { Colors = colors, Capacity = 4, EmptyJars = 2, Rule = RuleFor(level) };

            // Her 10 bölümde bir sakin "nefes" bölümü.
            if (level > 10 && level % 10 == 0) spec.Colors = Math.Max(3, colors - 2);

            switch (spec.Rule)
            {
                case LevelRule.SmallJars:
                    // Bir boş kavanoz yerine iki küçük kavanoz: yer var ama dar
                    spec.EmptyJars = 1;
                    spec.SmallJars = 2;
                    break;
                case LevelRule.Ice:
                    spec.Frozen = Math.Min(2 + level / 25, 5);
                    break;
                case LevelRule.Lock:
                    spec.Locked = 1;
                    break;
                case LevelRule.Challenge:
                    spec.Challenge = true;
                    break;
            }
            return spec;
        }

        /// <summary>
        /// Hangi bölümde hangi özel kural: küçük kavanoz 5'ten, buz 8'den, kilit 11'den,
        /// meydan okuma 16'dan itibaren ara ara gelir. Nefes bölümleri (10'un katları) sade kalır.
        /// </summary>
        public static LevelRule RuleFor(int level)
        {
            if (level > 10 && level % 10 == 0) return LevelRule.None;
            if (level >= 16 && level % 9 == 7) return LevelRule.Challenge;
            if (level >= 11 && level % 8 == 3) return LevelRule.Lock;
            if (level >= 8 && level % 6 == 2) return LevelRule.Ice;
            if (level >= 5 && level % 7 == 5) return LevelRule.SmallJars;
            return LevelRule.None;
        }

        public static Board Generate(int level)
        {
            var spec = SpecFor(level);
            return Generate(spec, level * 7919 + 17);
        }

        public static Board Generate(LevelSpec spec, int seed)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                var rng = new Random(seed + attempt * 104729);
                var board = Deal(spec, rng);
                if (IsTooEasy(board)) continue;
                if (!Solver.IsSolvable(board)) continue;
                if (spec.Challenge)
                {
                    int len = Solver.SolutionLength(board);
                    if (len <= 0) continue;
                    // Bulunan çözüme biraz pay: dikkatli oynayan rahatça yetişir
                    board.MoveLimit = len + 2 + len / 5;
                }
                return board;
            }
            throw new InvalidOperationException("Çözülebilir bölüm üretilemedi");
        }

        private static Board Deal(LevelSpec spec, Random rng)
        {
            var bag = new List<int>(spec.Colors * spec.Capacity);
            for (int c = 0; c < spec.Colors; c++)
                for (int i = 0; i < spec.Capacity; i++) bag.Add(c);

            // Fisher-Yates karıştırma
            for (int i = bag.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = bag[i]; bag[i] = bag[j]; bag[j] = tmp;
            }

            // Buzlu meyveler: dolu kavanozların alt üç sırasından rastgele seçilir (en üst hep serbest)
            var ice = new int[bag.Count];
            for (int k = 0; k < spec.Frozen; k++)
            {
                int pos;
                int guard = 0;
                do { pos = rng.Next(spec.Colors) * spec.Capacity + rng.Next(spec.Capacity - 1); }
                while (ice[pos] > 0 && ++guard < 50);
                // Erime eşiği: ilk ya da ikinci tamamlanan kavanozda
                ice[pos] = 1 + (k % 2);
            }

            // Kilitli kavanozlar: rastgele dolu kavanozlar, 1 tamamlanan kavanozla açılır
            var locked = new HashSet<int>();
            while (locked.Count < Math.Min(spec.Locked, spec.Colors - 1)) locked.Add(rng.Next(spec.Colors));

            var jars = new List<Jar>();
            for (int c = 0; c < spec.Colors; c++)
            {
                var colors = bag.GetRange(c * spec.Capacity, spec.Capacity);
                var iceValues = new List<int>();
                for (int i = 0; i < spec.Capacity; i++) iceValues.Add(ice[c * spec.Capacity + i]);
                jars.Add(new Jar(spec.Capacity, colors, iceValues, locked.Contains(c) ? 1 : 0));
            }
            for (int e = 0; e < spec.EmptyJars; e++) jars.Add(new Jar(spec.Capacity));
            for (int s = 0; s < spec.SmallJars; s++) jars.Add(new Jar(1, null, null, 0, true));
            return new Board(spec.Capacity, jars);
        }

        /// <summary>Başta tamamlanmış kavanoz olan tablolar sıkıcı, onları ele.</summary>
        private static bool IsTooEasy(Board b)
        {
            foreach (var j in b.Jars)
                if (j.IsComplete) return true;
            return false;
        }

        /// <summary>
        /// Günün bulmacası: tarihten türeyen tohumla herkes için aynı, orta zorlukta,
        /// her gün farklı bir özel kurallı tablo.
        /// </summary>
        public static Board GenerateDaily(int yyyymmdd)
        {
            var rng = new Random(yyyymmdd);
            var rules = new[] { LevelRule.None, LevelRule.Ice, LevelRule.SmallJars, LevelRule.Lock, LevelRule.Challenge };
            var rule = rules[yyyymmdd % rules.Length];
            var spec = new LevelSpec { Colors = 5 + rng.Next(3), Capacity = 4, EmptyJars = 2, Rule = rule };
            switch (rule)
            {
                case LevelRule.SmallJars: spec.EmptyJars = 1; spec.SmallJars = 2; break;
                case LevelRule.Ice: spec.Frozen = 3; break;
                case LevelRule.Lock: spec.Locked = 1; break;
                case LevelRule.Challenge: spec.Challenge = true; break;
            }
            return Generate(spec, yyyymmdd * 31 + 7);
        }

        public static LevelRule DailyRule(int yyyymmdd)
        {
            var rules = new[] { LevelRule.None, LevelRule.Ice, LevelRule.SmallJars, LevelRule.Lock, LevelRule.Challenge };
            return rules[yyyymmdd % rules.Length];
        }
    }
}
