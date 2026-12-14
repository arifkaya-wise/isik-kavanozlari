using System.Collections;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Tek bir ateş böceği: parlak gövde, nefes alan ışık halesi, renk körü deseni.
    /// Yerindeyken hafifçe salınır, hamlede kavisli bir yolla süzülerek uçar.
    /// </summary>
    public sealed class BugView : MonoBehaviour
    {
        public int ColorIndex { get; private set; }
        public bool Flying { get; private set; }

        private SpriteRenderer core, glow;
        private Vector3 home;
        private float phase;
        private float alpha = 1f;

        public static BugView Create(Transform parent, int color, float size, Vector3 position)
        {
            var go = new GameObject("Bocek");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var bug = go.AddComponent<BugView>();
            bug.Build(color, size);
            bug.home = position;
            return bug;
        }

        private void Build(int color, float size)
        {
            ColorIndex = color;
            phase = Random.value * 10f;
            var c = Palette.Bugs[color % Palette.Bugs.Length];

            glow = Child("Hale", ProceduralArt.SoftGlow, c, size * 1.7f, 0);
            core = Child("Meyve", ProceduralArt.Fruit(color), Color.white, size * 1.3f, 1);
        }

        /// <summary>Mevsim değişince meyve çizimini yeniler.</summary>
        public void RefreshArt() => core.sprite = ProceduralArt.Fruit(ColorIndex);

        private SpriteRenderer Child(string name, Sprite sprite, Color color, float scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 10 + order;
            return sr;
        }

        /// <summary>Böceğin durması gereken yer. Uçmuyorsa oraya yumuşakça kayar.</summary>
        public void SetHome(Vector3 worldPos) => home = worldPos;

        private void Update()
        {
            float t = Time.time;
            if (!Flying)
            {
                var bob = new Vector3(Mathf.Sin(t * 1.3f + phase) * 0.015f, Mathf.Sin(t * 1.7f + phase) * 0.025f, 0);
                float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, home + bob, k);
            }

            // Konma zıplaması: önce basılıp yayvanlaşır, sonra yaylanarak toparlanır
            if (squashT < 0.6f)
            {
                squashT += Time.deltaTime;
                float a = squashAmp * Mathf.Exp(-squashT * 8f) * Mathf.Cos(squashT * 26f);
                transform.localScale = new Vector3(1f + a, 1f - a, 1f);
                if (squashT >= 0.6f) transform.localScale = Vector3.one;
            }

            AnimateMelt();

            // Hale yavaşça "nefes alır"
            float pulse = 0.22f + 0.08f * Mathf.Sin(t * 2.1f + phase);
            var gc = glow.color; gc.a = pulse * alpha; glow.color = gc;
            var cc = core.color; cc.a = alpha; core.color = cc;
        }

        private float squashT = 1f, squashAmp;
        private SpriteRenderer iceCube;
        public bool Frozen { get; private set; }

        /// <summary>Buzlu meyve: üstünde buz küpü durur. Eriyince küp büyüyüp saydamlaşarak kaybolur.</summary>
        public void SetFrozen(bool frozen, bool animate = true)
        {
            if (frozen == Frozen && (frozen == (iceCube != null))) return;
            Frozen = frozen;
            if (frozen)
            {
                if (iceCube == null)
                {
                    iceCube = Child("Buz", RuleArt.Ice, Color.white, core.transform.localScale.x * 1.12f, 2);
                }
                iceCube.color = Color.white;
                iceCube.transform.localScale = core.transform.localScale * 1.12f;
                return;
            }
            if (iceCube == null) return;
            if (melting != null) Destroy(melting.gameObject);
            if (animate) { melting = iceCube; meltT = 0f; meltScale = iceCube.transform.localScale; }
            else Destroy(iceCube.gameObject);
            iceCube = null;
        }

        // Eriyen küp Update içinde canlandırılır (uçuş başlasa da yarım kalmaz)
        private SpriteRenderer melting;
        private float meltT;
        private Vector3 meltScale;

        private void AnimateMelt()
        {
            if (melting == null) return;
            meltT += Time.deltaTime / 0.45f;
            melting.transform.localScale = meltScale * (1f + 0.35f * meltT);
            melting.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - meltT));
            if (meltT >= 1f) { Destroy(melting.gameObject); melting = null; }
        }

        /// <summary>Kavanoza konduğu an hafif zıplama (basılma ve yaylanma).</summary>
        public void Land(float strength = 1f)
        {
            squashT = 0f;
            squashAmp = 0.26f * strength;
        }

        /// <summary>Kavisli bir yolla hedefe uçar. delay, grup halinde uçarken sırayla kalkmak için.</summary>
        public void FlyTo(Vector3 target, float duration, float arc, float delay = 0f, System.Action onArrive = null)
        {
            home = target;
            StopAllCoroutines();
            StartCoroutine(Fly(target, duration, arc, delay, onArrive));
        }

        private IEnumerator Fly(Vector3 target, float duration, float arc, float delay, System.Action onArrive)
        {
            Flying = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            Vector3 start = transform.position;
            Vector3 control = (start + target) * 0.5f + Vector3.up * arc;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                // İkinci dereceden Bezier eğrisi
                Vector3 a = Vector3.Lerp(start, control, e);
                Vector3 b = Vector3.Lerp(control, target, e);
                transform.position = Vector3.Lerp(a, b, e);
                yield return null;
            }
            transform.position = target;
            Flying = false;
            onArrive?.Invoke();
        }

        /// <summary>Bölüm sonunda gökyüzüne yükselip söner.</summary>
        public void Release(Vector3 skyTarget, float delay)
        {
            StopAllCoroutines();
            StartCoroutine(ReleaseRoutine(skyTarget, delay));
        }

        private IEnumerator ReleaseRoutine(Vector3 skyTarget, float delay)
        {
            Flying = true;
            yield return new WaitForSeconds(delay);
            Vector3 start = transform.position;
            float t = 0f;
            const float duration = 2.4f;
            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 2f);
                var wobble = new Vector3(Mathf.Sin(t * 9f + phase) * 0.25f, 0, 0);
                transform.position = Vector3.Lerp(start, skyTarget, e) + wobble;
                alpha = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
