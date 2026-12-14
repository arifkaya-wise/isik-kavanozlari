using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Prototip için tüm görselleri kodla üretir, böylece hiçbir çizim dosyası gerekmez.
    /// Gerçek çizimler gelince bu sınıfın yerine sprite dosyaları kullanılır.
    /// </summary>
    public static class ProceduralArt
    {
        private static Sprite softCircle, coreCircle, lid;

        /// <summary>Kenarlara doğru yumuşakça sönen ışık halesi (1 birim çap).</summary>
        public static Sprite SoftGlow => softCircle ? softCircle : (softCircle = Circle(128, 0f));

        /// <summary>Böceğin parlak gövdesi (1 birim çap).</summary>
        public static Sprite Core => coreCircle ? coreCircle : (coreCircle = Circle(96, 0.75f));

        private static Sprite Circle(int size, float hardness)
        {
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a;
                    if (d >= 1f) a = 0f;
                    else if (d <= hardness) a = 1f;
                    else
                    {
                        float t = (d - hardness) / (1f - hardness);
                        a = Mathf.Pow(1f - t, hardness > 0f ? 1.5f : 2.2f);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>Kavanoz boynunun gövdeye oranı (kapak da bu genişlikte).</summary>
        public const float NeckRatio = 0.82f;

        private static float RoundBox(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r), qy = Mathf.Abs(y - cy) - (hh - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        /// <summary>Cam kavanozun işaretli uzaklık alanı (birim cinsinden): yuvarlak gövde, omuz, boyun.</summary>
        private static float JarSdf(float x, float y, float width, float height)
        {
            const float neckH = 0.16f;
            float bodyTop = height - neckH;
            float body = RoundBox(x, y, 0f, bodyTop * 0.5f, width * 0.5f, bodyTop * 0.5f, 0.2f);
            float neck = RoundBox(x, y, 0f, bodyTop + neckH * 0.5f - 0.04f, width * NeckRatio * 0.5f, neckH * 0.5f + 0.04f, 0.03f);
            return SmoothMin(body, neck, 0.06f);
        }

        /// <summary>
        /// Gerçekçi cam kavanoz gövdesi (arkada kalan kısım). width x height birim, pivot altta ortada.
        /// Kalın cam kenarlar, kalın dip, boyunda vida dişleri ve kenarlara doğru koyulaşan cam.
        /// </summary>
        public static Sprite Jar(float width, float height) => CachedJar(width, height, false);

        /// <summary>Kavanozun önünde, meyvelerin üstüne düşen cam parlamaları.</summary>
        public static Sprite JarFront(float width, float height) => CachedJar(width, height, true);

        private static readonly System.Collections.Generic.Dictionary<int, Sprite> jars =
            new System.Collections.Generic.Dictionary<int, Sprite>();

        private static Sprite CachedJar(float width, float height, bool front)
        {
            int key = Mathf.RoundToInt(width * 100) * 100000 + Mathf.RoundToInt(height * 100) * 2 + (front ? 1 : 0);
            if (!jars.TryGetValue(key, out var s) || !s) jars[key] = s = BuildJar(width, height, front);
            return s;
        }

        private static Sprite BuildJar(float width, float height, bool front)
        {
            const int ppu = 128;
            int w = Mathf.RoundToInt(width * ppu), h = Mathf.RoundToInt(height * ppu);
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float pixel = 1f / ppu, half = width * 0.5f;
            float bodyTop = height - 0.16f;
            var glassEdge = new Color(0.42f, 0.56f, 0.66f);
            var glassTint = new Color(0.78f, 0.89f, 0.94f);
            for (int iy = 0; iy < h; iy++)
                for (int ix = 0; ix < w; ix++)
                {
                    float x = (ix + 0.5f) * pixel - half, y = (iy + 0.5f) * pixel;
                    float d = JarSdf(x, y, width, height);
                    float cover = Mathf.Clamp01(0.5f - d / pixel);
                    if (cover <= 0f) continue;
                    Color c;
                    if (!front)
                    {
                        // Kenara yakın cam daha kalın görünür (Fresnel benzeri)
                        float nx = Mathf.Abs(x) / half;
                        // Hafif buzlu iç kısım: arka plan ne olursa olsun meyveler net okunur
                        float a = 0.38f + 0.20f * Mathf.Pow(nx, 5f);
                        c = new Color(glassTint.r, glassTint.g, glassTint.b, a);
                        // Kalın cam duvar
                        float wall = Mathf.Clamp01(1f - (-d) / 0.045f);
                        c = Over(c, new Color(glassEdge.r, glassEdge.g, glassEdge.b, wall * 0.55f));
                        // İnce koyu dış çizgi
                        float rim = Mathf.Clamp01(1f - (-d) / 0.012f);
                        c = Over(c, new Color(0.28f, 0.38f, 0.48f, rim * 0.8f));
                        // Kalın dip
                        if (y < 0.075f)
                        {
                            float b = Mathf.Clamp01((0.075f - y) / 0.075f);
                            c = Over(c, new Color(0.55f, 0.68f, 0.76f, 0.25f + 0.25f * b));
                            if (Mathf.Abs(y - 0.06f) < 0.008f && Mathf.Abs(x) < half * 0.7f)
                                c = Over(c, new Color(1f, 1f, 1f, 0.6f));
                        }
                        // Boyundaki vida dişleri
                        if (y > bodyTop + 0.02f)
                        {
                            float k = Mathf.Repeat((y - bodyTop) / 0.045f, 1f);
                            if (k < 0.3f) c = Over(c, new Color(0.40f, 0.52f, 0.62f, 0.45f));
                        }
                    }
                    else
                    {
                        c = new Color(1f, 1f, 1f, 0f);
                        float inner = -d;
                        // Solda geniş, yumuşak parlama şeridi
                        float lx = (x + half * 0.66f) / (half * 0.09f);
                        float ly = Mathf.Clamp01((y - 0.18f) / 0.12f) * Mathf.Clamp01((bodyTop - 0.08f - y) / 0.15f);
                        c = Over(c, new Color(1f, 1f, 1f, Mathf.Exp(-lx * lx) * ly * 0.75f));
                        // Yanında ince ikinci parlama
                        float lx2 = (x + half * 0.48f) / (half * 0.025f);
                        c = Over(c, new Color(1f, 1f, 1f, Mathf.Exp(-lx2 * lx2) * ly * 0.45f));
                        // Sağda ince yansıma
                        float rx = (x - half * 0.78f) / (half * 0.03f);
                        float ry = Mathf.Clamp01((y - 0.30f) / 0.2f) * Mathf.Clamp01((bodyTop * 0.75f - y) / 0.2f);
                        c = Over(c, new Color(1f, 1f, 1f, Mathf.Exp(-rx * rx) * ry * 0.5f));
                        // Omuzda kavisli parlama
                        float sh = (y - (bodyTop - 0.10f)) / 0.025f;
                        if (x < 0f && x > -half * 0.6f) c = Over(c, new Color(1f, 1f, 1f, Mathf.Exp(-sh * sh) * 0.35f));
                        if (inner < 0.01f) c.a = 0f;
                    }
                    c.a *= cover;
                    px[iy * w + ix] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), ppu);
        }

        private static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0f) return new Color(0, 0, 0, 0);
            var rgb = (new Color(src.r, src.g, src.b) * src.a + new Color(dst.r, dst.g, dst.b) * dst.a * (1f - src.a)) / a;
            return new Color(rgb.r, rgb.g, rgb.b, a);
        }

        /// <summary>Metal vidalı kavanoz kapağı (tam renkli, beyaz tonla çizilir).</summary>
        public static Sprite Lid(float width)
        {
            if (lid) return lid;
            const int ppu = 128;
            float height = 0.17f;
            int w = Mathf.RoundToInt(width * ppu), h = Mathf.RoundToInt(height * ppu);
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float pixel = 1f / ppu;
            for (int iy = 0; iy < h; iy++)
                for (int ix = 0; ix < w; ix++)
                {
                    float x = (ix + 0.5f) * pixel - width * 0.5f, y = (iy + 0.5f) * pixel - height * 0.5f;
                    float d = RoundBox(x, y, 0f, 0f, width * 0.5f, height * 0.5f, 0.035f);
                    float cover = Mathf.Clamp01(0.5f - d / pixel);
                    if (cover <= 0f) continue;
                    // Yuvarlak metal: üstten alta parlak-koyu geçiş
                    float t = (y / (height * 0.5f) + 1f) * 0.5f;
                    float shade = 0.62f + 0.45f * Mathf.Sin(t * Mathf.PI * 0.9f + 0.2f);
                    var gold = new Color(0.86f, 0.70f, 0.38f);
                    var c = new Color(gold.r * shade, gold.g * shade, gold.b * shade, 1f);
                    // Dikey tırtıllar
                    float ridge = Mathf.Repeat((x + width * 0.5f) / 0.035f, 1f);
                    if (ridge < 0.35f) c = Over(c, new Color(0.45f, 0.33f, 0.15f, 0.35f));
                    // Üst parlama çizgisi
                    if (Mathf.Abs(t - 0.78f) < 0.06f) c = Over(c, new Color(1f, 0.97f, 0.85f, 0.55f));
                    // Kenar çizgisi
                    float rim = Mathf.Clamp01(1f - (-d) / 0.01f);
                    c = Over(c, new Color(0.35f, 0.25f, 0.10f, rim * 0.8f));
                    c.a *= cover;
                    px[iy * w + ix] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            lid = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            return lid;
        }

        // ------------------------------------------------------------------ meyveler

        /// <summary>
        /// Her renge ait yazlık meyve (1 birim çap, tam renkli; beyaz tonla çizilir).
        /// Şekiller birbirinden farklı olduğu için renk körü oyuncular da ayırt edebilir.
        /// Sıra: çilek, portakal, üzüm, karpuz, limon, kiraz, kivi, şeftali, yaban mersini, armut.
        /// </summary>
        public static Sprite Fruit(int color)
        {
            int season = (int)Seasons.Current;
            if (fruits == null) fruits = new Sprite[3, Palette.Bugs.Length];
            int i = color % Palette.Bugs.Length;
            if (fruits[season, i]) return fruits[season, i];
            var p = new FruitPainter(112);
            // Mevsimlik meyveler: aynı renk, mevsime uygun meyve (sonbaharda elma ve nar, kışın nar, mandalina ve greyfurt)
            int kind = i;
            if (season == (int)Season.Autumn && i == 0) kind = 100;      // elma
            else if ((season == (int)Season.Autumn && i == 5) || (season == (int)Season.Winter && i == 0)) kind = 101; // nar
            else if (season == (int)Season.Winter && i == 1) kind = 102; // mandalina
            else if (season == (int)Season.Winter && i == 7) kind = 103; // greyfurt
            switch (kind)
            {
                case 100: Apple(p); break;
                case 101: Pomegranate(p); break;
                case 102: Mandarin(p); break;
                case 103: Grapefruit(p); break;
                case 0: Strawberry(p); break;
                case 1: Orange(p); break;
                case 2: Grapes(p); break;
                case 3: Watermelon(p); break;
                case 4: Lemon(p); break;
                case 5: Cherries(p); break;
                case 6: Kiwi(p); break;
                case 7: Peach(p); break;
                case 8: Blueberry(p); break;
                default: Pear(p); break;
            }
            fruits[season, i] = p.ToSprite();
            return fruits[season, i];
        }

        private static Sprite[,] fruits;

        /// <summary>Mevsimine göre meyvenin adı (bahçe ve ipuçları için).</summary>
        public static string FruitName(int color)
        {
            int i = color % Palette.Bugs.Length;
            var season = Seasons.Current;
            if (season == Season.Autumn && i == 0) return "Elma";
            if ((season == Season.Autumn && i == 5) || (season == Season.Winter && i == 0)) return "Nar";
            if (season == Season.Winter && i == 1) return "Mandalina";
            if (season == Season.Winter && i == 7) return "Greyfurt";
            return Palette.FruitNames[i];
        }

        private static void Apple(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) =>
                SmoothMin(Circle(u, v, -0.13f, -0.06f, 0.29f), Circle(u, v, 0.13f, -0.06f, 0.29f), 0.08f)
                + Mathf.Max(0f, 0.05f - Mathf.Abs(u) * 0.4f) * Mathf.Clamp01((v - 0.12f) * 8f); // üstte çukur
            p.Body(body, Palette.Bugs[0]);
            p.FillClipped(body, (u, v) => Circle(u, v, 0.16f, -0.16f, 0.22f), new Color(1f, 0.78f, 0.25f, 0.30f));
            p.Fill((u, v) => Segment(u, v, 0f, 0.18f, 0.03f, 0.40f, 0.022f), Stem);
            LeafAt(p, 0.14f, 0.34f, 0.45f, 0.12f);
            p.Highlight(body, -0.16f, 0.06f, 0.08f, 0.06f);
        }

        private static void Pomegranate(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) => Circle(u, v, 0f, -0.06f, 0.36f);
            // Taç (çiçek kalıntısı)
            p.Body((u, v) => Mathf.Max(Box(u, v - 0.32f, 0.10f, 0.08f), -Circle(u, v, 0f, 0.43f, 0.05f)), Palette.Bugs[5] * 0.85f);
            for (int k = -1; k <= 1; k++)
            {
                float x = k * 0.07f;
                p.Body((u, v) => Ellipse(u, v, x, 0.40f, 0.035f, 0.05f, k * 0.4f), Palette.Bugs[5] * 0.85f);
            }
            p.Body(body, Palette.Bugs[5]);
            p.FillClipped(body, (u, v) => Circle(u, v, 0.14f, -0.18f, 0.24f), new Color(1f, 0.55f, 0.35f, 0.22f));
            p.Highlight(body, -0.15f, 0.07f, 0.09f, 0.06f);
        }

        private static void Mandarin(FruitPainter p)
        {
            // Basık turuncu meyve, iki yaprak
            System.Func<float, float, float> body = (u, v) => Ellipse(u, v, 0f, -0.06f, 0.40f, 0.33f);
            p.Body(body, Palette.Bugs[1]);
            var rnd = new System.Random(5);
            for (int k = 0; k < 34; k++)
            {
                float a = (float)rnd.NextDouble() * 6.283f, r = (float)rnd.NextDouble() * 0.30f;
                float sx = Mathf.Cos(a) * r, sy = -0.06f + Mathf.Sin(a) * r * 0.8f;
                p.FillClipped(body, (u, v) => Circle(u, v, sx, sy, 0.008f), new Color(0.92f, 0.42f, 0.04f, 0.7f));
            }
            p.Fill((u, v) => Segment(u, v, 0f, 0.25f, 0.01f, 0.32f, 0.02f), Stem);
            LeafAt(p, 0.13f, 0.33f, 0.25f, 0.13f);
            LeafAt(p, -0.12f, 0.33f, 2.85f, 0.11f);
            p.Highlight(body, -0.15f, 0.05f, 0.10f, 0.05f);
        }

        private static void Grapefruit(FruitPainter p)
        {
            // Yarım greyfurt: kalın kabuk, pembe dilimler
            System.Func<float, float, float> rind = (u, v) => Circle(u, v, 0f, 0f, 0.41f);
            p.Body(rind, new Color(1.00f, 0.72f, 0.35f));
            p.Fill((u, v) => Circle(u, v, 0f, 0f, 0.35f), new Color(0.99f, 0.94f, 0.85f));
            p.Fill((u, v) => Circle(u, v, 0f, 0f, 0.32f), Palette.Bugs[7] * 1.0f + new Color(0f, -0.15f, -0.1f, 0f));
            for (int k = 0; k < 10; k++)
            {
                float a = k * 6.283f / 10f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                p.Fill((u, v) => Segment(u, v, 0f, 0f, ca * 0.32f, sa * 0.32f, 0.008f), new Color(1f, 0.92f, 0.85f));
            }
            p.Fill((u, v) => Circle(u, v, 0f, 0f, 0.035f), new Color(1f, 0.93f, 0.86f));
            p.Highlight(rind, -0.16f, 0.12f, 0.08f, 0.04f);
        }

        private static float Box(float u, float v, float hx, float hy)
        {
            float qx = Mathf.Abs(u) - hx, qy = Mathf.Abs(v) - hy;
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0);
        }

        private static readonly Color Leaf = new Color(0.30f, 0.66f, 0.24f);
        private static readonly Color Stem = new Color(0.45f, 0.30f, 0.16f);

        private static float Circle(float u, float v, float cx, float cy, float r) =>
            Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - r;

        private static float Ellipse(float u, float v, float cx, float cy, float rx, float ry, float angle = 0f)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            float x = (u - cx) * c + (v - cy) * s, y = -(u - cx) * s + (v - cy) * c;
            return (Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry)) - 1f) * Mathf.Min(rx, ry);
        }

        private static float Segment(float u, float v, float ax, float ay, float bx, float by, float w)
        {
            float px = u - ax, py = v - ay, dx = bx - ax, dy = by - ay;
            float h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            float ex = px - dx * h, ey = py - dy * h;
            return Mathf.Sqrt(ex * ex + ey * ey) - w;
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static void LeafAt(FruitPainter p, float x, float y, float angle, float len = 0.13f)
        {
            p.Body((u, v) => Ellipse(u, v, x, y, len, len * 0.45f, angle), Leaf);
            p.Fill((u, v) => Segment(u, v, x - Mathf.Cos(angle) * len * 0.8f, y - Mathf.Sin(angle) * len * 0.8f,
                                          x + Mathf.Cos(angle) * len * 0.8f, y + Mathf.Sin(angle) * len * 0.8f, 0.006f),
                   new Color(0.20f, 0.48f, 0.16f));
        }

        private static void Strawberry(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) =>
            {
                float f = Mathf.Lerp(0.42f, 1f, Mathf.Clamp01((v + 0.40f) / 0.55f));
                float x = u / (0.36f * f), y = (v + 0.04f) / 0.38f;
                return (Mathf.Sqrt(x * x + y * y) - 1f) * 0.3f;
            };
            p.Body(body, Palette.Bugs[0]);
            for (int r = 0; r < 4; r++)
                for (int k = -2; k <= 2; k++)
                {
                    float sx = k * 0.11f + (r % 2) * 0.055f, sy = 0.14f - r * 0.13f;
                    p.FillClipped(body, (u, v) => Ellipse(u, v, sx, sy, 0.016f, 0.026f), new Color(1f, 0.90f, 0.45f));
                }
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.Deg2Rad * (195f + k * 37.5f);
                LeafAt(p, Mathf.Cos(a) * 0.12f, 0.31f + Mathf.Sin(a) * 0.06f, a, 0.12f);
            }
            p.Fill((u, v) => Segment(u, v, 0f, 0.31f, 0.02f, 0.45f, 0.022f), Leaf);
            p.Highlight(body, -0.12f, 0.12f, 0.08f, 0.05f);
        }

        private static void Orange(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) => Circle(u, v, 0f, -0.04f, 0.39f);
            p.Body(body, Palette.Bugs[1]);
            var rnd = new System.Random(7);
            for (int k = 0; k < 40; k++)
            {
                float a = (float)rnd.NextDouble() * 6.283f, r = (float)rnd.NextDouble() * 0.33f;
                float sx = Mathf.Cos(a) * r, sy = -0.04f + Mathf.Sin(a) * r;
                p.FillClipped(body, (u, v) => Circle(u, v, sx, sy, 0.009f), new Color(0.90f, 0.45f, 0.05f, 0.7f));
            }
            p.Fill((u, v) => Segment(u, v, 0f, 0.33f, 0.01f, 0.40f, 0.02f), Stem);
            LeafAt(p, 0.12f, 0.40f, 0.35f);
            p.Highlight(body, -0.14f, 0.10f, 0.10f, 0.06f);
        }

        private static void Grapes(FruitPainter p)
        {
            p.Fill((u, v) => Segment(u, v, 0f, 0.22f, 0.03f, 0.44f, 0.022f), Stem);
            LeafAt(p, 0.14f, 0.38f, 0.5f, 0.12f);
            var pos = new[]
            {
                new Vector2(-0.24f, 0.17f), new Vector2(0f, 0.20f), new Vector2(0.24f, 0.17f),
                new Vector2(-0.12f, -0.03f), new Vector2(0.12f, -0.03f),
                new Vector2(0f, -0.23f),
            };
            foreach (var g in pos)
            {
                var c = g;
                System.Func<float, float, float> grape = (u, v) => Circle(u, v, c.x, c.y, 0.135f);
                p.Body(grape, Palette.Bugs[2]);
                p.Highlight(grape, c.x - 0.05f, c.y + 0.05f, 0.035f, 0.025f);
            }
        }

        private static void Watermelon(FruitPainter p)
        {
            const float top = 0.16f;
            System.Func<float, float, float> rind = (u, v) => Mathf.Max(Circle(u, v, 0f, top, 0.46f), v - top);
            System.Func<float, float, float> white = (u, v) => Mathf.Max(Circle(u, v, 0f, top, 0.40f), v - top + 0.03f);
            System.Func<float, float, float> flesh = (u, v) => Mathf.Max(Circle(u, v, 0f, top, 0.36f), v - top + 0.03f);
            p.Body(rind, Palette.Bugs[3]);
            p.Fill(white, new Color(0.93f, 0.97f, 0.85f));
            p.Fill(flesh, new Color(0.97f, 0.27f, 0.35f));
            var seeds = new[]
            {
                new Vector2(-0.20f, 0.04f), new Vector2(0f, 0.02f), new Vector2(0.20f, 0.04f),
                new Vector2(-0.10f, -0.10f), new Vector2(0.10f, -0.10f),
            };
            foreach (var s in seeds)
            {
                var c = s;
                p.Fill((u, v) => Ellipse(u, v, c.x, c.y, 0.022f, 0.035f), new Color(0.15f, 0.10f, 0.10f));
            }
        }

        private static void Lemon(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) =>
                SmoothMin(Ellipse(u, v, 0f, -0.02f, 0.37f, 0.28f, 0.25f),
                          Mathf.Min(Circle(u, v, 0.37f, 0.08f, 0.035f), Circle(u, v, -0.37f, -0.12f, 0.035f)), 0.11f);
            p.Body(body, Palette.Bugs[4]);
            LeafAt(p, 0.18f, 0.30f, 0.6f, 0.12f);
            p.Highlight(body, -0.12f, 0.08f, 0.11f, 0.045f);
        }

        private static void Cherries(FruitPainter p)
        {
            p.Fill((u, v) => Segment(u, v, -0.15f, -0.06f, 0.06f, 0.38f, 0.016f), Stem);
            p.Fill((u, v) => Segment(u, v, 0.18f, -0.02f, 0.06f, 0.38f, 0.016f), Stem);
            LeafAt(p, 0.18f, 0.38f, 0.2f, 0.12f);
            System.Func<float, float, float> a = (u, v) => Circle(u, v, -0.15f, -0.20f, 0.18f);
            System.Func<float, float, float> b = (u, v) => Circle(u, v, 0.18f, -0.16f, 0.18f);
            p.Body(a, Palette.Bugs[5]);
            p.Body(b, Palette.Bugs[5]);
            p.Highlight(a, -0.21f, -0.13f, 0.05f, 0.03f);
            p.Highlight(b, 0.12f, -0.09f, 0.05f, 0.03f);
        }

        private static void Kiwi(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) => Circle(u, v, 0f, 0f, 0.41f);
            p.Body(body, new Color(0.55f, 0.40f, 0.22f));
            p.Fill((u, v) => Circle(u, v, 0f, 0f, 0.36f), new Color(0.45f, 0.74f, 0.16f));
            p.Fill((u, v) => Circle(u, v, 0f, 0f, 0.24f), new Color(0.62f, 0.85f, 0.30f));
            p.Fill((u, v) => Ellipse(u, v, 0f, 0f, 0.10f, 0.08f), new Color(0.97f, 0.96f, 0.82f));
            for (int k = 0; k < 14; k++)
            {
                float a = k * 6.283f / 14f;
                float sx = Mathf.Cos(a) * 0.16f, sy = Mathf.Sin(a) * 0.16f;
                p.Fill((u, v) => Ellipse(u, v, sx, sy, 0.03f, 0.014f, a), new Color(0.12f, 0.10f, 0.08f));
            }
        }

        private static void Peach(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) =>
                SmoothMin(Circle(u, v, -0.08f, -0.05f, 0.33f), Circle(u, v, 0.08f, -0.05f, 0.33f), 0.05f);
            p.Body(body, Palette.Bugs[7]);
            p.FillClipped(body, (u, v) => Circle(u, v, 0.12f, -0.12f, 0.26f), new Color(1f, 0.45f, 0.42f, 0.28f));
            p.FillClipped(body, (u, v) => Mathf.Max(Mathf.Abs(u - 0.05f - 0.10f * (v + 0.1f)) - 0.008f, -(v + 0.05f)),
                          new Color(0.85f, 0.40f, 0.30f, 0.8f));
            p.Fill((u, v) => Segment(u, v, 0.02f, 0.26f, 0.03f, 0.36f, 0.02f), Stem);
            LeafAt(p, -0.10f, 0.36f, 2.7f, 0.13f);
            p.Highlight(body, -0.16f, 0.08f, 0.08f, 0.05f);
        }

        private static void Blueberry(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) => Circle(u, v, 0f, -0.03f, 0.38f);
            p.Body(body, Palette.Bugs[8]);
            p.FillClipped(body, (u, v) => Circle(u, v, -0.06f, 0.04f, 0.30f), new Color(0.55f, 0.62f, 0.90f, 0.35f));
            p.Fill((u, v) =>
            {
                float x = u, y = v - 0.20f;
                float r = Mathf.Sqrt(x * x + y * y), th = Mathf.Atan2(y, x);
                return r - 0.075f * (0.65f + 0.35f * Mathf.Cos(5f * th));
            }, new Color(0.12f, 0.14f, 0.35f));
            p.Highlight(body, -0.16f, 0.06f, 0.08f, 0.05f);
        }

        private static void Pear(FruitPainter p)
        {
            System.Func<float, float, float> body = (u, v) =>
                SmoothMin(Circle(u, v, 0f, -0.14f, 0.30f), Circle(u, v, 0f, 0.16f, 0.17f), 0.12f);
            p.Body(body, Palette.Bugs[9]);
            p.FillClipped(body, (u, v) => Circle(u, v, 0.12f, -0.20f, 0.18f), new Color(0.95f, 0.65f, 0.25f, 0.35f));
            p.Fill((u, v) => Segment(u, v, 0f, 0.30f, 0.04f, 0.44f, 0.02f), Stem);
            LeafAt(p, 0.15f, 0.40f, 0.3f, 0.11f);
            p.Highlight(body, -0.13f, -0.06f, 0.06f, 0.08f);
        }

        /// <summary>Basit, kenarları yumuşatılmış katman katman boyama (işaretli uzaklık alanlarıyla).</summary>
        private sealed class FruitPainter
        {
            private readonly int size;
            private readonly Color[] px;

            public FruitPainter(int size)
            {
                this.size = size;
                px = new Color[size * size];
            }

            private void Paint(System.Func<float, float, float> sdf, System.Func<float, float, Color> color,
                               System.Func<float, float, float> clip = null)
            {
                float pixel = 1f / size;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) * pixel - 0.5f, v = (y + 0.5f) * pixel - 0.5f;
                        float d = sdf(u, v);
                        if (clip != null) d = Mathf.Max(d, clip(u, v));
                        float cover = Mathf.Clamp01(0.5f - d / pixel);
                        if (cover <= 0f) continue;
                        var c = color(u, v);
                        float a = c.a * cover;
                        int i = y * size + x;
                        var dst = px[i];
                        float outA = a + dst.a * (1f - a);
                        if (outA > 0f)
                        {
                            var rgb = (new Color(c.r, c.g, c.b) * a + new Color(dst.r, dst.g, dst.b) * dst.a * (1f - a)) / outA;
                            px[i] = new Color(rgb.r, rgb.g, rgb.b, outA);
                        }
                    }
            }

            public void Fill(System.Func<float, float, float> sdf, Color c) => Paint(sdf, (u, v) => c);

            public void FillClipped(System.Func<float, float, float> clip, System.Func<float, float, float> sdf, Color c) =>
                Paint(sdf, (u, v) => c, clip);

            /// <summary>Koyu kenar çizgisi ve sol üstten ışık alan gölgeli dolgu.</summary>
            public void Body(System.Func<float, float, float> sdf, Color c)
            {
                Paint(sdf, (u, v) => new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f));
                Paint((u, v) => sdf(u, v) + 0.022f, (u, v) =>
                {
                    float shade = Mathf.Clamp(1f + 0.35f * (v - u), 0.78f, 1.15f);
                    return new Color(Mathf.Clamp01(c.r * shade), Mathf.Clamp01(c.g * shade), Mathf.Clamp01(c.b * shade));
                });
            }

            public void Highlight(System.Func<float, float, float> clip, float x, float y, float rx, float ry) =>
                Paint((u, v) => Ellipse(u, v, x, y, rx, ry, 0.6f), (u, v) => new Color(1f, 1f, 1f, 0.55f), clip);

            public Sprite ToSprite()
            {
                var tex = NewTex(size, size);
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
        }

        private static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }
    }
}
