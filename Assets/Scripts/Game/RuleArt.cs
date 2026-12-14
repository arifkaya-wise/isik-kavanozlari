using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>Özel kuralların çizimleri: buz küpü ve asma kilit. Kodla üretilir.</summary>
    public static class RuleArt
    {
        private static Sprite ice, padlock;

        public static Sprite Ice => ice ? ice : ice = MakeIce();
        public static Sprite Padlock => padlock ? padlock : padlock = MakePadlock();

        private static Sprite Make(Color[] px, int w, int h, Vector2 pivot, float ppu)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu);
        }

        private static float Box(float u, float v, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(u) - (hw - r), qy = Mathf.Abs(v) - (hh - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        private static float Hash(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        /// <summary>Meyveyi saran yarı saydam buz küpü: buğulu yüzey, parlak kenar, çatlak çizgileri.</summary>
        private static Sprite MakeIce()
        {
            const int s = 128;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s - 0.5f;
                    // Hafif eğik, köşeleri yuvarlak küp
                    float ru = u * 0.98f + v * 0.08f, rv = v * 0.98f - u * 0.08f;
                    float d = Box(ru, rv, 0.44f, 0.44f, 0.1f);
                    float a = Mathf.Clamp01(0.5f - d * s);
                    if (a <= 0f) { px[y * s + x] = new Color(0.85f, 0.95f, 1f, 0f); continue; }
                    float frost = Noise(u * 14f + 3f, v * 14f) * 0.6f + Noise(u * 40f, v * 40f) * 0.4f;
                    float edge = Mathf.Clamp01(1f + d * 18f);           // kenara yakın daha beyaz
                    float hl = Mathf.Clamp01(1f - Mathf.Abs((u + v) - 0.42f) / 0.05f) * Mathf.Clamp01((v - 0.05f) * 6f); // köşe parlaması
                    float crack = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(u * 9f + 1.3f) * 0.18f + 0.1f - v) / 0.012f) * (u > -0.25f && u < 0.3f ? 1f : 0f);
                    crack = Mathf.Max(crack, Mathf.Clamp01(1f - Mathf.Abs(u * 0.6f - 0.05f - (v + 0.2f) * -0.4f) / 0.01f) * (v < -0.05f && v > -0.38f ? 1f : 0f));
                    var c = Color.Lerp(new Color(0.55f, 0.80f, 0.97f), new Color(0.90f, 0.97f, 1f), frost * 0.5f + edge * 0.5f);
                    c = Color.Lerp(c, Color.white, Mathf.Max(hl, crack * 0.8f));
                    float alpha = 0.55f + 0.3f * edge + 0.15f * frost + 0.4f * Mathf.Max(hl, crack);
                    px[y * s + x] = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha) * a);
                }
            return Make(px, s, s, new Vector2(0.5f, 0.5f), s);
        }

        /// <summary>Altın renkli asma kilit: metal halka, gövde ve anahtar deliği.</summary>
        private static Sprite MakePadlock()
        {
            const int w = 96, h = 128;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / w - 0.5f * h / w; // birim: genişlik
                    // Halka (U şekli)
                    float cx = u, cy = v - 0.12f;
                    float ring = Mathf.Abs(Mathf.Sqrt(cx * cx + cy * cy) - 0.22f) - 0.055f;
                    ring = cy < 0f ? Mathf.Min(Mathf.Abs(Mathf.Abs(cx) - 0.22f) - 0.055f, 1f) : ring;
                    ring = Mathf.Max(ring, -0.2f - cy); // gövdeye kadar
                    float body = Box(u, v + 0.18f, 0.36f, 0.27f, 0.07f);
                    float key = Mathf.Min(Mathf.Sqrt(u * u + (v + 0.14f) * (v + 0.14f)) - 0.06f, Box(u, v + 0.25f, 0.025f, 0.08f, 0.01f));
                    Color c = new Color(0, 0, 0, 0);
                    float ar = Mathf.Clamp01(0.5f - ring * w);
                    if (ar > 0f)
                    {
                        float shine = Mathf.Clamp01(0.5f + cx * 2f);
                        var metal = Color.Lerp(new Color(0.50f, 0.52f, 0.56f), new Color(0.90f, 0.92f, 0.95f), shine);
                        c = new Color(metal.r, metal.g, metal.b, ar);
                    }
                    float ab = Mathf.Clamp01(0.5f - body * w);
                    if (ab > 0f)
                    {
                        float lit = Mathf.Clamp01(0.5f + (v + 0.18f) * 1.6f - u * 0.6f);
                        var gold = Color.Lerp(new Color(0.78f, 0.52f, 0.10f), new Color(1.00f, 0.86f, 0.38f), lit);
                        float rim = Mathf.Clamp01(1f + body * 30f);
                        gold = Color.Lerp(gold * 0.8f, gold, rim);
                        float ak = Mathf.Clamp01(0.5f - key * w);
                        gold = Color.Lerp(gold, new Color(0.25f, 0.15f, 0.05f), ak);
                        c = Color.Lerp(c, new Color(gold.r, gold.g, gold.b, 1f), ab);
                        c.a = Mathf.Max(c.a, ab);
                    }
                    px[y * w + x] = c;
                }
            return Make(px, w, h, new Vector2(0.5f, 0.5f), w);
        }
    }
}
