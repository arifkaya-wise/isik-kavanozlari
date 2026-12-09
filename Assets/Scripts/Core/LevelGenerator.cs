using System;
using System.Collections.Generic;

namespace IsikKavanozlari.Core
{
    public struct LevelSpec
    {
        public int Colors;
        public int Capacity;
        public int EmptyJars;
    }

    /// <summary>
    /// Bölüm numarasından tekrarlanabilir (aynı numara = aynı tablo) ve
    /// çözülebilirliği doğrulanmış tablolar üretir.
    /// </summary>
    public static class LevelGenerator
    {
        public const int MaxColors = 10;

        /// <summary>Tasarım belgesindeki zorluk eğrisi.</summary>
        public static LevelSpec SpecFor(int level)
        {
            if (level < 1) level = 1;
            int colors;
            if (level <= 3) colors = 3;
            else if (level <= 10) colors = 4;
            else if (level <= 60) colors = 5 + (level - 11) * 3 / 50;   // 5 → 7
            else colors = Math.Min(MaxColors, 8 + (level - 61) / 20);   // 8 → 10

            // Her 10 bölümde bir sakin "nefes" bölümü.
            if (level > 10 && level % 10 == 0) colors = Math.Max(3, colors - 2);

            return new LevelSpec { Colors = colors, Capacity = 4, EmptyJars = 2 };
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
                if (Solver.IsSolvable(board)) return board;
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

            var contents = new List<List<int>>();
            for (int c = 0; c < spec.Colors; c++)
                contents.Add(bag.GetRange(c * spec.Capacity, spec.Capacity));
            for (int e = 0; e < spec.EmptyJars; e++) contents.Add(new List<int>());
            return new Board(spec.Capacity, contents);
        }

        /// <summary>Başta tamamlanmış kavanoz olan tablolar sıkıcı, onları ele.</summary>
        private static bool IsTooEasy(Board b)
        {
            foreach (var j in b.Jars)
                if (j.IsComplete) return true;
            return false;
        }
    }
}
