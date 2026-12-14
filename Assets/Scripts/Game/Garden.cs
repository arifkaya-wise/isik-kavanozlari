using System.Collections;
using System.Collections.Generic;
using IsikKavanozlari.Core;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Yaz bahçesi ilerlemesi: her meyvenin bahçede bir bitkisi vardır. O meyvenin
    /// kavanozu her dolduğunda bitki büyür (tohum → filiz → fidan → çiçek → meyve).
    /// Her biten bölüm bahçeye bir kır çiçeği ekler. Hepsi PlayerPrefs'e kaydedilir.
    /// </summary>
    public static class GardenData
    {
        /// <summary>Aşama eşikleri: 1 kavanoz filiz, 3 fidan, 6 çiçek, 10 meyve.</summary>
        public static readonly int[] Thresholds = { 1, 3, 6, 10 };
        public const int MaxStage = 4;
        public static int FruitCount => Palette.Bugs.Length;

        private const string Version = "bahce_surum";

        public static int Points(int f) => PlayerPrefs.GetInt("bahce_" + f, 0);

        public static int Stage(int f)
        {
            int p = Points(f), s = 0;
            foreach (var t in Thresholds) if (p >= t) s++;
            return s;
        }

        /// <summary>Bir kavanoz doldu: bitki büyür. Aşama atladıysa true.</summary>
        public static bool AddJar(int f)
        {
            int before = Stage(f);
            PlayerPrefs.SetInt("bahce_" + f, Points(f) + 1);
            return Stage(f) > before;
        }

        public static int Flowers => PlayerPrefs.GetInt("bahce_cicek", 0);
        public static void AddFlower() => PlayerPrefs.SetInt("bahce_cicek", Flowers + 1);
        public static int SeenFlowers => PlayerPrefs.GetInt("bahce_cicek_gor", 0);

        public static int Seen(int f) => PlayerPrefs.GetInt("bahce_gor_" + f, 0);

        public static void MarkAllSeen()
        {
            for (int f = 0; f < FruitCount; f++) PlayerPrefs.SetInt("bahce_gor_" + f, Stage(f));
            PlayerPrefs.SetInt("bahce_cicek_gor", Flowers);
            PlayerPrefs.Save();
        }

        /// <summary>Bahçede oyuncunun henüz görmediği bir büyüme var mı?</summary>
        public static bool HasUnseen
        {
            get
            {
                for (int f = 0; f < FruitCount; f++) if (Stage(f) > Seen(f)) return true;
                return Flowers > SeenFlowers;
            }
        }

        public static int TotalStages
        {
            get
            {
                int s = 0;
                for (int f = 0; f < FruitCount; f++) s += Stage(f);
                return s;
            }
        }

        public static int MaxStages => FruitCount * MaxStage;

        /// <summary>
        /// Bahçe gelmeden önce oynanan bölümler de sayılsın: her biten bölümde o bölümdeki
        /// her meyvenin bir kavanozu dolmuştur. Yalnızca bir kez yapılır.
        /// </summary>
        public static void MigrateFromLevel(int currentLevel)
        {
            if (PlayerPrefs.GetInt(Version, 0) >= 1) return;
            for (int l = 1; l < currentLevel; l++)
            {
                int colors = LevelGenerator.SpecFor(l).Colors;
                for (int f = 0; f < colors && f < FruitCount; f++) PlayerPrefs.SetInt("bahce_" + f, Points(f) + 1);
            }
            PlayerPrefs.SetInt("bahce_cicek", Mathf.Max(0, currentLevel - 1));
            PlayerPrefs.SetInt(Version, 1);
            PlayerPrefs.Save();
        }

        public static readonly string[] PlantNames =
        {
            "Çilek", "Portakal ağacı", "Üzüm asması", "Karpuz", "Limon ağacı",
            "Kiraz ağacı", "Kivi asması", "Şeftali ağacı", "Yaban mersini", "Armut ağacı",
        };

        public static readonly string[] StageNames = { "Tohum", "Filiz", "Fidan", "Çiçek açtı", "Meyve verdi" };

        public static string PlantName(int f) => PlantNames[f % PlantNames.Length];
    }

    /// <summary>Bitki biçimi: ağaç, alçak çalı, çardaklı asma, yere yayılan (karpuz).</summary>
    public enum PlantKind { Tree, Bush, Vine, Ground }

    /// <summary>
    /// Bahçe ekranı: yaz manzarasının çayırında her meyvenin bitkisi, aşamasına göre
    /// çizilir. Son ziyaretten beri büyüyen bitkiler sırayla, parıltıyla büyür.
    /// </summary>
    public sealed class GardenView : MonoBehaviour
    {
        private static readonly PlantKind[] Kinds =
        {
            PlantKind.Bush, PlantKind.Tree, PlantKind.Vine, PlantKind.Ground, PlantKind.Tree,
            PlantKind.Tree, PlantKind.Vine, PlantKind.Tree, PlantKind.Bush, PlantKind.Tree,
        };

        private sealed class Plot
        {
            public int Fruit, Stage;
            public Transform Root, Plant;
            public Vector2 Viewport;
            public float RowScale, Grow = 1f, Phase;
        }

        private Camera cam;
        private JuiceFx fx;
        private SoundSynth sound;
        private readonly List<Plot> plots = new List<Plot>();
        private readonly List<Transform> flowers = new List<Transform>();
        private readonly List<Vector3> flowerData = new List<Vector3>(); // x,y viewport, z boyut
        private float unit;

        public bool Animating { get; private set; }

        public static GardenView Create(Transform parent, Camera cam, JuiceFx fx, SoundSynth sound)
        {
            var go = new GameObject("Bahce");
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<GardenView>();
            g.cam = cam;
            g.fx = fx;
            g.sound = sound;
            g.Build();
            return g;
        }

        private void Build()
        {
            int n = GardenData.FruitCount;
            var layout = Layout(cam.aspect, n);
            for (int f = 0; f < n; f++)
            {
                var root = new GameObject("Bitki" + f).transform;
                root.SetParent(transform, false);
                var soil = AddSprite(root, GardenArt.Soil, 0);
                soil.transform.localPosition = new Vector3(0, 0.02f, 0);
                var p = new Plot
                {
                    Fruit = f, Root = root, Viewport = layout[f].Item1, RowScale = layout[f].Item2,
                    Stage = GardenData.Seen(f), Phase = Random.value * 6f,
                };
                plots.Add(p);
                SetStage(p, Mathf.Min(p.Stage, GardenData.Stage(f)));
            }

            // Kır çiçekleri: her biten bölüm bir tane (yerleri sabit tohumla seçilir)
            var rnd = new System.Random(42);
            int count = Mathf.Min(GardenData.Flowers, 80);
            for (int i = 0; i < count; i++)
            {
                float x = (float)rnd.NextDouble() * 0.96f + 0.02f;
                float y = 0.03f + Mathf.Pow((float)rnd.NextDouble(), 1.3f) * 0.40f;
                var t = new GameObject("Cicek").transform;
                t.SetParent(transform, false);
                var sr = t.gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = GardenArt.Flower(rnd.Next(GardenArt.FlowerColorCount));
                sr.sortingOrder = Mathf.RoundToInt((0.5f - y) * 30f);
                flowers.Add(t);
                flowerData.Add(new Vector3(x, y, Mathf.Lerp(0.16f, 0.06f, y / 0.43f)));
                // Yeni açanlar sonra belirsin
                if (i >= GardenData.SeenFlowers) t.localScale = Vector3.zero;
            }

            StartCoroutine(GrowNew());
        }

        /// <summary>Bitkilerin ekrandaki yerleri: arkadan öne sıralar, arkadakiler küçük.</summary>
        private static List<(Vector2, float)> Layout(float aspect, int n)
        {
            var result = new List<(Vector2, float)>();
            int[] rows = aspect < 1f ? new[] { 3, 4, 3 } : new[] { 5, 5 };
            float[] ys = aspect < 1f ? new[] { 0.44f, 0.31f, 0.18f } : new[] { 0.42f, 0.23f };
            float[] scales = aspect < 1f ? new[] { 0.72f, 0.86f, 1f } : new[] { 0.8f, 1f };
            int f = 0;
            for (int r = 0; r < rows.Length && f < n; r++)
                for (int i = 0; i < rows[r] && f < n; i++, f++)
                {
                    float x = (i + 0.5f) / rows[r];
                    x = Mathf.Lerp(0.08f, 0.92f, x) + (r % 2 == 1 ? 0f : 0.0f);
                    result.Add((new Vector2(x, ys[r]), scales[r]));
                }
            return result;
        }

        private SpriteRenderer AddSprite(Transform parent, Sprite s, int order)
        {
            var go = new GameObject("s");
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Bitkinin görüntüsünü verilen aşamaya göre baştan kurar.</summary>
        private void SetStage(Plot p, int stage)
        {
            p.Stage = stage;
            if (p.Plant != null) Destroy(p.Plant.gameObject);
            var plant = new GameObject("Govde").transform;
            plant.SetParent(p.Root, false);
            p.Plant = plant;
            int baseOrder = 1 + Mathf.RoundToInt((0.5f - p.Viewport.y) * 30f);
            p.Root.GetChild(0).GetComponent<SpriteRenderer>().sortingOrder = baseOrder;
            var kind = Kinds[p.Fruit % Kinds.Length];

            if (stage == 0)
            {
                var seed = AddSprite(plant, GardenArt.Seed, baseOrder + 1);
                seed.transform.localPosition = new Vector3(0, 0.06f, 0);
                seed.transform.localScale = Vector3.one * 0.5f;
                return;
            }
            if (stage == 1)
            {
                AddSprite(plant, GardenArt.Sprout, baseOrder + 1).transform.localScale = Vector3.one * 0.9f;
                return;
            }

            var body = AddSprite(plant, GardenArt.Plant(kind), baseOrder + 1);
            float size = stage == 2 ? 0.55f : 1f;
            body.transform.localScale = Vector3.one * size;

            var spots = GardenArt.Spots(kind);
            if (stage == 3)
            {
                for (int i = 0; i < spots.Length; i++)
                {
                    var b = AddSprite(plant, GardenArt.Blossom, baseOrder + 2);
                    b.transform.localPosition = spots[i] + new Vector2(0.04f, 0.05f) * (i % 2 == 0 ? 1 : -1);
                    b.transform.localScale = Vector3.one * 0.6f;
                }
            }
            else if (stage >= 4)
            {
                float fs = kind == PlantKind.Ground ? 0.36f : kind == PlantKind.Tree ? 0.2f : 0.17f;
                for (int i = 0; i < spots.Length; i++)
                {
                    var fr = AddSprite(plant, ProceduralArt.Fruit(p.Fruit), baseOrder + 2);
                    fr.transform.localPosition = spots[i];
                    fr.transform.localScale = Vector3.one * fs;
                    fr.transform.localRotation = Quaternion.Euler(0, 0, (i * 37f) % 30f - 15f);
                }
            }
        }

        /// <summary>Son ziyaretten beri büyüyen bitkileri sırayla büyüt, yeni çiçekleri aç.</summary>
        private IEnumerator GrowNew()
        {
            Animating = true;
            yield return new WaitForSeconds(0.5f);
            foreach (var p in plots)
            {
                int target = GardenData.Stage(p.Fruit);
                while (p.Stage < target)
                {
                    SetStage(p, p.Stage + 1);
                    p.Grow = 0f;
                    var top = PlotWorld(p) + Vector3.up * unit * p.RowScale * (p.Stage >= 3 ? 1.0f : 0.4f);
                    fx.Burst(top, Palette.Bugs[p.Fruit % Palette.Bugs.Length]);
                    sound.Note(p.Fruit, 0.5f, 1f + p.Stage * 0.12f);
                    yield return new WaitForSeconds(0.55f);
                }
            }
            for (int i = GardenData.SeenFlowers; i < flowers.Count; i++)
            {
                flowerGrow[i] = 0f;
                if (i % 3 == 0) sound.Note(i % GardenData.FruitCount, 0.25f, 1.5f);
                yield return new WaitForSeconds(0.12f);
            }
            GardenData.MarkAllSeen();
            Animating = false;
        }

        private readonly Dictionary<int, float> flowerGrow = new Dictionary<int, float>();

        private Vector3 PlotWorld(Plot p)
        {
            var w = cam.ViewportToWorldPoint(new Vector3(p.Viewport.x, p.Viewport.y, 10f));
            w.z = 0f;
            return w;
        }

        private void LateUpdate()
        {
            float h = cam.orthographicSize * 2f;
            unit = h * Mathf.Min(0.2f, cam.aspect * 0.245f);
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            foreach (var p in plots)
            {
                p.Root.position = PlotWorld(p);
                p.Grow = Mathf.Min(1f, p.Grow + dt * 2.2f);
                // Büyürken yaylanarak açılır (biraz taşar, sonra oturur)
                float g = p.Grow >= 1f ? 1f : 1f + Mathf.Sin(p.Grow * Mathf.PI * 1.25f) * (1f - p.Grow) * 0.6f - (1f - p.Grow) * 0.6f;
                p.Root.localScale = Vector3.one * unit * p.RowScale;
                p.Plant.localScale = new Vector3(Mathf.Max(0.01f, g), Mathf.Max(0.01f, g), 1f);
                // Esintide hafif salınım
                p.Plant.localRotation = Quaternion.Euler(0, 0, 1.6f * Mathf.Sin(t * 1.1f + p.Phase));
            }

            for (int i = 0; i < flowers.Count; i++)
            {
                var d = flowerData[i];
                var w = cam.ViewportToWorldPoint(new Vector3(d.x, d.y, 10f));
                w.z = 0f;
                flowers[i].position = w;
                float s = d.z * h * 0.5f;
                if (i >= GardenData.SeenFlowers || flowerGrow.ContainsKey(i))
                {
                    float gr = flowerGrow.TryGetValue(i, out var v) ? v : 0f;
                    if (flowerGrow.ContainsKey(i)) flowerGrow[i] = Mathf.Min(1f, gr + dt * 3f);
                    s *= Mathf.Sin(Mathf.Clamp01(gr) * Mathf.PI * 0.5f) * (1f + 0.2f * Mathf.Sin(Mathf.Clamp01(gr) * Mathf.PI));
                }
                flowers[i].localScale = Vector3.one * s;
                flowers[i].localRotation = Quaternion.Euler(0, 0, 4f * Mathf.Sin(t * 1.6f + i));
            }
        }

        /// <summary>Her bitkinin altına yazılacak isim ve aşama (ekran koordinatı, GUI için).</summary>
        public IEnumerable<(Vector2 screen, string name, string stage, int fruit, int st)> Labels()
        {
            foreach (var p in plots)
            {
                var sp = cam.WorldToScreenPoint(PlotWorld(p));
                bool known = p.Stage > 0;
                yield return (new Vector2(sp.x, Screen.height - sp.y), known ? GardenData.PlantName(p.Fruit) : "???",
                              GardenData.StageNames[p.Stage], p.Fruit, p.Stage);
            }
        }
    }

    /// <summary>Bahçe çizimleri: toprak, tohum, filiz, ağaç, çalı, asma, çiçekler. Kodla üretilir.</summary>
    public static class GardenArt
    {
        private const int Ppu = 160;
        private static Sprite soil, seed, sprout, blossom;
        private static readonly Dictionary<PlantKind, Sprite> plants = new Dictionary<PlantKind, Sprite>();
        private static readonly Dictionary<int, Sprite> flowers = new Dictionary<int, Sprite>();

        public static Sprite Soil => soil ? soil : soil = MakeSoil();
        public static Sprite Seed => seed ? seed : seed = MakeSeed();
        public static Sprite Sprout => sprout ? sprout : sprout = MakeSprout();
        public static Sprite Blossom => blossom ? blossom : blossom = MakeBlossom();

        public static Sprite Plant(PlantKind k)
        {
            if (!plants.TryGetValue(k, out var s) || !s) plants[k] = s = MakePlant(k);
            return s;
        }

        private static readonly Color[] FlowerColors =
        {
            new Color(1f, 1f, 0.97f), new Color(1f, 0.84f, 0.25f), new Color(0.96f, 0.45f, 0.62f),
            new Color(0.70f, 0.58f, 0.98f), new Color(0.95f, 0.30f, 0.25f),
        };
        public static int FlowerColorCount => FlowerColors.Length;

        public static Sprite Flower(int c)
        {
            if (!flowers.TryGetValue(c, out var s) || !s) flowers[c] = s = MakeFlower(FlowerColors[c % FlowerColors.Length]);
            return s;
        }

        /// <summary>Meyve ya da çiçeklerin bitki üzerindeki yerleri (bitki birimi, taban 0).</summary>
        public static Vector2[] Spots(PlantKind k)
        {
            switch (k)
            {
                case PlantKind.Tree:
                    return new[] { new Vector2(-0.2f, 0.95f), new Vector2(0.18f, 1.06f), new Vector2(0f, 1.26f), new Vector2(-0.06f, 0.82f), new Vector2(0.27f, 0.84f) };
                case PlantKind.Vine:
                    return new[] { new Vector2(-0.28f, 0.55f), new Vector2(-0.05f, 0.62f), new Vector2(0.22f, 0.58f), new Vector2(0.08f, 0.42f), new Vector2(-0.18f, 0.38f) };
                case PlantKind.Ground:
                    return new[] { new Vector2(-0.22f, 0.12f), new Vector2(0.26f, 0.14f) };
                default:
                    return new[] { new Vector2(-0.24f, 0.24f), new Vector2(0.2f, 0.28f), new Vector2(0f, 0.44f), new Vector2(-0.06f, 0.14f), new Vector2(0.3f, 0.12f) };
            }
        }

        // ------------------------------------------------------------------ boyama

        private delegate Color Painter(float x, float y);

        /// <summary>w x h birimlik tuvali boyar; x -w/2..w/2, y 0..h (pivot alt orta).</summary>
        private static Sprite Paint(float w, float h, Vector2 pivot, Painter f)
        {
            int pw = Mathf.CeilToInt(w * Ppu), ph = Mathf.CeilToInt(h * Ppu);
            var px = new Color[pw * ph];
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                    px[y * pw + x] = f((x + 0.5f) / Ppu - w * pivot.x, (y + 0.5f) / Ppu - h * pivot.y);
            var tex = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, pw, ph), pivot, Ppu);
        }

        private static float Cover(float d) => Mathf.Clamp01(0.5f - d * Ppu);

        private static float Circle(float x, float y, float cx, float cy, float r) =>
            Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        private static float Ell(float x, float y, float rx, float ry) =>
            (Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry)) - 1f) * Mathf.Min(rx, ry);

        private static float Hash(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>Yumuşak değer gürültüsü (0..1).</summary>
        private static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        private static Color With(Color c, float a) => new Color(c.r, c.g, c.b, a);

        private static Sprite MakeSoil() => Paint(1.1f, 0.34f, new Vector2(0.5f, 0.5f), (x, y) =>
        {
            float d = Ell(x, y, 0.5f, 0.13f);
            float lit = Mathf.Clamp01(0.5f + y / 0.2f);
            var c = Color.Lerp(new Color(0.30f, 0.20f, 0.12f), new Color(0.52f, 0.37f, 0.22f), lit);
            c *= 0.85f + 0.3f * Noise(x * 40f, y * 40f);
            float pebble = Hash(Mathf.Floor(x * 30f), Mathf.Floor(y * 30f)) > 0.93f ? 0.15f : 0f;
            c = Color.Lerp(c, new Color(0.7f, 0.62f, 0.5f), pebble);
            // Kenarda çimene karışan yumuşak gölge
            float shadow = Mathf.Clamp01(1f - Ell(x, y + 0.01f, 0.55f, 0.16f) / 0.04f) * 0.35f;
            float a = Cover(d);
            return a > 0f ? With(c, a) : new Color(0.1f, 0.18f, 0.05f, Mathf.Clamp01(shadow) * (d < 0.05f ? 1f : 0f));
        });

        private static Sprite MakeSeed() => Paint(0.3f, 0.3f, new Vector2(0.5f, 0f), (x, y) =>
        {
            float d = Ell(x, y - 0.12f, 0.08f, 0.11f);
            float hl = Mathf.Clamp01(1f - Circle(x, y, -0.03f, 0.16f, 0f) / 0.06f);
            var c = Color.Lerp(new Color(0.45f, 0.30f, 0.15f), new Color(0.85f, 0.70f, 0.45f), hl * 0.6f);
            return With(c, Cover(d));
        });

        private static Sprite MakeSprout() => Paint(0.5f, 0.45f, new Vector2(0.5f, 0f), (x, y) =>
        {
            float stem = Mathf.Abs(x - Mathf.Sin(y * 6f) * 0.015f) - 0.018f;
            stem = Mathf.Max(stem, y - 0.28f);
            // İki yaprak: eğik elipsler
            float l1 = LeafSdf(x + 0.09f, y - 0.30f, 0.11f, 0.05f, 25f);
            float l2 = LeafSdf(x - 0.09f, y - 0.33f, 0.12f, 0.055f, -30f);
            float leaf = Mathf.Min(l1, l2);
            float d = Mathf.Min(stem, leaf);
            var c = leaf < stem
                ? Color.Lerp(new Color(0.30f, 0.62f, 0.20f), new Color(0.62f, 0.85f, 0.35f), Mathf.Clamp01((y - 0.27f) / 0.1f))
                : new Color(0.35f, 0.58f, 0.22f);
            return With(c, Cover(d));
        });

        private static float LeafSdf(float x, float y, float rx, float ry, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float u = x * c + y * s, v = -x * s + y * c;
            return Ell(u, v, rx, ry);
        }

        private static Sprite MakeBlossom() => Paint(0.26f, 0.26f, new Vector2(0.5f, 0.5f), (x, y) =>
        {
            float d = 1f;
            for (int i = 0; i < 5; i++)
            {
                float a = (90f + i * 72f) * Mathf.Deg2Rad;
                d = Mathf.Min(d, Circle(x, y, Mathf.Cos(a) * 0.055f, Mathf.Sin(a) * 0.055f, 0.05f));
            }
            float r = Mathf.Sqrt(x * x + y * y);
            var c = Color.Lerp(new Color(1f, 0.78f, 0.86f), Color.white, Mathf.Clamp01(r / 0.1f));
            if (r < 0.03f) c = new Color(1f, 0.85f, 0.3f);
            return With(c, Cover(d));
        });

        private static Sprite MakeFlower(Color petal) => Paint(0.5f, 0.6f, new Vector2(0.5f, 0f), (x, y) =>
        {
            float stem = Mathf.Max(Mathf.Abs(x) - 0.02f, y - 0.38f);
            float leaf = LeafSdf(x - 0.07f, y - 0.16f, 0.08f, 0.03f, 30f);
            float d = 1f;
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 15f) * Mathf.Deg2Rad;
                d = Mathf.Min(d, LeafSdf(x - Mathf.Cos(a) * 0.09f, y - 0.42f - Mathf.Sin(a) * 0.09f, 0.085f, 0.05f, i * 60f + 15f));
            }
            float center = Circle(x, y, 0f, 0.42f, 0.045f);
            if (center < 0f || (center < 0.01f && d > 0f)) return With(new Color(0.95f, 0.72f, 0.15f), Cover(center));
            if (d < 0.005f)
            {
                var c = Color.Lerp(petal * 0.85f, petal, Mathf.Clamp01(Mathf.Sqrt(x * x + (y - 0.42f) * (y - 0.42f)) / 0.15f));
                return With(c, Cover(d));
            }
            float green = Mathf.Min(stem, leaf);
            return With(new Color(0.30f, 0.55f, 0.20f), Cover(green));
        });

        /// <summary>Ağaç (1 x 1.5), çalı (1 x 0.65), asma (çardaklı, 1 x 0.85), yere yayılan (1 x 0.35).</summary>
        private static Sprite MakePlant(PlantKind k)
        {
            switch (k)
            {
                case PlantKind.Tree:
                    return Paint(1.0f, 1.55f, new Vector2(0.5f, 0f), (x, y) =>
                    {
                        var circles = new[] { new Vector3(0f, 1.02f, 0.36f), new Vector3(-0.23f, 0.92f, 0.25f), new Vector3(0.23f, 0.94f, 0.26f),
                                              new Vector3(-0.1f, 1.24f, 0.25f), new Vector3(0.13f, 1.2f, 0.24f) };
                        return Foliage(x, y, circles, new Vector2(0f, 1.05f), 0.48f, Trunk(x, y, 0.07f, 0.85f));
                    });
                case PlantKind.Vine:
                    return Paint(1.0f, 0.85f, new Vector2(0.5f, 0f), (x, y) =>
                    {
                        // Ahşap çardak: iki direk ve üst kiriş
                        float post = Mathf.Min(Mathf.Abs(x + 0.38f) - 0.025f, Mathf.Abs(x - 0.38f) - 0.025f);
                        post = Mathf.Max(post, y - 0.72f);
                        float beam = Mathf.Max(Mathf.Abs(y - 0.7f) - 0.025f, Mathf.Abs(x) - 0.45f);
                        float wood = Mathf.Min(post, beam);
                        var circles = new[] { new Vector3(-0.25f, 0.55f, 0.17f), new Vector3(0f, 0.6f, 0.2f), new Vector3(0.25f, 0.56f, 0.17f),
                                              new Vector3(-0.12f, 0.4f, 0.15f), new Vector3(0.14f, 0.42f, 0.14f), new Vector3(0.05f, 0.22f, 0.1f) };
                        var behind = With(new Color(0.55f, 0.38f, 0.22f) * (0.85f + 0.2f * Noise(x * 60f, y * 8f)), Cover(wood));
                        return Foliage(x, y, circles, new Vector2(0f, 0.5f), 0.4f, behind);
                    });
                case PlantKind.Ground:
                    return Paint(1.0f, 0.4f, new Vector2(0.5f, 0f), (x, y) =>
                    {
                        var circles = new[] { new Vector3(-0.32f, 0.1f, 0.1f), new Vector3(-0.12f, 0.14f, 0.12f), new Vector3(0.08f, 0.13f, 0.11f),
                                              new Vector3(0.3f, 0.1f, 0.1f), new Vector3(0f, 0.24f, 0.09f) };
                        return Foliage(x, y, circles, new Vector2(0f, 0.12f), 0.4f, new Color(0, 0, 0, 0));
                    });
                default:
                    return Paint(1.0f, 0.7f, new Vector2(0.5f, 0f), (x, y) =>
                    {
                        var circles = new[] { new Vector3(0f, 0.26f, 0.25f), new Vector3(-0.26f, 0.18f, 0.18f), new Vector3(0.26f, 0.2f, 0.19f),
                                              new Vector3(-0.1f, 0.4f, 0.18f), new Vector3(0.13f, 0.42f, 0.16f) };
                        return Foliage(x, y, circles, new Vector2(0f, 0.3f), 0.35f, new Color(0, 0, 0, 0));
                    });
            }
        }

        private static Color Trunk(float x, float y, float halfW, float top)
        {
            float w = halfW * (1f - 0.35f * y / top);
            float d = Mathf.Max(Mathf.Abs(x) - w, y - top);
            // Dallar
            float b1 = Mathf.Abs((x + 0.12f) - (y - 0.62f) * -0.7f) - 0.025f;
            b1 = Mathf.Max(b1, Mathf.Max(0.6f - y, y - 0.9f));
            float b2 = Mathf.Abs((x - 0.12f) - (y - 0.66f) * 0.7f) - 0.025f;
            b2 = Mathf.Max(b2, Mathf.Max(0.64f - y, y - 0.92f));
            d = Mathf.Min(d, Mathf.Min(b1, b2));
            float side = Mathf.Clamp01(0.5f + x / (halfW * 2f));
            var c = Color.Lerp(new Color(0.30f, 0.20f, 0.12f), new Color(0.55f, 0.40f, 0.26f), side);
            c *= 0.85f + 0.25f * Noise(x * 90f, y * 12f);
            return With(c, Cover(d));
        }

        /// <summary>Yuvarlak yaprak kümeleri: sağ üstten ışık, yaprak dokusu, koyu iç gölgeler.</summary>
        private static Color Foliage(float x, float y, Vector3[] circles, Vector2 center, float radius, Color behind)
        {
            float d = 1f;
            foreach (var c in circles) d = Mathf.Min(d, Circle(x, y, c.x, c.y, c.z));
            d += (Noise(x * 30f, y * 30f) - 0.5f) * 0.03f;
            float a = Cover(d);
            if (a <= 0f) return behind;
            float nx = (x - center.x) / radius, ny = (y - center.y) / radius;
            float light = Mathf.Clamp01(0.45f + 0.45f * (nx * 0.6f + ny * 0.8f));
            float leaf = Noise(x * 55f, y * 55f) * 0.6f + Noise(x * 120f, y * 120f) * 0.4f;
            float rim = Mathf.Clamp01(1f + d * 14f); // kenara yakın daha açık
            var col = Color.Lerp(new Color(0.13f, 0.32f, 0.12f), new Color(0.45f, 0.70f, 0.25f), light * 0.75f + leaf * 0.25f);
            col = Color.Lerp(col, col * 0.75f, (1f - rim) * 0.3f);
            // Arka (behind) ile kenar karışımı
            float ba = behind.a;
            if (ba > 0f) col = Color.Lerp(behind, col, a);
            return With(col, Mathf.Max(a, ba));
        }
    }
}
