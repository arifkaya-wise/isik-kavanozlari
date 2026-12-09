using System;
using System.Collections.Generic;
using System.Diagnostics;
using IsikKavanozlari.Core;

internal static class Program
{
    private static int failed;
    private static int passed;

    private static void Check(bool cond, string name)
    {
        if (cond) passed++;
        else { failed++; Console.WriteLine("BAŞARISIZ: " + name); }
    }

    private static Board B(params int[][] jars) => new Board(4, jars);

    private static int Main()
    {
        // Hamle kuralları
        var b = B(new[] { 0, 1, 1 }, new[] { 2, 1 }, new int[0]);
        Check(b.MovableCount(0, 1) == 2, "üstteki grup aynı renge uçar, sığdığı kadar");
        Check(b.MovableCount(0, 2) == 2, "grup boş kavanoza uçar");
        Check(b.MovableCount(1, 0) == 1, "tek böcek uçar");
        Check(b.MovableCount(0, 0) == 0, "aynı kavanoza hamle yok");
        var c = B(new[] { 0, 1 }, new[] { 2 });
        Check(!c.CanMove(0, 1), "farklı renk üstüne konamaz");
        var full = B(new[] { 0, 0, 0, 1 }, new[] { 1, 1, 1, 0 });
        Check(!full.CanMove(0, 1), "dolu kavanoza konamaz");
        var partial = B(new[] { 0, 1, 1, 1 }, new[] { 2, 2, 1 });
        Check(partial.MovableCount(0, 1) == 1, "yer kadarı uçar, kalanı yerinde kalır");

        // Hamle ve geri alma
        Check(b.TryMove(0, 1, out var m) && m.Count == 2 && m.Color == 1, "hamle yapılır");
        Check(b.Jars[1].Count == 4 && b.Jars[0].Count == 1, "hamle sonrası sayılar doğru");
        Check(b.Undo(out _) && b.Jars[0].ToString() == "0,1,1" && b.Jars[1].ToString() == "2,1", "geri alma eski hale döner");
        b.AddEmptyJar();
        Check(b.Jars.Count == 4, "kavanoz ekleme");
        Check(b.Undo(out var um) && um.AddedJar && b.Jars.Count == 3, "kavanoz eklemeyi geri alma");

        // Tamamlanma
        var done = B(new[] { 0, 0, 0, 0 }, new int[0], new[] { 1, 1, 1, 1 });
        Check(done.IsSolved, "çözülmüş tahta tanınır");
        Check(done.Jars[0].IsComplete && !done.CanMove(0, 1), "tamamlanmış kavanoz kapalıdır");
        Check(!B(new[] { 0, 0, 0 }, new[] { 0 }).IsSolved, "eksik kavanoz çözülmüş sayılmaz");

        // Çözücü
        Check(Solver.IsSolvable(B(new[] { 0, 1, 0, 1 }, new[] { 1, 0, 1, 0 }, new int[0], new int[0])), "basit tablo çözülebilir");
        Check(!Solver.IsSolvable(B(new[] { 0, 1, 0, 1 }, new[] { 1, 0, 1, 0 })), "boş kavanozsuz kilitli tablo çözülemez");

        // Üretici: ilk 150 bölüm üretilebilir, tekrar üretilebilir ve çözülebilir
        var sw = Stopwatch.StartNew();
        long worstMs = 0;
        for (int level = 1; level <= 150; level++)
        {
            var t0 = sw.ElapsedMilliseconds;
            var g = LevelGenerator.Generate(level);
            worstMs = Math.Max(worstMs, sw.ElapsedMilliseconds - t0);
            var spec = LevelGenerator.SpecFor(level);
            Check(g.Jars.Count == spec.Colors + spec.EmptyJars, $"bölüm {level} kavanoz sayısı");
            Check(!g.IsSolved, $"bölüm {level} başta çözülmüş değil");
            Check(Solver.IsSolvable(g), $"bölüm {level} çözülebilir");
            Check(LevelGenerator.Generate(level).Key() == g.Key(), $"bölüm {level} her seferinde aynı");
            var counts = new Dictionary<int, int>();
            foreach (var j in g.Jars) foreach (var x in j.Items) counts[x] = counts.TryGetValue(x, out var n) ? n + 1 : 1;
            bool fours = counts.Count == spec.Colors;
            foreach (var kv in counts) fours &= kv.Value == 4;
            Check(fours, $"bölüm {level} her renkten 4 böcek");
        }
        Console.WriteLine($"150 bölüm {sw.ElapsedMilliseconds} ms içinde üretildi (en yavaş bölüm {worstMs} ms)");
        Console.WriteLine($"Zorluk: 1→{LevelGenerator.SpecFor(1).Colors}, 11→{LevelGenerator.SpecFor(11).Colors}, 60→{LevelGenerator.SpecFor(60).Colors}, 61→{LevelGenerator.SpecFor(61).Colors}, 150→{LevelGenerator.SpecFor(150).Colors} renk");

        Console.WriteLine($"{passed} geçti, {failed} başarısız");
        return failed == 0 ? 0 : 1;
    }
}
