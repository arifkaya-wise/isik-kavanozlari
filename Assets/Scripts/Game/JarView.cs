using System.Collections;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Cam kavanoz görseli: gövde, kapak ve tamamlanınca yayılan ışık.
    /// Kavanoz kendi yerine yumuşakça kayar (yeni kavanoz eklenince yerleşim değişir).
    /// </summary>
    public sealed class JarView : MonoBehaviour
    {
        public const float Width = 1.0f;
        public const float SlotHeight = 0.72f;
        public const float BottomPad = 0.42f;

        public int Capacity { get; private set; }
        public float Height => Capacity * SlotHeight + BottomPad;
        public bool Completed { get; private set; }

        private SpriteRenderer body, lid, halo;
        private Vector3 current;
        private Vector3 target;
        private float lightAlpha;
        private Color lightColor = Color.white;
        private Vector3 shake;

        public static JarView Create(Transform parent, int capacity, Vector3 position)
        {
            var go = new GameObject("Kavanoz");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var j = go.AddComponent<JarView>();
            j.Capacity = capacity;
            j.target = position;
            j.current = position;
            j.Build();
            return j;
        }

        private void Build()
        {
            halo = AddSprite("Isik", ProceduralArt.SoftGlow, new Color(1, 1, 1, 0), 0);
            halo.transform.localPosition = new Vector3(0, Height * 0.5f, 0);
            halo.transform.localScale = new Vector3(Width * 2.6f, Height * 1.6f, 1);

            body = AddSprite("Govde", ProceduralArt.Jar(Width, Height), Color.white, 5);
            // Cam parlamaları meyvelerin önünde durur, böylece meyveler gerçekten camın içinde görünür
            AddSprite("CamParlama", ProceduralArt.JarFront(Width, Height), Color.white, 18);

            lid = AddSprite("Kapak", ProceduralArt.Lid(Width * ProceduralArt.NeckRatio + 0.06f), new Color(1f, 1f, 1f, 0f), 20);
            lid.transform.localPosition = new Vector3(0, Height + 0.6f, 0);
        }

        private SpriteRenderer AddSprite(string name, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        public void MoveTo(Vector3 position) => target = position;

        /// <summary>i. sıradaki böceğin dünya konumu (0 = en alt). Hedef konuma göre hesaplanır.</summary>
        public Vector3 SlotPosition(int i) =>
            target + new Vector3(0, BottomPad * 0.6f + SlotHeight * (i + 0.5f), 0);

        /// <summary>Seçilen grubun havada beklediği yer: kavanozun hemen üstü.</summary>
        public Vector3 HoverPosition(int i) =>
            target + new Vector3(0, Height + 0.45f + SlotHeight * 0.85f * i, 0);

        public bool Contains(Vector3 world)
        {
            var p = world - target;
            return Mathf.Abs(p.x) < Width * 0.68f && p.y > -0.3f && p.y < Height + 1.2f;
        }

        private void Update()
        {
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            current = Vector3.Lerp(current, target, k);
            transform.position = current + shake;

            float want = Completed ? 0.55f + 0.08f * Mathf.Sin(Time.time * 1.8f) : 0f;
            lightAlpha = Mathf.MoveTowards(lightAlpha, want, Time.deltaTime * 0.8f);
            lightColor.a = lightAlpha;
            halo.color = lightColor;
        }

        /// <summary>Kavanoz tamamlandı ya da (geri alma ile) açıldı.</summary>
        public void SetCompleted(bool completed, Color color)
        {
            if (completed == Completed) return;
            Completed = completed;
            lightColor = color;
            StopCoroutine(nameof(LidRoutine));
            StartCoroutine(nameof(LidRoutine));
        }

        private IEnumerator LidRoutine()
        {
            Vector3 up = new Vector3(0, Height + 0.6f, 0), seat = new Vector3(0, Height + 0.03f, 0);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.28f;
                float e = Completed ? Mathf.SmoothStep(0, 1, t) : 1f - Mathf.SmoothStep(0, 1, t);
                lid.transform.localPosition = Vector3.Lerp(up, seat, e);
                var c = lid.color; c.a = e; lid.color = c;
                yield return null;
            }
        }

        /// <summary>Geçersiz hamlede kırmızı uyarı yerine nazik bir "hayır" sallanması.</summary>
        public void Nudge()
        {
            StopCoroutine(nameof(NudgeRoutine));
            StartCoroutine(nameof(NudgeRoutine));
        }

        private IEnumerator NudgeRoutine()
        {
            float t = 0f;
            while (t < 0.3f)
            {
                t += Time.deltaTime;
                shake = new Vector3(Mathf.Sin(t * 60f) * 0.04f * (1f - t / 0.3f), 0, 0);
                yield return null;
            }
            shake = Vector3.zero;
        }
    }
}
