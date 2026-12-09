using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Prototip için tüm görselleri kodla üretir, böylece hiçbir çizim dosyası gerekmez.
    /// Gerçek çizimler gelince bu sınıfın yerine sprite dosyaları kullanılır.
    /// </summary>
    public static class ProceduralArt
    {
        private static Sprite softCircle, coreCircle, jar, lid;
        private static Sprite[] patterns;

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

        /// <summary>Yuvarlak köşeli cam kavanoz gövdesi. width x height birim, pivot altta ortada.</summary>
        public static Sprite Jar(float width, float height)
        {
            if (jar) return jar;
            const int ppu = 128;
            int w = Mathf.RoundToInt(width * ppu), h = Mathf.RoundToInt(height * ppu);
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            float radius = 0.22f * ppu, border = 0.045f * ppu;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Yuvarlak dikdörtgen işaretli uzaklık alanı
                    float qx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius);
                    float qy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                    float sdf = outside + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = 0f;
                    if (sdf < 0) a = 0.07f;                                   // camın içi
                    float edge = 1f - Mathf.Clamp01(Mathf.Abs(sdf + border * 0.5f) / border);
                    a = Mathf.Max(a, edge * 0.55f);                           // cam kenarı
                    if (sdf < -border && x < w * 0.25f && x > w * 0.14f && y > h * 0.25f && y < h * 0.8f)
                        a = Mathf.Max(a, 0.16f);                              // parlama çizgisi
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            jar = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), ppu);
            return jar;
        }

        /// <summary>Kavanoz kapağı.</summary>
        public static Sprite Lid(float width)
        {
            if (lid) return lid;
            const int ppu = 128;
            int w = Mathf.RoundToInt(width * ppu), h = Mathf.RoundToInt(0.16f * ppu);
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float edgeX = Mathf.Min(x, w - 1 - x) / (float)h;
                    float a = Mathf.Clamp01(edgeX * 2f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 230));
                }
            tex.SetPixels32(px);
            tex.Apply();
            lid = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            return lid;
        }

        /// <summary>
        /// Renk körü oyuncular için her renge ayrı küçük desen: nokta, çizgi, artı vb.
        /// Böceğin gövdesinin üstüne koyu tonda çizilir.
        /// </summary>
        public static Sprite Pattern(int color)
        {
            if (patterns == null) patterns = new Sprite[Palette.Bugs.Length];
            int i = color % patterns.Length;
            if (patterns[i]) return patterns[i];
            const int s = 64;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s - 0.5f;
                    bool on = PatternHit(i, u, v);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            tex.SetPixels32(px);
            tex.Apply();
            patterns[i] = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            return patterns[i];
        }

        private static bool PatternHit(int i, float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            switch (i)
            {
                case 0: return r < 0.09f;                                            // nokta
                case 1: return Mathf.Abs(v) < 0.05f && Mathf.Abs(u) < 0.22f;          // yatay çizgi
                case 2: return Mathf.Abs(u) < 0.05f && Mathf.Abs(v) < 0.22f;          // dikey çizgi
                case 3: return (Mathf.Abs(u) < 0.05f || Mathf.Abs(v) < 0.05f) && r < 0.22f; // artı
                case 4: return Mathf.Abs(r - 0.16f) < 0.04f;                          // halka
                case 5: return Mathf.Abs(Mathf.Abs(u) - Mathf.Abs(v)) < 0.05f && r < 0.22f; // çarpı
                case 6: return Mathf.Abs(u) + Mathf.Abs(v) < 0.17f;                   // elmas
                case 7: return false;                                                 // düz
                case 8: return (Mathf.Abs(u + 0.1f) < 0.04f || Mathf.Abs(u - 0.1f) < 0.04f) && Mathf.Abs(v) < 0.18f; // iki çizgi
                default: return v > -0.12f && v < 0.14f && Mathf.Abs(u) < (0.14f - v) * 0.9f; // üçgen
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
