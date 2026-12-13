using System.Collections.Generic;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Gerçekçi yaz günü arka planı: derin maviden ufukta beyazımsıya geçen gökyüzü,
    /// yumuşak güneş ışıltısı, gürültü dokulu kabarık bulutlar, puslu uzak dağlar,
    /// ağaç sıralı orta tepeler ve önde dokulu, otlu çimen. Uzaklaştıkça renkler
    /// gökyüzüne karışır (atmosfer perspektifi). Tamamı kodla üretilir (lisans sorunu yok)
    /// ve her zaman kameranın görüş alanını kaplar.
    /// </summary>
    public sealed class SummerBackdrop : MonoBehaviour
    {
        /// <summary>Ufuk çizgisinin ekranın altından oranı.</summary>
        public const float Horizon = 0.40f;

        private Camera cam;
        private SpriteRenderer scene;
        private float builtAspect;
        private readonly List<SpriteRenderer> clouds = new List<SpriteRenderer>();
        private readonly List<Vector4> cloudData = new List<Vector4>(); // x: ekran oranı, y: yükseklik, z: hız, w: boyut

        public static SummerBackdrop Create(Transform parent, Camera cam)
        {
            var go = new GameObject("YazGunu");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<SummerBackdrop>();
            b.cam = cam;
            b.Build();
            return b;
        }

        // Çizim ağır olduğu için arka planda (ayrı iş parçacıklarında) hesaplanır; oyun beklemeden açılır,
        // hazır olana kadar kameranın gök mavisi arka plan rengi görünür.
        private System.Threading.Tasks.Task<Painted> sceneTask;
        private System.Threading.Tasks.Task<Painted[]> cloudTask;

        private struct Painted
        {
            public Color[] Pixels;
            public int W, H;
        }

        private void Build()
        {
            var sceneGo = new GameObject("Manzara");
            sceneGo.transform.SetParent(transform, false);
            scene = sceneGo.AddComponent<SpriteRenderer>();
            scene.sortingOrder = -100;
            Rebuild();

            cloudTask = System.Threading.Tasks.Task.Run(() => new[] { CloudPixels(1), CloudPixels(2), CloudPixels(3) });
            var rnd = new System.Random(3);
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject("Bulut");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = -95;
                clouds.Add(sr);
                // Yüksekteki bulutlar daha büyük ve hızlı (yakın), ufka yakınlar küçük ve yavaş (uzak)
                float y = 0.62f + (float)rnd.NextDouble() * 0.30f;
                float depth = Mathf.InverseLerp(0.62f, 0.92f, y);
                cloudData.Add(new Vector4((float)rnd.NextDouble(), y, 0.002f + 0.006f * depth, 0.55f + 0.6f * depth));
                sr.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * depth);
            }
        }

        private void Rebuild()
        {
            builtAspect = cam.aspect;
            float aspect = builtAspect;
            sceneTask = System.Threading.Tasks.Task.Run(() => ScenePixels(aspect));
        }

        private static Sprite ToSprite(Painted p, float ppu)
        {
            var tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels(p.Pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, p.W, p.H), new Vector2(0.5f, 0.5f), ppu);
        }

        private void LateUpdate()
        {
            if (cam == null) return;
            if (Mathf.Abs(cam.aspect - builtAspect) > 0.02f) Rebuild();

            // Arka planda hazırlanan resimler bitince dokuya dönüştür
            if (sceneTask != null && sceneTask.IsCompleted)
            {
                if (sceneTask.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    if (scene.sprite) Destroy(scene.sprite.texture);
                    var p = sceneTask.Result;
                    scene.sprite = ToSprite(p, p.H);
                }
                else Debug.LogException(sceneTask.Exception);
                sceneTask = null;
            }
            if (cloudTask != null && cloudTask.IsCompleted)
            {
                if (cloudTask.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    var shapes = new Sprite[cloudTask.Result.Length];
                    for (int i = 0; i < shapes.Length; i++) shapes[i] = ToSprite(cloudTask.Result[i], cloudTask.Result[i].W * 0.5f);
                    for (int i = 0; i < clouds.Count; i++) clouds[i].sprite = shapes[i % shapes.Length];
                }
                else Debug.LogException(cloudTask.Exception);
                cloudTask = null;
            }

            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            var center = cam.transform.position;
            transform.position = new Vector3(center.x, center.y, 5f);

            if (scene.sprite)
            {
                var size = scene.sprite.bounds.size;
                scene.transform.localScale = new Vector3(w / size.x, h / size.y, 1f);
            }

            float cloudScale = h * 0.13f;
            for (int i = 0; i < clouds.Count; i++)
            {
                var d = cloudData[i];
                d.x += d.z * Time.deltaTime;
                if (d.x > 1.3f) d.x = -0.3f;
                cloudData[i] = d;
                clouds[i].transform.localPosition = new Vector3((d.x - 0.5f) * w, (d.y - 0.5f) * h, -0.1f);
                clouds[i].transform.localScale = Vector3.one * cloudScale * d.w;
            }
        }

        // ------------------------------------------------------------------ gürültü

        /// <summary>Hızlı değer gürültüsü (tabloya dayalı) ve fraktal toplamı.</summary>
        private sealed class Noise
        {
            private readonly float[] table = new float[256 * 256];

            public Noise(int seed)
            {
                var r = new System.Random(seed);
                for (int i = 0; i < table.Length; i++) table[i] = (float)r.NextDouble();
            }

            public float Value(float x, float y)
            {
                int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
                float fx = x - xi, fy = y - yi;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                float a = T(xi, yi), b = T(xi + 1, yi), c = T(xi, yi + 1), d = T(xi + 1, yi + 1);
                return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
            }

            private float T(int x, int y) => table[((y & 255) << 8) | (x & 255)];

            public float Fbm(float x, float y, int octaves = 5)
            {
                float sum = 0f, amp = 0.5f, norm = 0f;
                for (int i = 0; i < octaves; i++)
                {
                    sum += Value(x, y) * amp;
                    norm += amp;
                    x = x * 2.03f + 17.1f;
                    y = y * 2.03f + 31.7f;
                    amp *= 0.5f;
                }
                return sum / norm;
            }
        }

        // ------------------------------------------------------------------ manzara

        private static readonly Color Zenith = new Color(0.20f, 0.46f, 0.84f);
        private static readonly Color SkyMid = new Color(0.45f, 0.70f, 0.95f);
        private static readonly Color HorizonSky = new Color(0.86f, 0.92f, 0.96f);
        private static readonly Color SunWarm = new Color(1.00f, 0.95f, 0.80f);

        private static Painted ScenePixels(float aspect)
        {
            int th = 800, tw = Mathf.Max(64, Mathf.RoundToInt(th * aspect));
            var px = new Color[tw * th];
            float pix = 1f / th;
            var n = new Noise(7);
            float sunX = aspect * 0.80f, sunY = 0.89f;

            // Her satır bağımsız: tüm işlemci çekirdeklerinde paralel hesaplanır
            System.Threading.Tasks.Parallel.For(0, th, y =>
            {
                float v = (y + 0.5f) * pix;
                for (int x = 0; x < tw; x++)
                {
                    float u = (x + 0.5f) * pix;

                    // --- Gökyüzü: ufukta açık, yukarıda derin mavi; güneşe doğru ılık ışıltı
                    float s = Mathf.Clamp01((v - Horizon + 0.02f) / (1f - Horizon));
                    var sky = s < 0.35f
                        ? Color.Lerp(HorizonSky, SkyMid, Mathf.SmoothStep(0f, 1f, s / 0.35f))
                        : Color.Lerp(SkyMid, Zenith, Mathf.Pow((s - 0.35f) / 0.65f, 0.9f));
                    float sx = u - sunX, sy = v - sunY;
                    float sd = Mathf.Sqrt(sx * sx + sy * sy);
                    float glow = Mathf.Exp(-sd * 3.2f) * 0.45f + Mathf.Exp(-sd * 14f) * 0.55f;
                    sky = Color.Lerp(sky, SunWarm, Mathf.Clamp01(glow));
                    // Çok ince, yüksek ince bulut (sirrus) dokusu
                    float cirrus = n.Fbm(u * 3f, v * 14f, 4);
                    sky = Color.Lerp(sky, Color.white, Mathf.Clamp01((cirrus - 0.58f) * 1.6f) * 0.25f * s);
                    // Güneş diski (yumuşak kenarlı)
                    float disk = Mathf.Clamp01(1f - (sd - 0.045f) / 0.006f);
                    var c = Color.Lerp(sky, new Color(1f, 0.99f, 0.93f), disk);

                    // Ufka yakın pus rengi: uzaktaki her şey buna karışır
                    var haze = Color.Lerp(HorizonSky, SkyMid, 0.15f);

                    // --- Uzak dağlar: mavimsi, çok puslu
                    float m = Horizon + 0.085f + 0.07f * n.Fbm(u * 2.2f + 3f, 0.5f, 5) - 0.02f;
                    if (v < m)
                    {
                        float shade = n.Fbm(u * 12f, v * 30f, 3);
                        var mount = new Color(0.46f, 0.58f, 0.70f) * (0.9f + 0.2f * shade);
                        // Güneş tarafı yamaçlar daha açık
                        float slope = n.Fbm(u * 2.2f + 3.02f, 0.5f, 5) - n.Fbm(u * 2.2f + 2.98f, 0.5f, 5);
                        mount = Color.Lerp(mount, new Color(0.70f, 0.78f, 0.86f), Mathf.Clamp01(slope * 20f) * 0.35f);
                        c = Lerp(Color.Lerp(mount, haze, 0.55f), c, EdgeAA(v, m, pix));
                    }

                    // --- Orta tepeler ve üzerlerinde ağaç sıraları
                    float hill = Horizon + 0.04f + 0.035f * n.Fbm(u * 3.5f + 11f, 1.5f, 4);
                    float treeMask = Mathf.Clamp01((n.Fbm(u * 4f + 40f, 2f, 3) - 0.45f) * 6f);
                    float trees = hill + treeMask * (0.012f + 0.014f * n.Fbm(u * 90f, 3f, 3));
                    if (v < trees)
                    {
                        Color col;
                        if (v > hill - 0.002f)
                        {
                            // Ağaç tepeleri: koyu yeşil, güneş tarafı açık, yapraklı doku
                            float leaf = n.Fbm(u * 140f, v * 140f, 3);
                            col = Color.Lerp(new Color(0.14f, 0.28f, 0.15f), new Color(0.32f, 0.48f, 0.24f), leaf);
                        }
                        else
                        {
                            float field = n.Fbm(u * 18f, v * 60f, 4);
                            col = Color.Lerp(new Color(0.40f, 0.56f, 0.30f), new Color(0.56f, 0.66f, 0.36f), field);
                            // Uzak tarla şeritleri
                            float strip = Mathf.Sin((u * 9f + v * 40f) + n.Fbm(u * 3f, v * 3f) * 6f);
                            col *= 1f + 0.05f * strip;
                        }
                        col.a = 1f;
                        c = Lerp(Color.Lerp(col, haze, 0.32f), c, EdgeAA(v, trees, pix));
                    }

                    // --- Ön çayır: dokulu çimen, aşağı doğru koyu ve canlı
                    float field2 = Horizon + 0.012f + 0.012f * n.Fbm(u * 2.5f + 70f, 4f, 3);
                    if (v < field2)
                    {
                        float depth = Mathf.Clamp01(v / field2); // 0 = en yakın (alt), 1 = ufuk
                        var near = new Color(0.22f, 0.46f, 0.14f);
                        var far = new Color(0.52f, 0.68f, 0.32f);
                        var g = Color.Lerp(near, far, Mathf.Pow(depth, 0.8f));
                        // Perspektifle küçülen çimen dokusu
                        float scale = Mathf.Lerp(60f, 260f, depth);
                        float tex = n.Fbm(u * scale, v * scale * 3f, 4);
                        float patch = n.Fbm(u * 6f + 5f, v * 10f, 3);
                        g *= 0.82f + 0.32f * tex;
                        g = Color.Lerp(g, new Color(0.62f, 0.72f, 0.30f), Mathf.Clamp01((patch - 0.55f) * 2.5f) * 0.35f);
                        // Güneşten gelen ılık ışık (sağ üst)
                        g = Color.Lerp(g, new Color(0.80f, 0.85f, 0.45f), Mathf.Clamp01(u / aspect - 0.4f) * 0.12f * depth);
                        g.a = 1f;
                        c = Lerp(Color.Lerp(g, haze, depth * depth * 0.18f), c, EdgeAA(v, field2, pix));
                    }
                    px[y * tw + x] = c;
                }
            });

            var rnd = new System.Random(11);

            // Orta mesafede birkaç tek ağaç (gölgeli, yapraklı taç)
            for (int i = 0; i < 3; i++)
            {
                float tx = aspect * (0.08f + 0.36f * i + 0.12f * (float)rnd.NextDouble());
                float baseY = Horizon + 0.006f + 0.01f * (float)rnd.NextDouble();
                float r = 0.028f + 0.01f * (float)rnd.NextDouble();
                Tree(px, tw, th, n, tx, baseY, r, sunX, sunY);
            }

            // Ön planda otlar (perspektif: aşağıda uzun ve seyrek, yukarıda kısa ve sık)
            for (int i = 0; i < 2600; i++)
            {
                float by = Mathf.Pow((float)rnd.NextDouble(), 1.6f) * (Horizon - 0.02f);
                float bx = (float)rnd.NextDouble() * aspect;
                float near = 1f - by / Horizon;
                float len = Mathf.Lerp(0.006f, 0.045f, near * near);
                float lean = ((float)rnd.NextDouble() - 0.4f) * len * 0.6f;
                float shade = (float)rnd.NextDouble();
                var col = Color.Lerp(new Color(0.16f, 0.36f, 0.10f), new Color(0.55f, 0.72f, 0.28f), shade);
                Blade(px, tw, th, bx, by, lean, len, Mathf.Lerp(1.0f, 2.6f, near), col, 0.75f);
            }

            // Çimen arasında seyrek, perspektifli kır çiçekleri
            var petals = new[]
            {
                new Color(1f, 1f, 0.97f), new Color(1f, 0.86f, 0.30f), new Color(0.95f, 0.55f, 0.70f), new Color(0.72f, 0.62f, 0.95f),
            };
            for (int i = 0; i < 90; i++)
            {
                float fy = Mathf.Pow((float)rnd.NextDouble(), 1.4f) * (Horizon - 0.05f);
                float fx = (float)rnd.NextDouble() * aspect;
                float near = 1f - fy / Horizon;
                float size = Mathf.Lerp(0.0015f, 0.008f, near * near);
                var col = petals[rnd.Next(petals.Length)];
                for (int p = 0; p < 5; p++)
                {
                    float a = p * 1.2566f + i;
                    Stamp(px, tw, th, fx + Mathf.Cos(a) * size, fy + Mathf.Sin(a) * size * 0.7f, size * 0.7f, size * 0.55f, col, 0.95f);
                }
                Stamp(px, tw, th, fx, fy, size * 0.45f, size * 0.4f, new Color(0.95f, 0.75f, 0.15f), 1f);
            }

            // Hafif kenar kararması ve güneşten gelen genel sıcaklık
            System.Threading.Tasks.Parallel.For(0, th, y =>
            {
                for (int x = 0; x < tw; x++)
                {
                    float u = (x + 0.5f) / tw - 0.5f, v = (y + 0.5f) / th - 0.5f;
                    float vig = 1f - 0.18f * Mathf.Clamp01((u * u + v * v) * 1.6f);
                    var c = px[y * tw + x];
                    px[y * tw + x] = new Color(c.r * vig, c.g * vig, c.b * vig, 1f);
                }
            });

            return new Painted { Pixels = px, W = tw, H = th };
        }

        /// <summary>Gölgeli, yapraklı taçlı ağaç: gövde, birkaç yaprak kümesi, güneş tarafı açık.</summary>
        private static void Tree(Color[] px, int tw, int th, Noise n, float cx, float baseY, float r, float sunX, float sunY)
        {
            float pix = 1f / th;
            // Gövde
            int x0 = Mathf.FloorToInt((cx - r * 0.12f) / pix), x1 = Mathf.CeilToInt((cx + r * 0.12f) / pix);
            int y0 = Mathf.FloorToInt(baseY / pix), y1 = Mathf.CeilToInt((baseY + r * 1.3f) / pix);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(th, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(tw, x1); x++)
                    px[y * tw + x] = Color.Lerp(new Color(0.30f, 0.22f, 0.15f), px[y * tw + x], 0.1f);

            // Zemin gölgesi
            Stamp(px, tw, th, cx - r * 0.3f, baseY, r * 1.1f, r * 0.18f, new Color(0.12f, 0.25f, 0.08f), 0.45f);

            // Taç: gürültüyle kenarı bozulmuş daire, ışık sağ üstten
            float ccx = cx, ccy = baseY + r * 1.9f;
            int bx0 = Mathf.FloorToInt((ccx - r * 1.4f) / pix), bx1 = Mathf.CeilToInt((ccx + r * 1.4f) / pix);
            int by0 = Mathf.FloorToInt((ccy - r * 1.4f) / pix), by1 = Mathf.CeilToInt((ccy + r * 1.4f) / pix);
            for (int y = Mathf.Max(0, by0); y < Mathf.Min(th, by1); y++)
                for (int x = Mathf.Max(0, bx0); x < Mathf.Min(tw, bx1); x++)
                {
                    float u = (x + 0.5f) * pix, v = (y + 0.5f) * pix;
                    float dx = (u - ccx) / r, dy = (v - ccy) / (r * 1.1f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = 1f + 0.35f * (n.Fbm(u * 220f, v * 220f, 3) - 0.5f);
                    float a = Mathf.Clamp01((edge - d) * 12f);
                    if (a <= 0f) continue;
                    float light = Mathf.Clamp01(0.5f + 0.5f * (dx * 0.6f + dy * 0.8f)); // sağ üst aydınlık
                    float leaf = n.Fbm(u * 300f, v * 300f, 3);
                    var col = Color.Lerp(new Color(0.12f, 0.26f, 0.12f), new Color(0.40f, 0.58f, 0.24f), light * 0.7f + leaf * 0.3f);
                    col = Color.Lerp(col, Color.Lerp(HorizonSky, SkyMid, 0.15f), 0.12f); // hafif pus
                    px[y * tw + x] = Color.Lerp(px[y * tw + x], new Color(col.r, col.g, col.b, 1f), a);
                }
        }

        /// <summary>Hafif eğik, ucu sivrilen tek ot sapı.</summary>
        private static void Blade(Color[] px, int tw, int th, float bx, float by, float lean, float len, float widthPx, Color col, float alpha)
        {
            float pix = 1f / th;
            int steps = Mathf.Max(2, Mathf.CeilToInt(len / pix));
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;
                float x = bx + lean * t * t, y = by + len * t;
                float w = widthPx * (1f - t * 0.85f);
                int cx = Mathf.RoundToInt(x / pix), cy = Mathf.RoundToInt(y / pix);
                int r = Mathf.CeilToInt(w * 0.5f);
                for (int ox = -r; ox <= r; ox++)
                {
                    int xx = cx + ox;
                    if (xx < 0 || xx >= tw || cy < 0 || cy >= th) continue;
                    float cover = Mathf.Clamp01(w * 0.5f + 0.5f - Mathf.Abs(ox));
                    var shade = Color.Lerp(col * 0.85f, col * 1.15f, t); // ucu daha açık
                    px[cy * tw + xx] = Color.Lerp(px[cy * tw + xx], new Color(shade.r, shade.g, shade.b, 1f), cover * alpha);
                }
            }
        }

        private static void Stamp(Color[] px, int tw, int th, float cx, float cy, float rx, float ry, Color col, float alpha)
        {
            float pix = 1f / th;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - rx) / pix) - 1), x1 = Mathf.Min(tw - 1, Mathf.CeilToInt((cx + rx) / pix) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt((cy - ry) / pix) - 1), y1 = Mathf.Min(th - 1, Mathf.CeilToInt((cy + ry) / pix) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = (x + 0.5f) * pix - cx, v = (y + 0.5f) * pix - cy;
                    float d = (Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry)) - 1f) * Mathf.Min(rx, ry);
                    float cov = Mathf.Clamp01(0.5f - d / pix) * alpha;
                    if (cov > 0f) px[y * tw + x] = Color.Lerp(px[y * tw + x], new Color(col.r, col.g, col.b, 1f), cov);
                }
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float EdgeAA(float v, float edge, float pix) => Mathf.Clamp01((v - edge) / pix + 0.5f);

        private static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, t);

        // ------------------------------------------------------------------ bulutlar

        /// <summary>
        /// Kabarık kümülüs bulutu: gürültüyle şekillenen yoğunluk, güneşe bakan üst kısım
        /// parlak beyaz, alt kısım mavimsi gri gölgeli, kenarlar yumuşak.
        /// </summary>
        private static Painted CloudPixels(int seed)
        {
            const int w = 320, h = 160;
            var n = new Noise(100 + seed);
            var px = new Color[w * h];
            var rnd = new System.Random(seed);
            // Temel şekil: tabanda geniş, üstte daha küçük kabarcıklar (kümülüs). Doku yüksekliği 0..0.5 birim.
            var puffs = new List<Vector3>();
            int baseCount = 5 + rnd.Next(2);
            for (int i = 0; i < baseCount; i++)
            {
                float x = 0.18f + 0.64f * (i + 0.5f) / baseCount + ((float)rnd.NextDouble() - 0.5f) * 0.05f;
                float r = (0.075f + 0.035f * (float)rnd.NextDouble()) * (1.1f - Mathf.Abs(x - 0.5f) * 0.9f);
                puffs.Add(new Vector3(x, 0.15f + r * 0.4f, r));
            }
            int topCount = 2 + rnd.Next(3);
            for (int i = 0; i < topCount; i++)
            {
                float x = 0.32f + 0.36f * (float)rnd.NextDouble();
                float r = 0.07f + 0.05f * (float)rnd.NextDouble();
                puffs.Add(new Vector3(x, 0.22f + r * 0.6f, r));
            }

            // Kabarcıklar yumuşakça birleşir (toplam), kenar gürültüyle kabarır
            float Density(float u, float v)
            {
                float d = 0f;
                foreach (var p in puffs)
                {
                    float dx = u - p.x, dy = v - p.y;
                    float q = (dx * dx + dy * dy) / (p.z * p.z);
                    d += Mathf.Exp(-q * 1.6f);
                }
                float bottom = Smooth01((v - 0.11f) / 0.06f); // düzlenmiş taban
                float detail = n.Fbm(u * 10f, v * 10f, 5);
                return d * bottom * (0.7f + 0.6f * detail);
            }

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h * 0.5f; // en-boy 2:1, birim kare
                    float d = Density(u, v);
                    // (Mathf.SmoothStep bir aralıkta ara değer verir, GLSL smoothstep değildir; o yüzden elle)
                    float a = Smooth01((d - 0.30f) / 0.25f);
                    if (a <= 0f) { px[y * w + x] = new Color(1, 1, 1, 0); continue; }
                    // Işık: güneş sağ üstte; üst kısım ve güneşe bakan kenarlar aydınlık, taban gölgeli
                    float toward = Density(u + 0.03f, v + 0.04f);
                    float height = Mathf.Clamp01((v - 0.11f) / 0.25f);
                    float lit = Mathf.Clamp01(0.35f + height * 0.9f - (toward - d) * 0.35f);
                    var shadow = new Color(0.70f, 0.75f, 0.85f);
                    var col = Color.Lerp(shadow, new Color(1f, 0.99f, 0.96f), Smooth01(lit));
                    px[y * w + x] = new Color(col.r, col.g, col.b, a * 0.96f);
                }
            return new Painted { Pixels = px, W = w, H = h };
        }
    }
}
