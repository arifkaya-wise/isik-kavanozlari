using System.Collections.Generic;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Oyun hissiyatı efektleri: meyve konarken meyve suyu sıçraması, kavanoz kapanınca
    /// parıltı patlaması ve kombo ışıltıları. Basit, havuzlanmış sprite parçacıklarıyla
    /// çizilir (parçacık sistemi ya da hazır doku gerekmez; dokular kodla üretilir).
    /// </summary>
    public sealed class JuiceFx : MonoBehaviour
    {
        private enum Kind { Drop, Spark, Ring }

        private sealed class Particle
        {
            public SpriteRenderer R;
            public Kind Kind;
            public Vector3 Pos, Vel;
            public float Life, MaxLife, Size, Spin, Gravity, Drag;
            public Color Color;
        }

        private readonly List<Particle> live = new List<Particle>();
        private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        private Sprite drop, spark, ring;

        public static JuiceFx Create(Transform parent)
        {
            var go = new GameObject("Efektler");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<JuiceFx>();
            fx.drop = DropSprite();
            fx.spark = SparkSprite();
            fx.ring = RingSprite();
            return fx;
        }

        /// <summary>Meyve kavanoza konunca: meyvenin renginde damlacıklar yukarı ve yanlara sıçrar.</summary>
        public void Splash(Vector3 at, Color juice, float strength = 1f)
        {
            int count = Mathf.RoundToInt(10 * strength);
            for (int i = 0; i < count; i++)
            {
                float ang = Mathf.Lerp(20f, 160f, Random.value) * Mathf.Deg2Rad;
                float speed = Random.Range(1.8f, 3.6f) * Mathf.Sqrt(strength);
                var c = Color.Lerp(juice, Color.white, Random.Range(0f, 0.2f));
                Spawn(Kind.Drop, at + new Vector3(Random.Range(-0.15f, 0.15f), 0.05f, 0),
                      new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0) * speed,
                      Random.Range(0.5f, 0.75f), Random.Range(0.11f, 0.2f) * Mathf.Sqrt(strength), c, 10f, 0.4f, 0f, 19);
            }
            // Çarpma anında yassı, hızla yayılan bir su lekesi
            Spawn(Kind.Ring, at + new Vector3(0, 0.02f, 0), Vector3.zero, 0.3f, 0.15f,
                  new Color(juice.r, juice.g, juice.b, 0.9f), 0f, 0f, 0f, 19);
        }

        /// <summary>Kavanoz kapanınca: halka dalgası, dışa saçılan yıldız parıltıları ve süzülen ışıltılar.</summary>
        public void Burst(Vector3 at, Color tint)
        {
            Spawn(Kind.Ring, at, Vector3.zero, 0.5f, 0.4f, Color.Lerp(tint, Color.white, 0.5f), 0f, 0f, 0f, 30);
            // Kısa, sıcak ışık parlaması
            Spawn(Kind.Spark, at, Vector3.zero, 0.35f, 1.6f, new Color(1f, 0.95f, 0.7f), 0f, 0f, 40f, 29);
            for (int i = 0; i < 18; i++)
            {
                float ang = (i / 18f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float speed = Random.Range(2.2f, 3.6f);
                var c = i % 3 == 0 ? new Color(1f, 0.9f, 0.45f) : Color.Lerp(tint, Color.white, 0.45f);
                Spawn(Kind.Spark, at, new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.8f + 0.3f, 0) * speed,
                      Random.Range(0.55f, 0.85f), Random.Range(0.30f, 0.48f), c, 2.5f, 3.0f, Random.Range(-360f, 360f), 31);
            }
            for (int i = 0; i < 8; i++)
            {
                Spawn(Kind.Spark, at + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.1f, 0.3f), 0),
                      new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.6f, 1.3f), 0),
                      Random.Range(0.8f, 1.2f), Random.Range(0.14f, 0.22f), new Color(1f, 0.97f, 0.8f), -0.3f, 1f,
                      Random.Range(-120f, 120f), 31);
            }
        }

        /// <summary>Kombo arttıkça kavanozun üstünde çoğalan küçük ışıltılar.</summary>
        public void ComboSparkle(Vector3 at, int combo)
        {
            int count = Mathf.Min(3 + combo * 2, 14);
            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Spawn(Kind.Spark, at, new Vector3(Mathf.Cos(ang), Mathf.Abs(Mathf.Sin(ang)) + 0.4f, 0) * Random.Range(0.8f, 1.8f),
                      Random.Range(0.45f, 0.7f), Random.Range(0.16f, 0.26f), new Color(1f, 0.88f, 0.4f), 1.5f, 2f,
                      Random.Range(-200f, 200f), 31);
            }
        }

        private void Spawn(Kind kind, Vector3 pos, Vector3 vel, float life, float size, Color color,
                           float gravity, float drag, float spin, int order)
        {
            var r = pool.Count > 0 ? pool.Pop() : NewRenderer();
            r.gameObject.SetActive(true);
            r.sprite = kind == Kind.Drop ? drop : kind == Kind.Spark ? spark : ring;
            r.sortingOrder = order;
            live.Add(new Particle
            {
                R = r, Kind = kind, Pos = pos, Vel = vel, Life = 0f, MaxLife = life, Size = size,
                Color = color, Gravity = gravity, Drag = drag, Spin = spin,
            });
            Apply(live[live.Count - 1]);
        }

        private SpriteRenderer NewRenderer()
        {
            var go = new GameObject("Parcacik");
            go.transform.SetParent(transform, false);
            return go.AddComponent<SpriteRenderer>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife)
                {
                    p.R.gameObject.SetActive(false);
                    pool.Push(p.R);
                    live.RemoveAt(i);
                    continue;
                }
                p.Vel += Vector3.down * p.Gravity * dt;
                p.Vel *= Mathf.Exp(-p.Drag * dt);
                p.Pos += p.Vel * dt;
                Apply(p);
            }
        }

        private static void Apply(Particle p)
        {
            float t = p.Life / p.MaxLife;
            var tr = p.R.transform;
            tr.position = p.Pos;
            var c = p.Color;
            switch (p.Kind)
            {
                case Kind.Drop:
                {
                    // Damla hız yönünde hafifçe uzar, sonda küçülerek kaybolur
                    float stretch = 1f + Mathf.Min(p.Vel.magnitude * 0.12f, 0.6f);
                    float s = p.Size * (1f - t * 0.6f);
                    tr.localScale = new Vector3(s, s * stretch, 1f);
                    tr.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(p.Vel.y, p.Vel.x) * Mathf.Rad2Deg - 90f);
                    c.a = 1f - t * t;
                    break;
                }
                case Kind.Spark:
                {
                    // Önce büyüyüp sonra küçülen, dönen yıldız
                    float s = p.Size * Mathf.Sin(Mathf.Min(1f, t * 1.4f + 0.15f) * Mathf.PI);
                    tr.localScale = Vector3.one * Mathf.Max(0.001f, s);
                    tr.rotation = Quaternion.Euler(0, 0, p.Spin * p.Life);
                    c.a = 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
                    break;
                }
                default:
                {
                    // Genişleyen ve incelen halka (küçük halka: yassı su lekesi)
                    float e = 1f - (1f - t) * (1f - t);
                    float grow = p.Size < 0.2f ? 0.9f : 1.6f;
                    float flat = p.Size < 0.2f ? 0.35f : 1f;
                    tr.localScale = new Vector3(p.Size + e * grow, (p.Size + e * grow) * flat, 1f);
                    tr.rotation = Quaternion.identity;
                    c.a = (1f - t) * 0.8f;
                    break;
                }
            }
            p.R.color = c;
        }

        // ------------------------------------------------------------------ dokular

        private static Sprite Make(Color[] px, int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s); // 1 birim
        }

        /// <summary>Parlak noktalı, yuvarlak meyve suyu damlası.</summary>
        private static Sprite DropSprite()
        {
            const int s = 32;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01((0.92f - d) * s * 0.5f);
                    float hl = Mathf.Clamp01(1f - Mathf.Sqrt((u + 0.3f) * (u + 0.3f) + (v - 0.35f) * (v - 0.35f)) / 0.3f);
                    float shade = 0.85f + 0.15f * (v + 1f) * 0.5f;
                    px[y * s + x] = new Color(Mathf.Lerp(shade, 1f, hl), Mathf.Lerp(shade, 1f, hl), Mathf.Lerp(shade, 1f, hl), a);
                }
            return Make(px, s);
        }

        /// <summary>Dört kollu yumuşak yıldız parıltısı.</summary>
        private static Sprite SparkSprite()
        {
            const int s = 64;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float au = Mathf.Abs(u), av = Mathf.Abs(v);
                    float star = Mathf.Max(Mathf.Clamp01(1f - au / 0.12f - av), Mathf.Clamp01(1f - av / 0.12f - au));
                    float core = Mathf.Exp(-(u * u + v * v) * 18f);
                    float a = Mathf.Clamp01(star * 1.4f + core);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            return Make(px, s);
        }

        private static Sprite RingSprite()
        {
            const int s = 128;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Exp(-Mathf.Pow((d - 0.85f) / 0.07f, 2f));
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            return Make(px, s);
        }
    }
}
