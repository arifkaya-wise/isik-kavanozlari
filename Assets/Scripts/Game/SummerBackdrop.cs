using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Derinlikli (2.5D) ve hareketli yaz günü arka planı. Manzara ayrı derinlik
    /// katmanlarına bölünür: gökyüzü, puslu dağlar, ağaçlı tepeler, çayır, tek tek ağaçlar
    /// ve ön plandaki otlar. Bakış yavaşça süzülür ve fareyi/eğimi izler; yakın katmanlar
    /// uzaktakilerden daha çok kayar (paralaks), böylece sahne üç boyutlu görünür.
    /// Otlar ve ağaçlar rüzgârda dalgalanır; bulutlar, kuşlar, kelebekler, polenler ve
    /// dönen güneş ışınları sahneyi canlı tutar. Tamamı kodla üretilir (lisans sorunu yok).
    /// </summary>
    public sealed class SummerBackdrop : MonoBehaviour
    {
        /// <summary>Ufuk çizgisinin sahnenin altından oranı.</summary>
        public const float Horizon = 0.40f;

        private const int TH = 800;             // sahne yüksekliği (piksel)
        private const float Over = 1.04f;       // dikey taşma payı (kayınca kenar görünmesin)
        private const float MaxShift = 0.028f;  // en yakın katmanın en çok kayması (sahne birimi)
        private const float Margin = 0.012f;    // rüzgâr için ek yan pay
        private const float GroundTop = Horizon + 0.045f;

        private Camera cam;
        private Transform root;
        private Material spriteMat;
        private float builtAspect, pa = 1f, pendingPa;
        private Task<Painted[]> sceneTask;
        private Task<Painted[]> cloudTask;
        private readonly List<Layer> layers = new List<Layer>();
        private Vector2 look;

        // Hareketli süsler
        private readonly List<SpriteRenderer> clouds = new List<SpriteRenderer>();
        private readonly List<Vector4> cloudData = new List<Vector4>(); // x: ekran oranı, y: yükseklik, z: hız, w: boyut
        private readonly List<Flyer> birds = new List<Flyer>();
        private readonly List<Flyer> butterflies = new List<Flyer>();
        private readonly List<Flyer> motes = new List<Flyer>();
        private readonly List<Flyer> fallers = new List<Flyer>(); // sonbaharda yaprak, kışın kar
        private Sprite leafSprite, flakeSprite;
        private Season season;
        private SpriteRenderer rays, rays2, vignette;

        private sealed class Flyer
        {
            public SpriteRenderer R;
            public float X, Y, Speed, Size, Phase, Seed;
        }

        private struct Painted
        {
            public Color[] Pixels;
            public int W, H;
            public float X0, Y0;     // sol alt köşe (sahne birimi)
            public int Order, Cols, Rows;
            public bool Ground;      // paralaks yüksekliğe göre değişir (yakın zemin)
            public float Par;        // sabit paralaks oranı (Ground değilse)
            public float Wind;       // rüzgâr genliği
            public bool Sway;        // ağaç gibi tabandan sallanır (değilse çimen dalgası)
        }

        private sealed class Layer
        {
            public GameObject Go;
            public Mesh Mesh;
            public Material Mat;
            public Vector3[] Rest, Pos;
            public Painted Info;
            public float Phase;
        }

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
            root = new GameObject("Derinlik").transform;
            root.SetParent(transform, false);

            // Sprite'ların varsayılan malzemesi: katman ağları da aynı gölgelendiriciyle çizilir
            var probe = new GameObject("probe").AddComponent<SpriteRenderer>();
            spriteMat = probe.sharedMaterial;
            Destroy(probe.gameObject);

            Rebuild();
            cloudTask = Task.Run(() => new[] { CloudPixels(1), CloudPixels(2), CloudPixels(3) });

            var rnd = new System.Random(3);
            for (int i = 0; i < 5; i++)
            {
                var sr = MakeSprite("Bulut", -105);
                clouds.Add(sr);
                // Yüksekteki bulutlar daha büyük ve hızlı (yakın), ufka yakınlar küçük ve yavaş (uzak)
                float y = 0.62f + (float)rnd.NextDouble() * 0.30f;
                float depth = Mathf.InverseLerp(0.62f, 0.92f, y);
                cloudData.Add(new Vector4((float)rnd.NextDouble(), y, 0.002f + 0.006f * depth, 0.55f + 0.6f * depth));
                sr.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * depth);
            }

            // Güneş ışınları: zıt yönlerde yavaşça dönen iki katman, ışıltılı bir parıltı verir
            var rayTex = RaysSprite();
            rays = MakeSprite("Isinlar", -108); rays.sprite = rayTex;
            rays2 = MakeSprite("Isinlar2", -107); rays2.sprite = rayTex;

            var birdSprite = BirdSprite();
            for (int i = 0; i < 3; i++)
            {
                var sr = MakeSprite("Kus", -104);
                sr.sprite = birdSprite;
                birds.Add(new Flyer
                {
                    R = sr, X = (float)rnd.NextDouble(), Y = 0.66f + 0.18f * (float)rnd.NextDouble(),
                    Speed = 0.018f + 0.01f * (float)rnd.NextDouble(), Size = 0.034f + 0.014f * (float)rnd.NextDouble(),
                    Phase = (float)rnd.NextDouble() * 6f, Seed = (float)rnd.NextDouble() * 10f,
                });
            }

            var wingColors = new[]
            {
                new Color(1.00f, 0.62f, 0.18f), new Color(1.00f, 0.95f, 0.55f), new Color(0.55f, 0.75f, 1.00f), new Color(1f, 1f, 1f),
            };
            for (int i = 0; i < 4; i++)
            {
                var sr = MakeSprite("Kelebek", -92);
                sr.sprite = ButterflySprite(wingColors[i % wingColors.Length], 50 + i);
                butterflies.Add(new Flyer
                {
                    R = sr, X = 0.15f + 0.7f * (float)rnd.NextDouble(), Y = 0.10f + 0.22f * (float)rnd.NextDouble(),
                    Speed = 0.6f + 0.5f * (float)rnd.NextDouble(), Size = 0.036f + 0.010f * (float)rnd.NextDouble(),
                    Phase = (float)rnd.NextDouble() * 6f, Seed = (float)rnd.NextDouble() * 10f,
                });
            }

            var dot = DotSprite();
            for (int i = 0; i < 28; i++)
            {
                var sr = MakeSprite("Polen", -91);
                sr.sprite = dot;
                motes.Add(new Flyer
                {
                    R = sr, X = (float)rnd.NextDouble(), Y = (float)rnd.NextDouble() * 0.75f,
                    Speed = 0.006f + 0.01f * (float)rnd.NextDouble(), Size = 0.004f + 0.006f * (float)rnd.NextDouble(),
                    Phase = (float)rnd.NextDouble() * 6f, Seed = (float)rnd.NextDouble() * 10f,
                });
            }

            // Mevsimlik düşen süsler: sonbaharda yapraklar, kışın kar taneleri
            leafSprite = LeafSprite();
            flakeSprite = dot;
            for (int i = 0; i < 46; i++)
            {
                var sr = MakeSprite("Dusen", -91);
                fallers.Add(new Flyer
                {
                    R = sr, X = (float)rnd.NextDouble(), Y = (float)rnd.NextDouble(),
                    Speed = 0.025f + 0.035f * (float)rnd.NextDouble(), Size = (float)rnd.NextDouble(),
                    Phase = (float)rnd.NextDouble() * 6f, Seed = (float)rnd.NextDouble() * 10f,
                });
            }
            ApplySeasonDecor();

            // Kenar kararması: hareket etmez, kameraya sabittir
            vignette = new GameObject("Vinyet").AddComponent<SpriteRenderer>();
            vignette.transform.SetParent(transform, false);
            vignette.sortingOrder = -90;
            vignette.sprite = VignetteSprite();
        }

        private SpriteRenderer MakeSprite(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Mevsim değişince manzarayı yeniden boyar ve süsleri değiştirir.</summary>
        public void RefreshSeason()
        {
            if (Seasons.Current == season) return;
            Rebuild();
            ApplySeasonDecor();
        }

        private void ApplySeasonDecor()
        {
            var leafColors = new[] { new Color(0.92f, 0.45f, 0.12f), new Color(0.85f, 0.25f, 0.12f), new Color(0.95f, 0.72f, 0.20f), new Color(0.70f, 0.38f, 0.15f) };
            for (int i = 0; i < fallers.Count; i++)
            {
                var f = fallers[i];
                f.R.enabled = season != Season.Summer;
                f.R.sprite = season == Season.Autumn ? leafSprite : flakeSprite;
                f.R.color = season == Season.Autumn ? leafColors[i % leafColors.Length] : Color.white;
                f.R.transform.localRotation = Quaternion.identity;
            }
            foreach (var b in butterflies) b.R.enabled = season == Season.Summer;
            foreach (var m in motes) m.R.enabled = season != Season.Winter;
        }

        private void Rebuild()
        {
            builtAspect = cam.aspect;
            season = Seasons.Current;
            var paintSeason = season;
            // Görünen genişlik + iki yanda kayma ve rüzgâr payı
            float width = builtAspect / Over + 2f * (MaxShift + Margin);
            pendingPa = width;
            sceneTask = Task.Run(() => PaintScene(width, paintSeason));
        }

        // ------------------------------------------------------------------ her kare

        private void LateUpdate()
        {
            if (cam == null) return;
            if (Mathf.Abs(cam.aspect - builtAspect) > 0.02f) Rebuild();
            ApplyFinishedWork();

            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            var center = cam.transform.position;
            transform.position = new Vector3(center.x, center.y, 5f);
            root.localScale = Vector3.one * (h * Over);
            if (vignette.sprite)
            {
                var size = vignette.sprite.bounds.size;
                vignette.transform.localScale = new Vector3(w / size.x, h / size.y, 1f);
            }

            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            // Bakış: kendiliğinden yavaşça süzülür, fareyi (telefonda eğimi) hafifçe izler
            var drift = new Vector2(
                Mathf.Sin(t * 0.13f) * 0.65f + Mathf.Sin(t * 0.051f + 1.7f) * 0.35f,
                Mathf.Sin(t * 0.09f + 0.6f) * 0.6f);
            var pointer = Vector2.zero;
            if (Input.touchSupported && SystemInfo.supportsAccelerometer)
                pointer = new Vector2(Input.acceleration.x, Input.acceleration.y + 0.5f) * 1.5f;
            else if (Application.isFocused && Screen.width > 0)
            {
                var m = Input.mousePosition;
                if (m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height)
                    pointer = new Vector2(m.x / Screen.width * 2f - 1f, m.y / Screen.height * 2f - 1f);
            }
            var target = Vector2.ClampMagnitude(drift * 0.55f + pointer * 0.6f, 1f);
            look = Vector2.Lerp(look, target, 1f - Mathf.Exp(-1.6f * dt));
            var off = new Vector2(look.x * MaxShift, look.y * MaxShift * 0.4f);

            foreach (var l in layers) UpdateLayer(l, off, t);
            UpdateDecor(off, t, dt);
        }

        private void ApplyFinishedWork()
        {
            if (sceneTask != null && sceneTask.IsCompleted)
            {
                if (sceneTask.Status == TaskStatus.RanToCompletion)
                {
                    foreach (var l in layers) { Destroy(l.Mat.mainTexture); Destroy(l.Mat); Destroy(l.Mesh); Destroy(l.Go); }
                    layers.Clear();
                    pa = pendingPa;
                    var rnd = new System.Random(9);
                    foreach (var p in sceneTask.Result) layers.Add(CreateLayer(p, (float)rnd.NextDouble() * 6f));
                }
                else Debug.LogException(sceneTask.Exception);
                sceneTask = null;
            }
            if (cloudTask != null && cloudTask.IsCompleted)
            {
                if (cloudTask.Status == TaskStatus.RanToCompletion)
                {
                    var shapes = new Sprite[cloudTask.Result.Length];
                    for (int i = 0; i < shapes.Length; i++)
                    {
                        var p = cloudTask.Result[i];
                        shapes[i] = Sprite.Create(MakeTexture(p), new Rect(0, 0, p.W, p.H), new Vector2(0.5f, 0.5f), p.W * 0.5f);
                    }
                    for (int i = 0; i < clouds.Count; i++) clouds[i].sprite = shapes[i % shapes.Length];
                }
                else Debug.LogException(cloudTask.Exception);
                cloudTask = null;
            }
        }

        private static Texture2D MakeTexture(Painted p)
        {
            var tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels(p.Pixels);
            tex.Apply(false, true);
            return tex;
        }

        private Layer CreateLayer(Painted p, float phase)
        {
            var go = new GameObject("Katman");
            go.transform.SetParent(root, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(spriteMat) { mainTexture = MakeTexture(p) };
            mr.sharedMaterial = mat;
            mr.sortingOrder = p.Order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            int cx = p.Cols, cy = p.Rows;
            float w = p.W / (float)TH, h = p.H / (float)TH;
            var rest = new Vector3[(cx + 1) * (cy + 1)];
            var uv = new Vector2[rest.Length];
            var col = new Color[rest.Length];
            for (int j = 0; j <= cy; j++)
                for (int i = 0; i <= cx; i++)
                {
                    int k = j * (cx + 1) + i;
                    rest[k] = new Vector3(p.X0 + w * i / cx - pa * 0.5f, p.Y0 + h * j / cy - 0.5f, 0f);
                    uv[k] = new Vector2(i / (float)cx, j / (float)cy);
                    col[k] = Color.white;
                }
            var tris = new int[cx * cy * 6];
            int q = 0;
            for (int j = 0; j < cy; j++)
                for (int i = 0; i < cx; i++)
                {
                    int a = j * (cx + 1) + i, b = a + 1, c = a + cx + 1, d = c + 1;
                    tris[q++] = a; tris[q++] = c; tris[q++] = b;
                    tris[q++] = b; tris[q++] = c; tris[q++] = d;
                }
            var mesh = new Mesh { name = "katman" };
            mesh.MarkDynamic();
            mesh.vertices = rest;
            mesh.uv = uv;
            mesh.colors = col;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000f, 1000f, 10f));
            mf.sharedMesh = mesh;

            return new Layer { Go = go, Mesh = mesh, Mat = mat, Rest = rest, Pos = (Vector3[])rest.Clone(), Info = p, Phase = phase };
        }

        /// <summary>Yakın zeminde paralaks büyük, ufka doğru küçülür (perspektif).</summary>
        private static float GroundPar(float v) => 1f - 0.72f * Mathf.Clamp01(v / GroundTop);

        /// <summary>Soldan sağa ilerleyen rüzgâr dalgaları; ara sıra sertleşen esinti.</summary>
        private static float Gust(float x, float t)
        {
            float strength = 0.65f + 0.35f * Mathf.Sin(t * 0.21f);
            float g = 0.55f * Mathf.Sin(t * 1.7f - x * 7f) + 0.30f * Mathf.Sin(t * 2.9f - x * 13f + 1.1f)
                      + 0.15f * Mathf.Sin(t * 5.3f + x * 3f);
            return (0.4f + 0.6f * g) * strength;
        }

        private void UpdateLayer(Layer l, Vector2 off, float t)
        {
            var p = l.Info;
            float h = p.H / (float)TH;
            for (int k = 0; k < l.Rest.Length; k++)
            {
                var r = l.Rest[k];
                float v = r.y + 0.5f, u = r.x + pa * 0.5f;
                float par = p.Ground ? GroundPar(v) : p.Par;
                float x = r.x + off.x * par, y = r.y + off.y * par;
                if (p.Wind > 0f)
                {
                    if (p.Sway)
                    {
                        // Ağaç: tabanı sabit, tepesi esintiyle salınır
                        float s = Mathf.Clamp01((v - p.Y0) / h);
                        x += p.Wind * s * s * (0.5f * Gust(u, t) + 0.5f * Mathf.Sin(t * 1.1f + l.Phase));
                    }
                    else
                    {
                        // Çimen: yakındaki uzun otlar daha çok eğilir
                        float near = 1f - Mathf.Clamp01(v / Horizon);
                        x += p.Wind * (0.15f + Mathf.Pow(near, 1.2f)) * Gust(u, t);
                    }
                }
                l.Pos[k] = new Vector3(x, y, 0f);
            }
            l.Mesh.vertices = l.Pos;
        }

        private void UpdateDecor(Vector2 off, float t, float dt)
        {
            float vis = pa - 2f * (MaxShift + Margin); // görünen genişlik (sahne birimi)
            float left = -vis * 0.5f;
            Vector3 Place(float fx, float fy, float par) =>
                new Vector3(left + fx * vis + off.x * par, fy - 0.5f + off.y * par, 0f);

            for (int i = 0; i < clouds.Count; i++)
            {
                var d = cloudData[i];
                d.x += d.z * Time.deltaTime;
                if (d.x > 1.3f) d.x = -0.3f;
                cloudData[i] = d;
                clouds[i].transform.localPosition = Place(d.x, d.y, 0.06f);
                clouds[i].transform.localScale = Vector3.one * 0.125f * d.w;
            }

            // Güneş ışınları güneşle birlikte durur, yavaşça döner ve nabız gibi parlar
            var sun = new Vector3(pa * 0.80f - pa * 0.5f + off.x * 0.04f, 0.89f - 0.5f + off.y * 0.04f, 0f);
            rays.transform.localPosition = sun;
            rays.transform.localRotation = Quaternion.Euler(0, 0, t * 2.2f);
            rays.transform.localScale = Vector3.one * 1.05f;
            float sunK = season == Season.Winter ? 0.55f : 1f;
            rays.color = new Color(1f, 0.97f, 0.85f, (0.20f + 0.06f * Mathf.Sin(t * 0.7f)) * sunK);
            rays2.transform.localPosition = sun;
            rays2.transform.localRotation = Quaternion.Euler(0, 0, -t * 1.4f + 17f);
            rays2.transform.localScale = Vector3.one * 0.75f;
            rays2.color = new Color(1f, 0.98f, 0.9f, 0.14f + 0.05f * Mathf.Sin(t * 1.1f + 2f));

            // Uzak kuşlar: gökyüzünde kanat çırparak süzülür
            foreach (var b in birds)
            {
                b.X += b.Speed * Time.deltaTime;
                if (b.X > 1.15f) { b.X = -0.15f; b.Y = 0.66f + 0.18f * Mathf.Repeat(b.Y * 7.31f, 1f); }
                float y = b.Y + 0.012f * Mathf.Sin(t * 0.6f + b.Seed);
                b.R.transform.localPosition = Place(b.X, y, 0.1f);
                float flap = Mathf.Sin(t * 6.5f + b.Phase);
                // Ara sıra kanatlarını açıp süzülür
                if (Mathf.Sin(t * 0.4f + b.Seed) > 0.4f) flap = 0.55f + 0.1f * flap;
                b.R.transform.localScale = new Vector3(b.Size, b.Size * flap, 1f);
                b.R.color = new Color(1f, 1f, 1f, 0.75f);
            }

            // Kelebekler: çayırın üstünde dolaşır, kanatları hızla açılıp kapanır
            foreach (var f in butterflies)
            {
                float s = t * 0.25f * f.Speed + f.Seed;
                float x = Mathf.Repeat(f.X + 0.22f * Mathf.Sin(s * 1.3f) + 0.08f * Mathf.Sin(s * 3.7f + 1f), 1f);
                float y = f.Y + 0.05f * Mathf.Sin(s * 2.1f + 0.5f) + 0.012f * Mathf.Sin(t * 5f + f.Phase);
                var pos = Place(x, y, 0.85f);
                float dir = Mathf.Cos(s * 1.3f) >= 0f ? 1f : -1f;
                float flap = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(t * 13f + f.Phase));
                f.R.transform.localPosition = pos;
                f.R.transform.localScale = new Vector3(f.Size * flap * dir, f.Size, 1f);
                f.R.transform.localRotation = Quaternion.Euler(0, 0, 10f * Mathf.Sin(t * 2f + f.Phase));
            }

            // Düşen yapraklar ya da kar taneleri: salınarak iner, rüzgârla yana kayar
            if (season != Season.Summer)
            {
                bool snow = season == Season.Winter;
                foreach (var f in fallers)
                {
                    float speed = snow ? f.Speed * 0.9f : f.Speed * 1.2f;
                    f.Y -= speed * Time.deltaTime;
                    f.X += (0.012f + 0.02f * Gust(f.X * vis, t)) * Time.deltaTime;
                    if (f.Y < -0.03f) { f.Y = 1.03f; f.X = Mathf.Repeat(f.X + 0.37f, 1f); }
                    if (f.X > 1.05f) f.X -= 1.1f;
                    float sway = (snow ? 0.008f : 0.02f) * Mathf.Sin(t * (snow ? 1.2f : 2.1f) + f.Phase);
                    float par = 0.5f + 0.5f * f.Size;
                    f.R.transform.localPosition = Place(f.X + sway, f.Y, par);
                    if (snow)
                    {
                        f.R.transform.localScale = Vector3.one * (0.009f + 0.014f * f.Size);
                        var cc = f.R.color; cc.a = 0.75f + 0.25f * f.Size; f.R.color = cc;
                    }
                    else
                    {
                        float flip = Mathf.Sin(t * 2.5f + f.Phase);
                        f.R.transform.localScale = new Vector3((0.016f + 0.012f * f.Size) * flip, 0.016f + 0.012f * f.Size, 1f);
                        f.R.transform.localRotation = Quaternion.Euler(0, 0, 40f * Mathf.Sin(t * 1.3f + f.Seed) + f.Seed * 30f);
                    }
                }
            }

            // Polenler: rüzgârla yükselip savrulan, parıldayan küçük ışık zerreleri
            foreach (var m in motes)
            {
                m.Y += m.Speed * Time.deltaTime;
                m.X += (0.01f + 0.02f * Gust(m.X * vis, t)) * Time.deltaTime;
                if (m.Y > 0.8f || m.X > 1.05f) { m.Y = 0f; m.X = Mathf.Repeat(m.X + 0.37f, 1f); }
                float wob = 0.006f * Mathf.Sin(t * 1.3f + m.Phase);
                m.R.transform.localPosition = Place(m.X + wob, m.Y, 0.9f);
                m.R.transform.localScale = Vector3.one * m.Size;
                float fade = Mathf.Clamp01(m.Y / 0.08f) * Mathf.Clamp01((0.8f - m.Y) / 0.15f);
                m.R.color = new Color(1f, 0.97f, 0.8f, fade * (0.35f + 0.3f * Mathf.Sin(t * 2.3f + m.Seed)));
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

        // ------------------------------------------------------------------ tuval

        /// <summary>Sahnenin bir dikdörtgen parçası; saydamlıklı boyama ("üstüne" karışım).</summary>
        private sealed class Canvas
        {
            public readonly Color[] Px;
            public readonly int W, H;
            public readonly float X0, Y0;

            public Canvas(float x0, float y0, float w, float h, Color clear)
            {
                X0 = x0; Y0 = y0;
                W = Mathf.Max(4, Mathf.CeilToInt(w * TH));
                H = Mathf.Max(4, Mathf.CeilToInt(h * TH));
                Px = new Color[W * H];
                // Saydam piksellerin rengi de anlamlı olsun: kenarlarda koyu hare oluşmaz
                for (int i = 0; i < Px.Length; i++) Px[i] = clear;
            }

            public float U(int x) => X0 + (x + 0.5f) / TH;
            public float V(int y) => Y0 + (y + 0.5f) / TH;

            public void Fill(System.Func<float, float, Color> f)
            {
                Parallel.For(0, H, y =>
                {
                    float v = V(y);
                    for (int x = 0; x < W; x++) Px[y * W + x] = f(U(x), v);
                });
            }

            public void Over(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || a <= 0f) return;
                int i = y * W + x;
                var d = Px[i];
                float k = d.a * (1f - a), oa = a + k;
                if (oa <= 0f) return;
                Px[i] = new Color((c.r * a + d.r * k) / oa, (c.g * a + d.g * k) / oa, (c.b * a + d.b * k) / oa, oa);
            }

            public Painted ToPainted(int order, int cols, int rows) =>
                new Painted { Pixels = Px, W = W, H = H, X0 = X0, Y0 = Y0, Order = order, Cols = cols, Rows = rows };
        }

        // ------------------------------------------------------------------ manzara

        private static readonly Color Zenith = new Color(0.20f, 0.46f, 0.84f);
        private static readonly Color SkyMid = new Color(0.45f, 0.70f, 0.95f);
        private static readonly Color HorizonSky = new Color(0.86f, 0.92f, 0.96f);
        private static readonly Color SunWarm = new Color(1.00f, 0.95f, 0.80f);
        private static readonly Color Haze = Color.Lerp(HorizonSky, SkyMid, 0.15f);

        private static Painted[] PaintScene(float pa, Season season)
        {
            var painted = PaintSummer(pa, season);
            if (season != Season.Summer)
                foreach (var p in painted) Grade(p, season);
            return painted;
        }

        /// <summary>Yumuşak değer gürültüsü (kare kare desen vermez).</summary>
        private static float SmoothHash(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), fx), Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), fx), fy);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967295f;
            }
        }

        /// <summary>
        /// Yaz manzarasını mevsime boyar: sonbaharda yeşiller turuncu, kızıl ve altın olur;
        /// kışın yer ve ağaçlar karla örtülür, gökyüzü soluklaşır.
        /// </summary>
        private static void Grade(Painted p, Season season)
        {
            var px = p.Pixels;
            int w = p.W;
            int kind = p.Order; // -110 gök, -102 dağ, -100 tepe, -99 çayır, -98 ağaç, -97 ot
            float treeHue = Hash(Mathf.RoundToInt(p.X0 * 10000f), 7);
            var snow = new Color(0.92f, 0.95f, 1.00f);
            Parallel.For(0, p.H, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    var c = px[i];
                    float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    float veg = Mathf.Clamp01((c.g - Mathf.Max(c.r, c.b)) * 7f);
                    if (season == Season.Autumn)
                    {
                        if (kind == -110) c = new Color(Mathf.Clamp01(c.r * 1.05f + 0.02f), c.g, c.b * 0.94f, c.a);
                        else if (kind == -98 || kind == -100)
                        {
                            float t = kind == -98 ? Mathf.Repeat(treeHue + SmoothHash(x / 7f, y / 7f) * 0.3f, 1f) : SmoothHash(x / 5f, y / 3f);
                            var target = t < 0.25f ? new Color(0.78f, 0.22f, 0.10f)
                                       : t < 0.65f ? new Color(0.90f, 0.46f, 0.12f) : new Color(0.93f, 0.70f, 0.20f);
                            float k = Mathf.Clamp(lum / 0.36f, 0.45f, 1.35f);
                            c = Color.Lerp(c, new Color(target.r * k, target.g * k, target.b * k, c.a), veg * 0.88f);
                        }
                        else if (kind == -99 || kind == -97)
                        {
                            float k = Mathf.Clamp(lum / 0.45f, 0.5f, 1.3f);
                            var target = Color.Lerp(new Color(0.55f, 0.50f, 0.20f), new Color(0.80f, 0.64f, 0.30f), SmoothHash(x / 26f, y / 9f));
                            c = Color.Lerp(c, new Color(target.r * k, target.g * k, target.b * k, c.a), veg * 0.6f);
                        }
                    }
                    else // kış
                    {
                        if (kind == -110) c = Color.Lerp(c, new Color(0.80f, 0.87f, 0.95f, c.a), 0.35f);
                        else if (kind == -102) c = Color.Lerp(c, new Color(snow.r * (0.8f + 0.3f * lum), snow.g * (0.8f + 0.3f * lum), snow.b, c.a), 0.55f);
                        else
                        {
                            float amount = kind == -99 ? 0.94f : kind == -100 ? 0.8f : kind == -98 ? 0.55f : 0.7f;
                            float shade = Mathf.Clamp(0.90f + 0.45f * (lum - 0.35f), 0.72f, 1.04f);
                            c = Color.Lerp(c, new Color(snow.r * shade, snow.g * shade, snow.b * Mathf.Min(1f, shade + 0.05f), c.a), veg * amount);
                            if (kind == -97) c.a *= 0.55f; // otların çoğu karın altında
                        }
                    }
                    px[i] = c;
                }
            });
        }

        private static Painted[] PaintSummer(float pa, Season season)
        {
            const float pix = 1f / TH;
            var n = new Noise(7);
            float sunX = pa * 0.80f, sunY = 0.89f;
            var result = new List<Painted>();

            // --- 1. Gökyüzü: ufukta açık, yukarıda derin mavi; güneşe doğru ılık ışıltı
            var sky = new Canvas(0f, Horizon - 0.05f, pa, 1f - (Horizon - 0.05f), Color.white);
            sky.Fill((u, v) =>
            {
                float s = Mathf.Clamp01((v - Horizon + 0.02f) / (1f - Horizon));
                var c = s < 0.35f
                    ? Color.Lerp(HorizonSky, SkyMid, Smooth01(s / 0.35f))
                    : Color.Lerp(SkyMid, Zenith, Mathf.Pow((s - 0.35f) / 0.65f, 0.9f));
                float sx = u - sunX, sy = v - sunY;
                float sd = Mathf.Sqrt(sx * sx + sy * sy);
                float glow = Mathf.Exp(-sd * 3.2f) * 0.45f + Mathf.Exp(-sd * 14f) * 0.55f;
                c = Color.Lerp(c, SunWarm, Mathf.Clamp01(glow));
                float cirrus = n.Fbm(u * 3f, v * 14f, 4);
                c = Color.Lerp(c, Color.white, Mathf.Clamp01((cirrus - 0.58f) * 1.6f) * 0.25f * s);
                float disk = Mathf.Clamp01(1f - (sd - 0.045f) / 0.006f);
                c = Color.Lerp(c, new Color(1f, 0.99f, 0.93f), disk);
                c.a = 1f;
                return c;
            });
            var skyP = sky.ToPainted(-110, 1, 1); skyP.Par = 0.04f;
            result.Add(skyP);

            // --- 2. Uzak dağlar: mavimsi, çok puslu
            var mountains = new Canvas(0f, Horizon - 0.06f, pa, 0.26f, Haze);
            mountains.Fill((u, v) =>
            {
                float m = Horizon + 0.065f + 0.07f * n.Fbm(u * 2.2f + 3f, 0.5f, 5);
                float shade = n.Fbm(u * 12f, v * 30f, 3);
                var mount = new Color(0.46f, 0.58f, 0.70f) * (0.9f + 0.2f * shade);
                float slope = n.Fbm(u * 2.2f + 3.02f, 0.5f, 5) - n.Fbm(u * 2.2f + 2.98f, 0.5f, 5);
                mount = Color.Lerp(mount, new Color(0.70f, 0.78f, 0.86f), Mathf.Clamp01(slope * 20f) * 0.35f);
                var c = Color.Lerp(mount, Haze, 0.55f);
                c.a = 1f - EdgeAA(v, m, pix);
                return c;
            });
            var mP = mountains.ToPainted(-102, 1, 1); mP.Par = 0.12f;
            result.Add(mP);

            // --- 3. Orta tepeler ve üzerlerinde ağaç sıraları
            var hills = new Canvas(0f, Horizon - 0.05f, pa, 0.16f, new Color(0.4f, 0.55f, 0.3f));
            hills.Fill((u, v) =>
            {
                float hill = Horizon + 0.04f + 0.035f * n.Fbm(u * 3.5f + 11f, 1.5f, 4);
                float treeMask = Mathf.Clamp01((n.Fbm(u * 4f + 40f, 2f, 3) - 0.45f) * 6f);
                float trees = hill + treeMask * (0.012f + 0.014f * n.Fbm(u * 90f, 3f, 3));
                Color col;
                if (v > hill - 0.002f)
                {
                    float leaf = n.Fbm(u * 140f, v * 140f, 3);
                    col = Color.Lerp(new Color(0.14f, 0.28f, 0.15f), new Color(0.32f, 0.48f, 0.24f), leaf);
                }
                else
                {
                    float field = n.Fbm(u * 18f, v * 60f, 4);
                    col = Color.Lerp(new Color(0.40f, 0.56f, 0.30f), new Color(0.56f, 0.66f, 0.36f), field);
                    float strip = Mathf.Sin((u * 9f + v * 40f) + n.Fbm(u * 3f, v * 3f) * 6f);
                    col *= 1f + 0.05f * strip;
                }
                var c = Color.Lerp(col, Haze, 0.32f);
                c.a = 1f - EdgeAA(v, trees, pix);
                return c;
            });
            var hP = hills.ToPainted(-100, 1, 1); hP.Par = 0.26f;
            result.Add(hP);

            // --- 4. Çayır: dokulu çimen, aşağı doğru koyu ve canlı
            var meadow = new Canvas(0f, 0f, pa, GroundTop, new Color(0.3f, 0.5f, 0.2f));
            meadow.Fill((u, v) =>
            {
                float field2 = Horizon + 0.012f + 0.012f * n.Fbm(u * 2.5f + 70f, 4f, 3);
                float depth = Mathf.Clamp01(v / field2);
                var g = Color.Lerp(new Color(0.22f, 0.46f, 0.14f), new Color(0.52f, 0.68f, 0.32f), Mathf.Pow(depth, 0.8f));
                float scale = Mathf.Lerp(60f, 260f, depth);
                float tex = n.Fbm(u * scale, v * scale * 3f, 4);
                float patch = n.Fbm(u * 6f + 5f, v * 10f, 3);
                g *= 0.82f + 0.32f * tex;
                g = Color.Lerp(g, new Color(0.62f, 0.72f, 0.30f), Mathf.Clamp01((patch - 0.55f) * 2.5f) * 0.35f);
                g = Color.Lerp(g, new Color(0.80f, 0.85f, 0.45f), Mathf.Clamp01(u / pa - 0.4f) * 0.12f * depth);
                var c = Color.Lerp(g, Haze, depth * depth * 0.18f);
                c.a = 1f - EdgeAA(v, field2, pix);
                return c;
            });

            var rnd = new System.Random(11);

            // --- 5. Tek tek ağaçlar (ayrı katman: tepeleri rüzgârda salınır)
            int treeCount = Mathf.Max(3, Mathf.RoundToInt(pa * 3.4f));
            for (int i = 0; i < treeCount; i++)
            {
                float tx = pa * ((i + 0.25f + 0.5f * (float)rnd.NextDouble()) / treeCount);
                float baseY = Horizon + 0.004f + 0.008f * (float)rnd.NextDouble();
                float r = 0.028f + 0.01f * (float)rnd.NextDouble();
                // Zemin gölgesi çayıra işlenir
                Stamp(meadow, tx - r * 0.3f, baseY, r * 1.1f, r * 0.18f, new Color(0.12f, 0.25f, 0.08f), 0.45f);
                var tree = Tree(n, tx, baseY, r);
                tree.Par = GroundPar(baseY);
                tree.Wind = r * 0.10f;
                tree.Sway = true;
                result.Add(tree);
            }
            var meadowP = meadow.ToPainted(-99, 1, 24); meadowP.Ground = true;
            result.Insert(3, meadowP);

            // --- 6. Ön plandaki otlar ve kır çiçekleri (rüzgârda dalgalanır)
            var grass = new Canvas(0f, 0f, pa, Horizon + 0.01f, new Color(0.35f, 0.55f, 0.2f, 0f));
            int blades = Mathf.RoundToInt(4300f * pa);
            for (int i = 0; i < blades; i++)
            {
                float by = Mathf.Pow((float)rnd.NextDouble(), 1.6f) * (Horizon - 0.02f);
                float bx = (float)rnd.NextDouble() * pa;
                float near = 1f - by / Horizon;
                float len = Mathf.Lerp(0.006f, 0.045f, near * near);
                float lean = ((float)rnd.NextDouble() - 0.4f) * len * 0.6f;
                float shade = (float)rnd.NextDouble();
                var col = Color.Lerp(new Color(0.16f, 0.36f, 0.10f), new Color(0.55f, 0.72f, 0.28f), shade);
                Blade(grass, bx, by, lean, len, Mathf.Lerp(1.0f, 2.6f, near), col, 0.8f);
            }
            var petals = new[]
            {
                new Color(1f, 1f, 0.97f), new Color(1f, 0.86f, 0.30f), new Color(0.95f, 0.55f, 0.70f), new Color(0.72f, 0.62f, 0.95f),
            };
            if (season == Season.Autumn)
                petals = new[] { new Color(0.95f, 0.55f, 0.15f), new Color(0.85f, 0.30f, 0.15f), new Color(0.95f, 0.80f, 0.30f), new Color(0.65f, 0.35f, 0.15f) };
            int flowers = season == Season.Winter ? 0 : Mathf.RoundToInt((season == Season.Autumn ? 110f : 150f) * pa);
            for (int i = 0; i < flowers; i++)
            {
                float fy = Mathf.Pow((float)rnd.NextDouble(), 1.4f) * (Horizon - 0.05f);
                float fx = (float)rnd.NextDouble() * pa;
                float near = 1f - fy / Horizon;
                float size = Mathf.Lerp(0.0015f, 0.008f, near * near);
                var col = petals[rnd.Next(petals.Length)];
                for (int p = 0; p < 5; p++)
                {
                    float a = p * 1.2566f + i;
                    Stamp(grass, fx + Mathf.Cos(a) * size, fy + Mathf.Sin(a) * size * 0.7f, size * 0.7f, size * 0.55f, col, 0.95f);
                }
                Stamp(grass, fx, fy, size * 0.45f, size * 0.4f, new Color(0.95f, 0.75f, 0.15f), 1f);
            }
            var gP = grass.ToPainted(-97, Mathf.CeilToInt(pa * 60f), 20);
            gP.Ground = true;
            gP.Wind = 0.0055f;
            result.Add(gP);

            return result.ToArray();
        }

        /// <summary>Gölgeli, yapraklı taçlı ağaç; kendi saydam tuvalinde, tabanı alt kenarda.</summary>
        private static Painted Tree(Noise n, float cx, float baseY, float r)
        {
            float pix = 1f / TH;
            var c = new Canvas(cx - r * 1.5f, baseY - 0.003f, r * 3f, r * 3.6f, new Color(0.2f, 0.35f, 0.15f, 0f));
            // Gövde
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    float u = c.U(x), v = c.V(y);
                    if (v < baseY || v > baseY + r * 1.3f) continue;
                    float half = r * (0.12f - 0.04f * (v - baseY) / (r * 1.3f));
                    float a = Mathf.Clamp01((half - Mathf.Abs(u - cx)) / pix + 0.5f);
                    float bark = 0.85f + 0.3f * n.Fbm(u * 900f, v * 200f, 2);
                    c.Over(x, y, new Color(0.30f, 0.22f, 0.15f) * bark, a);
                }
            // Taç: gürültüyle kenarı bozulmuş daire, ışık sağ üstten
            float ccx = cx, ccy = baseY + r * 1.9f;
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    float u = c.U(x), v = c.V(y);
                    float dx = (u - ccx) / r, dy = (v - ccy) / (r * 1.1f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = 1f + 0.35f * (n.Fbm(u * 220f, v * 220f, 3) - 0.5f);
                    float a = Mathf.Clamp01((edge - d) * 12f);
                    if (a <= 0f) continue;
                    float light = Mathf.Clamp01(0.5f + 0.5f * (dx * 0.6f + dy * 0.8f));
                    float leaf = n.Fbm(u * 300f, v * 300f, 3);
                    var col = Color.Lerp(new Color(0.12f, 0.26f, 0.12f), new Color(0.40f, 0.58f, 0.24f), light * 0.7f + leaf * 0.3f);
                    col = Color.Lerp(col, Haze, 0.12f);
                    c.Over(x, y, col, a);
                }
            return c.ToPainted(-98, 4, 8);
        }

        /// <summary>Hafif eğik, ucu sivrilen tek ot sapı.</summary>
        private static void Blade(Canvas c, float bx, float by, float lean, float len, float widthPx, Color col, float alpha)
        {
            float pix = 1f / TH;
            int steps = Mathf.Max(2, Mathf.CeilToInt(len / pix));
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;
                float x = bx + lean * t * t, y = by + len * t;
                float w = widthPx * (1f - t * 0.85f);
                int cx = Mathf.RoundToInt((x - c.X0) / pix), cy = Mathf.RoundToInt((y - c.Y0) / pix);
                int r = Mathf.CeilToInt(w * 0.5f);
                var shade = Color.Lerp(col * 0.85f, col * 1.15f, t); // ucu daha açık
                for (int ox = -r; ox <= r; ox++)
                {
                    float cover = Mathf.Clamp01(w * 0.5f + 0.5f - Mathf.Abs(ox));
                    c.Over(cx + ox, cy, shade, cover * alpha);
                }
            }
        }

        private static void Stamp(Canvas c, float cx, float cy, float rx, float ry, Color col, float alpha)
        {
            float pix = 1f / TH;
            int x0 = Mathf.FloorToInt((cx - rx - c.X0) / pix) - 1, x1 = Mathf.CeilToInt((cx + rx - c.X0) / pix) + 1;
            int y0 = Mathf.FloorToInt((cy - ry - c.Y0) / pix) - 1, y1 = Mathf.CeilToInt((cy + ry - c.Y0) / pix) + 1;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = c.U(x) - cx, v = c.V(y) - cy;
                    float d = (Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry)) - 1f) * Mathf.Min(rx, ry);
                    c.Over(x, y, col, Mathf.Clamp01(0.5f - d / pix) * alpha);
                }
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float EdgeAA(float v, float edge, float pix) => Mathf.Clamp01((v - edge) / pix + 0.5f);

        // ------------------------------------------------------------------ küçük süs çizimleri

        private static Sprite SpriteFrom(Color[] px, int w, int h, float ppu)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        }

        /// <summary>Güneşten yayılan yumuşak ışık huzmeleri (merkezden dışa sönen).</summary>
        private static Sprite RaysSprite()
        {
            const int s = 256;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                    float beams = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(a * 9f + Mathf.Sin(a * 3f) * 2f), 5f) * 0.6f
                                  + Mathf.Pow(0.5f + 0.5f * Mathf.Sin(a * 14f + 1.3f), 8f) * 0.4f;
                    float fall = Mathf.Exp(-r * 3.2f) * Smooth01((1f - r) / 0.25f) * Smooth01((r - 0.04f) / 0.08f);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(beams * fall * 1.6f));
                }
            return SpriteFrom(px, s, s, s); // 1 birim genişlik
        }

        /// <summary>Uzaktaki martı silueti; dikey ölçek değişince kanat çırpar.</summary>
        private static Sprite BirdSprite()
        {
            const int w = 64, h = 32;
            var px = new Color[w * h];
            var col = new Color(0.22f, 0.27f, 0.36f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h - 0.5f;
                    float au = Mathf.Abs(u);
                    float curve = 0.9f * au * (1.25f - au) * 0.5f;
                    float thick = 0.07f * (1f - au) + 0.02f;
                    float a = Mathf.Clamp01((thick - Mathf.Abs(v - curve)) * h + 0.5f) * Smooth01((1f - au) / 0.08f);
                    px[y * w + x] = new Color(col.r, col.g, col.b, a);
                }
            return SpriteFrom(px, w, h, w); // 1 birim genişlik
        }

        /// <summary>Dört kanatlı kelebek: renkli kanatlar, koyu kenar ve benekler, ince gövde.</summary>
        private static Sprite ButterflySprite(Color wing, int seed)
        {
            const int s = 64;
            var px = new Color[s * s];
            var edge = new Color(0.18f, 0.14f, 0.12f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float au = Mathf.Abs(u);
                    float up = Ell(au - 0.45f, v - 0.25f, 0.45f, 0.38f);
                    float low = Ell(au - 0.33f, v + 0.33f, 0.30f, 0.28f);
                    float d = Mathf.Min(up, low);
                    float aw = Mathf.Clamp01(-d * s * 0.5f + 0.5f);
                    var c = Color.Lerp(wing, edge, Smooth01((d + 0.18f) / 0.12f)); // kenara doğru koyulaşır
                    float spot = Ell(au - 0.55f, v - 0.35f, 0.08f, 0.08f);
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01(-spot * s * 0.5f) * 0.8f);
                    float body = Ell(u, v, 0.07f, 0.55f);
                    float ab = Mathf.Clamp01(-body * s * 0.5f + 0.5f);
                    c = Color.Lerp(c, edge, ab);
                    px[y * s + x] = new Color(c.r, c.g, c.b, Mathf.Max(aw, ab));
                }
            return SpriteFrom(px, s, s, s);
        }

        /// <summary>Düşen yaprak: sivri uçlu yaprak ve orta damar (renk sprite rengiyle verilir).</summary>
        private static Sprite LeafSprite()
        {
            const int s = 48;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float width = 0.55f * Mathf.Sin(Mathf.Clamp01((v + 0.9f) / 1.8f) * Mathf.PI);
                    float d = Mathf.Abs(u) - width;
                    float a = Mathf.Clamp01(-d * s * 0.5f + 0.5f) * (Mathf.Abs(v) < 0.9f ? 1f : 0f);
                    float vein = Mathf.Clamp01(1f - Mathf.Abs(u) * s * 0.4f) * 0.35f;
                    float shade = 0.85f + 0.25f * (u + v) * 0.5f;
                    var c = new Color(shade, shade, shade) * (1f - vein);
                    px[y * s + x] = new Color(c.r, c.g, c.b, a);
                }
            return SpriteFrom(px, s, s, s);
        }

        private static float Ell(float x, float y, float rx, float ry) =>
            (Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry)) - 1f) * Mathf.Min(rx, ry);

        private static Sprite DotSprite()
        {
            const int s = 32;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Exp(-(u * u + v * v) * 5f) * Smooth01(1f - Mathf.Sqrt(u * u + v * v)));
                }
            return SpriteFrom(px, s, s, s);
        }

        private static Sprite VignetteSprite()
        {
            const int s = 64;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s - 0.5f;
                    px[y * s + x] = new Color(0f, 0f, 0.02f, 0.18f * Mathf.Clamp01((u * u + v * v) * 1.6f));
                }
            return SpriteFrom(px, s, s, s);
        }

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

            float Density(float u, float v)
            {
                float d = 0f;
                foreach (var p in puffs)
                {
                    float dx = u - p.x, dy = v - p.y;
                    float q = (dx * dx + dy * dy) / (p.z * p.z);
                    d += Mathf.Exp(-q * 1.6f);
                }
                float bottom = Smooth01((v - 0.11f) / 0.06f);
                float detail = n.Fbm(u * 10f, v * 10f, 5);
                return d * bottom * (0.7f + 0.6f * detail);
            }

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h * 0.5f;
                    float d = Density(u, v);
                    float a = Smooth01((d - 0.30f) / 0.25f);
                    if (a <= 0f) { px[y * w + x] = new Color(1, 1, 1, 0); continue; }
                    float toward = Density(u + 0.03f, v + 0.04f);
                    float height = Mathf.Clamp01((v - 0.11f) / 0.25f);
                    float lit = Mathf.Clamp01(0.35f + height * 0.9f - (toward - d) * 0.35f);
                    var col = Color.Lerp(new Color(0.70f, 0.75f, 0.85f), new Color(1f, 0.99f, 0.96f), Smooth01(lit));
                    px[y * w + x] = new Color(col.r, col.g, col.b, a * 0.96f);
                }
            return new Painted { Pixels = px, W = w, H = h };
        }
    }
}
