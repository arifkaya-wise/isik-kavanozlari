using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Prototip seslerini kodla sentezler: her renk pentatonik bir nota (rastgele
    /// hamleler bile kulağa hoş gelir), cam tınısı, kapak "tık"ı ve yumuşak bir gece
    /// ambiyansı. Gerçek ses tasarımı gelince bu klipler dosyalarla değiştirilir.
    /// </summary>
    public sealed class SoundSynth : MonoBehaviour
    {
        private const int Rate = 44100;

        // Do majör pentatonik: C4 D4 E4 G4 A4 C5 D5 E5 G5 A5
        private static readonly float[] Pentatonic =
            { 261.63f, 293.66f, 329.63f, 392.00f, 440.00f, 523.25f, 587.33f, 659.25f, 783.99f, 880.00f };

        private AudioClip[] notes;
        private AudioClip lidClick, softBump, ambience;
        private AudioSource[] pool;
        private int next;

        public static SoundSynth Create(Transform parent)
        {
            var go = new GameObject("Sesler");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<SoundSynth>();
            s.Build();
            return s;
        }

        private void Build()
        {
            notes = new AudioClip[Pentatonic.Length];
            for (int i = 0; i < notes.Length; i++)
                notes[i] = GlassNote("nota" + i, Pentatonic[i], 1.1f);
            lidClick = Click();
            softBump = GlassNote("tumsek", 130.81f, 0.35f, 0.35f);
            ambience = Ambience();

            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
            }

            var amb = gameObject.AddComponent<AudioSource>();
            amb.clip = ambience;
            amb.loop = true;
            amb.volume = 0.35f;
            amb.Play();
        }

        public void Note(int color, float volume = 0.6f, float pitch = 1f) =>
            Play(notes[color % notes.Length], volume, pitch);

        public void Lid() => Play(lidClick, 0.7f, Random.Range(0.95f, 1.05f));
        public void Bump() => Play(softBump, 0.35f, 1f);

        private void Play(AudioClip clip, float volume, float pitch)
        {
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        /// <summary>Cam çanı: temel ton + hafif üst harmonikler, yumuşak sönüm.</summary>
        private static AudioClip GlassNote(string name, float f, float seconds, float bright = 1f)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / 0.006f);
                float env = attack * Mathf.Exp(-t * 4.2f);
                float s = Mathf.Sin(2 * Mathf.PI * f * t)
                          + 0.30f * bright * Mathf.Sin(2 * Mathf.PI * f * 2f * t) * Mathf.Exp(-t * 6f)
                          + 0.18f * bright * Mathf.Sin(2 * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 11f)
                          + 0.08f * bright * Mathf.Sin(2 * Mathf.PI * f * 5.40f * t) * Mathf.Exp(-t * 18f);
                data[i] = s * env * 0.42f;
            }
            return Make(name, data);
        }

        /// <summary>Kapağın oturma sesi: kısa, yumuşatılmış bir tık ve tiz bir cam tınısı.</summary>
        private static AudioClip Click()
        {
            int n = (int)(Rate * 0.18f);
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.25f; // basit alçak geçiren süzgeç
                float click = lp * Mathf.Exp(-t * 90f);
                float ring = Mathf.Sin(2 * Mathf.PI * 2093f * t) * Mathf.Exp(-t * 30f) * 0.25f;
                data[i] = (click * 0.9f + ring) * 0.8f;
            }
            return Make("kapak", data);
        }

        /// <summary>
        /// 8 saniyelik kesintisiz döngü: yumuşak ped akoru ve ara sıra cırcır böceği.
        /// Frekanslar 8 saniyede tam devir yapacak şekilde seçildi, döngüde çıt sesi olmaz.
        /// </summary>
        private static AudioClip Ambience()
        {
            const float seconds = 8f;
            int n = (int)(Rate * seconds);
            var data = new float[n];
            float[] pad = { 130.875f, 196.0f, 329.625f, 392.0f }; // C3 G3 E4 G4 (1/8 Hz'e yuvarlandı)
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                for (int k = 0; k < pad.Length; k++)
                {
                    float lfo = 0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * (0.125f * (k + 1)) * t + k);
                    s += Mathf.Sin(2 * Mathf.PI * pad[k] * t) * lfo / (k + 1.5f);
                }
                // Cırcır böceği: 4.5 kHz civarı kısa titreşimler, 2 saniyede bir küçük öbek
                float phase = t % 2f;
                float chirp = 0f;
                if (phase > 1.2f && phase < 1.5f)
                {
                    float gate = Mathf.Sin(2 * Mathf.PI * 30f * t) > 0.3f ? 1f : 0f;
                    chirp = Mathf.Sin(2 * Mathf.PI * 4500f * t) * gate * 0.03f;
                }
                data[i] = s * 0.10f + chirp;
            }
            return Make("ambiyans", data);
        }

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
