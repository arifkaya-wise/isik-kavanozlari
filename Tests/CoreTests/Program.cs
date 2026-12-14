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

        // Buzlu meyve: kavanoz tamamlanana kadar yerinden oynamaz
        var iceB = new Board(4, new List<Jar>
        {
            new Jar(4, new[] { 1, 0 }, new[] { 0, 1 }),
            new Jar(4, new[] { 0, 0, 0 }),
            new Jar(4, new[] { 1, 1, 1 }),
            new Jar(4),
        });
        Check(iceB.IsFrozen(0, 1) && !iceB.CanMove(0, 1) && iceB.MovableRun(0) == 0, "buzlu meyve oynamaz");
        Check(iceB.TryMove(2, 3, out _) && iceB.TryMove(3, 2, out _), "başka hamleler yapılabilir");
        var iceC = new Board(4, new List<Jar>
        {
            new Jar(4, new[] { 1, 0 }, new[] { 0, 1 }),
            new Jar(4, new[] { 0, 0, 0 }),
            new Jar(4, new[] { 2, 2, 2, 2 }),
            new Jar(4, new[] { 1, 1, 1 }),
        });
        Check(!iceC.IsFrozen(0, 1) && iceC.CanMove(0, 1), "bir kavanoz tamamlanınca buz erir");
        Check(iceC.TryMove(0, 1, out var im) && iceC.Undo(out _) && iceC.Jars[0].IceAt(1) == 1, "geri almada buz eşiği korunur");

        // Kilitli kavanoz
        var lockB = new Board(4, new List<Jar>
        {
            new Jar(4, new[] { 0, 1 }, null, 1),
            new Jar(4, new[] { 1, 1, 1 }),
            new Jar(4, new[] { 0, 0, 0 }),
            new Jar(4),
        });
        Check(lockB.IsLocked(0) && !lockB.CanMove(0, 3) && !lockB.CanMove(1, 0), "kilitli kavanoz hamleye katılmaz");
        Check(Solver.IsSolvable(lockB) == false, "kilit açılamıyorsa çözülemez");
        var lockC = new Board(4, new List<Jar>
        {
            new Jar(4, new[] { 0, 1 }, null, 1),
            new Jar(4, new[] { 1, 1, 1 }),
            new Jar(4, new[] { 2, 2, 2 }),
            new Jar(4, new[] { 0, 0, 0, 2 }),
            new Jar(4),
        });
        Check(Solver.IsSolvable(lockC), "kilit başka kavanoz tamamlanınca açılır ve çözülür");

        // Küçük kavanoz
        var small = new Board(4, new List<Jar> { new Jar(4, new[] { 0, 0, 0, 0 }), new Jar(1, new[] { 1 }, null, 0, true), new Jar(4, new[] { 1, 1, 1 }) });
        Check(!small.Jars[1].IsComplete && !small.IsSolved, "küçük kavanoz tamamlanmış sayılmaz, boş olmalı");
        Check(small.TryMove(1, 2, out _) && small.IsSolved, "küçük kavanozdaki meyve çıkınca çözülür");
        Check(!new Board(4, new List<Jar> { new Jar(1, new[] { 1 }, null, 0, true), new Jar(4, new[] { 2 }) }).CanMove(1, 0), "küçük kavanoz tek meyve alır");

        // Hamle sınırı
        var lim = B(new[] { 0, 1, 0, 1 }, new[] { 1, 0, 1, 0 }, new int[0], new int[0]);
        lim.MoveLimit = 1;
        Check(lim.TryMove(0, 2, out _) && !lim.CanMove(1, 3) && lim.OutOfMoves, "hamle sınırı dolunca hamle yok");
        Check(lim.Undo(out _) && lim.MovesLeft == 1, "geri alma hamleyi iade eder");
        Check(Solver.SolutionLength(B(new[] { 0, 1, 0, 1 }, new[] { 1, 0, 1, 0 }, new int[0], new int[0])) > 0, "kısa çözüm bulunur");

        // Karıştır
        var sh = LevelGenerator.Generate(25);
        var before = sh.Key();
        Check(sh.Shuffle(new Random(3)) && Solver.IsSolvable(sh), "karıştırma çözülebilir tablo verir");
        Check(sh.Key() != before && !sh.CanUndo, "karıştırma tabloyu değiştirir, geçmişi temizler");

        // Günlük bulmaca
        Check(LevelGenerator.GenerateDaily(20261214).Key() == LevelGenerator.GenerateDaily(20261214).Key(), "günlük bulmaca gün içinde aynı");
        Check(LevelGenerator.GenerateDaily(20261214).Key() != LevelGenerator.GenerateDaily(20261215).Key(), "günlük bulmaca her gün farklı");
        for (int d = 20261201; d <= 20261231; d++) Check(Solver.IsSolvable(LevelGenerator.GenerateDaily(d)), $"günlük {d} çözülebilir");

        // Kurallar ara ara gelir
        var seen = new HashSet<LevelRule>();
        for (int level = 1; level <= 40; level++) seen.Add(LevelGenerator.RuleFor(level));
        Check(seen.Count == 5, "ilk 40 bölümde bütün özel kurallar görülür");

        // Üretici: ilk 150 bölüm üretilebilir, tekrar üretilebilir ve çözülebilir
        var sw = Stopwatch.StartNew();
        long worstMs = 0;
        for (int level = 1; level <= 150; level++)
        {
            var t0 = sw.ElapsedMilliseconds;
            var g = LevelGenerator.Generate(level);
            worstMs = Math.Max(worstMs, sw.ElapsedMilliseconds - t0);
            var spec = LevelGenerator.SpecFor(level);
            Check(g.Jars.Count == spec.Colors + spec.EmptyJars + spec.SmallJars, $"bölüm {level} kavanoz sayısı");
            Check(!spec.Challenge || g.MoveLimit > 0, $"bölüm {level} meydan okumada hamle sınırı var");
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
