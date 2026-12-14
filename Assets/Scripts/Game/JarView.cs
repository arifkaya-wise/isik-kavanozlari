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
            target + new Vector3(0, Height + 0.32f + SlotHeight * 0.82f * i, 0);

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
        /// <param name="onContact">Kapak cama değdiği an çağrılır (kapanış sesi buradan çalar).</param>
        public void SetCompleted(bool completed, Color color, System.Action onContact = null)
        {
            if (completed == Completed) return;
            Completed = completed;
            lightColor = color;
            if (lidRoutine != null) StopCoroutine(lidRoutine);
            lidRoutine = StartCoroutine(completed ? CloseLid(onContact) : OpenLid());
        }

        private Coroutine lidRoutine;
        private Vector3 LidUp => new Vector3(0, Height + 0.6f, 0);
        private Vector3 LidSeat => new Vector3(0, Height + 0.03f, 0);

        /// <summary>
        /// Kapak iner, cama değer, vida dişlerinde üç kez "tık" diye çevrilir ve sıkıca oturur.
        /// Zamanlama SoundSynth.LidClose sesiyle aynıdır.
        /// </summary>
        private IEnumerator CloseLid(System.Action onContact)
        {
            var lt = lid.transform;
            Vector3 up = LidUp, touch = LidSeat + new Vector3(0, 0.05f, 0);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.2f;
                float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
                lt.localPosition = Vector3.Lerp(up, touch, e);
                var c = lid.color; c.a = Mathf.Clamp01(e * 1.5f); lid.color = c;
                yield return null;
            }
            onContact?.Invoke();

            float start = Time.time;
            float end = SoundSynth.LidThunk + 0.15f;
            while (true)
            {
                float s = Time.time - start;
                if (s >= end) break;
                // Her vida tıkında biraz daha aşağı iner ve kısa bir çevrilme sarsıntısı yapar
                int done = 0;
                float twist = 0f;
                foreach (var tick in SoundSynth.LidTicks)
                {
                    if (s >= tick) done++;
                    float d = s - tick;
                    if (d >= 0f && d < 0.06f) twist = Mathf.Sin(d / 0.06f * Mathf.PI);
                }
                float drop = 0.05f * (1f - done / (float)(SoundSynth.LidTicks.Length + 1));
                float th = s - SoundSynth.LidThunk;
                float squash = 0f;
                if (th >= 0f) { drop = 0f; squash = Mathf.Sin(Mathf.Clamp01(th / 0.15f) * Mathf.PI) * Mathf.Exp(-th * 10f); }
                lt.localPosition = LidSeat + new Vector3(0, drop - squash * 0.02f, 0);
                lt.localRotation = Quaternion.Euler(0, 0, twist * 2.5f);
                lt.localScale = new Vector3(1f + twist * 0.03f + squash * 0.05f, 1f - squash * 0.12f, 1f);
                yield return null;
            }
            lt.localPosition = LidSeat;
            lt.localRotation = Quaternion.identity;
            lt.localScale = Vector3.one;
        }

        /// <summary>Geri almada kapak sessizce açılıp yukarı kalkar.</summary>
        private IEnumerator OpenLid()
        {
            var lt = lid.transform;
            lt.localRotation = Quaternion.identity;
            lt.localScale = Vector3.one;
            Vector3 from = lt.localPosition;
            float a0 = lid.color.a;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.25f;
                float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));
                lt.localPosition = Vector3.Lerp(from, LidUp, e);
                var c = lid.color; c.a = Mathf.Lerp(a0, 0f, e); lid.color = c;
                yield return null;
            }
        }

        // ---------------------------------------------------------------- kilit

        private SpriteRenderer padlock;
        private float unlockT = -1f;
        public bool Locked { get; private set; }

        /// <summary>Kilitli kavanozun önünde asma kilit durur; açılınca kilit sıçrayıp kaybolur.</summary>
        public void SetLocked(bool locked, bool animate = true)
        {
            if (locked == Locked && (locked == (padlock != null && unlockT < 0f))) return;
            Locked = locked;
            if (locked)
            {
                if (padlock == null) padlock = AddSprite("Kilit", RuleArt.Padlock, Color.white, 21);
                unlockT = -1f;
                padlock.color = Color.white;
                padlock.transform.localPosition = LockSpot;
                padlock.transform.localRotation = Quaternion.identity;
                padlock.transform.localScale = Vector3.one * 0.85f;
                body.color = new Color(0.82f, 0.84f, 0.9f);
                return;
            }
            body.color = Color.white;
            if (padlock == null) return;
            if (animate) unlockT = 0f;
            else { Destroy(padlock.gameObject); padlock = null; }
        }

        /// <summary>Kilidin dünya konumu (kalan sayıyı yazmak için).</summary>
        public Vector3 LockWorld => transform.position + LockSpot;

        private Vector3 LockSpot => new Vector3(0, Height * 0.5f, 0);

        private void LateUpdate()
        {
            if (padlock == null || unlockT < 0f) return;
            unlockT += Time.deltaTime / 0.6f;
            float t = Mathf.Clamp01(unlockT);
            padlock.transform.localPosition = LockSpot + new Vector3(0, Mathf.Sin(t * Mathf.PI) * 0.5f + t * 0.3f, 0);
            padlock.transform.localRotation = Quaternion.Euler(0, 0, t * 35f);
            padlock.transform.localScale = Vector3.one * 0.85f * (1f + 0.4f * t);
            padlock.color = new Color(1f, 1f, 1f, 1f - t * t);
            if (unlockT >= 1f) { Destroy(padlock.gameObject); padlock = null; unlockT = -1f; }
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
