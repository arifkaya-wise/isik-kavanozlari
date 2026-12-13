using System.Collections.Generic;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Yaz günü arka planı: güneşli mavi gökyüzü, süzülen bulutlar, uzak tepeler,
    /// ağaçlar ve çiçekli çimen. Tamamı kodla çizilir ve her zaman kameranın
    /// görüş alanını kaplar (bölümler arasında kamera boyutu değişse de).
    /// </summary>
    public sealed class SummerBackdrop : MonoBehaviour
    {
        /// <summary>Ufuk çizgisinin ekranın altından oranı. Kavanozlar çimenin üstünde durur.</summary>
        public const float Horizon = 0.40f;

        private Camera cam;
        private SpriteRenderer scene;
        private float builtAspect;
        private readonly List<SpriteRenderer> clouds = new List<SpriteRenderer>();
        private readonly List<Vector3> cloudData = new List<Vector3>(); // x: ekran oranı, y: yükseklik oranı, z: hız

        public static SummerBackdrop Create(Transform parent, Camera cam)
        {
            var go = new GameObject("YazGunu");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<SummerBackdrop>();
            b.cam = cam;
            b.Build();
            return b;
        }

        private void Build()
        {
            var sceneGo = new GameObject("Manzara");
            sceneGo.transform.SetParent(transform, false);
            scene = sceneGo.AddComponent<SpriteRenderer>();
            scene.sortingOrder = -100;
            Rebuild();

            var cloudSprite = CloudSprite();
            var rnd = new System.Random(3);
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject("Bulut");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = cloudSprite;
                sr.sortingOrder = -95;
                sr.color = new Color(1f, 1f, 1f, 0.92f);
                clouds.Add(sr);
                cloudData.Add(new Vector3((float)rnd.NextDouble(), 0.70f + (float)rnd.NextDouble() * 0.24f,
                                          0.004f + (float)rnd.NextDouble() * 0.006f));
            }
        }

        private void Rebuild()
        {
            builtAspect = cam.aspect;
            if (scene.sprite) Destroy(scene.sprite.texture);
            scene.sprite = SceneSprite(builtAspect);
        }

        private void LateUpdate()
        {
            if (cam == null) return;
            if (Mathf.Abs(cam.aspect - builtAspect) > 0.02f) Rebuild();

            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            var center = cam.transform.position;
            transform.position = new Vector3(center.x, center.y, 5f);

            var size = scene.sprite.bounds.size;
            scene.transform.localScale = new Vector3(w / size.x, h / size.y, 1f);

            float cloudScale = h * 0.11f;
            for (int i = 0; i < clouds.Count; i++)
            {
                var d = cloudData[i];
                d.x += d.z * Time.deltaTime;
                if (d.x > 1.25f) d.x = -0.25f;
                cloudData[i] = d;
                clouds[i].transform.localPosition = new Vector3((d.x - 0.5f) * w, (d.y - 0.5f) * h, -0.1f);
                clouds[i].transform.localScale = Vector3.one * cloudScale * (0.7f + 0.15f * (i % 3));
            }
        }

        // ------------------------------------------------------------------ çizim

        private static Sprite SceneSprite(float aspect)
        {
            int th = 720, tw = Mathf.Max(64, Mathf.RoundToInt(th * aspect));
            var px = new Color[tw * th];
            float pix = 1f / th;

            var skyTop = new Color(0.36f, 0.66f, 0.95f);
            var skyLow = new Color(0.80f, 0.92f, 1.00f);
            var farHill = new Color(0.56f, 0.78f, 0.52f);
            var nearHill = new Color(0.44f, 0.72f, 0.32f);
            var grassTop = new Color(0.45f, 0.75f, 0.30f);
            var grassLow = new Color(0.30f, 0.58f, 0.20f);
            var sunCol = new Color(1f, 0.93f, 0.55f);

            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    // u: genişlik birimi (yükseklik = 1), v: 0 alt, 1 üst
                    float u = (x + 0.5f) * pix, v = (y + 0.5f) * pix;
                    float s = Mathf.Clamp01((v - Horizon) / (1f - Horizon));
                    var c = Color.Lerp(skyLow, skyTop, Mathf.Pow(s, 0.8f));

                    // Güneş ve ışıltısı (sağ üst)
                    float sx = u - aspect * 0.80f, sy = v - 0.89f;
                    float sd = Mathf.Sqrt(sx * sx + sy * sy);
                    c = Over(c, new Color(1f, 0.97f, 0.80f, Mathf.Exp(-sd * 9f) * 0.55f));
                    c = Over(c, new Color(sunCol.r, sunCol.g, sunCol.b, Mathf.Clamp01(0.5f - (sd - 0.055f) / pix)));

                    // Uzak tepeler (puslu)
                    float h1 = Horizon + 0.07f + 0.035f * Mathf.Sin(u * 5.5f + 1f) + 0.02f * Mathf.Sin(u * 13f + 0.3f);
                    float cov1 = Mathf.Clamp01(0.5f - (v - h1) / pix);
                    c = Over(c, new Color(farHill.r, farHill.g, farHill.b, cov1));

                    // Yakın tepeler
                    float h2 = Horizon + 0.02f + 0.03f * Mathf.Sin(u * 3.6f + 2.4f) + 0.012f * Mathf.Sin(u * 9f);
                    float cov2 = Mathf.Clamp01(0.5f - (v - h2) / pix);
                    float hs = Mathf.Clamp01((h2 - v) / 0.08f);
                    var hill = Color.Lerp(nearHill, grassTop, hs);
                    c = Over(c, new Color(hill.r, hill.g, hill.b, cov2));

                    // Ön çimen: aşağı doğru koyulaşır, ince ot dokusu
                    if (v < h2)
                    {
                        float g = Mathf.Clamp01(v / h2);
                        var grass = Color.Lerp(grassLow, grassTop, g);
                        float blade = Mathf.Sin(u * 260f + Mathf.Sin(v * 90f) * 2f) * Mathf.Sin(v * 140f + u * 30f);
                        grass *= 1f + 0.05f * blade * (1f - g * 0.5f);
                        grass.a = 1f;
                        c = Over(c, new Color(grass.r, grass.g, grass.b, cov2));
                    }
                    px[y * tw + x] = c;
                }

            // Uzak ağaçlar
            var rnd = new System.Random(11);
            for (int i = 0; i < 3; i++)
            {
                float tx = aspect * (0.12f + 0.32f * i + 0.1f * (float)rnd.NextDouble());
                float baseY = Horizon + 0.07f + 0.035f * Mathf.Sin(tx * 5.5f + 1f) + 0.02f * Mathf.Sin(tx * 13f + 0.3f) - 0.005f;
                float r = 0.013f + 0.007f * (float)rnd.NextDouble();
                Stamp(px, tw, th, tx, baseY + r * 0.6f, 0.006f, r * 0.7f, new Color(0.45f, 0.33f, 0.20f), true);
                Stamp(px, tw, th, tx, baseY + r * 1.5f, r, r, new Color(0.30f, 0.56f, 0.28f), false);
                Stamp(px, tw, th, tx - r * 0.3f, baseY + r * 1.75f, r * 0.45f, r * 0.45f, new Color(0.40f, 0.66f, 0.35f), false);
            }

            // Çimendeki çiçekler (alta doğru daha büyük)
            var petals = new[]
            {
                new Color(1f, 1f, 1f), new Color(1f, 0.85f, 0.25f), new Color(1f, 0.55f, 0.70f),
                new Color(0.75f, 0.60f, 1f), new Color(1f, 0.45f, 0.35f),
            };
            // Yalnızca en altta, kavanozların arkasını kalabalıklaştırmadan
            for (int i = 0; i < 40; i++)
            {
                float fv = (float)rnd.NextDouble() * 0.13f;
                float fu = (float)rnd.NextDouble() * aspect;
                float size = Mathf.Lerp(0.009f, 0.005f, fv / 0.13f);
                var col = petals[rnd.Next(petals.Length)];
                for (int p = 0; p < 5; p++)
                {
                    float a = p * 1.2566f + i;
                    Stamp(px, tw, th, fu + Mathf.Cos(a) * size, fv + Mathf.Sin(a) * size, size * 0.75f, size * 0.75f, col, false);
                }
                Stamp(px, tw, th, fu, fv, size * 0.6f, size * 0.6f, new Color(1f, 0.80f, 0.15f), false);
            }

            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), th);
        }

        /// <summary>Kenarı yumuşatılmış elips (ya da box=true ise dikdörtgen) damgası.</summary>
        private static void Stamp(Color[] px, int tw, int th, float cx, float cy, float rx, float ry, Color col, bool box)
        {
            float pix = 1f / th;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - rx) / pix) - 1), x1 = Mathf.Min(tw - 1, Mathf.CeilToInt((cx + rx) / pix) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt((cy - ry) / pix) - 1), y1 = Mathf.Min(th - 1, Mathf.CeilToInt((cy + ry) / pix) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = (x + 0.5f) * pix - cx, v = (y + 0.5f) * pix - cy;
                    float d = box
                        ? Mathf.Max(Mathf.Abs(u) - rx, Mathf.Abs(v) - ry)
                        : (Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry)) - 1f) * Mathf.Min(rx, ry);
                    float cov = Mathf.Clamp01(0.5f - d / pix);
                    if (cov > 0f) px[y * tw + x] = Over(px[y * tw + x], new Color(col.r, col.g, col.b, cov));
                }
        }

        private static Sprite CloudSprite()
        {
            const int w = 256, h = 128;
            var px = new Color[w * h];
            var puffs = new[]
            {
                new Vector3(0.28f, 0.38f, 0.20f), new Vector3(0.45f, 0.55f, 0.26f), new Vector3(0.64f, 0.48f, 0.22f),
                new Vector3(0.80f, 0.36f, 0.16f), new Vector3(0.18f, 0.30f, 0.13f),
            };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float d = 1f;
                    foreach (var p in puffs)
                    {
                        float dx = u - p.x, dy = (y + 0.5f) / h * 0.5f - p.y * 0.5f;
                        d = Mathf.Min(d, Mathf.Sqrt(dx * dx + dy * dy) - p.z * 0.5f);
                    }
                    // Düz taban
                    d = Mathf.Max(d, 0.12f - (y + 0.5f) / h * 0.5f);
                    float a = Mathf.Clamp01(0.5f - d * w * 0.5f);
                    float shade = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(((y + 0.5f) / h - 0.25f) / 0.4f));
                    px[y * w + x] = new Color(shade * 0.97f, shade * 0.98f, shade, a);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w * 0.5f);
        }

        private static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0f) return new Color(0, 0, 0, 0);
            var rgb = (new Color(src.r, src.g, src.b) * src.a + new Color(dst.r, dst.g, dst.b) * dst.a * (1f - src.a)) / a;
            return new Color(rgb.r, rgb.g, rgb.b, a);
        }
    }
}
