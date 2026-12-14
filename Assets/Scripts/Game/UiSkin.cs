using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Yaz temalı arayüz görünümü: yuvarlak köşeli, yumuşak gölgeli düğmeler, ikonlar ve
    /// açık/kapalı anahtarları. Tüm dokular kodla çizilir (dosya gerekmez).
    /// Düğme dokuları 9 parçalı (border) olduğu için her boyutta köşeler bozulmaz.
    /// </summary>
    public static class UiSkin
    {
        public static readonly Color TextDark = new Color(0.20f, 0.30f, 0.16f);
        public static readonly Color TextDanger = new Color(0.82f, 0.30f, 0.24f);

        // Köşe yarıçapı küçük tutuldu ki 9 parçalı kenarlar en küçük düğmeye (44 px) de sığsın
        private const int Radius = 16, Shadow = 6;
        public static RectOffset Border => new RectOffset(Radius + 2, Radius + 2, Radius + 2, Radius + 2 + Shadow);

        // ------------------------------------------------------------------ düğme yüzeyleri

        /// <summary>Gölgeli, dikey renk geçişli yuvarlak dikdörtgen. pressed: gölge küçülür, yüzey aşağı iner.</summary>
        public static Texture2D Surface(Color top, Color bottom, Color edge, bool pressed = false, int radius = Radius)
        {
            int w = radius * 2 + 12, h = radius * 2 + 12 + Shadow;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            float lift = pressed ? 2f : 0f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    // Yüzey: altta gölge payı kadar boşluk
                    float d = RoundRect(fx, fy - Shadow + lift, w, h - Shadow, radius);
                    // Gölge: biraz aşağıda, yumuşak
                    float ds = RoundRect(fx, fy - (pressed ? Shadow - 2 : 1), w, h - Shadow, radius);
                    float shadowA = (1f - Smooth01((ds + 2f) / 7f)) * (pressed ? 0.12f : 0.22f);
                    var c = new Color(0.10f, 0.18f, 0.10f, shadowA);

                    float cover = Mathf.Clamp01(0.5f - d);
                    if (cover > 0f)
                    {
                        float t = Mathf.Clamp01((fy - Shadow) / (h - Shadow));
                        var body = Color.Lerp(bottom, top, t);
                        // Üstte ince parlak çizgi, kenarda ince koyu çerçeve
                        if (d > -3.5f && fy > h * 0.55f) body = Color.Lerp(body, Color.white, 0.35f);
                        if (d > -1.6f) body = Color.Lerp(body, edge, 0.8f);
                        body.a = 1f;
                        c = Over(c, new Color(body.r, body.g, body.b, cover));
                    }
                    px[y * w + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Gölgesiz, yarı saydam beyaz "etiket" zemini (Bölüm / Işık yazıları için).</summary>
        public static Texture2D Chip()
        {
            int r = Radius, w = r * 2 + 12, h = r * 2 + 12;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = RoundRect(x + 0.5f, y + 0.5f, w, h, r);
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d) * 0.78f);
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ anahtar (toggle)

        /// <summary>Kaydırmalı açık/kapalı anahtarı: yeşil iz + sağda topuz (açık) ya da gri iz + solda topuz (kapalı).</summary>
        public static Texture2D Switch(bool on)
        {
            const int w = 120, h = 68;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            var track = on ? new Color(0.36f, 0.72f, 0.30f) : new Color(0.78f, 0.80f, 0.78f);
            float kr = 25f, kx = on ? w - 34f : 34f, ky = h * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = RoundRect(fx, fy, w, h, h * 0.5f - 4f, 4f);
                    var c = new Color(track.r, track.g, track.b, Mathf.Clamp01(0.5f - d));
                    // Topuz gölgesi ve topuz
                    float kd = Mathf.Sqrt((fx - kx) * (fx - kx) + (fy - ky + 2f) * (fy - ky + 2f)) - kr;
                    c = Over(c, new Color(0f, 0f, 0f, (1f - Smooth01((kd + 2f) / 6f)) * 0.25f));
                    float k = Mathf.Sqrt((fx - kx) * (fx - kx) + (fy - ky) * (fy - ky)) - kr;
                    c = Over(c, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - k)));
                    px[y * w + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ ikonlar

        public enum Icon { Pause, Undo, Plus, Restart, Play, Exit, Music, Speaker, Flower, Shuffle, Gift, Calendar }

        /// <summary>64x64 ikon, verilen renkte.</summary>
        public static Texture2D MakeIcon(Icon icon, Color color)
        {
            const int s = 64;
            var tex = NewTex(s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // Şekiller -0.3..0.3 aralığında tanımlı; dokuyu dolduracak kadar yakınlaştır
                    const float zoom = 0.66f;
                    float u = ((x + 0.5f) / s - 0.5f) * zoom, v = ((y + 0.5f) / s - 0.5f) * zoom;
                    float d = IconSdf(icon, u, v) * s / zoom;
                    px[y * s + x] = new Color(color.r, color.g, color.b, Mathf.Clamp01(0.5f - d) * color.a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float IconSdf(Icon icon, float u, float v)
        {
            switch (icon)
            {
                case Icon.Pause:
                    return Mathf.Min(Box(u + 0.12f, v, 0.065f, 0.24f, 0.03f), Box(u - 0.12f, v, 0.065f, 0.24f, 0.03f));
                case Icon.Play:
                    return Triangle(u + 0.04f, v, 0.24f);
                case Icon.Plus:
                    return Mathf.Min(Box(u, v, 0.26f, 0.055f, 0.03f), Box(u, v, 0.055f, 0.26f, 0.03f));
                case Icon.Undo:
                {
                    // Sola dönen yay ve ok başı
                    float ring = Arc(u - 0.02f, v + 0.02f, 0.2f, 0.055f, -110f, 150f);
                    return Mathf.Min(ring, ArrowHead(u, v, -0.18f, 0.14f, 240f));
                }
                case Icon.Restart:
                    return Mathf.Min(Arc(u, v, 0.22f, 0.055f, 40f, 330f), ArrowHead(u, v, 0.17f, 0.15f, 95f));
                case Icon.Exit:
                {
                    // Kapı ve dışarı ok
                    float door = Mathf.Max(Box(u + 0.08f, v, 0.17f, 0.26f, 0.03f), -Box(u + 0.08f, v, 0.11f, 0.20f, 0.01f));
                    door = Mathf.Max(door, -Box(u - 0.06f, v, 0.06f, 0.08f, 0f));
                    float shaft = Box(u - 0.08f, v, 0.14f, 0.045f, 0.02f);
                    return Mathf.Min(Mathf.Min(door, shaft), ArrowHead(u, v, 0.22f, 0f, 0f));
                }
                case Icon.Music:
                {
                    float head1 = Ellipse(u + 0.14f, v + 0.17f, 0.09f, 0.07f);
                    float head2 = Ellipse(u - 0.16f, v + 0.11f, 0.09f, 0.07f);
                    float stem1 = Box(u + 0.065f, v - 0.04f, 0.025f, 0.2f, 0f);
                    float stem2 = Box(u - 0.235f, v - 0.08f, 0.025f, 0.2f, 0f);
                    float beam = Box(u + 0.085f, v - 0.21f + u * 0.13f, 0.18f, 0.05f, 0f);
                    return Mathf.Min(Mathf.Min(head1, head2), Mathf.Min(Mathf.Min(stem1, stem2), beam));
                }
                case Icon.Flower:
                {
                    // Beş taç yapraklı çiçek, sap ve yaprak
                    float d = 1f;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (90f + i * 72f) * Mathf.Deg2Rad;
                        d = Mathf.Min(d, Ellipse(u - Mathf.Cos(a) * 0.1f, v - 0.07f - Mathf.Sin(a) * 0.1f, 0.075f, 0.075f));
                    }
                    d = Mathf.Max(d, -Ellipse(u, v - 0.07f, 0.045f, 0.045f));
                    d = Mathf.Min(d, Ellipse(u, v - 0.07f, 0.025f, 0.025f));
                    d = Mathf.Min(d, Box(u, v + 0.15f, 0.025f, 0.12f, 0.01f));
                    d = Mathf.Min(d, Ellipse(u - 0.08f, v + 0.16f, 0.07f, 0.035f));
                    return d;
                }
                case Icon.Shuffle:
                {
                    // Çapraz iki ok: karıştır
                    float l1 = Segment(u, v, -0.25f, -0.17f, 0.16f, 0.17f, 0.045f);
                    float l2 = Segment(u, v, -0.25f, 0.17f, 0.16f, -0.17f, 0.045f);
                    float h1 = ArrowHead(u, v, 0.2f, 0.17f, 0f);
                    float h2 = ArrowHead(u, v, 0.2f, -0.17f, 0f);
                    return Mathf.Min(Mathf.Min(l1, l2), Mathf.Min(h1, h2));
                }
                case Icon.Gift:
                {
                    float box = Box(u, v + 0.08f, 0.21f, 0.15f, 0.02f);
                    float lid = Box(u, v - 0.1f, 0.25f, 0.05f, 0.02f);
                    float d = Mathf.Min(box, lid);
                    d = Mathf.Max(d, -Box(u, v, 0.035f, 0.3f, 0f));          // kurdele boşluğu
                    d = Mathf.Max(d, -Box(u, v - 0.035f, 0.3f, 0.012f, 0f));
                    float bow = Mathf.Min(Ellipse(u - 0.08f, v - 0.2f, 0.08f, 0.05f), Ellipse(u + 0.08f, v - 0.2f, 0.08f, 0.05f));
                    bow = Mathf.Max(bow, -Mathf.Min(Ellipse(u - 0.08f, v - 0.2f, 0.035f, 0.018f), Ellipse(u + 0.08f, v - 0.2f, 0.035f, 0.018f)));
                    return Mathf.Min(d, bow);
                }
                case Icon.Calendar:
                {
                    float frame = Mathf.Max(Box(u, v + 0.03f, 0.25f, 0.23f, 0.04f), -Box(u, v + 0.07f, 0.19f, 0.14f, 0.01f));
                    float ring1 = Box(u - 0.11f, v - 0.22f, 0.03f, 0.06f, 0.02f), ring2 = Box(u + 0.11f, v - 0.22f, 0.03f, 0.06f, 0.02f);
                    float star = Box(u, v + 0.07f, 0.06f, 0.06f, 0.02f);
                    return Mathf.Min(Mathf.Min(frame, star), Mathf.Min(ring1, ring2));
                }
                default: // Speaker
                {
                    float body = Box(u + 0.17f, v, 0.07f, 0.09f, 0.01f);
                    float cone = Mathf.Max(Mathf.Abs(v) - (0.07f + (u + 0.10f) * 1.1f), Mathf.Abs(u + 0.02f) - 0.09f);
                    float wave = Arc(u + 0.02f, v, 0.17f, 0.03f, -45f, 45f);
                    float wave2 = Arc(u + 0.02f, v, 0.28f, 0.03f, -45f, 45f);
                    return Mathf.Min(Mathf.Min(body, cone), Mathf.Min(wave, wave2));
                }
            }
        }

        // ------------------------------------------------------------------ yardımcılar

        private static float RoundRect(float x, float y, float w, float h, float r, float inset = 0f)
        {
            float hw = w * 0.5f - inset, hh = h * 0.5f - inset;
            float qx = Mathf.Abs(x - w * 0.5f) - (hw - r), qy = Mathf.Abs(y - h * 0.5f) - (hh - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        private static float Box(float u, float v, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(u) - (hw - r), qy = Mathf.Abs(v) - (hh - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        private static float Segment(float u, float v, float ax, float ay, float bx, float by, float r)
        {
            float px = u - ax, py = v - ay, dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            float qx = px - dx * t, qy = py - dy * t;
            return Mathf.Sqrt(qx * qx + qy * qy) - r;
        }

        private static float Ellipse(float u, float v, float rx, float ry) =>
            (Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry)) - 1f) * Mathf.Min(rx, ry);

        /// <summary>Sağa bakan eşkenar üçgen (yarıçap r).</summary>
        private static float Triangle(float u, float v, float r)
        {
            // Üç kenar düzleminin en büyüğü
            float a = -u - r * 0.5f;
            float b = u * 0.5f + Mathf.Abs(v) * 0.866f - r * 0.5f;
            return Mathf.Max(a, b);
        }

        /// <summary>Halka parçası: merkez yarıçapı r, kalınlık t, açı aralığı (derece, 0 = sağ, saat yönü tersine).</summary>
        private static float Arc(float u, float v, float r, float t, float fromDeg, float toDeg)
        {
            float ang = Mathf.Atan2(v, u) * Mathf.Rad2Deg;
            float mid = (fromDeg + toDeg) * 0.5f, half = (toDeg - fromDeg) * 0.5f;
            float da = Mathf.Abs(Mathf.DeltaAngle(ang, mid));
            float ring = Mathf.Abs(Mathf.Sqrt(u * u + v * v) - r) - t;
            if (da <= half) return ring;
            // Uçlar yuvarlak
            float best = 1f;
            foreach (var deg in new[] { fromDeg, toDeg })
            {
                float ex = Mathf.Cos(deg * Mathf.Deg2Rad) * r, ey = Mathf.Sin(deg * Mathf.Deg2Rad) * r;
                best = Mathf.Min(best, Mathf.Sqrt((u - ex) * (u - ex) + (v - ey) * (v - ey)) - t);
            }
            return best;
        }

        /// <summary>(cx, cy) noktasında, dirDeg yönüne bakan ok başı.</summary>
        private static float ArrowHead(float u, float v, float cx, float cy, float dirDeg)
        {
            float c = Mathf.Cos(dirDeg * Mathf.Deg2Rad), s = Mathf.Sin(dirDeg * Mathf.Deg2Rad);
            float x = (u - cx) * c + (v - cy) * s, y = -(u - cx) * s + (v - cy) * c;
            return Triangle(x, y, 0.13f);
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0f) return new Color(0, 0, 0, 0);
            var rgb = (new Color(src.r, src.g, src.b) * src.a + new Color(dst.r, dst.g, dst.b) * dst.a * (1f - src.a)) / a;
            return new Color(rgb.r, rgb.g, rgb.b, a);
        }

        private static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
    }
}
